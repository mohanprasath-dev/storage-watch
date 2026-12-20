using System;
using System.Collections.Generic;
using System.Globalization;

// Completely isolated synthetic dataset for Demo Mode.
// Never writes to disk, never reads or mutates real reports, settings, or history.
internal sealed class DemoEnvironment
{
	internal Settings Settings;
	internal List<DriveMetric> Drives;
	internal ReportDataset Report;
	internal Analysis ExplorerAnalysis;
	internal DuplicateReport Duplicates;
	internal List<History.FreeSample> FreeSamples;
	internal History.TrendResult Trend;
	internal List<History.SnapshotInfo> Snapshots;
	internal List<History.FolderChange> Changes;
}

internal static class DemoDataProvider
{
	private const double BytesPerGiB = 1073741824.0;
	private const double BytesPerMiB = 1048576.0;

	internal static DemoEnvironment Create()
	{
		DemoEnvironment env = new DemoEnvironment();
		env.Settings = CreateDemoSettings();
		env.Drives = CreateDemoDrives(env.Settings);
		env.Report = CreateDemoReport(env.Drives);
		env.FreeSamples = CreateDemoFreeSamples(env.Drives);
		env.Trend = History.AnalyzeTrend("C:", env.FreeSamples, env.Settings.SuddenDropGiB);
		env.Snapshots = CreateDemoSnapshots();
		env.Changes = CreateDemoChanges();
		env.ExplorerAnalysis = CreateDemoExplorerAnalysis();
		env.Duplicates = CreateDemoDuplicates();
		return env;
	}

	private static long GiB(double value)
	{
		return (long)Math.Round(value * BytesPerGiB);
	}

	private static long MiB(double value)
	{
		return (long)Math.Round(value * BytesPerMiB);
	}

	private static Settings CreateDemoSettings()
	{
		Settings s = new Settings();
		s.LowSpacePercent = 15;
		s.ScanIntervalDays = 7;
		s.SnapshotRetention = 12;
		s.FreeSpaceLogDays = 365;
		s.SuddenDropGiB = 5.0;
		s.MaxLargestFiles = 100;
		s.OnboardingCompleted = true;
		s.OnboardingVersion = 3;
		s.SelectedDrive = "C:";
		s.ThemeMode = DesignTokens.ThemeMode;
		return s;
	}

	private static List<DriveMetric> CreateDemoDrives(Settings settings)
	{
		List<DriveMetric> drives = new List<DriveMetric>();
		int threshold = settings != null ? settings.LowSpacePercent : Policy.LowPercent;

		// C: 476 GiB total, 42.6 GiB free = 8.9% (low space — triggers single-drive warning)
		long cTotal = GiB(476.0);
		long cFree = GiB(42.6);
		long cUsed = cTotal - cFree;
		double cFreePct = cFree * 100.0 / cTotal;

		DriveMetric cDrive = new DriveMetric();
		cDrive.Root = "C:";
		cDrive.Label = "Windows SSD";
		cDrive.DriveTypeText = "Fixed";
		cDrive.Ready = true;
		cDrive.IsMonitored = true;
		cDrive.TotalBytes = cTotal;
		cDrive.FreeBytes = cFree;
		cDrive.UsedBytes = cUsed;
		cDrive.FreePercent = cFreePct;
		cDrive.UsedPercent = cUsed * 100.0 / cTotal;
		cDrive.LowSpace = cFreePct < threshold;
		cDrive.GrowthWeekBytes = GiB(11.4);
		cDrive.StatusMessage = cDrive.LowSpace ? "Low space" : "Healthy";
		drives.Add(cDrive);

		// D: 931 GiB total, 512 GiB free = 55.0% (healthy)
		long dTotal = GiB(931.0);
		long dFree = GiB(512.0);
		long dUsed = dTotal - dFree;
		double dFreePct = dFree * 100.0 / dTotal;

		DriveMetric dDrive = new DriveMetric();
		dDrive.Root = "D:";
		dDrive.Label = "Projects & Media";
		dDrive.DriveTypeText = "Fixed";
		dDrive.Ready = true;
		dDrive.IsMonitored = true;
		dDrive.TotalBytes = dTotal;
		dDrive.FreeBytes = dFree;
		dDrive.UsedBytes = dUsed;
		dDrive.FreePercent = dFreePct;
		dDrive.UsedPercent = dUsed * 100.0 / dTotal;
		dDrive.LowSpace = dFreePct < threshold;
		dDrive.GrowthWeekBytes = GiB(3.2);
		dDrive.StatusMessage = dDrive.LowSpace ? "Low space" : "Healthy";
		drives.Add(dDrive);

		// Aggregate check: (42.6 + 512) / (476 + 931) = 554.6 / 1407 = 39.4% free across 2 drives.
		return drives;
	}

