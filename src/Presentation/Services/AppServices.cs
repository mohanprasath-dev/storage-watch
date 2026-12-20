using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;

// Preserves the Inspector.Quote and Inspector.FormatTimestamp helpers exercised by existing unit tests.
internal static class Inspector
{
	internal static string Quote(string value)
	{
		string text = value ?? string.Empty;
		string trimmed = text.TrimStart();
		if (trimmed.Length > 0 && (trimmed[0] == '=' || trimmed[0] == '+' || trimmed[0] == '-' || trimmed[0] == '@'))
			text = "'" + text;
		return "\"" + text.Replace("\"", "\"\"") + "\"";
	}

	internal static string FormatTimestamp(long fileTimeUtc)
	{
		if (fileTimeUtc <= 0)
			return "-";
		try
		{
			long max = DateTime.MaxValue.ToFileTimeUtc();
			if (fileTimeUtc > max)
				return "-";
			return DateTime.FromFileTimeUtc(fileTimeUtc).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
		}
		catch (ArgumentOutOfRangeException)
		{
			return "-";
		}
	}
}

internal sealed class DriveMetric
{
	internal string Root;
	internal string Label;
	internal string DriveTypeText;
	internal bool Ready;
	internal bool LowSpace;
	internal bool IsMonitored;
	internal long TotalBytes;
	internal long FreeBytes;
	internal long UsedBytes;
	internal double FreePercent;
	internal double UsedPercent;
	internal double? GrowthWeekBytes;
	internal string StatusMessage;
}

internal sealed class ReportFolderRow
{
	internal string Kind;
	internal long SizeBytes;
	internal long ModifiedFileTimeUtc;
	internal string Path;
	internal string Name;
	internal string DriveRoot;
	internal long PreviousBytes;
	internal long DeltaBytes;
	internal bool HasPrevious;
	internal bool Removed;
	internal bool IsCleanupEligible;
	internal ArtifactInfo Artifact;
}

internal sealed class ReportDataset
{
	internal List<ReportFolderRow> Rows = new List<ReportFolderRow>();
	internal int SkippedCount;
	internal DateTime? LastScanUtc;
	internal string SourcePath;
	internal string BaselineLabel;
	internal bool HasBaseline;
	internal Dictionary<string, long> DriveReportedTotals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
}

internal static class AppServices
{
	internal const string ScanMutexName = @"Local\StorageWatchReport";
	internal static readonly string StatusPath = Path.Combine(Scan.home, "status.txt");
	internal static readonly string PreviousTsvPath = Path.Combine(Scan.home, "previous.tsv");
	internal static readonly string NoticePath = Path.Combine(Scan.home, "notice.txt");
	internal static readonly string MonitoredDrivesPath = Path.Combine(Policy.Data, "monitored-drives.txt");

