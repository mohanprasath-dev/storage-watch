using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class ScheduledTaskRecord
{
	internal string TaskName { get; set; }
	internal string ExecutePath { get; set; }
	internal string Arguments { get; set; }
	internal bool Enabled { get; set; }
	internal TimeSpan? DailyTime { get; set; }
	internal string UserId { get; set; }
}

internal enum TaskActionKind
{
	CreateNew,
	ReuseExisting,
	DisableExisting,
	ReportDuplicate,
	NoChange,
	NoneFound
}

internal sealed class ScheduledTaskStatus
{
	internal bool QuerySucceeded { get; set; }
	internal string RawJson { get; set; }
	internal string Summary { get; set; }
	internal string ActionKind { get; set; }
	internal bool Enabled { get; set; }
	internal int MatchedCount { get; set; }
	internal bool DuplicateDetected { get; set; }
	internal string TaskName { get; set; }
	internal string DailyTime { get; set; }
}

internal sealed class TaskPlan
{
	internal TaskActionKind ActionKind;
	internal string TargetTaskName;
	internal List<ScheduledTaskRecord> MatchedTasks = new List<ScheduledTaskRecord>();
	internal bool DuplicateDetected;
	internal TimeSpan? PreservedTime;
	internal string Summary;
}

internal static class SchedulerService
{
	internal const string DefaultExeName = "StorageWatch.exe";
	private static readonly Regex CheckArgRegex = new Regex(@"(^|[\s""])/check($|[\s""])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	internal static bool IsOwnedStorageWatchTask(ScheduledTaskRecord task, string expectedExeName)
	{
		if (task == null)
			return false;
		if (string.IsNullOrEmpty(task.ExecutePath) || task.ExecutePath.Trim().Length == 0)
			return false;
		if (string.IsNullOrEmpty(task.Arguments) || task.Arguments.Trim().Length == 0)
			return false;

		string exeName = string.IsNullOrEmpty(expectedExeName) || expectedExeName.Trim().Length == 0
			? DefaultExeName
			: expectedExeName.Trim();

		string cleanExec = StripWrappingQuotes(task.ExecutePath);
		if (cleanExec.Length == 0)
			return false;

		char[] invalidChars = Path.GetInvalidPathChars();
		if (cleanExec.IndexOfAny(invalidChars) >= 0)
			return false;

		string baseName;
		try
		{
			baseName = Path.GetFileName(cleanExec);
		}
		catch (ArgumentException)
		{
			return false;
		}

		if (!string.Equals(baseName, exeName, StringComparison.OrdinalIgnoreCase))
			return false;

		return CheckArgRegex.IsMatch(task.Arguments);
	}

	internal static TaskPlan PlanEnable(IList<ScheduledTaskRecord> existingTasks, string sidTaskName, string targetExePath, TimeSpan? requestedTime)
	{
		TaskPlan plan = new TaskPlan();
		List<ScheduledTaskRecord> matched = FilterOwnedTasks(existingTasks, DefaultExeName);
		plan.MatchedTasks = matched;

		if (matched.Count == 0)
		{
			string newName = string.IsNullOrEmpty(sidTaskName) || sidTaskName.Trim().Length == 0
				? "StorageWatch"
				: sidTaskName.Trim();
			plan.ActionKind = TaskActionKind.CreateNew;
			plan.TargetTaskName = newName;
			plan.DuplicateDetected = false;
			plan.PreservedTime = requestedTime;
			plan.Summary = requestedTime.HasValue
				? string.Format(CultureInfo.InvariantCulture, "No compatible task found. Create new task '{0}' at {1:00}:{2:00}.", newName, requestedTime.Value.Hours, requestedTime.Value.Minutes)
				: "No compatible task found. Create new task '" + newName + "'.";
			return plan;
		}

		if (matched.Count > 1)
		{
			plan.ActionKind = TaskActionKind.ReportDuplicate;
			plan.TargetTaskName = string.Empty;
			plan.DuplicateDetected = true;
			plan.PreservedTime = null;
			plan.Summary = "Duplicate Storage Watch tasks detected (" + JoinTaskNames(matched) + "). No third task will be created.";
			return plan;
		}

		ScheduledTaskRecord single = matched[0];
		plan.TargetTaskName = single.TaskName ?? string.Empty;
		plan.DuplicateDetected = false;
		plan.PreservedTime = requestedTime.HasValue ? requestedTime : single.DailyTime;

		bool exeMatches = PathsEqualNormalized(single.ExecutePath, targetExePath);
		bool timeMatches = !requestedTime.HasValue || TimesMatchHourMinute(single.DailyTime, requestedTime);
		// When requestedTime is omitted (path-only update), preserve the task's current enabled state.
		bool enabledMatches = !requestedTime.HasValue || single.Enabled;

		if (exeMatches && timeMatches && enabledMatches)
		{
			plan.ActionKind = TaskActionKind.NoChange;
			plan.Summary = single.Enabled
				? "Existing task '" + plan.TargetTaskName + "' is already configured as requested."
				: "Existing task '" + plan.TargetTaskName + "' already points to the target executable (currently disabled; state preserved).";
			return plan;
		}

		plan.ActionKind = TaskActionKind.ReuseExisting;
		if (!requestedTime.HasValue)
		{
			plan.Summary = single.DailyTime.HasValue
				? string.Format(CultureInfo.InvariantCulture, "Reuse existing task '{0}' in place, preserving trigger time {1:00}:{2:00} and enabled state ({3}).", plan.TargetTaskName, single.DailyTime.Value.Hours, single.DailyTime.Value.Minutes, single.Enabled)
				: "Reuse existing task '" + plan.TargetTaskName + "' in place, preserving existing trigger and enabled state (" + single.Enabled + ").";
		}
		else
		{
			plan.Summary = string.Format(CultureInfo.InvariantCulture, "Reuse existing task '{0}' in place with daily trigger at {1:00}:{2:00}.", plan.TargetTaskName, requestedTime.Value.Hours, requestedTime.Value.Minutes);
		}
		return plan;
	}

	internal static TaskPlan PlanDisable(IList<ScheduledTaskRecord> existingTasks, string sidTaskName)
	{
		TaskPlan plan = new TaskPlan();
		List<ScheduledTaskRecord> matched = FilterOwnedTasks(existingTasks, DefaultExeName);
		plan.MatchedTasks = matched;

		if (matched.Count == 0)
		{
			plan.ActionKind = TaskActionKind.NoneFound;
			plan.TargetTaskName = sidTaskName ?? string.Empty;
			plan.DuplicateDetected = false;
			plan.Summary = "No compatible Storage Watch task was found to disable (expected '" + plan.TargetTaskName + "' or a compatible legacy task).";
			return plan;
		}

		plan.DuplicateDetected = matched.Count > 1;
		int enabledCount = 0;
		for (int i = 0; i < matched.Count; i++)
		{
			if (matched[i].Enabled)
				enabledCount++;
		}

		plan.TargetTaskName = matched[0].TaskName ?? string.Empty;
		if (enabledCount == 0)
		{
			plan.ActionKind = TaskActionKind.NoChange;
			plan.Summary = plan.DuplicateDetected
				? "Duplicate Storage Watch tasks found (" + JoinTaskNames(matched) + "), all already disabled."
				: "Scheduled task '" + plan.TargetTaskName + "' is already disabled.";
			return plan;
		}

		plan.ActionKind = TaskActionKind.DisableExisting;
		plan.Summary = plan.DuplicateDetected
			? "Duplicate Storage Watch tasks detected; disabling all " + enabledCount + " enabled compatible task(s): " + JoinTaskNames(matched) + "."
			: "Disable existing Storage Watch task '" + plan.TargetTaskName + "'.";
		return plan;
	}

	internal static string ResolveScriptPath()
	{
		string baseDir = AppDomain.CurrentDomain.BaseDirectory;
		string localCandidate = Path.Combine(baseDir, "schedule.ps1");
		if (File.Exists(localCandidate))
			return localCandidate;

		try
		{
			string parentCandidate = Path.GetFullPath(Path.Combine(baseDir, "..", "schedule.ps1"));
			if (File.Exists(parentCandidate))
				return parentCandidate;
		}
		catch (ArgumentException) { }
		catch (PathTooLongException) { }

		return null;
	}

	internal static ScheduledTaskStatus GetLiveStatus()
	{
		string blockedReason;
		if (!AppExecutionContext.GuardProductionOperation("query scheduled task status", out blockedReason))
			return CreateStatusError(blockedReason);

		string script = ResolveScriptPath();
		if (string.IsNullOrEmpty(script))
			return CreateStatusError("schedule.ps1 was not found next to the application.");

		string args = "-NonInteractive -NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Mode Status";
		int exitCode;
		string stdout;
		string stderr;
		bool timedOut;
		string launchError;
		bool ran = RunPowerShell(args, 15000, out exitCode, out stdout, out stderr, out timedOut, out launchError);

		if (timedOut)
			return CreateStatusError("Timed out while querying scheduled task status.");

		if (!ran)
			return CreateStatusError(string.IsNullOrEmpty(launchError) ? "Could not launch PowerShell to query task status." : launchError);

		string trimmedOut = stdout == null ? string.Empty : stdout.Trim();
		if (trimmedOut.Length > 0)
		{
			ScheduledTaskStatus parsed = ParseStatusJson(trimmedOut, exitCode == 0);
			if (parsed != null)
				return parsed;
		}

		if (exitCode == 0)
			return CreateStatusError("Scheduled task status query returned an empty or unreadable response.");

		string trimmedErr = stderr == null ? string.Empty : stderr.Trim();
		if (trimmedErr.Length > 0)
			return CreateStatusError(trimmedErr);

		return CreateStatusError("Could not query scheduled task status.");
	}

	internal static bool Apply(bool enable, int hour, out string message)
	{
		int? nullableHour = (hour >= 0 && hour <= 23) ? (int?)hour : null;
		return Apply(enable, nullableHour, out message);
	}

	internal static bool Apply(bool enable, int? hour, out string message)
	{
		string guardReason;
		if (!AppExecutionContext.GuardProductionOperation("configure scheduled task", out guardReason))
		{
			message = guardReason;
			return false;
		}

		try
		{
			string script = ResolveScriptPath();
			if (string.IsNullOrEmpty(script))
			{
				message = "schedule.ps1 was not found next to the application. You can run it from the Storage Watch package folder.";
				return false;
			}

			if (enable && hour.HasValue && (hour.Value < 0 || hour.Value > 23))
			{
				message = "Invalid daily check hour. Expected 0 to 23.";
				return false;
			}

			string mode = enable ? "Enable" : "Disable";
			string args = "-NonInteractive -NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Mode " + mode;
			string timeArg = null;
			if (enable && hour.HasValue)
			{
				timeArg = string.Format(CultureInfo.InvariantCulture, "{0:00}:00", hour.Value);
				args = args + " -At " + timeArg;
			}

			int exitCode;
			string stdout;
			string stderr;
			bool timedOut;
			string launchError;
			bool ran = RunPowerShell(args, 15000, out exitCode, out stdout, out stderr, out timedOut, out launchError);

			if (timedOut)
			{
				message = "Timed out while updating the scheduled task.";
				return false;
			}

			if (!ran)
			{
				message = string.IsNullOrEmpty(launchError) ? "Could not launch PowerShell to configure the scheduled task." : launchError;
				return false;
			}

			string trimmedOut = stdout == null ? string.Empty : stdout.Trim();
			ScheduledTaskStatus parsed = trimmedOut.Length > 0 ? ParseStatusJson(trimmedOut, exitCode == 0) : null;

			if (exitCode == 0 && (parsed == null || parsed.QuerySucceeded))
			{
				if (parsed != null && !string.IsNullOrEmpty(parsed.Summary))
					message = parsed.Summary;
				else if (enable)
					message = timeArg != null ? "Daily scheduled check enabled for " + timeArg + "." : "Scheduled task updated while preserving existing schedule time.";
				else
					message = "Daily scheduled check disabled.";
				return true;
			}

			if (parsed != null && !string.IsNullOrEmpty(parsed.Summary))
				message = parsed.Summary;
			else if (!string.IsNullOrEmpty(stderr) && stderr.Trim().Length > 0)
				message = stderr.Trim();
			else if (trimmedOut.Length > 0)
				message = trimmedOut;
			else
				message = "Could not update the scheduled task.";
			return false;
		}
		catch (Exception ex)
		{
			message = ex.Message;
			return false;
		}
	}

	internal static string JsonEscape(string value)
	{
		if (string.IsNullOrEmpty(value))
			return string.Empty;

		StringBuilder sb = new StringBuilder(value.Length + 8);
		for (int i = 0; i < value.Length; i++)
		{
			char c = value[i];
			switch (c)
			{
				case '\\': sb.Append("\\\\"); break;
				case '"': sb.Append("\\\""); break;
				case '\b': sb.Append("\\b"); break;
				case '\f': sb.Append("\\f"); break;
				case '\n': sb.Append("\\n"); break;
				case '\r': sb.Append("\\r"); break;
				case '\t': sb.Append("\\t"); break;
				default:
					if (c < ' ')
						sb.Append("\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture));
					else
						sb.Append(c);
					break;
			}
		}
		return sb.ToString();
	}

	private static ScheduledTaskStatus CreateStatusError(string message)
	{
		string safeMsg = string.IsNullOrEmpty(message) ? "Could not query scheduled task status." : message;
		string raw = "{\"mode\":\"Status\",\"actionKind\":\"Error\",\"error\":true,\"matchedCount\":0,\"duplicateDetected\":false,\"enabled\":false,\"taskName\":\"\",\"dailyTime\":null,\"tasks\":[],\"summary\":\"" + JsonEscape(safeMsg) + "\"}";
		ScheduledTaskStatus status = new ScheduledTaskStatus();
		status.QuerySucceeded = false;
		status.RawJson = raw;
		status.Summary = safeMsg;
		status.ActionKind = "Error";
		status.Enabled = false;
		status.MatchedCount = 0;
		status.DuplicateDetected = false;
		status.TaskName = string.Empty;
		status.DailyTime = null;
		return status;
	}

	private static ScheduledTaskStatus ParseStatusJson(string rawJson, bool exitSucceeded)
	{
		object rootObj;
		int pos = 0;
		if (!TryParseJsonValue(rawJson, ref pos, out rootObj))
			return null;

		Dictionary<string, object> root = rootObj as Dictionary<string, object>;
		if (root == null)
			return null;

		bool errorFlag = GetJsonBool(root, "error", false);
		string summary = GetJsonString(root, "summary");
		if (string.IsNullOrEmpty(summary))
			summary = GetJsonString(root, "message");

		string actionKind = GetJsonString(root, "actionKind");
		if (string.IsNullOrEmpty(actionKind))
			actionKind = GetJsonString(root, "recommendedAction");

		bool duplicateDetected = GetJsonBool(root, "duplicateDetected", false);
		bool hasEnabled;
		bool enabled = GetJsonBool(root, "enabled", false, out hasEnabled);
		bool hasMatchedCount;
		int matchedCount = GetJsonInt(root, "matchedCount", 0, out hasMatchedCount);

		string taskName = GetJsonString(root, "taskName");
		if (string.IsNullOrEmpty(taskName))
			taskName = GetJsonString(root, "targetTaskName");

		string dailyTime = GetJsonString(root, "dailyTime");
		if (string.IsNullOrEmpty(dailyTime))
			dailyTime = GetJsonString(root, "preservedTime");

		List<object> tasksList = GetJsonArray(root, "tasks");
		if (tasksList == null)
			tasksList = GetJsonArray(root, "matchedTasks");

		if (tasksList != null)
		{
			if (!hasMatchedCount)
				matchedCount = tasksList.Count;

			if (tasksList.Count > 0)
			{
				Dictionary<string, object> firstTask = tasksList[0] as Dictionary<string, object>;
				if (firstTask != null)
				{
					if (string.IsNullOrEmpty(taskName))
						taskName = GetJsonString(firstTask, "taskName");
					if (string.IsNullOrEmpty(dailyTime))
						dailyTime = GetJsonString(firstTask, "dailyTime");
					if (!hasEnabled)
						enabled = GetJsonBool(firstTask, "enabled", false);
				}
			}
		}

		ScheduledTaskStatus status = new ScheduledTaskStatus();
		status.QuerySucceeded = exitSucceeded && !errorFlag;
		status.RawJson = rawJson;
		status.Summary = summary ?? string.Empty;
		status.ActionKind = actionKind ?? string.Empty;
		status.Enabled = enabled;
		status.MatchedCount = matchedCount;
		status.DuplicateDetected = duplicateDetected;
		status.TaskName = taskName ?? string.Empty;
		status.DailyTime = dailyTime;
		return status;
	}

	private static string ResolvePowerShellPath()
	{
		string winDir = Environment.GetEnvironmentVariable("WINDIR");
		if (string.IsNullOrEmpty(winDir))
			winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
		if (!string.IsNullOrEmpty(winDir))
		{
			string fullPath = Path.Combine(winDir, "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
			if (File.Exists(fullPath))
				return fullPath;
		}
		return "powershell.exe";
	}

	private static bool RunPowerShell(string scriptArgs, int timeoutMs, out int exitCode, out string stdout, out string stderr, out bool timedOut, out string launchError)
	{
		exitCode = -1;
		stdout = string.Empty;
		stderr = string.Empty;
		timedOut = false;
		launchError = null;

		try
		{
			ProcessStartInfo psi = new ProcessStartInfo(ResolvePowerShellPath(), scriptArgs);
			psi.UseShellExecute = false;
			psi.CreateNoWindow = true;
			psi.RedirectStandardOutput = true;
			psi.RedirectStandardError = true;
			psi.StandardOutputEncoding = Encoding.UTF8;
			psi.StandardErrorEncoding = Encoding.UTF8;

			StringBuilder outBuilder = new StringBuilder();
			StringBuilder errBuilder = new StringBuilder();
			object outLock = new object();
			object errLock = new object();

			using (Process proc = new Process())
			{
				proc.StartInfo = psi;
				proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
				{
					if (e.Data != null)
					{
						lock (outLock)
						{
							if (outBuilder.Length > 0)
								outBuilder.AppendLine();
							outBuilder.Append(e.Data);
						}
					}
				};
				proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
				{
					if (e.Data != null)
					{
						lock (errLock)
						{
							if (errBuilder.Length > 0)
								errBuilder.AppendLine();
							errBuilder.Append(e.Data);
						}
					}
				};

				if (!proc.Start())
				{
					launchError = "Could not launch PowerShell.";
					return false;
				}

				proc.BeginOutputReadLine();
				proc.BeginErrorReadLine();

				if (!proc.WaitForExit(timeoutMs))
				{
					timedOut = true;
					try { proc.Kill(); } catch { }
					try { proc.WaitForExit(2000); } catch { }
					lock (outLock) { stdout = outBuilder.ToString(); }
					lock (errLock) { stderr = errBuilder.ToString(); }
					return false;
				}

				// Wait without timeout so async stdout/stderr callbacks flush completely.
				proc.WaitForExit();
				exitCode = proc.ExitCode;
			}

			lock (outLock) { stdout = outBuilder.ToString(); }
			lock (errLock) { stderr = errBuilder.ToString(); }
			return true;
		}
		catch (Exception ex)
		{
			launchError = ex.Message ?? "Unexpected error launching PowerShell.";
			return false;
		}
	}

	private static string GetJsonString(Dictionary<string, object> obj, string key)
	{
		object val;
		if (obj.TryGetValue(key, out val) && val != null)
			return val as string;
		return null;
	}

	private static bool GetJsonBool(Dictionary<string, object> obj, string key, bool defaultValue)
	{
		bool found;
		return GetJsonBool(obj, key, defaultValue, out found);
	}

	private static bool GetJsonBool(Dictionary<string, object> obj, string key, bool defaultValue, out bool found)
	{
		object val;
		if (obj.TryGetValue(key, out val) && val is bool)
		{
			found = true;
			return (bool)val;
		}
		found = false;
		return defaultValue;
	}

	private static int GetJsonInt(Dictionary<string, object> obj, string key, int defaultValue, out bool found)
	{
		object val;
		if (obj.TryGetValue(key, out val) && val != null)
		{
			if (val is long)
			{
				found = true;
				return (int)(long)val;
			}
			if (val is double)
			{
				found = true;
				return (int)(double)val;
			}
		}
		found = false;
		return defaultValue;
	}

	private static List<object> GetJsonArray(Dictionary<string, object> obj, string key)
	{
		object val;
		if (obj.TryGetValue(key, out val))
			return val as List<object>;
		return null;
	}

	private static void SkipJsonWhitespace(string json, ref int pos)
	{
		while (pos < json.Length && char.IsWhiteSpace(json[pos]))
			pos++;
	}

	private static bool TryParseJsonValue(string json, ref int pos, out object result)
	{
		result = null;
		SkipJsonWhitespace(json, ref pos);
		if (pos >= json.Length)
			return false;

		char c = json[pos];
		if (c == '{')
			return TryParseJsonObject(json, ref pos, out result);
		if (c == '[')
			return TryParseJsonArray(json, ref pos, out result);
		if (c == '"')
		{
			string s;
			if (!TryParseJsonString(json, ref pos, out s))
				return false;
			result = s;
			return true;
		}
		if (c == 't' && pos + 4 <= json.Length && string.Compare(json, pos, "true", 0, 4, StringComparison.Ordinal) == 0)
		{
			pos += 4;
			result = true;
			return true;
		}
		if (c == 'f' && pos + 5 <= json.Length && string.Compare(json, pos, "false", 0, 5, StringComparison.Ordinal) == 0)
		{
			pos += 5;
			result = false;
			return true;
		}
		if (c == 'n' && pos + 4 <= json.Length && string.Compare(json, pos, "null", 0, 4, StringComparison.Ordinal) == 0)
		{
			pos += 4;
			result = null;
			return true;
		}
		if (c == '-' || (c >= '0' && c <= '9'))
			return TryParseJsonNumber(json, ref pos, out result);

		return false;
	}

	private static bool TryParseJsonObject(string json, ref int pos, out object result)
	{
		result = null;
		if (pos >= json.Length || json[pos] != '{')
			return false;
		pos++;
		Dictionary<string, object> dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
		SkipJsonWhitespace(json, ref pos);
		if (pos < json.Length && json[pos] == '}')
		{
			pos++;
			result = dict;
			return true;
		}
		while (pos < json.Length)
		{
			SkipJsonWhitespace(json, ref pos);
			string key;
			if (!TryParseJsonString(json, ref pos, out key))
				return false;
			SkipJsonWhitespace(json, ref pos);
			if (pos >= json.Length || json[pos] != ':')
				return false;
			pos++;
			object val;
			if (!TryParseJsonValue(json, ref pos, out val))
				return false;
			dict[key] = val;
			SkipJsonWhitespace(json, ref pos);
			if (pos >= json.Length)
				return false;
			if (json[pos] == '}')
			{
				pos++;
				result = dict;
				return true;
			}
			if (json[pos] != ',')
				return false;
			pos++;
		}
		return false;
	}

	private static bool TryParseJsonArray(string json, ref int pos, out object result)
	{
		result = null;
		if (pos >= json.Length || json[pos] != '[')
			return false;
		pos++;
		List<object> list = new List<object>();
		SkipJsonWhitespace(json, ref pos);
		if (pos < json.Length && json[pos] == ']')
		{
			pos++;
			result = list;
			return true;
		}
		while (pos < json.Length)
		{
			object item;
			if (!TryParseJsonValue(json, ref pos, out item))
				return false;
			list.Add(item);
			SkipJsonWhitespace(json, ref pos);
			if (pos >= json.Length)
				return false;
			if (json[pos] == ']')
			{
				pos++;
				result = list;
				return true;
			}
			if (json[pos] != ',')
				return false;
			pos++;
		}
		return false;
	}

	private static bool TryParseJsonString(string json, ref int pos, out string result)
	{
		result = null;
		if (pos >= json.Length || json[pos] != '"')
			return false;
		pos++;
		StringBuilder sb = new StringBuilder();
		while (pos < json.Length)
		{
			char c = json[pos++];
			if (c == '"')
			{
				result = sb.ToString();
				return true;
			}
			if (c == '\\')
			{
				if (pos >= json.Length)
					return false;
				char esc = json[pos++];
				switch (esc)
				{
					case '"': sb.Append('"'); break;
					case '\\': sb.Append('\\'); break;
					case '/': sb.Append('/'); break;
					case 'b': sb.Append('\b'); break;
					case 'f': sb.Append('\f'); break;
					case 'n': sb.Append('\n'); break;
					case 'r': sb.Append('\r'); break;
					case 't': sb.Append('\t'); break;
					case 'u':
						if (pos + 4 > json.Length)
							return false;
						string hex = json.Substring(pos, 4);
						int codePoint;
						if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out codePoint))
							return false;
						sb.Append((char)codePoint);
						pos += 4;
						break;
					default:
						return false;
				}
			}
			else
			{
				sb.Append(c);
			}
		}
		return false;
	}

	private static bool TryParseJsonNumber(string json, ref int pos, out object result)
	{
		result = null;
		int start = pos;
		if (pos < json.Length && json[pos] == '-')
			pos++;
		bool hasDigits = false;
		while (pos < json.Length && json[pos] >= '0' && json[pos] <= '9')
		{
			hasDigits = true;
			pos++;
		}
		if (!hasDigits)
			return false;
		bool isFloat = false;
		if (pos < json.Length && json[pos] == '.')
		{
			isFloat = true;
			pos++;
			while (pos < json.Length && json[pos] >= '0' && json[pos] <= '9')
				pos++;
		}
		if (pos < json.Length && (json[pos] == 'e' || json[pos] == 'E'))
		{
			isFloat = true;
			pos++;
			if (pos < json.Length && (json[pos] == '+' || json[pos] == '-'))
				pos++;
			while (pos < json.Length && json[pos] >= '0' && json[pos] <= '9')
				pos++;
		}
		string token = json.Substring(start, pos - start);
		if (isFloat)
		{
			double d;
			if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
				return false;
			result = d;
			return true;
		}
		long l;
		if (!long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
			return false;
		result = l;
		return true;
	}

	private static List<ScheduledTaskRecord> FilterOwnedTasks(IList<ScheduledTaskRecord> existingTasks, string expectedExeName)
	{
		List<ScheduledTaskRecord> matched = new List<ScheduledTaskRecord>();
		if (existingTasks == null)
			return matched;
		for (int i = 0; i < existingTasks.Count; i++)
		{
			ScheduledTaskRecord rec = existingTasks[i];
			if (IsOwnedStorageWatchTask(rec, expectedExeName))
				matched.Add(rec);
		}
		return matched;
	}

	private static string JoinTaskNames(IList<ScheduledTaskRecord> tasks)
	{
		string[] names = new string[tasks.Count];
		for (int i = 0; i < tasks.Count; i++)
			names[i] = tasks[i].TaskName ?? "(unnamed)";
		return string.Join(", ", names);
	}

	private static string StripWrappingQuotes(string value)
	{
		if (string.IsNullOrEmpty(value))
			return string.Empty;
		string trimmed = value.Trim();
		while (trimmed.Length >= 2 && ((trimmed[0] == '"' && trimmed[trimmed.Length - 1] == '"') || (trimmed[0] == '\'' && trimmed[trimmed.Length - 1] == '\'')))
			trimmed = trimmed.Substring(1, trimmed.Length - 2).Trim();
		return trimmed;
	}

	private static bool PathsEqualNormalized(string left, string right)
	{
		string a = NormalizePath(left);
		string b = NormalizePath(right);
		if (a.Length == 0 || b.Length == 0)
			return false;
		return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
	}

	private static string NormalizePath(string raw)
	{
		string clean = StripWrappingQuotes(raw);
		if (clean.Length == 0)
			return string.Empty;
		try
		{
			string expanded = Environment.ExpandEnvironmentVariables(clean);
			if (Path.IsPathRooted(expanded))
				return Path.GetFullPath(expanded);
			return expanded;
		}
		catch (ArgumentException)
		{
			return clean;
		}
		catch (PathTooLongException)
		{
			return clean;
		}
	}

	private static bool TimesMatchHourMinute(TimeSpan? existing, TimeSpan? requested)
	{
		if (!existing.HasValue || !requested.HasValue)
			return false;
		return existing.Value.Hours == requested.Value.Hours && existing.Value.Minutes == requested.Value.Minutes;
	}
}