	private static ReportDataset CreateDemoReport(IList<DriveMetric> drives)
	{
		ReportDataset report = new ReportDataset();
		report.SourcePath = @"C:\Sample\Reports\folders.tsv";
		report.LastScanUtc = DateTime.UtcNow.AddMinutes(-24);
		report.SkippedCount = 12;
		report.HasBaseline = true;
		report.BaselineLabel = "Demo baseline (14 days ago)";

		for (int i = 0; i < drives.Count; i++)
			report.DriveReportedTotals[drives[i].Root] = drives[i].UsedBytes;

		long nowFt = DateTime.UtcNow.ToFileTimeUtc();
		long dayFt = TimeSpan.FromDays(1).Ticks;

		// 15 realistic synthetic rows across C:\Sample\... and D:\Sample\...
		report.Rows.Add(MakeRow(
			"WSL",
			GiB(34.6),
			GiB(28.4),
			nowFt - dayFt,
			@"C:\Sample\AppData\Docker\wsl",
			"wsl",
			"C:",
			false,
			MakeArtifact(
				"Containers / WSL",
				"WSL",
				ArtifactClass.ApplicationManaged,
				false,
				true,
				true,
				"Holds Windows Subsystem for Linux virtual disk files (such as ext4.vhdx) and distribution state.",
				"Windows Subsystem for Linux (WSL)",
				"Manual deletion destroys the Linux distribution filesystem, files, and installed packages.",
				"wsl --list --verbose")));

		report.Rows.Add(MakeRow(
			"Docker",
			GiB(18.2),
			GiB(15.0),
			nowFt - dayFt * 2,
			@"C:\Sample\AppData\Docker\DockerDesktopWSL",
			"DockerDesktopWSL",
			"C:",
			false,
			MakeArtifact(
				"Containers / WSL",
				"Docker",
				ArtifactClass.ApplicationManaged,
				false,
				true,
				true,
				"Stores Docker Desktop images, container layers, build cache, and backing virtual disks.",
				"Docker Desktop / Docker Engine",
				"Manual deletion corrupts Docker Desktop state and deletes containers, images, and volumes.",
				"docker system prune")));

		report.Rows.Add(MakeRow(
			"Folder",
			GiB(28.9),
			GiB(24.1),
			nowFt - dayFt * 3,
			@"C:\Sample\Users\Alex\Videos",
			"Videos",
			"C:",
			false,
			MakeUnknownArtifact("Personal video recordings, screen captures, and exported clips.")));

		report.Rows.Add(MakeRow(
			"Folder",
			GiB(16.4),
			GiB(13.2),
			nowFt - dayFt,
			@"C:\Sample\Users\Alex\Downloads",
			"Downloads",
			"C:",
			false,
			MakeUnknownArtifact("Downloaded installers, archives, documents, and browser saves.")));

		// Parent folder intentionally included alongside its children to verify non-double-counting.
		report.Rows.Add(MakeRow(
			"Folder",
			GiB(4.62),
			GiB(3.90),
			nowFt - dayFt * 2,
			@"C:\Sample\Projects\marketing-site",
			"marketing-site",
			"C:",
			false,
			MakeUnknownArtifact("Sample web application project folder containing source code and generated build output.")));

		report.Rows.Add(MakeRow(
			"Node",
			GiB(2.84),
			GiB(2.40),
			nowFt - dayFt * 2,
			@"C:\Sample\Projects\marketing-site\node_modules",
			"node_modules",
			"C:",
			true,
			MakeArtifact(
				"JavaScript / TypeScript",
				"Node",
				ArtifactClass.Regenerable,
				true,
				true,
				false,
				"Installed third-party JavaScript/TypeScript packages declared in package.json.",
				"npm, yarn, pnpm, or bun",
				"Project cannot run or build until packages are reinstalled (requires internet or local cache).",
				"npm ci")));

		report.Rows.Add(MakeRow(
			"Next.js",
			GiB(1.42),
			GiB(0.95),
			nowFt - dayFt,
			@"C:\Sample\Projects\marketing-site\.next",
			".next",
			"C:",
			true,
			MakeArtifact(
				"JavaScript / TypeScript",
				"Next.js",
				ArtifactClass.Regenerable,
				true,
				false,
				false,
				"Compiled Next.js build output, server bundles, and incremental cache.",
				"Next.js (next dev / next build)",
				"Next build or dev server start will take longer while regenerating this folder.",
				"next build")));

		report.Rows.Add(MakeRow(
			"Cache",
			GiB(4.18),
			GiB(3.60),
			nowFt - dayFt * 4,
			@"C:\Sample\AppData\npm-cache",
			"npm-cache",
			"C:",
			false,
			MakeArtifact(
				"JavaScript / TypeScript",
				"Cache",
				ArtifactClass.SharedCache,
				false,
				true,
				true,
				"Shared npm download and npx execution cache across multiple projects.",
				"npm",
				"Clearing it forces npm to re-download packages on future installs.",
				"npm cache clean --force")));

		report.Rows.Add(MakeRow(
			"Python",
			GiB(2.36),
			GiB(2.10),
			nowFt - dayFt * 5,
			@"C:\Sample\Projects\data-notebook\.venv",
			".venv",
			"C:",
			false,
			MakeArtifact(
				"Python",
				"Python",
				ArtifactClass.PossiblyRegenerable,
				false,
				true,
				false,
				"Project-local Python virtual environment holding installed libraries and interpreter links.",
				"python -m venv, virtualenv, or Poetry",
				"Must be recreated and packages reinstalled; may contain unpinned or local editable installs.",
				"python -m venv .venv")));

		report.Rows.Add(MakeRow(
			"Python",
			MiB(148.0),
			MiB(120.0),
			nowFt - dayFt * 3,
			@"C:\Sample\Projects\data-notebook\__pycache__",
			"__pycache__",
			"C:",
			false,
			MakeArtifact(
				"Python",
				"Python",
				ArtifactClass.Regenerable,
				true,
				false,
				false,
				"Compiled Python bytecode (*.pyc) cached to speed up module imports.",
				"CPython interpreter",
				"Python recompiles modules automatically on the next import.",
				string.Empty)));

		report.Rows.Add(MakeRow(
			"Folder",
			GiB(1.12),
			GiB(1.05),
			nowFt - dayFt * 6,
			@"C:\Sample\Projects\dashboard-core\.git",
			".git",
			"C:",
			false,
			MakeArtifact(
				"System / Data",
				"GitHistory",
				ArtifactClass.Protected,
				false,
				false,
				false,
				"Source-control commit history, branches, tags, and repository metadata.",
				"Git",
				"Deleting it permanently destroys local commit history and unpushed branches.",
				string.Empty)));

		report.Rows.Add(MakeRow(
			"Rust",
			GiB(9.85),
			GiB(6.10),
			nowFt - dayFt,
			@"D:\Sample\Code\log-indexer\target",
			"target",
			"D:",
			true,
			MakeArtifact(
				"Rust",
				"Rust",
				ArtifactClass.Regenerable,
				true,
				false,
				false,
				"Compiled Rust binaries, intermediate crates, and incremental build artifacts.",
				"Cargo (cargo build / cargo check / cargo test)",
				"The next Cargo build will recompile dependencies from scratch, taking extra CPU time.",
				"cargo clean")));

		report.Rows.Add(MakeRow(
			"Node",
			GiB(3.65),
			GiB(3.20),
			nowFt - dayFt * 4,
			@"D:\Sample\Code\dashboard-app\node_modules",
			"node_modules",
			"D:",
			true,
			MakeArtifact(
				"JavaScript / TypeScript",
				"Node",
				ArtifactClass.Regenerable,
				true,
				true,
				false,
				"Installed third-party JavaScript/TypeScript packages declared in package.json.",
				"npm, yarn, pnpm, or bun",
				"Project cannot run or build until packages are reinstalled (requires internet or local cache).",
				"npm ci")));

		report.Rows.Add(MakeRow(
			"Folder",
			GiB(84.3),
			GiB(82.0),
			nowFt - dayFt * 7,
			@"D:\Sample\Media\CameraImports",
			"CameraImports",
			"D:",
			false,
			MakeUnknownArtifact("Original photo and video imports organized by date.")));

		report.Rows.Add(MakeRow(
			"Folder",
			GiB(42.1),
			GiB(41.5),
			nowFt - dayFt * 12,
			@"D:\Sample\Archive\ClientAssets",
			"ClientAssets",
			"D:",
			false,
			MakeUnknownArtifact("Archived design exports, fonts, and source project media.")));

		return report;
	}

