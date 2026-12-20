using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Renders privacy-safe synthetic screenshots of every major Storage Watch v3.0 screen
// in both Carbon Dark and Porcelain Light themes using actual WPF layout & rendering.
internal static class VisualQARunner
{
	[STAThread]
	internal static void Main(string[] args)
	{
		string outDir = args != null && args.Length > 0 ? args[0] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qa-screenshots");
		Directory.CreateDirectory(outDir);

		Application app = new Application();
		BrandFonts.EnsureInitialized();
		DesignTokens.Initialize("Dark", true);
		ControlStyles.Register(app.Resources);

		Console.WriteLine("Geist loaded: " + BrandFonts.IsGeistLoaded + " | Geist Mono loaded: " + BrandFonts.IsGeistMonoLoaded + " | Dir: " + BrandFonts.FontsDirectory);

		Settings settings = BuildSyntheticSettings();
		List<DriveMetric> drives = BuildSyntheticDrives();
		ReportDataset report = BuildSyntheticReport();
		Analysis analysis = BuildSyntheticAnalysis();
		DuplicateReport dupReport = BuildSyntheticDuplicates();
		List<History.SnapshotInfo> snapshots = BuildSyntheticSnapshots();
		List<History.FolderChange> changes = BuildSyntheticChanges();

		// 1. Dark & Light Dashboard (collapsed nav)
		RenderShellPage(outDir, "01-dashboard-dark.png", 1440, 900, true, false, "Overview", settings, drives, report, analysis, dupReport, snapshots, changes, false);
		RenderShellPage(outDir, "02-dashboard-light.png", 1440, 900, false, false, "Overview", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 2. Expanded navigation (dark & light)
		RenderShellPage(outDir, "03-dashboard-expanded-dark.png", 1440, 900, true, true, "Overview", settings, drives, report, analysis, dupReport, snapshots, changes, false);
		RenderShellPage(outDir, "04-dashboard-1280x720-light.png", 1280, 720, false, false, "Overview", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 3. Storage Explorer + Treemap (dark & light)
		RenderShellPage(outDir, "05-explorer-dark.png", 1440, 900, true, false, "Explorer", settings, drives, report, analysis, dupReport, snapshots, changes, false);
		RenderShellPage(outDir, "06-explorer-light.png", 1440, 900, false, false, "Explorer", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 4. Analytics (dark & light) with clearly labeled demo chart
		RenderShellPage(outDir, "07-analytics-dark.png", 1440, 900, true, false, "Analytics", settings, drives, report, analysis, dupReport, snapshots, changes, false);
		RenderShellPage(outDir, "08-analytics-light.png", 1440, 900, false, false, "Analytics", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 5. History comparison
		RenderShellPage(outDir, "09-history-dark.png", 1440, 900, true, false, "History", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 6. Developer Storage
		RenderShellPage(outDir, "10-developer-dark.png", 1440, 900, true, false, "Developer", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 7. Duplicate Finder
		RenderShellPage(outDir, "11-duplicates-light.png", 1440, 900, false, false, "Duplicates", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 8. Cleanup Center
		RenderShellPage(outDir, "12-cleanup-dark.png", 1440, 900, true, false, "Cleanup", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 9. Settings — Appearance & Theme Swatches
		RenderShellPage(outDir, "13-settings-appearance-dark.png", 1440, 900, true, true, "Settings", settings, drives, report, analysis, dupReport, snapshots, changes, false);
		RenderShellPage(outDir, "14-settings-appearance-light.png", 1440, 900, false, true, "Settings", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 10. Help & Tutorials
		RenderShellPage(outDir, "15-help-light.png", 1440, 900, false, false, "Help", settings, drives, report, analysis, dupReport, snapshots, changes, false);

		// 11. Guided Tutorial Spotlight Overlay
		RenderShellPage(outDir, "16-tutorial-spotlight-dark.png", 1440, 900, true, false, "Overview", settings, drives, report, analysis, dupReport, snapshots, changes, true);

		// 12. Onboarding Welcome (light & dark), Drives, Monitoring, Privacy
		Settings lightSettings = BuildSyntheticSettings();
		lightSettings.ThemeMode = "Light";
		RenderOnboarding(outDir, "17-onboarding-welcome-light.png", 1280, 720, false, 0, lightSettings);
		RenderOnboarding(outDir, "18-onboarding-welcome-dark.png", 1280, 720, true, 0, settings);
		RenderOnboarding(outDir, "19-onboarding-drives-light.png", 1280, 720, false, 1, lightSettings);
		RenderOnboarding(outDir, "20-onboarding-monitoring-dark.png", 1280, 720, true, 2, settings);
		RenderOnboarding(outDir, "21-onboarding-privacy-light.png", 1280, 720, false, 3, lightSettings);

		// 13. Simulated Cleanup Confirmation Dialog (dark & light)
		RenderConfirmation(outDir, "22-cleanup-dialog-dark.png", true);
		RenderConfirmation(outDir, "23-cleanup-dialog-light.png", false);

		// 14. Empty Dashboard State
		RenderShellPage(outDir, "24-dashboard-empty-dark.png", 1280, 720, true, false, "Overview", settings, drives, new ReportDataset(), analysis, dupReport, snapshots, changes, false);

		DesignTokens.Shutdown();
		Console.WriteLine("Captured all 24 screenshots to " + outDir);
	}

	private static void RenderShellPage(string outDir, string fileName, double w, double h, bool dark, bool expanded,
		string page, Settings settings, List<DriveMetric> drives, ReportDataset report, Analysis analysis,
		DuplicateReport dupReport, List<History.SnapshotInfo> snapshots, List<History.FolderChange> changes, bool showTour)
	{
		DesignTokens.SetThemeMode(dark ? "Dark" : "Light");
		Window host = new Window();
		host.Width = w;
		host.Height = h;
		host.WindowStyle = WindowStyle.None;
		host.SetResourceReference(Control.BackgroundProperty, "BgBrush");

		Grid rootLayer = new Grid();
		rootLayer.SetResourceReference(Panel.BackgroundProperty, "BgBrush");
		Grid shell = new Grid();
		shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		AppTitleBar tb = new AppTitleBar(host);
		tb.SetAlertIndicator(true);
		Grid.SetRow(tb, 0);
		shell.Children.Add(tb);

		Grid body = new Grid();
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		NavigationRail rail = new NavigationRail(expanded);
		rail.SetActive(page);
		Grid.SetColumn(rail, 0);
		body.Children.Add(rail);

		FrameworkElement view;
		DashboardView dv = null;
		if (page == "Explorer")
		{
			ExplorerView ev = new ExplorerView();
			ev.UpdateSettings(settings, drives);
			ev.LoadSyntheticAnalysis(analysis, false);
			view = ev;
		}
		else if (page == "Analytics")
		{
			AnalyticsView av = new AnalyticsView();
			av.UpdateData(settings, drives, report);
			av.ShowDemoPreview(true);
			view = av;
		}
		else if (page == "History")
		{
			HistoryView hv = new HistoryView();
			hv.LoadSyntheticData(snapshots, changes, settings);
			view = hv;
		}
		else if (page == "Developer")
		{
			DeveloperStorageView dsv = new DeveloperStorageView();
			dsv.UpdateData(settings, report);
			view = dsv;
		}
		else if (page == "Duplicates")
		{
			DuplicateFinderView dfv = new DuplicateFinderView();
			dfv.LoadSyntheticReport(dupReport);
			view = dfv;
		}
		else if (page == "Cleanup")
		{
			CleanupCenterView cv = new CleanupCenterView();
			cv.UpdateData(settings, report);
			view = cv;
		}
		else if (page == "Settings")
		{
			SettingsView sv = new SettingsView();
			sv.LoadSettings(settings);
			sv.SelectSection(1); // Appearance with visual theme swatches
			view = sv;
		}
		else if (page == "Help")
		{
			HelpView hv = new HelpView();
			hv.UpdateSettings(settings);
			view = hv;
		}
		else
		{
			dv = new DashboardView();
			dv.UpdateData(settings, drives, report);
			view = dv;
		}

		Grid.SetColumn(view, 1);
		body.Children.Add(view);
		Grid.SetRow(body, 1);
		shell.Children.Add(body);
		rootLayer.Children.Add(shell);

		TutorialOverlay overlay = null;
		if (showTour && dv != null)
		{
			overlay = new TutorialOverlay();
			overlay.TargetResolver = delegate(string key) { return dv.GetSpotlightTarget(key); };
			rootLayer.Children.Add(overlay);
		}

		RenderRoot(rootLayer, w, h, Path.Combine(outDir, fileName), delegate
		{
			if (overlay != null)
			{
				overlay.Start(TutorialCatalog.GetMainTour(), 0);
				overlay.UpdateLayout();
			}
		});
	}

	private static void RenderOnboarding(string outDir, string fileName, double w, double h, bool dark, int step, Settings settings)
	{
		DesignTokens.SetThemeMode(dark ? "Dark" : "Light");
		OnboardingView ob = new OnboardingView(settings);
		ob.ShowStep(step);
		Grid host = new Grid();
		host.SetResourceReference(Panel.BackgroundProperty, "BgBrush");
		host.Children.Add(ob);
		RenderRoot(host, w, h, Path.Combine(outDir, fileName), null);
	}

	private static void RenderConfirmation(string outDir, string fileName, bool dark)
	{
		DesignTokens.SetThemeMode(dark ? "Dark" : "Light");
		CleanupDialogRequest req = new CleanupDialogRequest();
		req.FullPath = @"C:\Projects\example-web-app\node_modules";
		req.MeasuredSizeText = "612 MiB (example)";
		req.MeasuredTimestampText = "Last scanned 12 minutes ago";
		req.ItemCountText = "18,420 items";
		req.Classification = "Regenerable";
		req.Ecosystem = "JavaScript / TypeScript";
		req.Impact = "Removes downloaded npm packages for this example project. Source code is unaffected.";
		req.Restoration = "Run npm install inside the project folder to restore dependencies.";
		req.RequiresInternet = true;
		req.WarningNote = "If Windows offers permanent deletion instead of Recycle Bin, choose Cancel to keep your files.";
		req.IsSimulatedTutorialExample = true;

		CleanupConfirmationDialog dlg = new CleanupConfirmationDialog(null, req);
		FrameworkElement content = dlg.Content as FrameworkElement;
		dlg.Content = null;
		Grid backdrop = new Grid();
		backdrop.SetResourceReference(Panel.BackgroundProperty, "BgBrush");
		if (content != null)
		{
			content.HorizontalAlignment = HorizontalAlignment.Center;
			content.VerticalAlignment = VerticalAlignment.Center;
			backdrop.Children.Add(content);
		}
		RenderRoot(backdrop, 900, 680, Path.Combine(outDir, fileName), null);
	}

	private static void RenderRoot(FrameworkElement el, double w, double h, string outPath, Action afterLayout)
	{
		el.Width = w;
		el.Height = h;
		el.Measure(new Size(w, h));
		el.Arrange(new Rect(0, 0, w, h));
		el.UpdateLayout();

		if (afterLayout != null)
		{
			afterLayout();
			el.Measure(new Size(w, h));
			el.Arrange(new Rect(0, 0, w, h));
			el.UpdateLayout();
		}

		// Force one dispatcher pump so dynamic resources & canvas layouts settle.
		Application.Current.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Render, new Action(delegate { }));
		el.UpdateLayout();

		RenderTargetBitmap rtb = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
		rtb.Render(el);

		PngBitmapEncoder enc = new PngBitmapEncoder();
		enc.Frames.Add(BitmapFrame.Create(rtb));
		using (FileStream fs = File.Create(outPath))
			enc.Save(fs);
	}

	private static Settings BuildSyntheticSettings()
	{
		Settings s = new Settings();
		s.ThemeMode = "Dark";
		s.LowSpacePercent = 15;
		s.ScanIntervalDays = 7;
		s.SnapshotRetention = 12;
		s.FreeSpaceLogDays = 365;
		s.SuddenDropGiB = 5.0;
		s.MarkTutorialCompleted("first-scan");
		return s;
	}

	private static List<DriveMetric> BuildSyntheticDrives()
	{
		long gib = 1073741824L;
		return new List<DriveMetric>
		{
			new DriveMetric { Root = "C:", Label = "Windows NVMe", DriveTypeText = "Fixed", Ready = true, IsMonitored = true, LowSpace = true, StatusMessage = "Low space", TotalBytes = 474 * gib, FreeBytes = (long)(46.8 * gib), UsedBytes = (long)(427.2 * gib), FreePercent = 9.9, UsedPercent = 90.1, GrowthWeekBytes = (long)(12.4 * gib) },
			new DriveMetric { Root = "D:", Label = "Projects SSD", DriveTypeText = "Fixed", Ready = true, IsMonitored = true, LowSpace = false, StatusMessage = "Healthy", TotalBytes = 931 * gib, FreeBytes = 518 * gib, UsedBytes = 413 * gib, FreePercent = 55.6, UsedPercent = 44.4, GrowthWeekBytes = (long)(3.2 * gib) }
		};
	}

	private static ReportDataset BuildSyntheticReport()
	{
		long gib = 1073741824L;
		long mib = 1048576L;
		ReportDataset ds = new ReportDataset();
		ds.LastScanUtc = DateTime.UtcNow.AddMinutes(-12);
		ds.HasBaseline = true;
		ds.BaselineLabel = "Previous scan";
		ds.SkippedCount = 14;

		AddRow(ds, "Folder", 142 * gib, 138 * gib, @"C:\Users\Demo\AppData", "AppData", false);
		AddRow(ds, "Folder", 88 * gib, 84 * gib, @"C:\Program Files", "Program Files", false);
		AddRow(ds, "Folder", 64 * gib, 62 * gib, @"C:\Projects", "Projects", false);
		AddRow(ds, "Folder", 39 * gib, 35 * gib, @"C:\Users\Demo\Downloads", "Downloads", false);
		AddRow(ds, "Folder", 28 * gib, 28 * gib, @"C:\Windows", "Windows", false);
		AddRow(ds, "Node", 1840 * mib, 1620 * mib, @"C:\Projects\web-dashboard\node_modules", "node_modules", true);
		AddRow(ds, "Next.js", 640 * mib, 410 * mib, @"C:\Projects\web-dashboard\.next", ".next", true);
		AddRow(ds, "Rust", 4200 * mib, 3900 * mib, @"C:\Projects\sync-engine\target", "target", true);
		AddRow(ds, "Review", 18 * gib, 15 * gib, @"C:\Users\Demo\AppData\Local\Docker\wsl", "wsl", false);
		AddRow(ds, "Folder", 11 * gib, 9 * gib, @"D:\Archives\2026-Q4", "2026-Q4", false);
		AddRow(ds, "Node", 980 * mib, 980 * mib, @"D:\Work\marketing-site\node_modules", "node_modules", true);
		return ds;
	}

	private static void AddRow(ReportDataset ds, string kind, long bytes, long prev, string path, string name, bool eligible)
	{
		ReportFolderRow r = new ReportFolderRow();
		r.Kind = kind;
		r.SizeBytes = bytes;
		r.PreviousBytes = prev;
		r.DeltaBytes = bytes - prev;
		r.HasPrevious = true;
		r.ModifiedFileTimeUtc = DateTime.UtcNow.AddDays(-2).ToFileTimeUtc();
		r.Path = path;
		r.Name = name;
		r.DriveRoot = path.Substring(0, 2);
		r.IsCleanupEligible = eligible;
		r.Artifact = DevIntel.Classify(path, name, AppServices.SafeParent(path));
		if (r.Artifact.Classification == ArtifactClass.Unknown)
		{
			if (kind == "Node")
			{
				r.Artifact = new ArtifactInfo { Ecosystem = "JavaScript / TypeScript", Kind = "Node", Classification = ArtifactClass.Regenerable, AutoCleanupEligible = eligible, RequiresInternetToRestore = true, WhyExists = "Installed npm dependencies for a JavaScript project.", GeneratedBy = "npm / pnpm / yarn", RemovalImpact = "Source code stays intact; dependencies must be reinstalled.", OfficialCleanupCommand = "npm ci" };
			}
			else if (kind == "Next.js")
			{
				r.Artifact = new ArtifactInfo { Ecosystem = "JavaScript / TypeScript", Kind = "Next.js", Classification = ArtifactClass.Regenerable, AutoCleanupEligible = eligible, RequiresInternetToRestore = false, WhyExists = "Generated Next.js build cache and compiled output.", GeneratedBy = "Next.js", RemovalImpact = "Next build will take slightly longer to regenerate.", OfficialCleanupCommand = "npm run build" };
			}
			else if (kind == "Rust")
			{
				r.Artifact = new ArtifactInfo { Ecosystem = "Rust", Kind = "Rust", Classification = ArtifactClass.Regenerable, AutoCleanupEligible = eligible, RequiresInternetToRestore = false, WhyExists = "Compiled Rust intermediate artifacts and binaries.", GeneratedBy = "Cargo", RemovalImpact = "Next cargo build will recompile from source.", OfficialCleanupCommand = "cargo clean" };
			}
		}
		ds.Rows.Add(r);
	}

	private static Analysis BuildSyntheticAnalysis()
	{
		long mib = 1048576L;
		Analysis a = new Analysis(@"C:\Projects\web-dashboard");
		a.Total.Add(4280 * mib, 4190 * mib, false);
		a.Total.Files = 28412;

		AddChild(a, "node_modules", 1840 * mib, 1790 * mib, 19820, 42);
		AddChild(a, "target", 1120 * mib, 1110 * mib, 4120, 0);
		AddChild(a, ".next", 640 * mib, 635 * mib, 1890, 0);
		AddChild(a, "assets", 380 * mib, 378 * mib, 420, 0);
		AddChild(a, "dist", 210 * mib, 208 * mib, 92, 0);
		AddChild(a, "src", 64 * mib, 62 * mib, 310, 0);
		AddChild(a, "docs", 26 * mib, 24 * mib, 68, 0);

		AddType(a, ".js", 1220 * mib, 1200 * mib, 12400);
		AddType(a, ".wasm", 640 * mib, 638 * mib, 4);
		AddType(a, ".png", 420 * mib, 420 * mib, 240);
		AddType(a, ".json", 180 * mib, 174 * mib, 5400);
		AddType(a, ".ts", 140 * mib, 138 * mib, 1900);
		return a;
	}

	private static void AddChild(Analysis a, string name, long logical, long alloc, long files, long shared)
	{
		Analysis.Bucket b = new Analysis.Bucket();
		b.Name = @"C:\Projects\web-dashboard\" + name;
		b.Logical = logical;
		b.Allocated = alloc;
		b.Files = files;
		b.Shared = shared;
		a.Children[b.Name] = b;
	}

	private static void AddType(Analysis a, string ext, long logical, long alloc, long files)
	{
		Analysis.Bucket b = new Analysis.Bucket();
		b.Name = ext;
		b.Logical = logical;
		b.Allocated = alloc;
		b.Files = files;
		a.Types[ext] = b;
	}

	private static DuplicateReport BuildSyntheticDuplicates()
	{
		long mib = 1048576L;
		DuplicateReport r = new DuplicateReport();
		r.Root = @"C:\Users\Demo\Downloads";
		r.FilesScanned = 4820;
		r.FilesSkipped = 6;
		r.CloudPlaceholdersSkipped = 12;
		r.HardLinkOnlyGroups = 1;
		r.TotalReclaimableEstimate = 248 * mib;
		r.Groups = new List<DuplicateGroup>
		{
			new DuplicateGroup
			{
				HashHex = "8f4e2a9c1b7d3e6f5a0c9b8d7e6f5a4b3c2d1e0f",
				FileSize = 142 * mib,
				DistinctCopyCount = 2,
				HardLinkPathCount = 0,
				ReclaimableEstimate = 142 * mib,
				Entries = new List<DuplicateEntry>
				{
					new DuplicateEntry { Path = @"C:\Users\Demo\Downloads\design-archive.zip", LogicalBytes = 142 * mib, AllocatedBytes = 142 * mib, LastWriteUtc = DateTime.UtcNow.AddDays(-5) },
					new DuplicateEntry { Path = @"C:\Users\Demo\Downloads\design-archive (1).zip", LogicalBytes = 142 * mib, AllocatedBytes = 142 * mib, LastWriteUtc = DateTime.UtcNow.AddDays(-2) }
				}
			},
			new DuplicateGroup
			{
				HashHex = "3c9b7a1e5d2f8a4c6e0b9d3f7a1c5e8b2d4f6a0c",
				FileSize = 106 * mib,
				DistinctCopyCount = 2,
				HardLinkPathCount = 0,
				ReclaimableEstimate = 106 * mib,
				Entries = new List<DuplicateEntry>
				{
					new DuplicateEntry { Path = @"C:\Users\Demo\Downloads\installer-backup.msi", LogicalBytes = 106 * mib, AllocatedBytes = 106 * mib, LastWriteUtc = DateTime.UtcNow.AddDays(-18) },
					new DuplicateEntry { Path = @"C:\Users\Demo\Documents\Archive\installer-backup.msi", LogicalBytes = 106 * mib, AllocatedBytes = 106 * mib, LastWriteUtc = DateTime.UtcNow.AddDays(-30) }
				}
			}
		};
		return r;
	}

	private static List<History.SnapshotInfo> BuildSyntheticSnapshots()
	{
		long gib = 1073741824L;
		return new List<History.SnapshotInfo>
		{
			new History.SnapshotInfo { Path = "snap-1", Timestamp = DateTime.Now.AddDays(-1), TotalBytes = 427 * gib, EntryCount = 1284 },
			new History.SnapshotInfo { Path = "snap-2", Timestamp = DateTime.Now.AddDays(-8), TotalBytes = 415 * gib, EntryCount = 1261 },
			new History.SnapshotInfo { Path = "snap-3", Timestamp = DateTime.Now.AddDays(-15), TotalBytes = 408 * gib, EntryCount = 1244 }
		};
	}

	private static List<History.FolderChange> BuildSyntheticChanges()
	{
		long gib = 1073741824L;
		long mib = 1048576L;
		return new List<History.FolderChange>
		{
			new History.FolderChange { Path = @"C:\Users\Demo\AppData", Kind = "Folder", CurrentBytes = 142 * gib, PreviousBytes = 138 * gib, DeltaBytes = 4 * gib, Status = "Grown" },
			new History.FolderChange { Path = @"C:\Users\Demo\Downloads", Kind = "Folder", CurrentBytes = 39 * gib, PreviousBytes = 35 * gib, DeltaBytes = 4 * gib, Status = "Grown" },
			new History.FolderChange { Path = @"C:\Projects\sync-engine\target", Kind = "Rust", CurrentBytes = 4200 * mib, PreviousBytes = 3900 * mib, DeltaBytes = 300 * mib, Status = "Grown" },
			new History.FolderChange { Path = @"C:\Projects\old-prototype\node_modules", Kind = "Node", CurrentBytes = 0, PreviousBytes = 740 * mib, DeltaBytes = -740 * mib, Status = "Removed" },
			new History.FolderChange { Path = @"C:\Projects\web-dashboard\.next", Kind = "Next.js", CurrentBytes = 640 * mib, PreviousBytes = 0, DeltaBytes = 640 * mib, Status = "New" },
			new History.FolderChange { Path = @"C:\Windows\Temp", Kind = "Folder", CurrentBytes = 1200 * mib, PreviousBytes = 2400 * mib, DeltaBytes = -1200 * mib, Status = "Shrunk" }
		};
	}
}