	internal static bool IsPortableMode()
	{
		return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "StorageWatch.portable"));
	}

	internal static bool IsExistingUserUpgrade()
	{
		try
		{
			return File.Exists(Scan.file)
				|| File.Exists(History.FreeLogPath)
				|| File.Exists(StatusPath)
				|| File.Exists(PreviousTsvPath)
				|| (File.Exists(Settings.DefaultPath) && File.ReadAllText(Settings.DefaultPath).IndexOf("OnboardingCompleted", StringComparison.OrdinalIgnoreCase) < 0);
		}
		catch
		{
			return false;
		}
	}

	internal static void MigrateLegacyStatusIfNeeded(Settings settings)
	{
		try
		{
			if (!File.Exists(History.FreeLogPath) && File.Exists(StatusPath))
			{
				List<History.FreeSample> migrated = History.ParseLegacyStatusLog(StatusPath);
				if (migrated.Count > 0)
					History.AppendFreeSamples(migrated, settings.FreeSpaceLogDays);
			}
		}
		catch (IOException) { }
		catch (UnauthorizedAccessException) { }
	}

	internal static List<DriveMetric> MeasureDrives(Settings settings, bool includeAllFixed)
	{
		List<DriveMetric> result = new List<DriveMetric>();
		HashSet<string> monitored = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			foreach (string m in Policy.MonitoredDrives())
				monitored.Add(m.TrimEnd('\\'));
		}
		catch { }

		List<string> roots = new List<string>();
		if (includeAllFixed)
		{
			foreach (DriveInfo di in DriveInfo.GetDrives())
			{
				try
				{
					if (di.DriveType == DriveType.Fixed || di.DriveType == DriveType.Removable)
					{
						string r = di.Name.TrimEnd('\\');
						if (!roots.Contains(r, StringComparer.OrdinalIgnoreCase))
							roots.Add(r);
					}
				}
				catch { }
			}
		}
		else
		{
			if (monitored.Count > 0)
				roots.AddRange(monitored);
			else
				roots.AddRange(Policy.Drives());
		}

		List<History.FreeSample> samples = History.LoadFreeSamples();
		int threshold = settings != null ? settings.LowSpacePercent : Policy.LowPercent;

		for (int i = 0; i < roots.Count; i++)
		{
			string root = roots[i];
			DriveMetric dm = new DriveMetric();
			dm.Root = root;
			dm.IsMonitored = monitored.Count == 0 || monitored.Contains(root);
			try
			{
				DriveInfo di = new DriveInfo(root + "\\");
				dm.DriveTypeText = di.DriveType.ToString();
				dm.Ready = di.IsReady;
				if (!dm.Ready)
				{
					dm.Label = "Unavailable drive";
					dm.LowSpace = true;
					dm.StatusMessage = "Drive unavailable";
					result.Add(dm);
					continue;
				}
				string vol = "";
				try { vol = di.VolumeLabel; } catch { }
				dm.Label = string.IsNullOrEmpty(vol) ? (di.DriveType == DriveType.Removable ? "Removable drive" : "Local Disk") : vol;
				dm.TotalBytes = di.TotalSize;
				dm.FreeBytes = di.AvailableFreeSpace;
				dm.UsedBytes = Math.Max(0, dm.TotalBytes - dm.FreeBytes);
				dm.FreePercent = dm.TotalBytes > 0 ? (dm.FreeBytes * 100.0 / dm.TotalBytes) : 0;
				dm.UsedPercent = dm.TotalBytes > 0 ? (dm.UsedBytes * 100.0 / dm.TotalBytes) : 0;
				dm.LowSpace = dm.FreePercent < threshold;
				dm.StatusMessage = dm.LowSpace ? "Low space" : "Healthy";

				// Compute real 7-day growth only if we have recorded historical samples
				List<History.FreeSample> ds = samples.Where(s => string.Equals(s.Drive, root, StringComparison.OrdinalIgnoreCase)).OrderBy(s => s.Timestamp).ToList();
				if (ds.Count >= 2)
				{
					DateTime cutoff = DateTime.Now.AddDays(-7);
					History.FreeSample baseline = ds.LastOrDefault(s => s.Timestamp <= cutoff);
					if (baseline == null) baseline = ds[0];
					History.FreeSample latest = ds[ds.Count - 1];
					if ((latest.Timestamp - baseline.Timestamp).TotalHours >= 1)
					{
						long usedPrev = Math.Max(0, baseline.TotalBytes - baseline.FreeBytes);
						long usedNow = dm.UsedBytes;
						dm.GrowthWeekBytes = usedNow - usedPrev;
					}
				}
			}
			catch (Exception ex)
			{
				dm.Ready = false;
				dm.LowSpace = true;
				dm.Label = "Unavailable drive";
				dm.StatusMessage = ex.Message;
			}
			result.Add(dm);
		}
		return result;
	}

	internal static string FormatDriveSummaryLine(IList<DriveMetric> drives)
	{
		List<string> parts = new List<string>();
		for (int i = 0; i < drives.Count; i++)
		{
			DriveMetric d = drives[i];
			if (!d.Ready)
				parts.Add(d.Root + " unavailable");
			else
				parts.Add(string.Format(CultureInfo.InvariantCulture,
					"{0}   {1:F1} GiB free   ({2:F1}%){3}",
					d.Root,
					d.FreeBytes / History.BytesPerGiB,
					d.FreePercent,
					d.LowSpace ? " LOW" : ""));
		}
		return string.Join("         ", parts.ToArray());
	}

	internal static void RecordLegacyStatus(IList<DriveMetric> drives)
	{
		try
		{
			Directory.CreateDirectory(Scan.home);
			string summary = FormatDriveSummaryLine(drives);
			string entry = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "   " + summary;
			List<string> lines = new List<string>();
			if (File.Exists(StatusPath))
				lines.AddRange(File.ReadAllLines(StatusPath, Encoding.UTF8));
			lines.Add(entry);
			if (lines.Count > 90)
				lines = lines.Skip(lines.Count - 90).ToList();
			Policy.WriteTextAtomic(StatusPath, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine, new UTF8Encoding(false));
		}
		catch (IOException) { }
		catch (UnauthorizedAccessException) { }
	}

	internal static void SaveMonitoredDrives(IEnumerable<string> driveRoots)
	{
		List<string> clean = new List<string>();
		if (driveRoots != null)
		{
			foreach (string raw in driveRoots)
			{
				if (string.IsNullOrEmpty(raw)) continue;
				string v = raw.Trim().TrimEnd('\\');
				if (v.Length == 2 && v[1] == ':' && char.IsLetter(v[0]) && !clean.Contains(v, StringComparer.OrdinalIgnoreCase))
					clean.Add(v);
			}
		}
		if (clean.Count == 0)
			throw new InvalidOperationException("Select at least one drive to monitor.");
		Policy.WriteTextAtomic(MonitoredDrivesPath, string.Join(Environment.NewLine, clean.ToArray()) + Environment.NewLine, new UTF8Encoding(false));
	}

	internal static void RunDiskScan(Settings settings, CancellationToken token, Action<long> progress)
	{
		Mutex mutex = new Mutex(false, ScanMutexName);
		bool acquired = false;
		try
		{
			try
			{
				acquired = mutex.WaitOne(0);
			}
			catch (AbandonedMutexException)
			{
				acquired = true;
			}
			if (!acquired)
				throw new InvalidOperationException("Another Storage Watch scan is already running.");

			// Preserve previous scan baseline before replacing folders.tsv
			if (File.Exists(Scan.file))
			{
				try
				{
					string tempPrev = PreviousTsvPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
					File.Copy(Scan.file, tempPrev, true);
					if (File.Exists(PreviousTsvPath))
						File.Replace(tempPrev, PreviousTsvPath, null, true);
					else
						File.Move(tempPrev, PreviousTsvPath);
				}
				catch (IOException) { }
				catch (UnauthorizedAccessException) { }
			}

			IEnumerable<string> exclusions = settings != null ? settings.ExcludedPaths : null;
			Scan.Run(token, progress, exclusions);

			if (!token.IsCancellationRequested && File.Exists(Scan.file))
			{
				History.ArchiveSnapshot(Scan.file, settings != null ? settings.SnapshotRetention : 12);
				History.RecordCurrentFreeSpace(settings != null ? settings.FreeSpaceLogDays : 365);
				List<DriveMetric> drives = MeasureDrives(settings, false);
				RecordLegacyStatus(drives);
			}
		}
		finally
		{
			if (acquired)
			{
				try { mutex.ReleaseMutex(); } catch { }
			}
			mutex.Dispose();
		}
	}

	internal static ReportDataset LoadReport(string currentTsvPath, string baselineTsvPath, string baselineLabel)
	{
		ReportDataset data = new ReportDataset();
		data.SourcePath = currentTsvPath ?? Scan.file;
		data.BaselineLabel = baselineLabel ?? string.Empty;

		if (!File.Exists(data.SourcePath))
			return data;

		data.LastScanUtc = File.GetLastWriteTimeUtc(data.SourcePath);

		Dictionary<string, ReportFolderRow> current = ReadTsvEntries(data.SourcePath, out data.SkippedCount, data.DriveReportedTotals);
		Dictionary<string, ReportFolderRow> prev = new Dictionary<string, ReportFolderRow>(StringComparer.OrdinalIgnoreCase);
		if (!string.IsNullOrEmpty(baselineTsvPath) && File.Exists(baselineTsvPath))
		{
			int ignored;
			Dictionary<string, long> ignoredDrives = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
			prev = ReadTsvEntries(baselineTsvPath, out ignored, ignoredDrives);
			data.HasBaseline = prev.Count > 0;
		}

		string[] roots = ReadCleanupRoots();

		foreach (ReportFolderRow row in current.Values)
		{
			ReportFolderRow oldRow;
			if (prev.TryGetValue(row.Path, out oldRow))
			{
				row.HasPrevious = true;
				row.PreviousBytes = oldRow.SizeBytes;
				row.DeltaBytes = row.SizeBytes - oldRow.SizeBytes;
			}
			row.IsCleanupEligible = roots.Length > 0 && Policy.Eligible(row.Path, row.Kind, roots);
			row.Artifact = DevIntel.Classify(row.Path, row.Name, SafeParent(row.Path));
			data.Rows.Add(row);
		}

		if (data.HasBaseline)
		{
			foreach (ReportFolderRow oldRow in prev.Values)
			{
				if (!current.ContainsKey(oldRow.Path))
				{
					oldRow.Removed = true;
					oldRow.HasPrevious = true;
					oldRow.PreviousBytes = oldRow.SizeBytes;
					oldRow.DeltaBytes = -oldRow.SizeBytes;
					oldRow.SizeBytes = 0;
					oldRow.IsCleanupEligible = false;
					data.Rows.Add(oldRow);
				}
			}
		}

		return data;
	}

	private static Dictionary<string, ReportFolderRow> ReadTsvEntries(string path, out int skipped, Dictionary<string, long> driveTotals)
	{
		Dictionary<string, ReportFolderRow> map = new Dictionary<string, ReportFolderRow>(StringComparer.OrdinalIgnoreCase);
		skipped = 0;
		long maxFt = DateTime.MaxValue.ToFileTimeUtc();

		string[] lines;
		try { lines = File.ReadAllLines(path, Encoding.UTF8); }
		catch { return map; }

		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i];
			if (string.IsNullOrEmpty(line)) continue;
			string[] p = line.Split('\t');
			if (p.Length < 2) continue;
			if (p[0] == "Skipped")
			{
				int sc;
				if (int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out sc))
					skipped = sc;
				continue;
			}
			if (p[0] == "Drive")
			{
				long dt;
				if (p.Length >= 4 && long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out dt))
					driveTotals[p[3].TrimEnd('\\')] = dt;
				continue;
			}
			if (p.Length < 4) continue;

			long bytes;
			if (!long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out bytes) || bytes < 0)
				continue;
			long mod;
			if (!long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out mod) || mod < 0 || mod > maxFt)
				mod = 0;

			string fullPath = p[3].Trim();
			if (fullPath.Length == 0) continue;

			ReportFolderRow row = new ReportFolderRow();
			row.Kind = p[0];
			row.SizeBytes = bytes;
			row.ModifiedFileTimeUtc = mod;
			row.Path = fullPath;
			row.Name = Path.GetFileName(fullPath.TrimEnd('\\'));
			if (string.IsNullOrEmpty(row.Name)) row.Name = fullPath;
			row.DriveRoot = fullPath.Length >= 2 && fullPath[1] == ':' ? fullPath.Substring(0, 2) : "";
			map[fullPath] = row;
		}
		return map;
	}

	internal static string[] ReadCleanupRoots()
	{
		try
		{
			if (!File.Exists(Policy.Roots))
				return new string[0];
			return File.ReadAllLines(Policy.Roots, Encoding.UTF8)
				.Select(l => l == null ? "" : l.Trim())
				.Where(l => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal))
				.ToArray();
		}
		catch
		{
			return new string[0];
		}
	}

	internal static string SafeParent(string path)
	{
		try
		{
			string p = Path.GetDirectoryName(path.TrimEnd('\\'));
			return p ?? string.Empty;
		}
		catch
		{
			return string.Empty;
		}
	}

	internal static bool CheckCleanupEligibility(string path, string kind)
	{
		try
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(Policy.Roots))
				return false;
			return Policy.Eligible(path, kind, ReadCleanupRoots());
		}
		catch
		{
			return false;
		}
	}

	internal static string FormatRelativeTime(DateTime? utc)
	{
		if (!utc.HasValue)
			return "Not scanned yet";
		TimeSpan elapsed = DateTime.UtcNow - utc.Value;
		if (elapsed.TotalSeconds < 60) return "Last scanned just now";
		if (elapsed.TotalMinutes < 60)
		{
			int m = Math.Max(1, (int)elapsed.TotalMinutes);
			return "Last scanned " + m + (m == 1 ? " minute ago" : " minutes ago");
		}
		if (elapsed.TotalHours < 24)
		{
			int h = (int)elapsed.TotalHours;
			return "Last scanned " + h + (h == 1 ? " hour ago" : " hours ago");
		}
		int d = (int)elapsed.TotalDays;
		return "Last scanned " + d + (d == 1 ? " day ago" : " days ago");
	}

	internal static string FormatSignedBytes(long delta)
	{
		if (delta == 0) return "0 B";
		return (delta > 0 ? "+" : "-") + Analysis.Format(Math.Abs(delta));
	}

	internal static string FormatGiB(long bytes)
	{
		double gib = bytes / History.BytesPerGiB;
		if (gib >= 100) return gib.ToString("F0", CultureInfo.InvariantCulture) + " GiB";
		return gib.ToString("F1", CultureInfo.InvariantCulture) + " GiB";
	}

	internal static void RevealInExplorer(string path)
	{
		if (string.IsNullOrEmpty(path) || path.IndexOf('"') >= 0)
			return;
		string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
		try
		{
			if (File.Exists(path))
				Process.Start(explorer, "/select,\"" + path + "\"");
			else if (Directory.Exists(path))
				Process.Start(explorer, "\"" + path + "\"");
		}
		catch { }
	}

	internal static void OpenUrl(string url)
	{
		if (string.IsNullOrEmpty(url)) return;
		if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
		try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
		catch { }
	}

	internal static void OpenDataFolder()
	{
		try
		{
			Directory.CreateDirectory(Policy.Data);
			RevealInExplorer(Policy.Data);
		}
		catch { }
	}

	internal static void CopyToClipboard(string text)
	{
		try
		{
			if (!string.IsNullOrEmpty(text))
				Clipboard.SetText(text);
		}
		catch { }
	}

	internal static string BuildDiagnosticsReport(Settings settings)
	{
		StringBuilder sb = new StringBuilder();
		sb.AppendLine("Storage Watch v3.0.0 Diagnostics");
		sb.AppendLine("OS: " + Environment.OSVersion.VersionString);
		sb.AppendLine(".NET Runtime: " + Environment.Version.ToString());
		sb.AppendLine("64-bit Process: " + (Environment.Is64BitProcess ? "Yes" : "No"));
		sb.AppendLine("Portable Mode: " + (IsPortableMode() ? "Yes" : "No"));
		sb.AppendLine("Theme Mode: " + (settings != null ? settings.ThemeMode : "System") + " (Resolved: " + (DesignTokens.IsDark ? "Dark" : "Light") + ")");
		sb.AppendLine("Geist Loaded: " + (BrandFonts.IsGeistLoaded ? "Yes" : "Fallback"));
		sb.AppendLine("Geist Mono Loaded: " + (BrandFonts.IsGeistMonoLoaded ? "Yes" : "Fallback"));
		sb.AppendLine("High Contrast: " + (DesignTokens.IsHighContrast ? "Yes" : "No"));
		sb.AppendLine("Reduced Motion: " + (DesignTokens.ReducedMotion ? "Yes" : "No"));
		sb.AppendLine("Data Directory: " + Policy.Data);
		sb.AppendLine("Reports Present: " + (File.Exists(Scan.file) ? "Yes" : "No"));
		sb.AppendLine("Snapshots Count: " + History.ListSnapshots().Count);
		return sb.ToString();
	}

	internal static void RecycleDirectory(string path)
	{
		Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
			path,
			Microsoft.VisualBasic.FileIO.UIOption.AllDialogs,
			Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,
			Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
	}

	internal static bool TryConfigureScheduledTask(bool enable, int hour, out string message)
	{
		try
		{
			string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "schedule.ps1");
			if (!File.Exists(script))
			{
				string repoCandidate = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "schedule.ps1"));
				if (File.Exists(repoCandidate))
					script = repoCandidate;
			}
			if (!File.Exists(script))
			{
				message = "schedule.ps1 was not found next to the application. You can run it from the Storage Watch package folder.";
				return false;
			}

			string mode = enable ? "Enable" : "Disable";
			string timeArg = string.Format(CultureInfo.InvariantCulture, "{0:00}:00", Math.Max(0, Math.Min(23, hour)));
			string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -Mode " + mode + " -At " + timeArg;
			ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", args);
			psi.UseShellExecute = false;
			psi.CreateNoWindow = true;
			psi.RedirectStandardOutput = true;
			psi.RedirectStandardError = true;
			using (Process proc = Process.Start(psi))
			{
				string stderr = proc.StandardError.ReadToEnd();
				proc.WaitForExit(15000);
				if (proc.ExitCode == 0)
				{
					message = enable
						? "Daily scheduled check enabled for " + timeArg + "."
						: "Daily scheduled check disabled.";
					return true;
				}
				message = string.IsNullOrEmpty(stderr) ? "Could not update the scheduled task." : stderr.Trim();
				return false;
			}
		}
		catch (Exception ex)
		{
			message = ex.Message;
			return false;
		}
	}

	internal static void SaveCsvWithDialog(Window owner, string suggestedName, IList<string> headers, IList<string[]> rows)
	{
		Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
		dlg.Title = "Export CSV (includes visible paths)";
		dlg.Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*";
		dlg.FileName = string.IsNullOrEmpty(suggestedName) ? "storage-analysis.csv" : suggestedName;
		bool? ok = owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
		if (ok != true) return;

		StringBuilder sb = new StringBuilder();
		sb.AppendLine(string.Join(",", headers.Select(Inspector.Quote).ToArray()));
		for (int i = 0; i < rows.Count; i++)
			sb.AppendLine(string.Join(",", rows[i].Select(Inspector.Quote).ToArray()));

		Policy.WriteTextAtomic(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
	}
}