	private static ReportFolderRow MakeRow(
		string kind,
		long sizeBytes,
		long previousBytes,
		long modifiedFileTimeUtc,
		string path,
		string name,
		string driveRoot,
		bool isEligible,
		ArtifactInfo artifact)
	{
		ReportFolderRow row = new ReportFolderRow();
		row.Kind = kind;
		row.SizeBytes = sizeBytes;
		row.PreviousBytes = previousBytes;
		row.DeltaBytes = sizeBytes - previousBytes;
		row.HasPrevious = true;
		row.ModifiedFileTimeUtc = modifiedFileTimeUtc;
		row.Path = path;
		row.Name = name;
		row.DriveRoot = driveRoot;
		row.Removed = false;
		row.IsCleanupEligible = isEligible;
		row.Artifact = artifact;
		return row;
	}

	private static ArtifactInfo MakeArtifact(
		string ecosystem,
		string kind,
		ArtifactClass classification,
		bool autoEligible,
		bool requiresInternet,
		bool sharedAcrossProjects,
		string whyExists,
		string generatedBy,
		string removalImpact,
		string officialCommand)
	{
		ArtifactInfo info = new ArtifactInfo();
		info.Ecosystem = ecosystem;
		info.Kind = kind;
		info.Classification = classification;
		info.AutoCleanupEligible = autoEligible;
		info.RequiresInternetToRestore = requiresInternet;
		info.SharedAcrossProjects = sharedAcrossProjects;
		info.WhyExists = whyExists;
		info.GeneratedBy = generatedBy;
		info.RemovalImpact = removalImpact;
		info.OfficialCleanupCommand = officialCommand;
		return info;
	}

