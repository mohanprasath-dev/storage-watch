using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal static class Rc2Tests
{
	private static void Check(bool result, string name)
	{
		if (!result) throw new Exception("RC2Test Failed: " + name);
		Console.WriteLine("PASS " + name);
	}

	internal static void Run(string tempDir)
	{
		Directory.CreateDirectory(tempDir);
		try
		{
			TestAggregateVsDriveSpecificWarnings();
			TestSchedulerCompatibility();
			TestDemoDataIsolation();
			TestCleanupAllowlistAndExplanations();
			TestHelpSynonymsGlossaryAndF1();
			TestOnboardingAndNavigationDefaults();
		}
		finally
		{
			try { Directory.Delete(tempDir, true); } catch { }
		}
	}

	private static void TestAggregateVsDriveSpecificWarnings()
	{
		long gib = 1073741824L;
		// One low drive (9.9% free) + one healthy drive (55.6% free) => aggregate 40.2% free, NOT low overall!
		List<DriveMetric> mixed = new List<DriveMetric>
		{
			new DriveMetric { Root = "C:", Ready = true, TotalBytes = 474 * gib, FreeBytes = (long)(46.8 * gib), UsedBytes = (long)(427.2 * gib), FreePercent = 9.9, UsedPercent = 90.1, LowSpace = true },
			new DriveMetric { Root = "D:", Ready = true, TotalBytes = 931 * gib, FreeBytes = 518 * gib, UsedBytes = 413 * gib, FreePercent = 55.6, UsedPercent = 44.4, LowSpace = false }
		};
		AggregateStorageSummary aggMixed = AppServices.ComputeAggregateSummary(mixed, 15);
		Check(!aggMixed.AggregateIsLow, "aggregate NOT flagged low when only 1 of 2 drives is low");
		Check(aggMixed.LowDriveCount == 1, "LowDriveCount reports exactly 1 drive");
		Check(aggMixed.AvailabilitySubtitle.IndexOf("1 needs attention", StringComparison.OrdinalIgnoreCase) >= 0, "aggregate subtitle notes 1 drive needs attention");
		Check(aggMixed.AvailabilitySubtitle.IndexOf("Low space", StringComparison.OrdinalIgnoreCase) < 0, "aggregate subtitle does not claim overall Low space");

		// Both drives healthy => no attention wording
		List<DriveMetric> healthy = new List<DriveMetric>
		{
			new DriveMetric { Root = "C:", Ready = true, TotalBytes = 500 * gib, FreeBytes = 250 * gib, UsedBytes = 250 * gib, FreePercent = 50.0, LowSpace = false },
			new DriveMetric { Root = "D:", Ready = true, TotalBytes = 500 * gib, FreeBytes = 300 * gib, UsedBytes = 200 * gib, FreePercent = 60.0, LowSpace = false }
		};
		AggregateStorageSummary aggHealthy = AppServices.ComputeAggregateSummary(healthy, 15);
		Check(!aggHealthy.AggregateIsLow && aggHealthy.LowDriveCount == 0, "healthy aggregate has zero low drives");
		Check(aggHealthy.AvailabilitySubtitle.IndexOf("attention", StringComparison.OrdinalIgnoreCase) < 0, "healthy subtitle omits attention warning");

		// Aggregate actually below threshold => flagged low
		List<DriveMetric> bothLow = new List<DriveMetric>
		{
			new DriveMetric { Root = "C:", Ready = true, TotalBytes = 500 * gib, FreeBytes = 40 * gib, UsedBytes = 460 * gib, FreePercent = 8.0, LowSpace = true },
			new DriveMetric { Root = "D:", Ready = true, TotalBytes = 500 * gib, FreeBytes = 50 * gib, UsedBytes = 450 * gib, FreePercent = 10.0, LowSpace = true }
		};
		AggregateStorageSummary aggLow = AppServices.ComputeAggregateSummary(bothLow, 15);
		Check(aggLow.AggregateIsLow && aggLow.LowDriveCount == 2, "aggregate flagged low when combined free < threshold");
		Check(aggLow.AvailabilitySubtitle.IndexOf("Low space", StringComparison.OrdinalIgnoreCase) >= 0, "low aggregate subtitle says Low space");

		// Single ready drive
		List<DriveMetric> singleLow = new List<DriveMetric>
		{
			new DriveMetric { Root = "C:", Ready = true, TotalBytes = 500 * gib, FreeBytes = 40 * gib, UsedBytes = 460 * gib, FreePercent = 8.0, LowSpace = true }
		};
		AggregateStorageSummary aggSingle = AppServices.ComputeAggregateSummary(singleLow, 15);
		Check(aggSingle.AggregateIsLow && aggSingle.AvailabilitySubtitle.IndexOf("Needs attention", StringComparison.OrdinalIgnoreCase) >= 0, "single low drive flags needs attention");
	}

	private static void TestSchedulerCompatibility()
	{
		string sidName = "StorageWatch-S-1-5-21-TEST";
		string exePath = @"C:\Apps\StorageWatch\StorageWatch.exe";

		ScheduledTaskRecord unrelated = new ScheduledTaskRecord { TaskName = "StorageSense", ExecutePath = @"C:\Windows\System32\svchost.exe", Arguments = "", Enabled = true };
		ScheduledTaskRecord legacy = new ScheduledTaskRecord { TaskName = "Storage Watch - C and D", ExecutePath = exePath, Arguments = "/check", Enabled = true, DailyTime = new TimeSpan(10, 0, 0) };
		ScheduledTaskRecord sidTask = new ScheduledTaskRecord { TaskName = sidName, ExecutePath = exePath, Arguments = "/check", Enabled = true, DailyTime = new TimeSpan(10, 0, 0) };
		ScheduledTaskRecord disabledLegacy = new ScheduledTaskRecord { TaskName = "Storage Watch - C and D", ExecutePath = exePath, Arguments = "/check", Enabled = false, DailyTime = new TimeSpan(9, 30, 0) };

		// Ownership checks
		Check(!SchedulerService.IsOwnedStorageWatchTask(unrelated, "StorageWatch.exe"), "unrelated task ignored");
		Check(SchedulerService.IsOwnedStorageWatchTask(legacy, "StorageWatch.exe"), "legacy task recognized as owned");
		Check(!SchedulerService.IsOwnedStorageWatchTask(new ScheduledTaskRecord { TaskName = "Other", ExecutePath = exePath, Arguments = "/help" }, "StorageWatch.exe"), "task without /check not owned");

		// 1. Fresh install
		TaskPlan pFresh = SchedulerService.PlanEnable(new List<ScheduledTaskRecord> { unrelated }, sidName, exePath, new TimeSpan(10, 0, 0));
		Check(pFresh.ActionKind == TaskActionKind.CreateNew && pFresh.TargetTaskName == sidName, "fresh install creates SID task");

		// 2. Existing legacy task reused (NO duplicate!)
		TaskPlan pLegacy = SchedulerService.PlanEnable(new List<ScheduledTaskRecord> { unrelated, legacy }, sidName, @"D:\NewLocation\StorageWatch.exe", null);
		Check(pLegacy.ActionKind == TaskActionKind.ReuseExisting && pLegacy.TargetTaskName == legacy.TaskName && !pLegacy.DuplicateDetected, "existing legacy task reused without duplicate");
		Check(pLegacy.PreservedTime.HasValue && pLegacy.PreservedTime.Value.Hours == 10, "legacy task trigger time preserved");

		// 3. Repeated identical setup => NoChange
		TaskPlan pSame = SchedulerService.PlanEnable(new List<ScheduledTaskRecord> { legacy }, sidName, exePath, new TimeSpan(10, 0, 0));
		Check(pSame.ActionKind == TaskActionKind.NoChange, "identical setup produces NoChange");

		// 4. Both legacy and SID present => ReportDuplicate
		TaskPlan pDup = SchedulerService.PlanEnable(new List<ScheduledTaskRecord> { legacy, sidTask }, sidName, exePath, new TimeSpan(10, 0, 0));
		Check(pDup.ActionKind == TaskActionKind.ReportDuplicate && pDup.DuplicateDetected, "duplicate tasks detected and third blocked");

		// 5. Disabled legacy task preserved on path-only update
		TaskPlan pDisabled = SchedulerService.PlanEnable(new List<ScheduledTaskRecord> { disabledLegacy }, sidName, @"D:\Moved\StorageWatch.exe", null);
		Check(pDisabled.ActionKind == TaskActionKind.ReuseExisting && pDisabled.PreservedTime.Value.Hours == 9 && pDisabled.PreservedTime.Value.Minutes == 30, "disabled legacy task preserves schedule on path update");

		// 6. Disable matches owned task, never unrelated
		TaskPlan pDis = SchedulerService.PlanDisable(new List<ScheduledTaskRecord> { unrelated, legacy }, sidName);
		Check(pDis.ActionKind == TaskActionKind.DisableExisting && pDis.MatchedTasks.Count == 1 && pDis.MatchedTasks[0].TaskName == legacy.TaskName, "disable targets legacy task only");

		// 7. Disable with nothing found
		TaskPlan pNone = SchedulerService.PlanDisable(new List<ScheduledTaskRecord> { unrelated }, sidName);
		Check(pNone.ActionKind == TaskActionKind.NoneFound, "disable reports NoneFound when no owned tasks");
	}

	private static void TestDemoDataIsolation()
	{
		DemoEnvironment demo = DemoDataProvider.Create();
		Check(demo != null && demo.Drives.Count == 2, "demo env provides 2 sample drives");
		Check(demo.Drives.Count(d => d.LowSpace) == 1, "demo env demonstrates single-drive low space");
		Check(demo.Report != null && demo.Report.Rows.Count >= 10, "demo env populates realistic folder rows");
		Check(demo.Report.Rows.All(r => r.Path.StartsWith(@"C:\Sample\", StringComparison.OrdinalIgnoreCase) || r.Path.StartsWith(@"D:\Sample\", StringComparison.OrdinalIgnoreCase)), "all demo paths isolated under Sample namespace");
		Check(demo.Duplicates != null && demo.Duplicates.HardLinkOnlyGroups >= 1, "demo duplicates include hard-link-only group");
		Check(demo.FreeSamples != null && demo.FreeSamples.Count >= 10, "demo history includes trend samples");
		Check(demo.Snapshots != null && demo.Snapshots.Count >= 2, "demo snapshots present for comparison");
	}

	private static void TestCleanupAllowlistAndExplanations()
	{
		string err;
		Check(!AppServices.ValidateAllowedProjectRoot(@"C:\", out err), "reject drive root as allowed project folder");
		Check(!AppServices.ValidateAllowedProjectRoot(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), out err), "reject entire UserProfile as allowed project folder");
		Check(!AppServices.ValidateAllowedProjectRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows), out err), "reject Windows directory as allowed project folder");
		Check(!AppServices.ValidateAllowedProjectRoot(@"\\server\share\projects", out err), "reject network share as allowed project folder");

		// Ineligibility explanations must always be non-empty and specific
		ReportFolderRow appManaged = new ReportFolderRow { Path = @"C:\Demo\Docker\wsl", Kind = "Review", Artifact = new ArtifactInfo { Classification = ArtifactClass.ApplicationManaged } };
		Check(AppServices.ExplainCleanupIneligibility(appManaged, new string[0]).IndexOf("manages its own storage", StringComparison.OrdinalIgnoreCase) >= 0, "explains application-managed storage clearly");

		ReportFolderRow prot = new ReportFolderRow { Path = @"C:\Demo\project\.git", Kind = "Folder", Artifact = new ArtifactInfo { Classification = ArtifactClass.Protected } };
		Check(AppServices.ExplainCleanupIneligibility(prot, new string[0]).IndexOf("protected", StringComparison.OrdinalIgnoreCase) >= 0, "explains protected location clearly");

		ReportFolderRow noRoots = new ReportFolderRow { Path = @"C:\Projects\app\node_modules", Kind = "Node", Artifact = new ArtifactInfo { Classification = ArtifactClass.Regenerable } };
		Check(AppServices.ExplainCleanupIneligibility(noRoots, new string[0]).IndexOf("No allowed project folders", StringComparison.OrdinalIgnoreCase) >= 0, "explains missing allowlist clearly");
	}

	private static void TestHelpSynonymsGlossaryAndF1()
	{
		Check(HelpContent.Search("disk full").Count >= 1, "help search recognizes 'disk full'");
		Check(HelpContent.Search("remove junk").Count >= 1, "help search recognizes 'remove junk'");
		Check(HelpContent.Search("free space").Count >= 1, "help search recognizes 'free space'");
		Check(HelpContent.Search("slow scan").Count >= 1, "help search recognizes 'slow scan'");
		Check(HelpContent.Search("turn off notifications").Count >= 1, "help search recognizes 'turn off notifications'");

		List<GlossaryTerm> glossary = HelpContent.GetGlossary();
		Check(glossary.Count >= 12, "measurement glossary defines all 12 storage terms");

		Check(!string.IsNullOrEmpty(HelpContent.GetTopicIdForPage("Explorer")), "F1 resolves contextual topic for Explorer");
		Check(!string.IsNullOrEmpty(HelpContent.GetTopicIdForPage("Cleanup")), "F1 resolves contextual topic for Cleanup");
		Check(!string.IsNullOrEmpty(HelpContent.GetTopicIdForPage("Duplicates")), "F1 resolves contextual topic for Duplicates");
	}

	private static void TestOnboardingAndNavigationDefaults()
	{
		Settings fresh = new Settings();
		Check(fresh.SidebarExpanded, "sidebar defaults to expanded for first-time user discoverability");
		Check(NavigationRail.DefaultItems.All(i => !string.IsNullOrEmpty(i.Group) && !string.IsNullOrEmpty(i.TooltipHint)), "every nav item has group header and plain-language tooltip");
		Check(TutorialCatalog.FindById("first-scan") != null, "legacy tutorial alias first-scan resolves");
		Check(TutorialCatalog.FindById("disk-measurements") != null, "legacy tutorial alias disk-measurements resolves");
	}
}
