using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

internal static class Rc3Tests
{
	private static void Check(bool result, string name)
	{
		if (!result) throw new Exception("RC3Test Failed: " + name);
		Console.WriteLine("PASS " + name);
	}

	internal static void Run(string tempDir)
	{
		Directory.CreateDirectory(tempDir);
		try
		{
			TestSampleModeBoundaryIsolation(tempDir);
			TestHelpSearchAll13Questions();
			TestTutorialAndOnboardingDefaults();
			TestHistoryHardening(tempDir);
			TestDevIntelAndPolicyHardening(tempDir);
			TestVersionConsistency();
		}
		finally
		{
			AppExecutionContext.ExitSampleMode();
			AppExecutionContext.ResetCounters();
			try { Directory.Delete(tempDir, true); } catch { }
		}
	}

	private static void TestSampleModeBoundaryIsolation(string tempDir)
	{
		AppExecutionContext.ResetCounters();
		int g0 = AppExecutionContext.Generation;
		int g1 = AppExecutionContext.EnterSampleMode();
		Check(AppExecutionContext.IsSampleMode && !AppExecutionContext.IsProductionWriteAllowed, "Sample mode blocks production writes");
		Check(g1 > g0, "Entering sample mode increments generation");

		bool threwMon = false;
		try { AppServices.SaveMonitoredDrives(new string[] { "C:" }); }
		catch (InvalidOperationException) { threwMon = true; }
		Check(threwMon, "SaveMonitoredDrives blocked in sample mode");

		bool threwRoots = false;
		try { AppServices.SaveCleanupRoots(new string[] { tempDir }); }
		catch (InvalidOperationException) { threwRoots = true; }
		Check(threwRoots, "SaveCleanupRoots blocked in sample mode");

		bool threwScan = false;
		try { AppServices.RunDiskScan(new Settings(), System.Threading.CancellationToken.None, null); }
		catch (InvalidOperationException) { threwScan = true; }
		Check(threwScan, "RunDiskScan blocked in sample mode");

		bool threwRecycle = false;
		try { AppServices.RecycleDirectory(tempDir); }
		catch (InvalidOperationException) { threwRecycle = true; }
		Check(threwRecycle, "RecycleDirectory blocked in sample mode");

		string schedMsg;
		bool schedOk = SchedulerService.Apply(true, 10, out schedMsg);
		Check(!schedOk && schedMsg.IndexOf("sample data mode", StringComparison.OrdinalIgnoreCase) >= 0, "SchedulerService.Apply(enable) blocked in sample mode");

		bool schedOk2 = SchedulerService.Apply(false, (int?)null, out schedMsg);
		Check(!schedOk2 && schedMsg.IndexOf("sample data mode", StringComparison.OrdinalIgnoreCase) >= 0, "SchedulerService.Apply(disable) blocked in sample mode");

		int blocksBefore = AppExecutionContext.BlockedOperationCount;
		AppServices.RecordLegacyStatus(new List<DriveMetric>());
		AppServices.OpenDataFolder();
		AppServices.RevealInExplorer(tempDir);
		Check(AppExecutionContext.BlockedOperationCount >= blocksBefore + 3, "RecordLegacyStatus, OpenDataFolder, and RevealInExplorer blocked in sample mode");

		int g2 = AppExecutionContext.ExitSampleMode();
		Check(!AppExecutionContext.IsSampleMode && AppExecutionContext.IsProductionWriteAllowed && g2 > g1, "ExitSampleMode restores normal mode and increments generation");

		// Repeated transitions
		int g3 = AppExecutionContext.EnterSampleMode();
		int g4 = AppExecutionContext.ExitSampleMode();
		Check(g4 > g3 && !AppExecutionContext.IsSampleMode, "Repeated sample/normal transitions stay consistent");
	}