	private static ArtifactInfo MakeUnknownArtifact(string whyExists)
	{
		return MakeArtifact(
			"General",
			"Folder",
			ArtifactClass.Unknown,
			false,
			false,
			false,
			whyExists,
			"User files or installed applications",
			"May contain personal files that cannot be recreated automatically.",
			string.Empty);
	}

	private static List<History.FreeSample> CreateDemoFreeSamples(IList<DriveMetric> drives)
	{
		List<History.FreeSample> samples = new List<History.FreeSample>();
		DateTime nowUtc = DateTime.UtcNow;

		long cTotal = drives[0].TotalBytes;
		long dTotal = drives[1].TotalBytes;

		// 15 historical points across 30 days for C: (ends at 42.6 GiB with a 6.2 GiB recent drop)
		double[] cFreeHistoryGiB = new double[]
		{
			69.2, 67.8, 66.5, 65.1, 63.9,
			62.4, 60.8, 59.5, 58.2, 56.4,
			54.9, 53.0, 50.8, 48.8, 42.6
		};

		// Matching 15 historical points across 30 days for D: (ends at 512.0 GiB)
		double[] dFreeHistoryGiB = new double[]
		{
			526.0, 525.2, 524.5, 523.8, 522.9,
			521.4, 520.6, 519.8, 518.5, 517.2,
			516.1, 515.0, 514.2, 513.1, 512.0
		};

		for (int i = 0; i < cFreeHistoryGiB.Length; i++)
		{
			double daysAgo = (cFreeHistoryGiB.Length - 1 - i) * (30.0 / (cFreeHistoryGiB.Length - 1));
			DateTime ts = nowUtc.AddDays(-daysAgo);

			History.FreeSample cs = new History.FreeSample();
			cs.Timestamp = ts;
			cs.Drive = "C:";
			cs.FreeBytes = GiB(cFreeHistoryGiB[i]);
			cs.TotalBytes = cTotal;
			samples.Add(cs);

			History.FreeSample ds = new History.FreeSample();
			ds.Timestamp = ts;
			ds.Drive = "D:";
			ds.FreeBytes = GiB(dFreeHistoryGiB[i]);
			ds.TotalBytes = dTotal;
			samples.Add(ds);
		}

		return samples;
	}

