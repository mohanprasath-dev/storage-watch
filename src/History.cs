using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

internal static class History
{
    internal const double BytesPerGiB = 1073741824.0;
    internal const double BytesPerMiB = 1048576.0;

    internal static readonly string FreeLogPath = Path.Combine(Policy.Data, "history-free.tsv");
    internal static readonly string SnapshotsDir = Path.Combine(Policy.Data, "snapshots");

    internal sealed class FreeSample
    {
        internal DateTime Timestamp { get; set; }
        internal string Drive { get; set; }
        internal long FreeBytes { get; set; }
        internal long TotalBytes { get; set; }
    }

    internal sealed class TrendResult
    {
        internal string Drive { get; set; }
        internal int SampleCount { get; set; }
        internal double SpanDays { get; set; }
        internal bool SufficientData { get; set; }
        internal double BytesPerDayChange { get; set; }
        internal double? EstimatedDaysToFull { get; set; }
        internal string ConfidenceNote { get; set; }
        internal string Classification { get; set; }
        internal bool SuddenDropDetected { get; set; }
        internal double RecentDropGiB { get; set; }
    }

    internal sealed class SnapshotInfo
    {
        internal string Path { get; set; }
        internal DateTime Timestamp { get; set; }
        internal long TotalBytes { get; set; }
        internal int EntryCount { get; set; }
    }

    internal sealed class FolderChange
    {
        internal string Path { get; set; }
        internal string Kind { get; set; }
        internal long CurrentBytes { get; set; }
        internal long PreviousBytes { get; set; }
        internal long DeltaBytes { get; set; }
        internal long Modified { get; set; }
        internal string Status { get; set; }
    }

    private sealed class SnapshotEntry
    {
        internal string Path { get; set; }
        internal string Kind { get; set; }
        internal long Bytes { get; set; }
        internal long Modified { get; set; }
    }

    internal static List<FreeSample> LoadFreeSamples(string path = null)
    {
        List<FreeSample> samples = new List<FreeSample>();
        string targetPath = string.IsNullOrEmpty(path) ? FreeLogPath : path;

        string[] lines;
        try
        {
            if (!File.Exists(targetPath))
                return samples;
            lines = File.ReadAllLines(targetPath, Encoding.UTF8);
        }
        catch (IOException)
        {
            return samples;
        }
        catch (UnauthorizedAccessException)
        {
            return samples;
        }
        catch (ArgumentException)
        {
            return samples;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            FreeSample sample;
            if (TryParseFreeSampleLine(lines[i], out sample))
                samples.Add(sample);
        }

        return samples;
    }

    internal static void AppendFreeSamples(IEnumerable<FreeSample> newSamples, int retentionDays, string path = null)
    {
        string targetPath = string.IsNullOrEmpty(path) ? FreeLogPath : path;
        int clampedDays = retentionDays < 7 ? 7 : (retentionDays > 1825 ? 1825 : retentionDays);
        DateTime cutoffUtc = DateTime.UtcNow.AddDays(-clampedDays);

        List<FreeSample> combined = LoadFreeSamples(targetPath);
        if (newSamples != null)
        {
            foreach (FreeSample s in newSamples)
            {
                if (s == null || string.IsNullOrEmpty(s.Drive) || s.FreeBytes < 0 || s.TotalBytes < 0)
                    continue;
                combined.Add(new FreeSample
                {
                    Timestamp = s.Timestamp.Kind == DateTimeKind.Unspecified
                        ? DateTime.SpecifyKind(s.Timestamp, DateTimeKind.Utc)
                        : s.Timestamp.ToUniversalTime(),
                    Drive = NormalizeDrive(s.Drive),
                    FreeBytes = s.FreeBytes,
                    TotalBytes = s.TotalBytes
                });
            }
        }

        List<FreeSample> retained = new List<FreeSample>();
        for (int i = 0; i < combined.Count; i++)
        {
            FreeSample item = combined[i];
            DateTime tsUtc = item.Timestamp.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(item.Timestamp, DateTimeKind.Utc)
                : item.Timestamp.ToUniversalTime();
            if (tsUtc >= cutoffUtc)
                retained.Add(item);
        }

        retained.Sort(CompareSamplesByTime);

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < retained.Count; i++)
        {
            FreeSample s = retained[i];
            sb.Append(s.Timestamp.ToString("o", CultureInfo.InvariantCulture));
            sb.Append('\t');
            sb.Append(s.Drive);
            sb.Append('\t');
            sb.Append(s.FreeBytes.ToString(CultureInfo.InvariantCulture));
            sb.Append('\t');
            sb.AppendLine(s.TotalBytes.ToString(CultureInfo.InvariantCulture));
        }

