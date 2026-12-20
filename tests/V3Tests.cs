using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;

internal static class V3Tests
{
	private static void Check(bool result, string name)
	{
		if (!result) throw new Exception("V3Test Failed: " + name);
		Console.WriteLine("PASS " + name);
	}

	internal static void Run(string tempDir)
	{
		Directory.CreateDirectory(tempDir);
		try
		{
			TestDesignTokensAndContrast();
			TestThemeModeSwitching();
			TestSettingsV3PersistenceAndMigration(tempDir);
			TestHelpContentAndSearch();
			TestTutorialCatalogAndSafety();
			TestIconLibraryAndBrandAssets();
			TestFormattingHelpers();
		}
		finally
		{
			try { Directory.Delete(tempDir, true); } catch { }
		}
	}

	private static void TestDesignTokensAndContrast()
	{
		// Pastel card ink vs all four signature brand cards (WCAG AAA >= 7:1)
		Check(DesignTokens.ContrastRatio(DesignTokens.CarbonBlackHex, DesignTokens.PowderBlueHex) >= 7.0, "contrast carbon on Powder Blue");
		Check(DesignTokens.ContrastRatio(DesignTokens.CarbonBlackHex, DesignTokens.SoftSageHex) >= 7.0, "contrast carbon on Soft Sage");
		Check(DesignTokens.ContrastRatio(DesignTokens.CarbonBlackHex, DesignTokens.ButterYellowHex) >= 7.0, "contrast carbon on Butter Yellow");
		Check(DesignTokens.ContrastRatio(DesignTokens.CarbonBlackHex, DesignTokens.MistLavenderHex) >= 7.0, "contrast carbon on Mist Lavender");

		// Dark theme text contrast (WCAG AA >= 4.5:1)
		Check(DesignTokens.ContrastRatio("#F5F5F3", "#191A1D") >= 4.5, "dark primary text vs bg");
		Check(DesignTokens.ContrastRatio("#B6B7BC", "#222326") >= 4.5, "dark secondary text vs surface");
		Check(DesignTokens.ContrastRatio("#999BA2", "#2B2C30") >= 4.5, "dark muted text vs elevated surface");
		Check(DesignTokens.ContrastRatio("#17181A", "#F8F6EE") >= 7.0, "dark primary button ink vs bg");

		// Light theme text contrast (WCAG AA >= 4.5:1)
		Check(DesignTokens.ContrastRatio("#191A1D", "#F7F8F6") >= 4.5, "light primary text vs bg");
		Check(DesignTokens.ContrastRatio("#51545A", "#FFFFFF") >= 4.5, "light secondary text vs surface");
		Check(DesignTokens.ContrastRatio("#686C73", "#EFF1EE") >= 4.5, "light muted text vs sidebar");
		Check(DesignTokens.ContrastRatio("#FFFFFF", "#191A1D") >= 7.0, "light primary button ink vs bg");

		// Semantic status tokens
		Check(DesignTokens.ContrastRatio("#A8DAB3", "#222326") >= 4.5, "dark success contrast");
		Check(DesignTokens.ContrastRatio("#FFE18B", "#222326") >= 4.5, "dark warning contrast");
		Check(DesignTokens.ContrastRatio("#FF9C9C", "#222326") >= 4.5, "dark critical contrast");
		Check(DesignTokens.ContrastRatio("#276640", "#FFFFFF") >= 4.5, "light success contrast");
		Check(DesignTokens.ContrastRatio("#805500", "#FFFFFF") >= 4.5, "light warning contrast");
		Check(DesignTokens.ContrastRatio("#B42324", "#FFFFFF") >= 4.5, "light critical contrast");

		// ResourceDictionary population
		ResourceDictionary darkDict = new ResourceDictionary();
		DesignTokens.ApplyToDictionary(darkDict, true);
		Check(darkDict.Contains("BgBrush") && darkDict.Contains("PrimaryBtnBgBrush") && darkDict.Contains("BrandPowderBlueBrush"), "dark resource dictionary keys present");

		ResourceDictionary lightDict = new ResourceDictionary();
		DesignTokens.ApplyToDictionary(lightDict, false);
		Check(lightDict.Contains("BgBrush") && lightDict.Contains("PrimaryBtnBgBrush") && lightDict.Contains("NavActiveBgBrush"), "light resource dictionary keys present");
	}