	private static List<History.SnapshotInfo> CreateDemoSnapshots()
	{
		List<History.SnapshotInfo> list = new List<History.SnapshotInfo>();
		DateTime now = DateTime.Now;

		History.SnapshotInfo s1 = new History.SnapshotInfo();
		s1.Path = @"C:\Sample\Reports\snapshots\sample-snapshot-latest.tsv";
		s1.Timestamp = now.AddDays(-1);
		s1.TotalBytes = GiB(252.2);
		s1.EntryCount = 15;
		list.Add(s1);

		History.SnapshotInfo s2 = new History.SnapshotInfo();
		s2.Path = @"C:\Sample\Reports\snapshots\sample-snapshot-mid.tsv";
		s2.Timestamp = now.AddDays(-14);
		s2.TotalBytes = GiB(233.6);
		s2.EntryCount = 14;
		list.Add(s2);

		History.SnapshotInfo s3 = new History.SnapshotInfo();
		s3.Path = @"C:\Sample\Reports\snapshots\sample-snapshot-old.tsv";
		s3.Timestamp = now.AddDays(-28);
		s3.TotalBytes = GiB(218.9);
		s3.EntryCount = 13;
		list.Add(s3);

		return list;
	}

	private static List<History.FolderChange> CreateDemoChanges()
	{
		List<History.FolderChange> changes = new List<History.FolderChange>();
		long nowFt = DateTime.UtcNow.ToFileTimeUtc();
		long dayFt = TimeSpan.FromDays(1).Ticks;

		changes.Add(MakeChange(@"C:\Sample\AppData\Docker\wsl", "WSL", GiB(34.6), GiB(28.4), nowFt - dayFt, "Grown"));
		changes.Add(MakeChange(@"C:\Sample\Users\Alex\Videos", "Folder", GiB(28.9), GiB(24.1), nowFt - dayFt * 3, "Grown"));
		changes.Add(MakeChange(@"D:\Sample\Code\log-indexer\target", "Rust", GiB(9.85), GiB(6.10), nowFt - dayFt, "Grown"));
		changes.Add(MakeChange(@"C:\Sample\Users\Alex\Downloads", "Folder", GiB(16.4), GiB(13.2), nowFt - dayFt, "Grown"));
		changes.Add(MakeChange(@"C:\Sample\AppData\Docker\DockerDesktopWSL", "Docker", GiB(18.2), GiB(15.0), nowFt - dayFt * 2, "Grown"));
		changes.Add(MakeChange(@"C:\Sample\Projects\marketing-site\.next", "Next.js", GiB(1.42), 0, nowFt - dayFt, "New"));
		changes.Add(MakeChange(@"C:\Sample\Projects\marketing-site\node_modules", "Node", GiB(2.84), GiB(2.40), nowFt - dayFt * 2, "Grown"));
		changes.Add(MakeChange(@"D:\Sample\Archive\OldExports", "Folder", 0, GiB(1.90), nowFt - dayFt * 14, "Removed"));

		return changes;
	}