	private static void TestHelpSearchAll13Questions()
	{
		string[] queries = new string[]
		{
			"Why is my disk full?",
			"How do I free up space?",
			"What is taking up space?",
			"Which files are safe to review?",
			"Why is my C drive full?",
			"How do I find large folders?",
			"How do I find duplicate files?",
			"Why did my free space decrease?",
			"How do I stop monitoring?",
			"How do I change the scan time?",
			"Where are my reports?",
			"Can I undo cleanup?",
			"Will my files be deleted automatically?"
		};
		for (int i = 0; i < queries.Length; i++)
		{
			List<HelpArticle> hits = HelpContent.Search(queries[i]);
			Check(hits.Count >= 1, "Help search finds result for: " + queries[i]);
		}
		Check(HelpContent.Search("xyzzynonexistent").Count == 0, "Help search returns 0 for unmatched query");
		Check(HelpContent.GetGlossary().Count >= 13, "Glossary includes 13+ terms including GiB");
		Check(HelpContent.GetGlossary().Any(g => g.Key == "gib" || g.Term.IndexOf("GiB", StringComparison.OrdinalIgnoreCase) >= 0), "Glossary explains GiB vs GB");
	}

	private static void TestTutorialAndOnboardingDefaults()
	{
		Settings fresh = new Settings();
		Check(!fresh.ScheduledMonitoringEnabled, "Fresh Settings defaults ScheduledMonitoringEnabled to false (opt-in)");

		TutorialDefinition alerts = TutorialCatalog.FindById("alerts");
		Check(alerts != null && alerts.Steps.Count > 0 && alerts.Steps[0].TargetKey == "settings.monitoring", "alerts tour spotlights settings.monitoring (not appearance)");

		TutorialDefinition main = TutorialCatalog.GetMainTour();
		TutorialStep devDups = main.Steps.FirstOrDefault(s => s.TargetKey == "nav.duplicates");
		Check(devDups != null && devDups.TargetPage == "Duplicates", "step-dev-dups aligns TargetPage Duplicates with nav.duplicates");
	}

	private static void TestHistoryHardening(string tempDir)
	{
		// 1. Snapshot TotalBytes sums Drive rows instead of double-counting nested Folder rows
		string snapDir = Path.Combine(tempDir, "snaps");
		Directory.CreateDirectory(snapDir);
		string snapFile = Path.Combine(snapDir, "20261201-120000.tsv");
		long gib = 1073741824L;
		File.WriteAllText(snapFile,
			"Drive\t" + (100 * gib) + "\t0\tC:\\\n" +
			"Drive\t" + (200 * gib) + "\t0\tD:\\\n" +
			"Folder\t" + (100 * gib) + "\t0\tC:\\Users\n" +
			"Folder\t" + (80 * gib) + "\t0\tC:\\Users\\Demo\n",
			new UTF8Encoding(false));
		List<History.SnapshotInfo> snaps = History.ListSnapshots(snapDir);
		Check(snaps.Count == 1 && snaps[0].TotalBytes == 300 * gib, "ListSnapshots sums Drive rows without double-counting nested folders");

		// 2. Time-gated sudden drop: 6 GiB over 90 days must NOT fire sudden drop
		DateTime now = DateTime.UtcNow;
		List<History.FreeSample> slowDrop = new List<History.FreeSample>
		{
			new History.FreeSample { Drive = "C:", Timestamp = now.AddDays(-90), FreeBytes = 100 * gib, TotalBytes = 500 * gib },
			new History.FreeSample { Drive = "C:", Timestamp = now, FreeBytes = 94 * gib, TotalBytes = 500 * gib }
		};
		History.TrendResult slowRes = History.AnalyzeTrend("C:", slowDrop, 5.0);
		Check(!slowRes.SuddenDropDetected, "6 GiB drop over 90 days does not trigger sudden-drop alert");

		// 3. 6 GiB drop over 2 days MUST fire sudden drop
		List<History.FreeSample> fastDrop = new List<History.FreeSample>
		{
			new History.FreeSample { Drive = "C:", Timestamp = now.AddDays(-2), FreeBytes = 100 * gib, TotalBytes = 500 * gib },
			new History.FreeSample { Drive = "C:", Timestamp = now, FreeBytes = 94 * gib, TotalBytes = 500 * gib }
		};
		History.TrendResult fastRes = History.AnalyzeTrend("C:", fastDrop, 5.0);
		Check(fastRes.SuddenDropDetected, "6 GiB drop over 2 days triggers sudden-drop alert");

		// 4. Require >= 3 distinct calendar days (2 on day 1 + 1 on day 4 = only 2 distinct days -> insufficient)
		List<History.FreeSample> twoDays = new List<History.FreeSample>
		{
			new History.FreeSample { Drive = "C:", Timestamp = now.Date.AddDays(-3).AddHours(9), FreeBytes = 100 * gib, TotalBytes = 500 * gib },
			new History.FreeSample { Drive = "C:", Timestamp = now.Date.AddDays(-3).AddHours(10), FreeBytes = 99 * gib, TotalBytes = 500 * gib },
			new History.FreeSample { Drive = "C:", Timestamp = now.Date.AddHours(9), FreeBytes = 95 * gib, TotalBytes = 500 * gib }
		};
		Check(!History.AnalyzeTrend("C:", twoDays, 5.0).SufficientData, "Forecast requires >= 3 distinct calendar days");
	}