	private static void TestThemeModeSwitching()
	{
		Check(DesignTokens.NormalizeMode("light") == "Light", "normalize light mode");
		Check(DesignTokens.NormalizeMode("DARK") == "Dark", "normalize dark mode");
		Check(DesignTokens.NormalizeMode("unknown") == "System", "normalize unknown mode to System");
		Check(DesignTokens.ResolveIsDark("Dark"), "resolve Dark mode true");
		Check(!DesignTokens.ResolveIsDark("Light"), "resolve Light mode false");

		DesignTokens.ReducedMotion = true;
		Check(DesignTokens.EffectiveDuration(250) == TimeSpan.Zero, "reduced motion zeroes duration");
		DesignTokens.ReducedMotion = false;
	}

	private static void TestSettingsV3PersistenceAndMigration(string tempDir)
	{
		// Simulate legacy v2 settings.ini with DarkMode=true and no ThemeMode/OnboardingCompleted
		string legacyPath = Path.Combine(tempDir, "legacy-settings.ini");
		File.WriteAllText(legacyPath,
			"LowSpacePercent=20" + Environment.NewLine +
			"DarkMode=true" + Environment.NewLine +
			"ScanIntervalDays=14" + Environment.NewLine +
			"EnableTrayIcon=true" + Environment.NewLine,
			new UTF8Encoding(false));

		Settings loadedLegacy = Settings.Load(legacyPath);
		Check(loadedLegacy.LowSpacePercent == 20, "v2 LowSpacePercent preserved");
		Check(loadedLegacy.ScanIntervalDays == 14, "v2 ScanIntervalDays preserved");
		Check(loadedLegacy.EnableTrayIcon, "v2 EnableTrayIcon preserved");
		Check(loadedLegacy.ThemeMode == "Dark", "v2 DarkMode migrates to ThemeMode=Dark");
		Check(!loadedLegacy.OnboardingCompleted, "v2 config leaves OnboardingCompleted false until upgrade flow marks it");

		// Round-trip v3 fields
		string v3Path = Path.Combine(tempDir, "v3-settings.ini");
		Settings s = new Settings();
		s.ThemeMode = "Light";
		s.SidebarExpanded = true;
		s.OnboardingCompleted = true;
		s.OnboardingVersion = 3;
		s.TourCompleted = true;
		s.UpgradeWelcomeDismissed = true;
		s.ReducedMotion = true;
		s.DefaultPage = "Analytics";
		s.MinimizeToTray = true;
		s.SelectedDrive = @"C:\";
		s.ScheduledMonitoringEnabled = false;
		s.PreferredNotificationHour = 19;
		s.MarkTutorialCompleted("first-scan");
		s.MarkTutorialCompleted("safe-cleanup");
		s.MarkTutorialCompleted("first-scan"); // duplicate ignored
		s.Save(v3Path);

		Settings r = Settings.Load(v3Path);
		Check(r.ThemeMode == "Light", "v3 ThemeMode round-trip");
		Check(!r.DarkMode, "v3 Light syncs DarkMode false");
		Check(r.SidebarExpanded, "v3 SidebarExpanded round-trip");
		Check(r.OnboardingCompleted, "v3 OnboardingCompleted round-trip");
		Check(r.OnboardingVersion == 3, "v3 OnboardingVersion round-trip");
		Check(r.TourCompleted, "v3 TourCompleted round-trip");
		Check(r.UpgradeWelcomeDismissed, "v3 UpgradeWelcomeDismissed round-trip");
		Check(r.ReducedMotion, "v3 ReducedMotion round-trip");
		Check(r.DefaultPage == "Analytics", "v3 DefaultPage round-trip");
		Check(r.MinimizeToTray, "v3 MinimizeToTray round-trip");
		Check(r.SelectedDrive == "C:", "v3 SelectedDrive normalized");
		Check(!r.ScheduledMonitoringEnabled, "v3 ScheduledMonitoringEnabled round-trip");
		Check(r.PreferredNotificationHour == 19, "v3 PreferredNotificationHour round-trip");
		Check(r.CompletedTutorials.Count == 2 && r.HasCompletedTutorial("safe-cleanup"), "v3 tutorials deduplicated and round-tripped");
	}

