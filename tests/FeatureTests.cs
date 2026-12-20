using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal static class FeatureTests
{
	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

	private static void Check(bool condition, string name)
	{
		if (!condition)
			throw new Exception("Failed: " + name);
		Console.WriteLine("PASS " + name);
	}

	internal static void Run(string tempRoot)
	{
		string workDir = Path.Combine(Path.GetTempPath(), "sw-feature-tests-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(workDir);
		try
		{
			RunSettingsTests(workDir);
			RunHistoryTests(workDir);
			RunDevIntelTests(workDir);
			RunDuplicatesTests(workDir);
			RunPolicyTests(workDir);
			RunAnalysisTests(workDir);
		}
		finally
		{
			SafeDeleteDirectory(workDir);
		}
	}

	private static void RunSettingsTests(string workDir)
	{
		string settingsPath = Path.Combine(workDir, "settings.ini");
		Settings s = new Settings();
		s.LowSpacePercent = 22;
		s.ScanIntervalDays = 14;
		s.SnapshotRetention = 24;
		s.FreeSpaceLogDays = 180;
		s.NotificationCooldownDays = 10;
		s.QuietHoursStart = 22;
		s.QuietHoursEnd = 7;
		s.QuietHoursEnabled = true;
		s.SuddenDropGiB = 12.5;
		s.MaxLargestFiles = 250;
		s.DarkMode = true;
		s.FastScanDefault = true;
		s.EnableTrayIcon = true;
		s.ExcludedPaths = new List<string> { @"C:\Cache", @"D:\Temp\Scratch", @"c:\cache" };
		s.Save(settingsPath);

		Settings loaded = Settings.Load(settingsPath);
		Check(loaded.LowSpacePercent == 22, "settings round-trip LowSpacePercent");
		Check(loaded.ScanIntervalDays == 14, "settings round-trip ScanIntervalDays");
		Check(loaded.SnapshotRetention == 24, "settings round-trip SnapshotRetention");
		Check(loaded.FreeSpaceLogDays == 180, "settings round-trip FreeSpaceLogDays");
		Check(loaded.NotificationCooldownDays == 10, "settings round-trip NotificationCooldownDays");
		Check(loaded.QuietHoursStart == 22 && loaded.QuietHoursEnd == 7, "settings round-trip quiet hours");
		Check(loaded.QuietHoursEnabled, "settings round-trip QuietHoursEnabled");
		Check(Math.Abs(loaded.SuddenDropGiB - 12.5) < 0.001, "settings round-trip SuddenDropGiB");
		Check(loaded.MaxLargestFiles == 250, "settings round-trip MaxLargestFiles");
		Check(loaded.DarkMode && loaded.FastScanDefault && loaded.EnableTrayIcon, "settings round-trip booleans");
		Check(loaded.ExcludedPaths.Count == 2, "settings deduplicates ExcludedPaths case-insensitively");

		// Clamping out-of-range values
		Settings clamped = new Settings();
		clamped.LowSpacePercent = 0;
		Check(clamped.LowSpacePercent == 1, "settings clamps LowSpacePercent min");
		clamped.LowSpacePercent = 999;
		Check(clamped.LowSpacePercent == 50, "settings clamps LowSpacePercent max");
		clamped.ScanIntervalDays = -5;
		Check(clamped.ScanIntervalDays == 1, "settings clamps ScanIntervalDays min");
		clamped.ScanIntervalDays = 200;
		Check(clamped.ScanIntervalDays == 90, "settings clamps ScanIntervalDays max");
		clamped.SnapshotRetention = 1;
		Check(clamped.SnapshotRetention == 2, "settings clamps SnapshotRetention min");
		clamped.SnapshotRetention = 500;
		Check(clamped.SnapshotRetention == 100, "settings clamps SnapshotRetention max");
		clamped.FreeSpaceLogDays = 1;
		Check(clamped.FreeSpaceLogDays == 7, "settings clamps FreeSpaceLogDays min");
		clamped.FreeSpaceLogDays = 5000;
		Check(clamped.FreeSpaceLogDays == 1825, "settings clamps FreeSpaceLogDays max");
		clamped.QuietHoursStart = -1;
		clamped.QuietHoursEnd = 25;
		Check(clamped.QuietHoursStart == 0 && clamped.QuietHoursEnd == 23, "settings clamps quiet hour bounds");
		clamped.SuddenDropGiB = double.NaN;
		Check(Math.Abs(clamped.SuddenDropGiB - 0.5) < 0.001, "settings clamps NaN SuddenDropGiB");
		clamped.SuddenDropGiB = 1000.0;
		Check(Math.Abs(clamped.SuddenDropGiB - 500.0) < 0.001, "settings clamps max SuddenDropGiB");
		clamped.MaxLargestFiles = 5;
		Check(clamped.MaxLargestFiles == 25, "settings clamps MaxLargestFiles min");
		clamped.MaxLargestFiles = 5000;
		Check(clamped.MaxLargestFiles == 1000, "settings clamps MaxLargestFiles max");

		// Malformed lines and comments
		string malformedPath = Path.Combine(workDir, "malformed.ini");
		string[] rawLines = new string[]
		{
			"# comment line",
			"   # indented comment",
			"",
			"noequalsign",
			"=missingkey",
			"LowSpacePercent=notanumber",
			"ScanIntervalDays=999",
			"DarkMode=1",
			"FastScanDefault=0",
			"EnableTrayIcon=maybe",
			"UnknownKey=123",
			"SuddenDropGiB=-10"
		};
		File.WriteAllLines(malformedPath, rawLines, Encoding.UTF8);
		Settings parsed = Settings.Load(malformedPath);
		Check(parsed.LowSpacePercent == Policy.LowPercent, "settings ignores malformed numeric value");
		Check(parsed.ScanIntervalDays == 90, "settings clamps loaded out-of-range value");
		Check(parsed.DarkMode, "settings parses boolean 1 as true");
		Check(!parsed.FastScanDefault, "settings parses boolean 0 as false");
		Check(!parsed.EnableTrayIcon, "settings ignores malformed boolean value");
		Check(Math.Abs(parsed.SuddenDropGiB - 0.5) < 0.001, "settings clamps loaded negative SuddenDropGiB");

		// Quiet hours: overnight 22..7
		Settings overnight = new Settings();
		overnight.QuietHoursEnabled = false;
		overnight.QuietHoursStart = 22;
		overnight.QuietHoursEnd = 7;
		Check(!overnight.IsQuietHour(new DateTime(2026, 1, 1, 23, 0, 0)), "quiet hours disabled returns false");
		overnight.QuietHoursEnabled = true;
		Check(overnight.IsQuietHour(new DateTime(2026, 1, 1, 22, 0, 0)), "overnight quiet hours includes start 22");
		Check(overnight.IsQuietHour(new DateTime(2026, 1, 1, 23, 30, 0)), "overnight quiet hours includes 23");
		Check(overnight.IsQuietHour(new DateTime(2026, 1, 2, 0, 0, 0)), "overnight quiet hours includes 0");
		Check(overnight.IsQuietHour(new DateTime(2026, 1, 2, 6, 59, 0)), "overnight quiet hours includes 6");
		Check(!overnight.IsQuietHour(new DateTime(2026, 1, 2, 7, 0, 0)), "overnight quiet hours excludes end 7");
		Check(!overnight.IsQuietHour(new DateTime(2026, 1, 2, 12, 0, 0)), "overnight quiet hours excludes midday");
		Check(!overnight.IsQuietHour(new DateTime(2026, 1, 2, 21, 59, 0)), "overnight quiet hours excludes 21");

		// Quiet hours: same-day 9..17
		Settings sameDay = new Settings();
		sameDay.QuietHoursEnabled = true;
		sameDay.QuietHoursStart = 9;
		sameDay.QuietHoursEnd = 17;
		Check(!sameDay.IsQuietHour(new DateTime(2026, 1, 1, 8, 59, 0)), "same-day quiet hours excludes 8");
		Check(sameDay.IsQuietHour(new DateTime(2026, 1, 1, 9, 0, 0)), "same-day quiet hours includes start 9");
		Check(sameDay.IsQuietHour(new DateTime(2026, 1, 1, 12, 0, 0)), "same-day quiet hours includes 12");
		Check(sameDay.IsQuietHour(new DateTime(2026, 1, 1, 16, 59, 0)), "same-day quiet hours includes 16");
		Check(!sameDay.IsQuietHour(new DateTime(2026, 1, 1, 17, 0, 0)), "same-day quiet hours excludes end 17");
		Check(!sameDay.IsQuietHour(new DateTime(2026, 1, 1, 22, 0, 0)), "same-day quiet hours excludes 22");

		// Excluded path matching
		Settings ex = new Settings();
		ex.ExcludedPaths = new List<string> { @"C:\Excluded\Dir\" };
		Check(ex.IsExcluded(@"C:\Excluded\Dir"), "excluded exact match trims trailing slash");
		Check(ex.IsExcluded(@"c:\excluded\dir"), "excluded match is case-insensitive");
		Check(ex.IsExcluded(@"C:\Excluded\Dir\Sub\File.txt"), "excluded matches nested descendant");
		Check(!ex.IsExcluded(@"C:\Excluded\Dir2\File.txt"), "excluded respects directory boundary");
		Check(!ex.IsExcluded(string.Empty), "excluded ignores empty path");
		Check(!ex.IsExcluded(null), "excluded ignores null path");
	}

	private static void RunHistoryTests(string workDir)
	{
		string logPath = Path.Combine(workDir, "history-free.tsv");
		DateTime nowUtc = DateTime.UtcNow;
		long giB = 1073741824L;

		List<History.FreeSample> initial = new List<History.FreeSample>
		{
			new History.FreeSample { Timestamp = nowUtc.AddDays(-20), Drive = "c:\\", FreeBytes = 80L * giB, TotalBytes = 500L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddDays(-5), Drive = "C:", FreeBytes = 60L * giB, TotalBytes = 500L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddDays(-1), Drive = "C:\\", FreeBytes = 55L * giB, TotalBytes = 500L * giB }
		};

		History.AppendFreeSamples(initial, 10, logPath);
		List<History.FreeSample> loaded = History.LoadFreeSamples(logPath);
		Check(loaded.Count == 2, "history retention trims samples older than 10 days");
		Check(loaded[0].Drive == "C:" && loaded[1].Drive == "C:", "history normalizes drive letters");
		Check(loaded[0].Timestamp < loaded[1].Timestamp, "history sorts samples chronologically");

		// Malformed line resilience
		File.AppendAllText(logPath, "# comment\n\nbad\tline\nnotadate\tC:\t100\t200\n" + nowUtc.ToString("o") + "\tC:\t-5\t200\n", Encoding.UTF8);
		List<History.FreeSample> resilient = History.LoadFreeSamples(logPath);
		Check(resilient.Count == 2, "history ignores malformed and negative TSV lines");

		// Legacy status.txt migration parsing
		string legacyPath = Path.Combine(workDir, "status.txt");
		string legacyContent =
			"# Legacy log\n" +
			nowUtc.AddDays(-3).ToString("o") + "\tC:\t100000000\t500000000\n" +
			"timestamp=" + nowUtc.AddDays(-2).ToString("o") + ";drive=D:\\;freeBytes=200000000;totalBytes=600000000\n" +
			"timestamp=invalid;drive=C:;free=10;total=20\n" +
			"garbage line\n";
		File.WriteAllText(legacyPath, legacyContent, Encoding.UTF8);
		List<History.FreeSample> migrated = History.ParseLegacyStatusLog(legacyPath);
		Check(migrated.Count == 2, "history parses legacy TSV and key=value status lines");
        File.WriteAllText(legacyPath, "2025-06-10 12:15   E: 40.8 GiB free (9.6%) LOW   F: 6,0 GiB free (12.2%) LOW");
        var desktop = History.ParseLegacyStatusLog(legacyPath);
        var selectedDrives = new List<string>(Policy.SelectDrives(new[]{"A:", "B:", "F:"}, new[]{"a:", @"F:\"}));
        Check(selectedDrives.Count == 2 && !selectedDrives.Contains("B:"), "scheduled checks respect drive selection");
        bool unavailable = false;
        try { Policy.SelectDrives(new[]{"F:"}, new[]{"A:"}); } catch (IOException) { unavailable = true; }
        Check(unavailable, "missing selected drives never trigger full scans");
        Check(desktop.Count == 2 && desktop[1].FreeBytes == 6L * 1024 * 1024 * 1024 &&
            desktop[0].Drive == "E:", "import rounded multi-drive desktop history");
        var when = new DateTime(2025, 6, 10, 12, 15, 0, DateTimeKind.Local);
        Check(Inspector.FormatTimestamp(when.ToFileTimeUtc()) == when.ToString("yyyy-MM-dd HH:mm"), "recent files use Windows file times");
		Check(migrated[0].Drive == "C:" && migrated[1].Drive == "D:", "history preserves drives from legacy migration");

		// OLS trend: insufficient data (<3 samples)
		History.TrendResult fewSamples = History.AnalyzeTrend("C:", new List<History.FreeSample>
		{
			new History.FreeSample { Timestamp = nowUtc.AddDays(-5), Drive = "C:", FreeBytes = 50L * giB, TotalBytes = 100L * giB },
			new History.FreeSample { Timestamp = nowUtc, Drive = "C:", FreeBytes = 40L * giB, TotalBytes = 100L * giB }
		}, 5.0);
		Check(!fewSamples.SufficientData && fewSamples.Classification == "Insufficient data", "trend reports insufficient data for <3 samples");
		Check(fewSamples.SuddenDropDetected && Math.Abs(fewSamples.RecentDropGiB - 10.0) < 0.01, "trend detects sudden drop even with 2 samples");

		// OLS trend: insufficient span (<2 days)
		History.TrendResult shortSpan = History.AnalyzeTrend("C:", new List<History.FreeSample>
		{
			new History.FreeSample { Timestamp = nowUtc.AddHours(-12), Drive = "C:", FreeBytes = 50L * giB, TotalBytes = 100L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddHours(-6), Drive = "C:", FreeBytes = 49L * giB, TotalBytes = 100L * giB },
			new History.FreeSample { Timestamp = nowUtc, Drive = "C:", FreeBytes = 48L * giB, TotalBytes = 100L * giB }
		}, 5.0);
		Check(!shortSpan.SufficientData && shortSpan.Classification == "Insufficient data", "trend reports insufficient data for <2 days span");
		Check(!shortSpan.SuddenDropDetected, "trend does not flag sudden drop below threshold");

		// OLS trend: losing 10 GiB/day over 4 days (50 GiB remaining -> ~5.0 days to full)
		History.TrendResult shrinking = History.AnalyzeTrend("C:", new List<History.FreeSample>
		{
			new History.FreeSample { Timestamp = nowUtc.AddDays(-4), Drive = "C:", FreeBytes = 90L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddDays(-3), Drive = "C:", FreeBytes = 80L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddDays(-2), Drive = "C:", FreeBytes = 70L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddDays(-1), Drive = "C:", FreeBytes = 60L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc, Drive = "C:", FreeBytes = 50L * giB, TotalBytes = 200L * giB }
		}, 5.0);
		Check(shrinking.SufficientData, "trend sufficient for 5 samples over 4 days");
		Check(Math.Abs((shrinking.BytesPerDayChange / History.BytesPerGiB) - (-10.0)) < 0.01, "trend OLS slope accurate (-10 GiB/day)");
		Check(shrinking.EstimatedDaysToFull.HasValue && Math.Abs(shrinking.EstimatedDaysToFull.Value - 5.0) < 0.01, "trend EstimatedDaysToFull accurate (~5.0 days)");

		// OLS trend: growing -> null EstimatedDaysToFull
		History.TrendResult growing = History.AnalyzeTrend("C:", new List<History.FreeSample>
		{
			new History.FreeSample { Timestamp = nowUtc.AddDays(-4), Drive = "C:", FreeBytes = 50L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddDays(-2), Drive = "C:", FreeBytes = 60L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc, Drive = "C:", FreeBytes = 70L * giB, TotalBytes = 200L * giB }
		}, 5.0);
		Check(growing.SufficientData && !growing.EstimatedDaysToFull.HasValue, "trend growing free space returns null EstimatedDaysToFull");

		// OLS trend: flat -> null EstimatedDaysToFull
		History.TrendResult flat = History.AnalyzeTrend("C:", new List<History.FreeSample>
		{
			new History.FreeSample { Timestamp = nowUtc.AddDays(-4), Drive = "C:", FreeBytes = 50L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc.AddDays(-2), Drive = "C:", FreeBytes = 50L * giB, TotalBytes = 200L * giB },
			new History.FreeSample { Timestamp = nowUtc, Drive = "C:", FreeBytes = 50L * giB, TotalBytes = 200L * giB }
		}, 5.0);
		Check(flat.SufficientData && !flat.EstimatedDaysToFull.HasValue, "trend flat free space returns null EstimatedDaysToFull");

		// Snapshot archiving, pruning, and comparison
		string snapDir = Path.Combine(workDir, "snapshots");
		string prevSnapSrc = Path.Combine(workDir, "prev.tsv");
		string curSnapSrc = Path.Combine(workDir, "cur.tsv");
		// Use Scan.cs TSV column order: kind\tbytes\tmodified\tpath
		File.WriteAllText(
			prevSnapSrc,
			"Folder\t1000\t100\tC:\\Work\\Grown\n" +
			"Folder\t5000\t100\tC:\\Work\\Shrunk\n" +
			"Folder\t3000\t100\tC:\\Work\\Removed\n" +
			"Folder\t2000\t100\tC:\\Work\\Unchanged\n" +
			"Drive\t11000\t100\tC:\n" +
			"Skipped\t0\t0\t-\n",
			Encoding.UTF8);
		File.WriteAllText(
			curSnapSrc,
			"Node\t4000\t200\tC:\\Work\\New\n" +
			"Folder\t2500\t200\tC:\\Work\\Grown\n" +
			"Folder\t1500\t200\tC:\\Work\\Shrunk\n" +
			"Folder\t2000\t200\tC:\\Work\\Unchanged\n" +
			"Drive\t10000\t200\tC:\n" +
			"Skipped\t0\t0\t-\n",
			Encoding.UTF8);

		History.ArchiveSnapshot(prevSnapSrc, 2, snapDir);
		History.ArchiveSnapshot(prevSnapSrc, 2, snapDir);
		History.ArchiveSnapshot(curSnapSrc, 2, snapDir);
		List<History.SnapshotInfo> snaps = History.ListSnapshots(snapDir);
		Check(snaps.Count == 2, "history archives and prunes snapshots to retention limit");

		List<History.FolderChange> diff = History.CompareSnapshots(curSnapSrc, prevSnapSrc);
		Dictionary<string, string> statusByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < diff.Count; i++)
			statusByPath[diff[i].Path] = diff[i].Status;

		Check(statusByPath[@"C:\Work\New"] == "New", "snapshot diff detects New");
		Check(statusByPath[@"C:\Work\Grown"] == "Grown", "snapshot diff detects Grown");
		Check(statusByPath[@"C:\Work\Shrunk"] == "Shrunk", "snapshot diff detects Shrunk");
		Check(statusByPath[@"C:\Work\Removed"] == "Removed", "snapshot diff detects Removed");
		Check(statusByPath[@"C:\Work\Unchanged"] == "Unchanged", "snapshot diff detects Unchanged");
	}

	private static void RunDevIntelTests(string workDir)
	{
		// node_modules with / without package.json
		string jsWith = Path.Combine(workDir, "js-with");
		string jsWithModules = Path.Combine(jsWith, "node_modules");
		Directory.CreateDirectory(jsWithModules);
		File.WriteAllText(Path.Combine(jsWith, "package.json"), "{}");
		ArtifactInfo nodeWith = DevIntel.Classify(jsWithModules, "node_modules", jsWith);
		Check(nodeWith.Classification == ArtifactClass.Regenerable && nodeWith.AutoCleanupEligible, "DevIntel node_modules with package.json");

		string jsWithout = Path.Combine(workDir, "js-without");
		string jsWithoutModules = Path.Combine(jsWithout, "node_modules");
		Directory.CreateDirectory(jsWithoutModules);
		ArtifactInfo nodeWithout = DevIntel.Classify(jsWithoutModules, "node_modules", jsWithout);
		Check(nodeWithout.Classification == ArtifactClass.Unknown && !nodeWithout.AutoCleanupEligible, "DevIntel node_modules without package.json");

		// target with / without Cargo.toml
		string rustWith = Path.Combine(workDir, "rust-with");
		string rustWithTarget = Path.Combine(rustWith, "target");
		Directory.CreateDirectory(rustWithTarget);
		File.WriteAllText(Path.Combine(rustWith, "Cargo.toml"), "[package]");
		ArtifactInfo cargoWith = DevIntel.Classify(rustWithTarget, "target", rustWith);
		Check(cargoWith.Classification == ArtifactClass.Regenerable && cargoWith.AutoCleanupEligible, "DevIntel target with Cargo.toml");

		string rustWithout = Path.Combine(workDir, "rust-without");
		string rustWithoutTarget = Path.Combine(rustWithout, "target");
		Directory.CreateDirectory(rustWithoutTarget);
		ArtifactInfo cargoWithout = DevIntel.Classify(rustWithoutTarget, "target", rustWithout);
		Check(cargoWithout.Classification == ArtifactClass.Unknown && !cargoWithout.AutoCleanupEligible, "DevIntel target without Cargo.toml");

		// .venv with / without pyvenv.cfg
		string pyWith = Path.Combine(workDir, "py-with");
		string pyWithVenv = Path.Combine(pyWith, ".venv");
		Directory.CreateDirectory(pyWithVenv);
		File.WriteAllText(Path.Combine(pyWithVenv, "pyvenv.cfg"), "home = C:\\Python");
		ArtifactInfo venvWith = DevIntel.Classify(pyWithVenv, ".venv", pyWith);
		Check(venvWith.Classification == ArtifactClass.PossiblyRegenerable && !venvWith.AutoCleanupEligible, "DevIntel .venv with pyvenv.cfg");

		string pyWithout = Path.Combine(workDir, "py-without");
		string pyWithoutVenv = Path.Combine(pyWithout, ".venv");
		Directory.CreateDirectory(pyWithoutVenv);
		ArtifactInfo venvWithout = DevIntel.Classify(pyWithoutVenv, ".venv", pyWithout);
		Check(venvWithout.Classification == ArtifactClass.Unknown && !venvWithout.AutoCleanupEligible, "DevIntel .venv without pyvenv.cfg");

		// .NET obj / bin with / without *.csproj
		string netWith = Path.Combine(workDir, "net-with");
		string netWithObj = Path.Combine(netWith, "obj");
		string netWithBin = Path.Combine(netWith, "bin");
		Directory.CreateDirectory(netWithObj);
		Directory.CreateDirectory(netWithBin);
		File.WriteAllText(Path.Combine(netWith, "App.csproj"), "<Project />");
		ArtifactInfo objWith = DevIntel.Classify(netWithObj, "obj", netWith);
		ArtifactInfo binWith = DevIntel.Classify(netWithBin, "bin", netWith);
		Check(objWith.Classification == ArtifactClass.Regenerable && !objWith.AutoCleanupEligible, "DevIntel obj with csproj");
		Check(binWith.Classification == ArtifactClass.PossiblyRegenerable && !binWith.AutoCleanupEligible, "DevIntel bin with csproj");

		string netWithout = Path.Combine(workDir, "net-without");
		string netWithoutObj = Path.Combine(netWithout, "obj");
		string netWithoutBin = Path.Combine(netWithout, "bin");
		Directory.CreateDirectory(netWithoutObj);
		Directory.CreateDirectory(netWithoutBin);
		ArtifactInfo objWithout = DevIntel.Classify(netWithoutObj, "obj", netWithout);
		ArtifactInfo binWithout = DevIntel.Classify(netWithoutBin, "bin", netWithout);
		Check(objWithout.Classification == ArtifactClass.Unknown && binWithout.Classification == ArtifactClass.Unknown, "DevIntel obj/bin without csproj");

		// DockerDesktopWSL and *.vhdx never auto-cleanup eligible
		string dockerDir = Path.Combine(workDir, "DockerDesktopWSL");
		Directory.CreateDirectory(dockerDir);
		ArtifactInfo dockerInfo = DevIntel.Classify(dockerDir, "DockerDesktopWSL", workDir);
		Check(dockerInfo.Classification == ArtifactClass.ApplicationManaged && !dockerInfo.AutoCleanupEligible, "DevIntel DockerDesktopWSL is ApplicationManaged and protected");

		ArtifactInfo vhdxInfo = DevIntel.Classify(@"C:\Users\Dev\ext4.vhdx", "ext4.vhdx", @"C:\Users\Dev");
		Check(vhdxInfo.Classification == ArtifactClass.Protected && !vhdxInfo.AutoCleanupEligible, "DevIntel *.vhdx is Protected and never auto-cleanup eligible");

		// IsProtectedSystemOrDatabase
		Check(DevIntel.IsProtectedSystemOrDatabase(@"C:\Repo\.git\objects"), "DevIntel protects .git");
		Check(DevIntel.IsProtectedSystemOrDatabase(@"C:\Data\app.sqlite"), "DevIntel protects .sqlite");
		Check(DevIntel.IsProtectedSystemOrDatabase(@"C:\WSL\ext4.vhdx"), "DevIntel protects .vhdx");
		Check(DevIntel.IsProtectedSystemOrDatabase(@"C:\Windows\System32\drivers"), "DevIntel protects System32");
		Check(!DevIntel.IsProtectedSystemOrDatabase(@"C:\Projects\App\README.md"), "DevIntel does not protect regular file");
	}

	private static void RunDuplicatesTests(string workDir)
	{
		string dupDir = Path.Combine(workDir, "dups");
		Directory.CreateDirectory(dupDir);

		byte[] payloadA = new byte[4096];
		byte[] payloadUnique = new byte[4096];
		byte[] payloadSmall = new byte[128];
		for (int i = 0; i < payloadA.Length; i++)
		{
			payloadA[i] = (byte)(i % 251);
			payloadUnique[i] = (byte)((i * 3 + 7) % 251);
		}
		for (int i = 0; i < payloadSmall.Length; i++)
			payloadSmall[i] = 42;

		string dup1 = Path.Combine(dupDir, "copy1.bin");
		string dup2 = Path.Combine(dupDir, "copy2.bin");
		string unique = Path.Combine(dupDir, "unique.bin");
		string small1 = Path.Combine(dupDir, "small1.bin");
		string small2 = Path.Combine(dupDir, "small2.bin");

		File.WriteAllBytes(dup1, payloadA);
		File.WriteAllBytes(dup2, payloadA);
		File.WriteAllBytes(unique, payloadUnique);
		File.WriteAllBytes(small1, payloadSmall);
		File.WriteAllBytes(small2, payloadSmall);

		DuplicateReport report = Duplicates.Find(dupDir, 1024, CancellationToken.None, null);
		Check(report.Groups.Count == 1, "duplicates finds exact duplicate group and ignores unique & below-threshold files");
		Check(report.Groups[0].DistinctCopyCount == 2, "duplicates counts 2 distinct copies");
		Check(report.Groups[0].ReclaimableEstimate == payloadA.Length, "duplicates reclaimable estimate equals 1 * size");
		Check(report.TotalReclaimableEstimate == payloadA.Length, "duplicates total reclaimable matches");
		Check(report.HardLinkOnlyGroups == 0, "duplicates real copies not flagged as hard-link-only");

		// Hard-linked files
		string hlDir = Path.Combine(workDir, "hardlinks");
		Directory.CreateDirectory(hlDir);
		string hlOrig = Path.Combine(hlDir, "orig.bin");
		string hlLink = Path.Combine(hlDir, "link.bin");
		File.WriteAllBytes(hlOrig, payloadA);
		Check(CreateHardLink(hlLink, hlOrig, IntPtr.Zero), "duplicates creates hard link fixture");

		DuplicateReport hlReport = Duplicates.Find(hlDir, 1024, CancellationToken.None, null);
		Check(hlReport.HardLinkOnlyGroups == 1, "duplicates detects hard-link-only group");
		Check(hlReport.TotalReclaimableEstimate == 0, "duplicates hard-link-only reclaimable is 0");
		Check(hlReport.Groups.Count == 1 && hlReport.Groups[0].ReclaimableEstimate == 0, "duplicates group reclaimable is 0 for hard links");

		// Cancellation honored
		using (CancellationTokenSource cts = new CancellationTokenSource())
		{
			cts.Cancel();
			bool canceled = false;
			try
			{
				Duplicates.Find(dupDir, 1, cts.Token, null);
			}
			catch (OperationCanceledException)
			{
				canceled = true;
			}
			Check(canceled, "duplicates honors cancellation token");
		}
	}

	private static void RunPolicyTests(string workDir)
	{
		Check(!Policy.Local("C:\\Temp\\bad\0name"), "policy rejects null char");
		Check(!Policy.Local(@"C:\Temp\CON"), "policy rejects reserved device CON");
		Check(!Policy.Local(@"C:\Temp\NUL.txt"), "policy rejects reserved device NUL.txt");
		Check(!Policy.Local(@"C:\Temp\COM1"), "policy rejects reserved device COM1");

		Check(Policy.IsProtectedFile(@"C:\Repo\.git\config"), "policy protects .git file");
		Check(Policy.IsProtectedFile(@"C:\Data\store.sqlite"), "policy protects .sqlite");
		Check(Policy.IsProtectedFile(@"C:\WSL\ext4.vhdx"), "policy protects .vhdx");
		Check(!Policy.IsProtectedFile(@"C:\Notes\todo.txt"), "policy allows normal .txt");

		Check(Policy.IsCloudPlaceholder(0x400000u), "policy detects RECALL_ON_DATA_ACCESS");
		Check(Policy.IsCloudPlaceholder(0x40000u), "policy detects RECALL_ON_OPEN");
		Check(Policy.IsCloudPlaceholder(0x1000u), "policy detects OFFLINE");
		Check(!Policy.IsCloudPlaceholder(0x20u), "policy ignores normal archive attribute");

		string atomicPath = Path.Combine(workDir, "atomic.txt");
		Policy.WriteTextAtomic(atomicPath, "first-version", new UTF8Encoding(false));
		Check(File.ReadAllText(atomicPath, Encoding.UTF8) == "first-version", "policy WriteTextAtomic creates file");
		Policy.WriteTextAtomic(atomicPath, "second-version", new UTF8Encoding(false));
		Check(File.ReadAllText(atomicPath, Encoding.UTF8) == "second-version", "policy WriteTextAtomic replaces existing file");
	}

	private static void RunAnalysisTests(string workDir)
	{
		string analysisDir = Path.Combine(workDir, "analysis");
		Directory.CreateDirectory(analysisDir);

		string f1 = Path.Combine(analysisDir, "one.bin");
		string f2 = Path.Combine(analysisDir, "two.bin");
		string fLink = Path.Combine(analysisDir, "one-link.bin");

		File.WriteAllBytes(f1, new byte[8192]);
		File.WriteAllBytes(f2, new byte[4096]);
		File.SetLastWriteTimeUtc(f1, new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(f2, new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc));
		Check(CreateHardLink(fLink, f1, IntPtr.Zero), "analysis creates hard link fixture");

		// Fast mode
		var exclusions = new Settings { ExcludedPaths = new List<string> { analysisDir } };
        bool rejected = false;
        try { Duplicates.Find(analysisDir, 1, CancellationToken.None, null, exclusions); }
        catch (IOException) { rejected = true; }
        Check(rejected, "duplicate search honors excluded root");
        var excludedChild = Path.Combine(analysisDir, "ignored");
        Directory.CreateDirectory(excludedChild);
        File.WriteAllText(Path.Combine(excludedChild,"hidden.txt"), "ignored");
        exclusions.ExcludedPaths = new List<string>{excludedChild};
        Check(!Analysis.Run(analysisDir, CancellationToken.None, null, false, 100, exclusions).Types.ContainsKey(".txt"), "inspector honors excluded folders");
        File.Delete(Path.Combine(excludedChild,"hidden.txt"));
        Directory.Delete(excludedChild);
        Analysis fast = Analysis.Run(analysisDir, CancellationToken.None, null, true, 100);
		Check(fast.FastMode, "analysis sets FastMode flag");
		Check(fast.Total.Files == 3 && fast.Total.Unknown == fast.Total.Files, "analysis fast mode marks all files unknown allocation");
		Check(fast.Total.Allocated == 0, "analysis fast mode skips allocation queries");

		// Recent tracking
		Check(fast.Recent.Count == 3, "analysis tracks recent files");
		Check(string.Equals(fast.Recent.Max.Name, f2, StringComparison.OrdinalIgnoreCase), "analysis identifies newest file in Recent");

		// SharedAllocatedBytes on hard links in detailed mode
		Analysis detailed = Analysis.Run(analysisDir, CancellationToken.None, null, false, 100);
		Check(detailed.SharedAllocatedBytes >= 8192, "analysis records SharedAllocatedBytes for hard links");
		Check(detailed.Repeated == 1 && detailed.Total.Shared == 2, "analysis deduplicates hard link allocation");
	}

	private static void SafeDeleteDirectory(string path)
	{
		try
		{
			if (Directory.Exists(path))
				Directory.Delete(path, true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