	private static History.FolderChange MakeChange(string path, string kind, long currentBytes, long previousBytes, long modified, string status)
	{
		History.FolderChange fc = new History.FolderChange();
		fc.Path = path;
		fc.Kind = kind;
		fc.CurrentBytes = currentBytes;
		fc.PreviousBytes = previousBytes;
		fc.DeltaBytes = currentBytes - previousBytes;
		fc.Modified = modified;
		fc.Status = status;
		return fc;
	}

	private static Analysis CreateDemoExplorerAnalysis()
	{
		// Populate buckets directly so Demo Mode performs zero Win32 or filesystem access.
		Analysis analysis = new Analysis(@"C:\Sample\Projects", false, 100);
		analysis.ReparseSkipped = 4;
		analysis.AccessDenied = 1;
		analysis.CloudSkipped = 6;
		analysis.CloudLogicalBytes = MiB(420.0);
		analysis.CompressedCount = 128;
		analysis.SparseCount = 3;
		analysis.SharedAllocatedBytes = MiB(312.0);
		analysis.Repeated = 94;

		AddDemoFolderStats(analysis, @"C:\Sample\Projects\marketing-site", 18420, GiB(4.62), GiB(4.71), 42, 0, 2, 18, 0);
		AddDemoFolderStats(analysis, @"C:\Sample\Projects\data-notebook", 9240, GiB(2.51), GiB(2.58), 18, 0, 0, 12, 0);
		AddDemoFolderStats(analysis, @"C:\Sample\Projects\dashboard-core", 1412, GiB(1.18), GiB(1.20), 6, 0, 0, 4, 0);
		AddDemoFolderStats(analysis, @"C:\Sample\Projects\notes-archive", 214, MiB(486.0), MiB(490.0), 0, 0, 4, 16, 1);
		AddDemoFolderStats(analysis, Analysis.Direct, 12, MiB(14.5), MiB(14.6), 0, 0, 0, 0, 0);

		AddDemoTypeStats(analysis, ".js", 12450, GiB(2.14), GiB(2.21), 28);
		AddDemoTypeStats(analysis, ".pack", 14, GiB(1.12), GiB(1.12), 0);
		AddDemoTypeStats(analysis, ".whl", 64, MiB(940.0), MiB(942.0), 0);
		AddDemoTypeStats(analysis, ".mp4", 9, MiB(780.0), MiB(780.0), 0);
		AddDemoTypeStats(analysis, ".node", 38, MiB(612.0), MiB(614.0), 12);
		AddDemoTypeStats(analysis, ".ts", 6820, MiB(418.0), MiB(430.0), 14);
		AddDemoTypeStats(analysis, ".png", 914, MiB(295.0), MiB(298.0), 0);
		AddDemoTypeStats(analysis, ".zip", 18, MiB(240.0), MiB(240.0), 0);
		AddDemoTypeStats(analysis, ".pyc", 2104, MiB(148.0), MiB(152.0), 0);

		DateTime nowUtc = DateTime.UtcNow;
		AddDemoFile(analysis, @"C:\Sample\Projects\dashboard-core\.git\objects\pack\pack-sample01.pack", GiB(1.08), GiB(1.08), false, nowUtc.AddDays(-2));
		AddDemoFile(analysis, @"C:\Sample\Projects\marketing-site\.next\cache\webpack\client-production\0.pack", MiB(642.0), MiB(642.0), false, nowUtc.AddHours(-8));
		AddDemoFile(analysis, @"C:\Sample\Projects\data-notebook\.venv\Lib\site-packages\torch\lib\sample_runtime.dll", MiB(518.0), MiB(518.0), false, nowUtc.AddDays(-5));
		AddDemoFile(analysis, @"C:\Sample\Projects\notes-archive\demo-walkthrough.mp4", MiB(390.0), MiB(390.0), false, nowUtc.AddDays(-3));
		AddDemoFile(analysis, @"C:\Sample\Projects\marketing-site\node_modules\@next\swc-win32-x64-msvc\next-swc.win32-x64-msvc.node", MiB(128.0), MiB(128.0), true, nowUtc.AddDays(-2));
		AddDemoFile(analysis, @"C:\Sample\Projects\data-notebook\datasets\sample-metrics-archive.zip", MiB(112.0), MiB(112.0), false, nowUtc.AddDays(-9));

		return analysis;
	}