	private static void TestHelpContentAndSearch()
	{
		List<HelpArticle> articles = HelpContent.GetArticles();
		Check(articles.Count >= 20, "help center includes at least 20 offline articles");
		Check(HelpContent.Search("node_modules").Count >= 1, "help search matches node_modules");
		Check(HelpContent.Search("Docker").Count >= 1, "help search matches Docker");
		Check(HelpContent.Search("hard link").Count >= 1, "help search matches hard links");
		Check(HelpContent.Search("xyzzynonexistent").Count == 0, "help search returns empty for unmatched query");
		Check(HelpContent.GetShortcuts().Count >= 8, "keyboard shortcuts catalog populated");
		Check(HelpContent.GetThirdPartyNotices().Count >= 2, "third-party notices include Geist and Lucide");
		Check(HelpContent.GetPrivacyPoints().Count == 4, "privacy points count is 4");
	}

	private static void TestTutorialCatalogAndSafety()
	{
		TutorialDefinition main = TutorialCatalog.GetMainTour();
		Check(main != null && main.Steps.Count == 10, "main guided tour has 10 steps");
		Check(TutorialCatalog.GetContextualTours().Count == 8, "8 contextual replayable tours present");
		Check(TutorialCatalog.FindById("safe-cleanup") != null, "FindById resolves contextual tour");

		bool hasSimCleanup = false;
		for (int i = 0; i < main.Steps.Count; i++)
		{
			if (main.Steps[i].ActionKind == "SimulatedCleanup")
				hasSimCleanup = true;
		}
		Check(hasSimCleanup, "cleanup tutorial step uses isolated SimulatedCleanup action");
	}

	private static void TestIconLibraryAndBrandAssets()
	{
		Check(IconLibrary.Count >= 55, "IconLibrary contains bundled Lucide icons");
		string[] required = new string[]
		{
			"layout-grid", "folder", "line-chart", "copy", "code-2", "sparkles",
			"history", "settings", "help-circle", "hard-drive", "database",
			"layers", "trending-up", "search", "bell", "refresh-cw", "shield-check",
			"trash-2", "sun", "moon", "monitor"
		};
		for (int i = 0; i < required.Length; i++)
			Check(IconLibrary.HasIcon(required[i]), "icon present: " + required[i]);
	}

	private static void TestFormattingHelpers()
	{
		Check(AppServices.FormatSignedBytes(0) == "0 B", "FormatSignedBytes zero");
		Check(AppServices.FormatSignedBytes(1024).StartsWith("+"), "FormatSignedBytes positive");
		Check(AppServices.FormatSignedBytes(-1024).StartsWith("-"), "FormatSignedBytes negative");
		Check(AppServices.FormatRelativeTime(null) == "Not scanned yet", "FormatRelativeTime null");
		Check(AppServices.FormatRelativeTime(DateTime.UtcNow.AddSeconds(-10)) == "Last scanned just now", "FormatRelativeTime just now");
		Check(Inspector.Quote("-SUM(A1)").StartsWith("\"'"), "CSV neutralizes leading minus");
	}
}