        WriteTextAtomic(targetPath, sb.ToString());
    }

    internal static void RecordCurrentFreeSpace(int retentionDays, string path = null)
    {
        List<FreeSample> current = new List<FreeSample>();
        DateTime nowUtc = DateTime.UtcNow;

		foreach (string root in Policy.MonitoredDrives())
		{
			try
			{
				DriveInfo d = new DriveInfo(root);
				if (d.DriveType == DriveType.Fixed && d.IsReady)
				{
					current.Add(new FreeSample
					{
						Timestamp = nowUtc,
						Drive = NormalizeDrive(d.Name),
						FreeBytes = d.AvailableFreeSpace,
						TotalBytes = d.TotalSize
					});
				}
			}
			catch (ArgumentException)
			{
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}

        if (current.Count > 0)
            AppendFreeSamples(current, retentionDays, path);
    }

    internal static string ArchiveSnapshot(string foldersTsvPath, int retention, string dir = null)
    {
        if (string.IsNullOrEmpty(foldersTsvPath) || !File.Exists(foldersTsvPath))
            return null;

        string targetDir = string.IsNullOrEmpty(dir) ? SnapshotsDir : dir;
        if (!Directory.Exists(targetDir))
            Directory.CreateDirectory(targetDir);

		string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
		string tempPath = Path.Combine(targetDir, Path.GetRandomFileName() + ".tmp");
		string destPath = null;
		try
		{
			using (FileStream src = new FileStream(foldersTsvPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
			using (FileStream dst = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
			{
				src.CopyTo(dst);
				dst.Flush(true);
			}

			int suffix = 0;
			while (true)
			{
				string candidateName = suffix == 0
					? stamp + ".tsv"
					: stamp + "-" + suffix.ToString(CultureInfo.InvariantCulture) + ".tsv";
				string candidatePath = Path.Combine(targetDir, candidateName);
				if (!File.Exists(candidatePath))
				{
					try
					{
						File.Move(tempPath, candidatePath);
						destPath = candidatePath;
						break;
					}
					catch (IOException)
					{
						if (!File.Exists(candidatePath))
							throw;
					}
				}
				suffix++;
			}
		}
		finally
		{
			try
			{
				if (File.Exists(tempPath))
					File.Delete(tempPath);
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
		}

        int keep = retention < 2 ? 2 : (retention > 100 ? 100 : retention);
        List<SnapshotInfo> all = ListSnapshots(targetDir);
        for (int i = keep; i < all.Count; i++)
        {
            try
            {
                File.Delete(all[i].Path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return destPath;
    }

    internal static List<SnapshotInfo> ListSnapshots(string dir = null)
    {
        List<SnapshotInfo> results = new List<SnapshotInfo>();
        string targetDir = string.IsNullOrEmpty(dir) ? SnapshotsDir : dir;
        if (!Directory.Exists(targetDir))
            return results;

        string[] files;
        try
        {
            files = Directory.GetFiles(targetDir, "*.tsv");
        }
        catch (IOException)
        {
            return results;
        }
        catch (UnauthorizedAccessException)
        {
            return results;
        }

        for (int i = 0; i < files.Length; i++)
        {
            string filePath = files[i];
            DateTime timestamp = ParseSnapshotTimestamp(filePath);
			long totalBytes;
			int entryCount;
			ReadSnapshotSummary(filePath, out totalBytes, out entryCount);

			results.Add(new SnapshotInfo
			{
				Path = filePath,
				Timestamp = timestamp,
				TotalBytes = totalBytes,
				EntryCount = entryCount
			});
        }

        results.Sort(CompareSnapshotsNewestFirst);
        return results;
    }

    internal static TrendResult AnalyzeTrend(string drive, IList<FreeSample> samples, double suddenDropGiB)
    {
        string normalizedDrive = NormalizeDrive(drive);
        TrendResult result = new TrendResult
        {
            Drive = normalizedDrive,
            SampleCount = 0,
            SpanDays = 0.0,
            SufficientData = false,
            BytesPerDayChange = 0.0,
            EstimatedDaysToFull = null,
            ConfidenceNote = "Not enough history collected yet.",
            Classification = "Insufficient data",
            SuddenDropDetected = false,
            RecentDropGiB = 0.0
        };

        if (samples == null || samples.Count == 0)
            return result;

        List<FreeSample> matching = new List<FreeSample>();
        for (int i = 0; i < samples.Count; i++)
        {
            FreeSample s = samples[i];
            if (s == null || string.IsNullOrEmpty(s.Drive))
                continue;
            if (!string.Equals(NormalizeDrive(s.Drive), normalizedDrive, StringComparison.OrdinalIgnoreCase))
                continue;
            if (s.FreeBytes < 0 || s.TotalBytes < 0)
                continue;

            matching.Add(new FreeSample
            {
                Timestamp = s.Timestamp.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(s.Timestamp, DateTimeKind.Utc)
                    : s.Timestamp.ToUniversalTime(),
                Drive = normalizedDrive,
                FreeBytes = s.FreeBytes,
                TotalBytes = s.TotalBytes
            });
        }

        matching.Sort(CompareSamplesByTime);
        result.SampleCount = matching.Count;

		if (matching.Count >= 2)
		{
			FreeSample prev = matching[matching.Count - 2];
			FreeSample latest = matching[matching.Count - 1];
			double dropBytes = (double)(prev.FreeBytes - latest.FreeBytes);
			double dropGiB = dropBytes / BytesPerGiB;
			if (dropGiB > 0.0)
				result.RecentDropGiB = dropGiB;

			double gapDays = (latest.Timestamp - prev.Timestamp).TotalDays;
			double threshold = suddenDropGiB < 0.5 ? 0.5 : suddenDropGiB;
			if (gapDays >= 0.0 && gapDays <= 7.0 && dropBytes >= threshold * BytesPerGiB)
				result.SuddenDropDetected = true;
		}

		if (matching.Count < 3)
		{
			result.ConfidenceNote = "Need at least 3 samples across 3+ distinct days to estimate a trend.";
			return result;
		}

		DateTime firstTs = matching[0].Timestamp;
		DateTime lastTs = matching[matching.Count - 1].Timestamp;
		double spanDays = (lastTs - firstTs).TotalDays;
		result.SpanDays = spanDays;

		HashSet<DateTime> distinctDays = new HashSet<DateTime>();
		for (int i = 0; i < matching.Count; i++)
			distinctDays.Add(matching[i].Timestamp.Date);

		if (spanDays < 2.0 || distinctDays.Count < 3)
		{
			result.ConfidenceNote = "History needs samples across at least 3 distinct days spanning 2+ days before projecting.";
			return result;
		}

		// Mean-centered ordinary least-squares regression avoids catastrophic cancellation on multi-TB drives.
		int n = matching.Count;
		double[] xs = new double[n];
		double[] ys = new double[n];
		double meanX = 0.0;
		double meanY = 0.0;

		for (int i = 0; i < n; i++)
		{
			xs[i] = (matching[i].Timestamp - firstTs).TotalDays;
			ys[i] = (double)matching[i].FreeBytes;
			meanX += xs[i];
			meanY += ys[i];
		}
		meanX /= n;
		meanY /= n;

		double sxx = 0.0;
		double sxy = 0.0;
		for (int i = 0; i < n; i++)
		{
			double dx = xs[i] - meanX;
			double dy = ys[i] - meanY;
			sxx += dx * dx;
			sxy += dx * dy;
		}

		if (Math.Abs(sxx) < 1e-9)
		{
			result.ConfidenceNote = "Samples were recorded at nearly the same time; trend cannot be calculated.";
			return result;
		}

		double slope = sxy / sxx;
        result.SufficientData = true;
        result.BytesPerDayChange = slope;
        result.Classification = "Estimate";

        FreeSample newest = matching[n - 1];
        if (slope < -BytesPerMiB)
        {
            double daysLeft = newest.FreeBytes / (-slope);
            if (daysLeft < 0.0)
                daysLeft = 0.0;
            result.EstimatedDaysToFull = daysLeft;
            result.ConfidenceNote = string.Format(
                CultureInfo.InvariantCulture,
                "Linear estimate from {0} samples over {1:0.0} days.",
                n,
                spanDays);
        }
        else if (slope > BytesPerMiB)
        {
            result.EstimatedDaysToFull = null;
            result.ConfidenceNote = string.Format(
                CultureInfo.InvariantCulture,
                "Free space is trending upward based on {0} samples over {1:0.0} days.",
                n,
                spanDays);
        }
        else
        {
            result.EstimatedDaysToFull = null;
            result.ConfidenceNote = string.Format(
                CultureInfo.InvariantCulture,
                "Free space is roughly stable across {0} samples over {1:0.0} days.",
                n,
                spanDays);
        }

        return result;
    }

    internal static List<FolderChange> CompareSnapshots(string currentTsv, string previousTsv)
    {
        Dictionary<string, SnapshotEntry> current = ReadSnapshotEntries(currentTsv);
        Dictionary<string, SnapshotEntry> previous = ReadSnapshotEntries(previousTsv);

        HashSet<string> allPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string key in current.Keys)
            allPaths.Add(key);
        foreach (string key in previous.Keys)
            allPaths.Add(key);

        List<FolderChange> changes = new List<FolderChange>();
        foreach (string path in allPaths)
        {
            SnapshotEntry cur;
            SnapshotEntry prev;
            bool hasCur = current.TryGetValue(path, out cur);
            bool hasPrev = previous.TryGetValue(path, out prev);

            long curBytes = hasCur ? cur.Bytes : 0L;
            long prevBytes = hasPrev ? prev.Bytes : 0L;
            long delta = curBytes - prevBytes;
            string kind = hasCur ? cur.Kind : prev.Kind;
            long modified = hasCur ? cur.Modified : prev.Modified;
            string displayPath = hasCur ? cur.Path : prev.Path;

            string status;
            if (hasCur && !hasPrev)
                status = "New";
            else if (!hasCur && hasPrev)
                status = "Removed";
            else if (delta > 0)
                status = "Grown";
            else if (delta < 0)
                status = "Shrunk";
            else
                status = "Unchanged";

            changes.Add(new FolderChange
            {
                Path = displayPath,
                Kind = kind,
                CurrentBytes = curBytes,
                PreviousBytes = prevBytes,
                DeltaBytes = delta,
                Modified = modified,
                Status = status
            });
        }

        changes.Sort(CompareFolderChanges);
        return changes;
    }

    internal static List<FreeSample> ParseLegacyStatusLog(string statusPath)
    {
        List<FreeSample> parsed = new List<FreeSample>();
        if (string.IsNullOrEmpty(statusPath) || !File.Exists(statusPath))
            return parsed;

        string[] lines;
        try
        {
            lines = File.ReadAllLines(statusPath, Encoding.UTF8);
        }
        catch (IOException)
        {
            return parsed;
        }
        catch (UnauthorizedAccessException)
        {
            return parsed;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line))
                continue;

            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                continue;

            FreeSample sample;
            if (TryParseFreeSampleLine(trimmed, out sample))
            {
                parsed.Add(sample);
                continue;
            }

			// Desktop v1 logged multiple drives on one line, in local time and rounded GiB.
			DateTime local;
			if (trimmed.Length > 16 && DateTime.TryParseExact(trimmed.Substring(0, 16), "yyyy-MM-dd HH:mm",
				CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out local))
			{
				bool matchedDesktop = false;
				foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(
					trimmed.Substring(16), @"\b([A-Za-z]:)\s+(\d{1,9}(?:[.,]\d{1,6})?)\s+GiB\s+free\b"))
				{
					double free = double.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
					parsed.Add(new FreeSample { Drive = NormalizeDrive(m.Groups[1].Value),
						Timestamp = local.ToUniversalTime(), FreeBytes = (long)Math.Round(free * BytesPerGiB),
						TotalBytes = 0 }); // capacity was never logged exactly
					matchedDesktop = true;
				}
				if (matchedDesktop)
					continue;
			}

            // Fallback: handle simple key=value lines like timestamp=...;drive=C:;freeBytes=...;totalBytes=...
            if (trimmed.IndexOf('=') >= 0)
            {
                if (TryParseLegacyKeyValueLine(trimmed, out sample))
                    parsed.Add(sample);
            }
        }

        return parsed;
    }

    private static bool TryParseFreeSampleLine(string line, out FreeSample sample)
    {
        sample = null;
        if (string.IsNullOrEmpty(line))
            return false;

        string trimmed = line.Trim();
        if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
            return false;

        string[] parts = trimmed.Split('\t');
        if (parts.Length < 4)
            return false;

        DateTime timestamp;
        if (!DateTime.TryParse(
            parts[0].Trim(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out timestamp))
        {
            return false;
        }
        if (timestamp.Kind == DateTimeKind.Unspecified)
            timestamp = DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);

        string drive = NormalizeDrive(parts[1]);
        if (string.IsNullOrEmpty(drive))
            return false;

        long freeBytes;
        long totalBytes;
        if (!long.TryParse(parts[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out freeBytes))
            return false;
        if (!long.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out totalBytes))
            return false;

        if (freeBytes < 0 || totalBytes < 0)
            return false;

        sample = new FreeSample
        {
            Timestamp = timestamp.ToUniversalTime(),
            Drive = drive,
            FreeBytes = freeBytes,
            TotalBytes = totalBytes
        };
        return true;
    }

    private static bool TryParseLegacyKeyValueLine(string line, out FreeSample sample)
    {
        sample = null;
        DateTime timestamp = DateTime.MinValue;
        string drive = null;
        long freeBytes = -1;
        long totalBytes = -1;

        string[] tokens = line.Split(new char[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < tokens.Length; i++)
        {
            int sep = tokens[i].IndexOf('=');
            if (sep <= 0)
                continue;

            string k = tokens[i].Substring(0, sep).Trim().ToLowerInvariant();
            string v = tokens[i].Substring(sep + 1).Trim();

            if (k == "timestamp" || k == "time" || k == "date")
            {
                if (DateTime.TryParse(
                    v,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out timestamp) && timestamp.Kind == DateTimeKind.Unspecified)
                {
                    timestamp = DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
                }
            }
            else if (k == "drive")
            {
                drive = NormalizeDrive(v);
            }
            else if (k == "freebytes" || k == "free")
            {
                long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out freeBytes);
            }
            else if (k == "totalbytes" || k == "total")
            {
                long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out totalBytes);
            }
        }

        if (timestamp == DateTime.MinValue || string.IsNullOrEmpty(drive) || freeBytes < 0 || totalBytes < 0)
            return false;

        sample = new FreeSample
        {
            Timestamp = timestamp.ToUniversalTime(),
            Drive = drive,
            FreeBytes = freeBytes,
            TotalBytes = totalBytes
        };
        return true;
    }

    private static Dictionary<string, SnapshotEntry> ReadSnapshotEntries(string tsvPath)
    {
        Dictionary<string, SnapshotEntry> entries = new Dictionary<string, SnapshotEntry>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(tsvPath) || !File.Exists(tsvPath))
            return entries;

        string[] lines;
        try
        {
            lines = File.ReadAllLines(tsvPath, Encoding.UTF8);
        }
        catch (IOException)
        {
            return entries;
        }
        catch (UnauthorizedAccessException)
        {
            return entries;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line))
                continue;

            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                continue;

            string[] parts = trimmed.Split('\t');
            if (parts.Length < 4)
                continue;

            // Match Scan.cs format: kind\tbytes\tmodified\tpath
            string kind = parts[0].Trim();
            if (string.Equals(kind, "Drive", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, "Skipped", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            long bytes;
            if (!long.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out bytes))
                continue;

            if (bytes < 0)
                continue;

            long modified = 0;
            long.TryParse(parts[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out modified);

            string path = parts[3].Trim();
            if (path.Length == 0 || path == "-")
                continue;

            entries[path] = new SnapshotEntry
            {
                Path = path,
                Kind = kind,
                Bytes = bytes,
                Modified = modified
            };
        }

        return entries;
    }

    private static DateTime ParseSnapshotTimestamp(string filePath)
    {
        string name = Path.GetFileNameWithoutExtension(filePath);
        if (!string.IsNullOrEmpty(name))
        {
            string baseName = name.Length >= 15 ? name.Substring(0, 15) : name;
            DateTime parsed;
            if (DateTime.TryParseExact(
                baseName,
                "yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out parsed))
            {
                return parsed;
            }
        }

        try
        {
            return File.GetLastWriteTime(filePath);
        }
        catch (IOException)
        {
            return DateTime.MinValue;
        }
        catch (UnauthorizedAccessException)
        {
            return DateTime.MinValue;
        }
    }

	private static void ReadSnapshotSummary(string tsvPath, out long totalBytes, out int entryCount)
	{
		totalBytes = 0;
		entryCount = 0;
		if (string.IsNullOrEmpty(tsvPath) || !File.Exists(tsvPath))
			return;

		string[] lines;
		try
		{
			lines = File.ReadAllLines(tsvPath, Encoding.UTF8);
		}
		catch (IOException)
		{
			return;
		}
		catch (UnauthorizedAccessException)
		{
			return;
		}

		Dictionary<string, long> driveTotals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, SnapshotEntry> entries = new Dictionary<string, SnapshotEntry>(StringComparer.OrdinalIgnoreCase);

		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i];
			if (string.IsNullOrEmpty(line))
				continue;

			string trimmed = line.Trim();
			if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
				continue;

			string[] parts = trimmed.Split('\t');
			if (parts.Length < 4)
				continue;

			string kind = parts[0].Trim();
			if (string.Equals(kind, "Skipped", StringComparison.OrdinalIgnoreCase))
				continue;

			long bytes;
			if (!long.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out bytes) || bytes < 0)
				continue;

			string path = parts[3].Trim();
			if (path.Length == 0 || path == "-")
				continue;

			if (string.Equals(kind, "Drive", StringComparison.OrdinalIgnoreCase))
			{
				driveTotals[NormalizeDrive(path)] = bytes;
				continue;
			}

			entries[path] = new SnapshotEntry
			{
				Path = path,
				Kind = kind,
				Bytes = bytes
			};
		}

		entryCount = entries.Count;
		if (driveTotals.Count > 0)
		{
			foreach (KeyValuePair<string, long> kvp in driveTotals)
				totalBytes += kvp.Value;
			return;
		}

		foreach (KeyValuePair<string, SnapshotEntry> kvp in entries)
		{
			if (string.Equals(kvp.Value.Kind, "Folder", StringComparison.OrdinalIgnoreCase)
				&& IsTopLevelFolderPath(kvp.Value.Path))
			{
				totalBytes += kvp.Value.Bytes;
			}
		}
	}

	private static bool IsTopLevelFolderPath(string path)
	{
		if (string.IsNullOrEmpty(path))
			return false;
		string trimmed = path.TrimEnd('\\');
		if (trimmed.Length < 4 || trimmed[1] != ':' || trimmed[2] != '\\')
			return false;
		return trimmed.IndexOf('\\', 3) < 0;
	}

	private static int ParseSnapshotSuffix(string filePath)
	{
		if (string.IsNullOrEmpty(filePath))
			return 0;
		string name = Path.GetFileNameWithoutExtension(filePath);
		if (string.IsNullOrEmpty(name) || name.Length <= 16 || name[15] != '-')
			return 0;
		int suffix;
		if (int.TryParse(name.Substring(16), NumberStyles.Integer, CultureInfo.InvariantCulture, out suffix) && suffix >= 0)
			return suffix;
		return 0;
	}

	private static void WriteTextAtomic(string targetPath, string content)
	{
		Policy.WriteTextAtomic(targetPath, content, new UTF8Encoding(false));
	}

	private static string NormalizeDrive(string drive)
	{
		if (string.IsNullOrEmpty(drive))
			return string.Empty;
		return drive.Trim().TrimEnd('\\').ToUpperInvariant();
	}

	private static int CompareSamplesByTime(FreeSample a, FreeSample b)
	{
		return a.Timestamp.CompareTo(b.Timestamp);
	}

	private static int CompareSnapshotsNewestFirst(SnapshotInfo a, SnapshotInfo b)
	{
		int cmp = b.Timestamp.CompareTo(a.Timestamp);
		if (cmp != 0)
			return cmp;
		cmp = ParseSnapshotSuffix(b.Path).CompareTo(ParseSnapshotSuffix(a.Path));
		if (cmp != 0)
			return cmp;
		return StringComparer.OrdinalIgnoreCase.Compare(b.Path, a.Path);
	}

	private static ulong SafeAbs(long value)
	{
		if (value >= 0)
			return (ulong)value;
		if (value == long.MinValue)
			return ((ulong)long.MaxValue) + 1UL;
		return (ulong)(-value);
	}

	private static int CompareFolderChanges(FolderChange a, FolderChange b)
	{
		ulong absA = SafeAbs(a.DeltaBytes);
		ulong absB = SafeAbs(b.DeltaBytes);
		int cmp = absB.CompareTo(absA);
		if (cmp != 0)
			return cmp;
		return b.CurrentBytes.CompareTo(a.CurrentBytes);
	}
}