	private static void AddDemoFolderStats(
		Analysis analysis,
		string childPath,
		long files,
		long logical,
		long allocated,
		long shared,
		long unknown,
		long cloud,
		long compressed,
		long sparse)
	{
		Analysis.Bucket b = new Analysis.Bucket();
		b.Name = childPath;
		b.Files = files;
		b.Logical = logical;
		b.Allocated = allocated;
		b.Shared = shared;
		b.Unknown = unknown;
		b.CloudPlaceholders = cloud;
		b.CompressedFiles = compressed;
		b.SparseFiles = sparse;
		analysis.Children[childPath] = b;

		analysis.Total.Files += files;
		analysis.Total.Logical += logical;
		analysis.Total.Allocated += allocated;
		analysis.Total.Shared += shared;
		analysis.Total.Unknown += unknown;
		analysis.Total.CloudPlaceholders += cloud;
		analysis.Total.CompressedFiles += compressed;
		analysis.Total.SparseFiles += sparse;
	}

	private static void AddDemoTypeStats(Analysis analysis, string ext, long files, long logical, long allocated, long shared)
	{
		Analysis.Bucket b = new Analysis.Bucket();
		b.Name = ext;
		b.Files = files;
		b.Logical = logical;
		b.Allocated = allocated;
		b.Shared = shared;
		analysis.Types[ext] = b;
	}

	private static void AddDemoFile(Analysis analysis, string path, long logical, long allocated, bool shared, DateTime modifiedUtc)
	{
		Analysis.Bucket f = new Analysis.Bucket();
		f.Name = path;
		f.LastWriteTicks = modifiedUtc.Ticks;
		f.Add(logical, allocated, shared, false, false, false);
		analysis.Largest.Add(f);
		analysis.Recent.Add(f);
	}