	private static void TestDevIntelAndPolicyHardening(string tempDir)
	{
		// Policy.Local rejects ".." segment and Policy.Eligible handles null roots without throwing
		Check(!Policy.Local(Path.Combine(tempDir, "..", "escape")), "Policy.Local rejects .. segment");
		Check(!Policy.Eligible(Path.Combine(tempDir, "node_modules"), "Node", null), "Policy.Eligible handles null roots safely");

		// DevIntel marks unsupported cleanup kinds as AutoCleanupEligible = false
		string pyCache = Path.Combine(tempDir, "__pycache__");
		Directory.CreateDirectory(pyCache);
		ArtifactInfo pyInfo = DevIntel.Classify(pyCache, "__pycache__", tempDir);
		Check(!pyInfo.AutoCleanupEligible, "DevIntel __pycache__ aligned with Policy.Eligible (AutoCleanupEligible=false)");

		// DevIntel downgrades node_modules directly containing a .sqlite file to Protected
		string projDir = Path.Combine(tempDir, "proj-with-db");
		string nmDir = Path.Combine(projDir, "node_modules");
		Directory.CreateDirectory(nmDir);
		File.WriteAllText(Path.Combine(projDir, "package.json"), "{}");
		File.WriteAllText(Path.Combine(nmDir, "local.sqlite"), "db");
		ArtifactInfo nmInfo = DevIntel.Classify(nmDir, "node_modules", projDir);
		Check(nmInfo.Classification == ArtifactClass.Protected && !nmInfo.AutoCleanupEligible, "DevIntel protects folder directly containing .sqlite file");
	}

	private static void TestVersionConsistency()
	{
		Check(AppServices.AppDisplayVersion == "3.0.0-rc.3", "AppServices.AppDisplayVersion reports 3.0.0-rc.3");
		Check(HelpContent.GetDisplayVersion() == "3.0.0-rc.3", "HelpContent.GetDisplayVersion reports 3.0.0-rc.3");

		// Defense-in-depth checks from Wave 4 review
		string neg = AppServices.FormatSignedBytes(long.MinValue);
		Check(neg.StartsWith("-"), "AppServices.FormatSignedBytes handles long.MinValue safely");

		AppExecutionContext.EnterSampleMode();
		try
		{
			ScheduledTaskStatus status = SchedulerService.GetLiveStatus();
			Check(status != null && !status.QuerySucceeded && !string.IsNullOrEmpty(status.Summary) &&
				status.Summary.IndexOf("sample", StringComparison.OrdinalIgnoreCase) >= 0,
				"SchedulerService.GetLiveStatus blocked in Sample Mode");
		}
		finally
		{
			AppExecutionContext.ExitSampleMode();
		}
	}
}
