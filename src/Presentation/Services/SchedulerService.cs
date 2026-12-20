using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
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

	internal static string GetLiveStatus()
	{
		string script = ResolveScriptPath();
		if (string.IsNullOrEmpty(script))
			return "{\"mode\":\"Status\",\"matchedCount\":0,\"duplicateDetected\":false,\"enabled\":false,\"recommendedAction\":\"NoneFound\",\"tasks\":[],\"summary\":\"schedule.ps1 was not found next to the application.\"}";

		try
		{
			string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Mode Status";
			ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", args);
			psi.UseShellExecute = false;
			psi.CreateNoWindow = true;
			psi.RedirectStandardOutput = true;
			psi.RedirectStandardError = true;
			using (Process proc = Process.Start(psi))
			{
				if (proc == null)
					return "{\"mode\":\"Status\",\"matchedCount\":0,\"duplicateDetected\":false,\"enabled\":false,\"recommendedAction\":\"NoneFound\",\"tasks\":[],\"summary\":\"Could not launch PowerShell to query task status.\"}";

				string stdout = proc.StandardOutput.ReadToEnd();
				string stderr = proc.StandardError.ReadToEnd();
				if (!proc.WaitForExit(15000))
				{
					try { proc.Kill(); } catch { }
					return "{\"mode\":\"Status\",\"matchedCount\":0,\"duplicateDetected\":false,\"enabled\":false,\"recommendedAction\":\"NoneFound\",\"tasks\":[],\"summary\":\"Timed out while querying scheduled task status.\"}";
				}
				if (proc.ExitCode == 0 && !string.IsNullOrEmpty(stdout) && stdout.Trim().Length > 0)
					return stdout.Trim();

				string err = string.IsNullOrEmpty(stderr) ? "Could not query scheduled task status." : stderr.Trim().Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
				return "{\"mode\":\"Status\",\"matchedCount\":0,\"duplicateDetected\":false,\"enabled\":false,\"recommendedAction\":\"NoneFound\",\"tasks\":[],\"summary\":\"" + err + "\"}";
			}
		}
		catch (Exception ex)
		{
			string err = (ex.Message ?? "Unexpected error").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
			return "{\"mode\":\"Status\",\"matchedCount\":0,\"duplicateDetected\":false,\"enabled\":false,\"recommendedAction\":\"NoneFound\",\"tasks\":[],\"summary\":\"" + err + "\"}";
		}
	}

	internal static bool Apply(bool enable, int hour, out string message)
	{
		try
		{
			string script = ResolveScriptPath();
			if (string.IsNullOrEmpty(script))
			{
				message = "schedule.ps1 was not found next to the application. You can run it from the Storage Watch package folder.";
				return false;
			}

			string mode = enable ? "Enable" : "Disable";
			string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Mode " + mode;
			string timeArg = null;
			if (enable && hour >= 0 && hour <= 23)
			{
				timeArg = string.Format(CultureInfo.InvariantCulture, "{0:00}:00", hour);
				args = args + " -At " + timeArg;
			}

			ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", args);
			psi.UseShellExecute = false;
			psi.CreateNoWindow = true;
			psi.RedirectStandardOutput = true;
			psi.RedirectStandardError = true;
			using (Process proc = Process.Start(psi))
			{
				if (proc == null)
				{
					message = "Could not launch PowerShell to configure the scheduled task.";
					return false;
				}
				string stdout = proc.StandardOutput.ReadToEnd();
				string stderr = proc.StandardError.ReadToEnd();
				if (!proc.WaitForExit(15000))
				{
					try { proc.Kill(); } catch { }
					message = "Timed out while updating the scheduled task.";
					return false;
				}
				if (proc.ExitCode == 0)
				{
					if (enable)
						message = timeArg != null ? "Daily scheduled check enabled for " + timeArg + "." : "Scheduled task updated while preserving existing schedule time.";
					else
						message = "Daily scheduled check disabled.";
					return true;
				}
				if (!string.IsNullOrEmpty(stderr) && stderr.Trim().Length > 0)
					message = stderr.Trim();
				else if (!string.IsNullOrEmpty(stdout) && stdout.Trim().Length > 0)
					message = stdout.Trim();
				else
					message = "Could not update the scheduled task.";
				return false;
			}
		}
		catch (Exception ex)
		{
			message = ex.Message;
			return false;
		}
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