	private static DuplicateReport CreateDemoDuplicates()
	{
		DuplicateReport report = new DuplicateReport();
		report.Root = @"D:\Sample\Media";
		report.FilesScanned = 4820;
		report.FilesSkipped = 14;
		report.CloudPlaceholdersSkipped = 3;

		DateTime nowUtc = DateTime.UtcNow;

		// Group 1: True duplicate video export (2 distinct copies)
		DuplicateGroup g1 = new DuplicateGroup();
		g1.HashHex = "a1b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3d4e5f60718293a4b5c6d7e8f90";
		g1.FileSize = GiB(1.45);
		g1.DistinctCopyCount = 2;
		g1.HardLinkPathCount = 0;
		g1.ReclaimableEstimate = GiB(1.45);
		g1.Entries.Add(MakeDupEntry(@"D:\Sample\Media\CameraImports\2025-11\product-launch-cut.mp4", g1.FileSize, false, "vol1:0001:a1", nowUtc.AddDays(-21)));
		g1.Entries.Add(MakeDupEntry(@"D:\Sample\Archive\ClientAssets\product-launch-cut-copy.mp4", g1.FileSize, false, "vol1:0001:a2", nowUtc.AddDays(-10)));
		report.Groups.Add(g1);

		// Group 2: True duplicate archive (3 distinct copies => 2x reclaimable)
		DuplicateGroup g2 = new DuplicateGroup();
		g2.HashHex = "b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3d4e5f60718293a4b5c6d7e8f9011";
		g2.FileSize = MiB(412.0);
		g2.DistinctCopyCount = 3;
		g2.HardLinkPathCount = 0;
		g2.ReclaimableEstimate = MiB(412.0) * 2;
		g2.Entries.Add(MakeDupEntry(@"D:\Sample\Archive\ClientAssets\brand-kit-v2.zip", g2.FileSize, false, "vol1:0002:b1", nowUtc.AddDays(-40)));
		g2.Entries.Add(MakeDupEntry(@"D:\Sample\Media\Backups\brand-kit-v2.zip", g2.FileSize, false, "vol1:0002:b2", nowUtc.AddDays(-35)));
		g2.Entries.Add(MakeDupEntry(@"C:\Sample\Users\Alex\Downloads\brand-kit-v2.zip", g2.FileSize, false, "vol0:0002:b3", nowUtc.AddDays(-18)));
		report.Groups.Add(g2);

		// Group 3: True duplicate installer (2 distinct copies)
		DuplicateGroup g3 = new DuplicateGroup();
		g3.HashHex = "c3d4e5f60718293a4b5c6d7e8f90a1b2c3d4e5f60718293a4b5c6d7e8f901122";
		g3.FileSize = MiB(88.5);
		g3.DistinctCopyCount = 2;
		g3.HardLinkPathCount = 0;
		g3.ReclaimableEstimate = MiB(88.5);
		g3.Entries.Add(MakeDupEntry(@"D:\Sample\Media\Installers\audio-editor-setup.exe", g3.FileSize, false, "vol1:0003:c1", nowUtc.AddDays(-62)));
		g3.Entries.Add(MakeDupEntry(@"C:\Sample\Users\Alex\Downloads\audio-editor-setup.exe", g3.FileSize, false, "vol0:0003:c2", nowUtc.AddDays(-58)));
		report.Groups.Add(g3);

		// Group 4: Hard-link-only group (2 paths pointing to ONE physical file => 0 B reclaimable!)
		DuplicateGroup g4 = new DuplicateGroup();
		g4.HashHex = string.Empty;
		g4.FileSize = MiB(256.0);
		g4.DistinctCopyCount = 1;
		g4.HardLinkPathCount = 1;
		g4.ReclaimableEstimate = 0;
		g4.Entries.Add(MakeDupEntry(@"D:\Sample\Media\SharedTextures\studio-backdrop.tif", g4.FileSize, true, "vol1:0004:shared", nowUtc.AddDays(-90)));
		g4.Entries.Add(MakeDupEntry(@"D:\Sample\Archive\ClientAssets\studio-backdrop.tif", g4.FileSize, true, "vol1:0004:shared", nowUtc.AddDays(-90)));
		report.Groups.Add(g4);

		report.HardLinkOnlyGroups = 1;
		long total = 0;
		for (int i = 0; i < report.Groups.Count; i++)
			total += report.Groups[i].ReclaimableEstimate;
		report.TotalReclaimableEstimate = total;

		return report;
	}

	private static DuplicateEntry MakeDupEntry(string path, long sizeBytes, bool isHardLink, string fileId, DateTime lastWriteUtc)
	{
		DuplicateEntry entry = new DuplicateEntry();
		entry.Path = path;
		entry.LogicalBytes = sizeBytes;
		entry.AllocatedBytes = sizeBytes;
		entry.IsHardLinkShared = isHardLink;
		entry.VolumeFileId = fileId;
		entry.LastWriteUtc = lastWriteUtc;
		return entry;
	}

	internal static string FormatAggregateSummary(IList<DriveMetric> drives)
	{
		if (drives == null || drives.Count == 0)
			return "No drives available";
		long total = 0;
		long free = 0;
		int readyCount = 0;
		for (int i = 0; i < drives.Count; i++)
		{
			if (drives[i] != null && drives[i].Ready)
			{
				total += drives[i].TotalBytes;
				free += drives[i].FreeBytes;
				readyCount++;
			}
		}
		if (total <= 0 || readyCount == 0)
			return "No ready drives";
		double pct = free * 100.0 / total;
		return string.Format(
			CultureInfo.InvariantCulture,
			"{0:F1}% free across {1} {2}",
			pct,
			readyCount,
			readyCount == 1 ? "drive" : "drives");
	}
}
