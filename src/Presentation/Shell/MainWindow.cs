using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

// Main Storage Watch v3.0 WPF desktop application shell.
// Hosts native WindowChrome title bar, grouped NavigationRail, all redesigned views,
// 6-step Guided Storage Recovery Wizard, isolated Demo Mode, Ctrl+K Global Search,
// live TutorialOverlay, NotificationToast host, and Onboarding / Upgrade welcome flow.
internal sealed class MainWindow : Window
{
	private const int CurrentOnboardingVersion = 3;

	private readonly Settings _settings;
	private List<DriveMetric> _drives;
	private ReportDataset _report;

	private readonly AppTitleBar _titleBar;
	private readonly NavigationRail _rail;
	private readonly ContentControl _pageHost;
	private readonly StackPanel _upgradeBannerHost;
	private readonly Border _demoBanner;
	private readonly GlobalSearchOverlay _searchOverlay;
	private readonly TutorialOverlay _tutorialOverlay;
	private readonly Grid _onboardingHost;
	private readonly NotificationToast _toast;

	private readonly DashboardView _dashboardView;
	private readonly ExplorerView _explorerView;
	private readonly AnalyticsView _analyticsView;
	private readonly DuplicateFinderView _duplicatesView;
	private readonly DeveloperStorageView _developerView;
	private readonly CleanupCenterView _cleanupView;
	private readonly HistoryView _historyView;
	private readonly SettingsView _settingsView;
	private readonly HelpView _helpView;
	private readonly RecoveryWizardView _recoveryView;

	private readonly TrayService _trayService;

	private readonly List<string> _navBack = new List<string>();
	private readonly List<string> _navForward = new List<string>();
	private string _currentPage = "Overview";
	private bool _isScanning;
	private bool _isDemoMode;
	private DemoEnvironment _demoEnv;
	private CancellationTokenSource _scanCts;
	private bool _forceExit;
	private bool _disposed;
	private string _savedThemeBeforeTutorial;
	private string _savedThemeBeforeDemo;
	private bool _savedReducedMotionBeforeDemo;
	private bool _savedSidebarBeforeDemo;
	private Settings _activeOnboardingSettings;
	private EventHandler _themeChangedHandler;

	internal MainWindow(Settings settings, List<DriveMetric> initialDrives)
	{
		_settings = settings ?? new Settings();
		_drives = initialDrives ?? new List<DriveMetric>();

		Title = "Storage Watch";
		Width = 1380;
		Height = 840;
		MinWidth = 1024;
		MinHeight = 640;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.CanResize;
		FontFamily = BrandFonts.Ui;
		SetResourceReference(BackgroundProperty, "BgBrush");
		SetResourceReference(ForegroundProperty, "TextPrimaryBrush");
		Icon = BrandAssets.CreateWindowIconSource();

		WindowChrome chrome = new WindowChrome();
		chrome.CaptionHeight = DesignTokens.TitleBarHeight;
		chrome.CornerRadius = new CornerRadius(0);
		chrome.GlassFrameThickness = new Thickness(0);
		chrome.ResizeBorderThickness = new Thickness(6);
		chrome.UseAeroCaptionButtons = false;
		WindowChrome.SetWindowChrome(this, chrome);

		Grid rootLayer = new Grid();
		rootLayer.SetResourceReference(Panel.BackgroundProperty, "BgBrush");

		Grid shell = new Grid();
		shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		_titleBar = new AppTitleBar(this);
		_titleBar.SearchRequested += delegate { _searchOverlay.Open(); };
		_titleBar.NotificationsRequested += OnNotificationsClicked;
		Grid.SetRow(_titleBar, 0);
		shell.Children.Add(_titleBar);

		Grid body = new Grid();
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		_rail = new NavigationRail(_settings.SidebarExpanded);
		_rail.PageSelected += delegate(string page) { NavigateTo(page, true); };
		_rail.ExpandedChanged += delegate(bool expanded)
		{
			if (!_isDemoMode)
			{
				_settings.SidebarExpanded = expanded;
				SafeSaveSettings();
			}
			_tutorialOverlay.ForceReposition();
		};
		Grid.SetColumn(_rail, 0);
		body.Children.Add(_rail);

		Grid contentStack = new Grid();
		contentStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		contentStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		contentStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Isolated Sample Data Mode banner
		_demoBanner = BuildDemoBanner();
		_demoBanner.Visibility = Visibility.Collapsed;
		Grid.SetRow(_demoBanner, 0);
		contentStack.Children.Add(_demoBanner);

		_upgradeBannerHost = new StackPanel();
		Grid.SetRow(_upgradeBannerHost, 1);
		contentStack.Children.Add(_upgradeBannerHost);

		_pageHost = new ContentControl();
		_pageHost.Focusable = false;
		Grid.SetRow(_pageHost, 2);
		contentStack.Children.Add(_pageHost);

		Grid.SetColumn(contentStack, 1);
		body.Children.Add(contentStack);

		Grid.SetRow(body, 1);
		shell.Children.Add(body);
		rootLayer.Children.Add(shell);

		// Toast overlay (bottom-right)
		_toast = new NotificationToast(string.Empty, "info");
		_toast.HorizontalAlignment = HorizontalAlignment.Right;
		_toast.VerticalAlignment = VerticalAlignment.Bottom;
		_toast.Margin = new Thickness(0, 0, 24, 24);
		_toast.Visibility = Visibility.Collapsed;
		_toast.Dismissed += delegate { _toast.Visibility = Visibility.Collapsed; };
		rootLayer.Children.Add(_toast);

		// Global Search overlay (Ctrl+K)
		_searchOverlay = new GlobalSearchOverlay(BuildSearchItems);
		rootLayer.Children.Add(_searchOverlay);

		// Interactive Tutorial overlay
		_tutorialOverlay = new TutorialOverlay();
		_tutorialOverlay.TargetResolver = ResolveSpotlightTarget;
		_tutorialOverlay.NavigateRequested += delegate(string page) { NavigateTo(page, false); };
		_tutorialOverlay.TutorialActionRequested += OnTutorialAction;
		_tutorialOverlay.TourClosed += OnTourClosed;
		rootLayer.Children.Add(_tutorialOverlay);

		// First-launch Onboarding overlay
		_onboardingHost = new Grid();
		_onboardingHost.Visibility = Visibility.Collapsed;
		rootLayer.Children.Add(_onboardingHost);

		Content = new ZoomHost(this, rootLayer);

		// Instantiate views
		_dashboardView = new DashboardView();
		_explorerView = new ExplorerView();
		_analyticsView = new AnalyticsView();
		_duplicatesView = new DuplicateFinderView();
		_developerView = new DeveloperStorageView();
		_cleanupView = new CleanupCenterView();
		_cleanupView.SetOwnerWindow(this);
		_historyView = new HistoryView();
		_settingsView = new SettingsView();
		_helpView = new HelpView();
		_recoveryView = new RecoveryWizardView();
		_recoveryView.SetOwnerWindow(this);

		WireViewEvents();

		// Tray icon bridge (opt-in)
		_trayService = new TrayService(
			delegate
			{
				Dispatcher.BeginInvoke(new Action(delegate
				{
					Show();
					if (WindowState == WindowState.Minimized)
						WindowState = WindowState.Normal;
					Activate();
				}));
			},
			delegate
			{
				Dispatcher.BeginInvoke(new Action(delegate
				{
					if (_isDemoMode) return;
					_drives = AppServices.MeasureDrives(_settings, false);
					History.RecordCurrentFreeSpace(_settings.FreeSpaceLogDays);
					AppServices.RecordLegacyStatus(_drives);
					PushDataToViews();
					ShowToast("Free-space check recorded at " + DateTime.Now.ToString("HH:mm") + ".", "success");
				}));
			},
			delegate
			{
				Dispatcher.BeginInvoke(new Action(delegate
				{
					_forceExit = true;
					Close();
				}));
			});

		_themeChangedHandler = delegate
		{
			_trayService.UpdateThemeIcon();
			_tutorialOverlay.ForceReposition();
		};
		DesignTokens.ThemeChanged += _themeChangedHandler;
		PreviewKeyDown += OnWindowPreviewKeyDown;
		Closing += OnWindowClosing;
		StateChanged += OnWindowStateChanged;

		ReloadReportAndRefresh();
		ApplyTrayConfiguration();

		string startPage = string.IsNullOrEmpty(_settings.DefaultPage) ? "Overview" : _settings.DefaultPage;
		NavigateTo(startPage, false);

		// First-launch onboarding vs existing v2.0.0 user upgrade welcome
		if (!_settings.OnboardingCompleted)
		{
			if (AppServices.IsExistingUserUpgrade())
			{
				_settings.OnboardingCompleted = true;
				_settings.OnboardingVersion = CurrentOnboardingVersion;
				SafeSaveSettings();
				if (!_settings.UpgradeWelcomeDismissed)
					ShowUpgradeWelcomeBanner();
			}
			else
			{
				ShowOnboarding(0);
			}
		}
	}

	private Border BuildDemoBanner()
	{
		Border b = new Border();
		b.CornerRadius = DesignTokens.RadiusInput;
		b.Margin = new Thickness(DesignTokens.ContentPadding, 12, DesignTokens.ContentPadding, 0);
		b.Padding = new Thickness(14, 9, 12, 9);
		b.BorderThickness = new Thickness(1);
		b.SetResourceReference(Border.BackgroundProperty, "BrandButterYellowBrush");
		b.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement ico = IconLibrary.CreateIconElement("eye", 16, DesignTokens.BrushFromHex(DesignTokens.CarbonBlackHex), 1.9);
		ico.VerticalAlignment = VerticalAlignment.Center;
		ico.Margin = new Thickness(0, 0, 10, 0);
		Grid.SetColumn(ico, 0);
		g.Children.Add(ico);

		TextBlock txt = new TextBlock();
		txt.Text = "Sample data mode — your real files, reports, settings, and scheduled tasks are never touched.";
		txt.FontFamily = BrandFonts.Ui;
		txt.FontSize = 12.5;
		txt.FontWeight = FontWeights.SemiBold;
		txt.VerticalAlignment = VerticalAlignment.Center;
		txt.TextWrapping = TextWrapping.Wrap;
		txt.Foreground = DesignTokens.BrushFromHex(DesignTokens.CarbonBlackHex);
		Grid.SetColumn(txt, 1);
		g.Children.Add(txt);

		Button exitBtn = UiKit.MakePrimaryButton("Exit sample mode", "x", delegate { ExitDemoMode(); });
		exitBtn.Height = 30;
		exitBtn.Padding = new Thickness(12, 0, 12, 0);
		exitBtn.Margin = new Thickness(12, 0, 0, 0);
		Grid.SetColumn(exitBtn, 2);
		g.Children.Add(exitBtn);

		b.Child = g;
		return b;
	}

	private void WireViewEvents()
	{
		_dashboardView.ScanRequested += StartFullScan;
		_dashboardView.ScanDriveRequested += delegate(string drive) { StartFullScan(drive); };
		_dashboardView.CancelScanRequested += CancelFullScan;
		_dashboardView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_dashboardView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };
		_dashboardView.StartRecoveryRequested += delegate { OpenRecoveryWizard(null); };
		_dashboardView.OpenHelpRequested += OpenContextualHelp;

		_developerView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_developerView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };
		_developerView.ToastRequested += ShowToast;

		_explorerView.ToastRequested += ShowToast;
		_duplicatesView.ToastRequested += ShowToast;

		_historyView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_historyView.ToastRequested += ShowToast;

		_cleanupView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_cleanupView.ScanRequested += StartFullScan;
		_cleanupView.ToastRequested += ShowToast;
		_cleanupView.CleanupCompleted += ReloadReportAndRefresh;
		_cleanupView.StartRecoveryRequested += delegate { OpenRecoveryWizard(null); };
		_cleanupView.OpenHelpRequested += OpenContextualHelp;

		_recoveryView.Closed += delegate { NavigateTo("Overview", false); };
		_recoveryView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_recoveryView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };
		_recoveryView.ToastRequested += ShowToast;
		_recoveryView.CleanupCompleted += ReloadReportAndRefresh;

		_helpView.StartTourRequested += StartTourById;
		_helpView.StartDemoRequested += EnterDemoMode;
		_helpView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };

		_settingsView.SettingsSaved += delegate(Settings updated)
		{
			if (_isDemoMode)
			{
				ShowToast("Settings are read-only in sample data mode.", "info");
				return;
			}
			ApplyUpdatedSettings(updated);
			ShowToast("Settings saved.", "success");
		};
		_settingsView.ThemePreviewRequested += delegate(string mode)
		{
			DesignTokens.SetThemeMode(mode);
			if (!_isDemoMode)
			{
				_settings.ThemeMode = mode;
				SafeSaveSettings();
			}
		};
		_settingsView.SidebarPreferenceChanged += delegate(bool expanded)
		{
			_rail.SetExpanded(expanded);
			if (!_isDemoMode)
			{
				_settings.SidebarExpanded = expanded;
				SafeSaveSettings();
			}
			_tutorialOverlay.ForceReposition();
		};
		_settingsView.ReplayOnboardingRequested += delegate { ShowOnboarding(0); };
		_settingsView.StartTourRequested += delegate { StartTourById(TutorialCatalog.MainTourId); };
		_settingsView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };
		_settingsView.ToastRequested += ShowToast;
	}

	internal void EnterDemoMode()
	{
		if (_isScanning || _explorerView.IsScanning || _duplicatesView.IsScanning)
		{
			ShowToast("Cancel the active scan before entering sample data mode.", "warning");
			return;
		}
		if (_isDemoMode)
			return;

		_recoveryView.CancelActiveWork();
		_savedThemeBeforeDemo = DesignTokens.ThemeMode;
		_savedReducedMotionBeforeDemo = DesignTokens.ReducedMotion;
		_savedSidebarBeforeDemo = _rail.IsExpanded;

		AppExecutionContext.EnterSampleMode();
		_demoEnv = DemoDataProvider.Create();
		_isDemoMode = true;
		_demoBanner.Visibility = Visibility.Visible;
		_upgradeBannerHost.Visibility = Visibility.Collapsed;
		_dashboardView.ClearScanSummary();
		PushDemoDataToViews();
		NavigateTo("Overview", false);
		ShowToast("Exploring sample data. Nothing here affects your real files, settings, or scheduled tasks.", "info");
	}

	internal void ExitDemoMode()
	{
		if (!_isDemoMode)
			return;

		_recoveryView.CancelActiveWork();
		_explorerView.CancelScan();
		_duplicatesView.CancelScan();
		AppExecutionContext.ExitSampleMode();

		_isDemoMode = false;
		_demoEnv = null;
		_demoBanner.Visibility = Visibility.Collapsed;
		_upgradeBannerHost.Visibility = Visibility.Visible;

		// Restore exact pre-demo appearance & shell preferences
		if (!string.IsNullOrEmpty(_savedThemeBeforeDemo))
			DesignTokens.SetThemeMode(_savedThemeBeforeDemo);
		DesignTokens.ReducedMotion = _savedReducedMotionBeforeDemo;
		_rail.SetExpanded(_savedSidebarBeforeDemo);

		_dashboardView.SetDemoMode(false);
		_dashboardView.ClearScanSummary();
		_explorerView.SetDemoMode(false);
		_explorerView.ClearState();
		_duplicatesView.SetDemoMode(false);
		_duplicatesView.ClearState();
		_developerView.SetDemoMode(false);
		_cleanupView.SetDemoMode(false);
		_analyticsView.SetGlobalDemoMode(false);
		_analyticsView.ShowDemoPreview(false);
		_settingsView.SetDemoMode(false);

		PushDataToViews();
		NavigateTo("Overview", false);
		ShowToast("Returned to your real storage data.", "success");
	}

	internal void OpenRecoveryWizard(string initialDriveRoot)
	{
		if (_isDemoMode && _demoEnv != null)
			_recoveryView.Configure(_demoEnv.Settings, _demoEnv.Drives, _demoEnv.Report, true, initialDriveRoot);
		else
			_recoveryView.Configure(_settings, _drives, _report, false, initialDriveRoot);
		_currentPage = "Recovery";
		_pageHost.Content = _recoveryView;
	}

	private void PushDemoDataToViews()
	{
		if (_demoEnv == null) return;
		_titleBar.SetAlertIndicator(_demoEnv.Drives.Any(d => d.LowSpace));
		_dashboardView.SetDemoMode(true);
		_dashboardView.UpdateData(_demoEnv.Settings, _demoEnv.Drives, _demoEnv.Report);
		_explorerView.SetDemoMode(true);
		_explorerView.UpdateSettings(_demoEnv.Settings, _demoEnv.Drives);
		_explorerView.LoadSyntheticAnalysis(_demoEnv.ExplorerAnalysis, false);
		_analyticsView.SetGlobalDemoMode(true);
		_analyticsView.UpdateData(_demoEnv.Settings, _demoEnv.Drives, _demoEnv.Report);
		_analyticsView.ShowDemoPreview(true);
		_duplicatesView.SetDemoMode(true);
		_duplicatesView.LoadSyntheticReport(_demoEnv.Duplicates);
		_developerView.SetDemoMode(true);
		_developerView.UpdateData(_demoEnv.Settings, _demoEnv.Report);
		_cleanupView.SetDemoMode(true);
		_cleanupView.UpdateData(_demoEnv.Settings, _demoEnv.Report);
		_historyView.LoadSyntheticData(_demoEnv.Snapshots, _demoEnv.Changes, _demoEnv.Settings);
		_settingsView.SetDemoMode(true);
		_settingsView.LoadSettings(_demoEnv.Settings);
		_helpView.UpdateSettings(_demoEnv.Settings);
	}

	internal void NavigateTo(string page, bool recordHistory)
	{
		if (string.IsNullOrEmpty(page)) page = "Overview";
		if (string.Equals(page, "Recovery", StringComparison.OrdinalIgnoreCase))
		{
			OpenRecoveryWizard(null);
			return;
		}
		if (recordHistory && !string.Equals(_currentPage, page, StringComparison.OrdinalIgnoreCase))
		{
			_navBack.Add(_currentPage);
			_navForward.Clear();
		}

		_currentPage = page;
		_rail.SetActive(page);

		if (string.Equals(page, "Explorer", StringComparison.OrdinalIgnoreCase))
			_pageHost.Content = _explorerView;
		else if (string.Equals(page, "Analytics", StringComparison.OrdinalIgnoreCase))
		{
			if (!_isDemoMode) _analyticsView.RefreshFromDisk(_settings, _drives);
			_pageHost.Content = _analyticsView;
		}
		else if (string.Equals(page, "Duplicates", StringComparison.OrdinalIgnoreCase))
			_pageHost.Content = _duplicatesView;
		else if (string.Equals(page, "Developer", StringComparison.OrdinalIgnoreCase))
			_pageHost.Content = _developerView;
		else if (string.Equals(page, "Cleanup", StringComparison.OrdinalIgnoreCase))
			_pageHost.Content = _cleanupView;
		else if (string.Equals(page, "History", StringComparison.OrdinalIgnoreCase))
			_pageHost.Content = _historyView;
		else if (string.Equals(page, "Settings", StringComparison.OrdinalIgnoreCase))
		{
			_settingsView.LoadSettings(_isDemoMode && _demoEnv != null ? _demoEnv.Settings : _settings);
			_pageHost.Content = _settingsView;
		}
		else if (string.Equals(page, "Help", StringComparison.OrdinalIgnoreCase))
		{
			_helpView.UpdateSettings(_isDemoMode && _demoEnv != null ? _demoEnv.Settings : _settings);
			_pageHost.Content = _helpView;
		}
		else
		{
			_currentPage = "Overview";
			_rail.SetActive("Overview");
			_pageHost.Content = _dashboardView;
		}

		if (_tutorialOverlay.IsActive)
			_tutorialOverlay.ForceReposition();
	}

	private void OpenContextualHelp()
	{
		string topicId = HelpContent.GetTopicIdForPage(_currentPage);
		NavigateTo("Help", true);
		if (!string.IsNullOrEmpty(topicId))
			_helpView.OpenArticleById(topicId);
	}

	internal void OpenFolderInExplorer(string path)
	{
		if (_isDemoMode)
		{
			NavigateTo("Explorer", true);
			ShowToast("Sample data mode: showing example folder breakdown.", "info");
			return;
		}
		NavigateTo("Explorer", true);
		if (!string.IsNullOrEmpty(path))
			_explorerView.AnalyzePath(path);
	}

	private void ReloadReportAndRefresh()
	{
		if (_isDemoMode) return;
		_drives = AppServices.MeasureDrives(_settings, false);
		string baseline = File.Exists(AppServices.PreviousTsvPath) ? AppServices.PreviousTsvPath : null;
		_report = AppServices.LoadReport(Scan.file, baseline, baseline != null ? "Previous scan" : string.Empty);
		PushDataToViews();
	}

	private void PushDataToViews()
	{
		bool anyLow = _drives != null && _drives.Any(d => d.LowSpace);
		_titleBar.SetAlertIndicator(anyLow);

		_dashboardView.UpdateData(_settings, _drives, _report);
		_explorerView.UpdateSettings(_settings, _drives);
		_analyticsView.UpdateData(_settings, _drives, _report);
		_duplicatesView.UpdateSettings(_settings);
		_developerView.UpdateData(_settings, _report);
		_cleanupView.UpdateData(_settings, _report);
		_historyView.UpdateData(_settings, _report);
		_settingsView.LoadSettings(_settings);
		_helpView.UpdateSettings(_settings);
	}

	private void StartFullScan()
	{
		StartFullScan(null);
	}

	private void StartFullScan(string targetDrive)
	{
		if (_isDemoMode || AppExecutionContext.IsSampleMode)
		{
			int demoCount = _demoEnv != null && _demoEnv.Report != null ? _demoEnv.Report.Rows.Count : 0;
			int demoSkipped = _demoEnv != null && _demoEnv.Report != null ? _demoEnv.Report.SkippedCount : 0;
			_dashboardView.ShowScanSummary(demoCount, demoSkipped, 42318);
			ShowToast("Sample data mode: simulated scan complete (no real files scanned).", "info");
			return;
		}
		if (!string.IsNullOrEmpty(targetDrive))
		{
			OpenFolderInExplorer(targetDrive.TrimEnd('\\') + "\\");
			ShowToast("Opening " + targetDrive + " in Explore storage for a focused scan.", "info");
			return;
		}
		if (_isScanning) return;
		_isScanning = true;
		CancellationTokenSource myCts = new CancellationTokenSource();
		_scanCts = myCts;
		CancellationToken token = myCts.Token;
		int startGen = AppExecutionContext.Generation;
		_dashboardView.SetScanningState(true, 0);

		Thread worker = new Thread(delegate()
		{
			string errorMsg = null;
			bool canceled = false;
			long lastCount = 0;
			try
			{
				AppServices.RunDiskScan(_settings, token, delegate(long count)
				{
					lastCount = count;
					Dispatcher.BeginInvoke(new Action(delegate
					{
						if (_scanCts == myCts && _isScanning && AppExecutionContext.Generation == startGen && !_isDemoMode)
							_dashboardView.SetScanningState(true, count);
					}));
				});
				canceled = token.IsCancellationRequested;
			}
			catch (OperationCanceledException)
			{
				canceled = true;
			}
			catch (Exception ex)
			{
				errorMsg = ex.Message;
			}

			Dispatcher.BeginInvoke(new Action(delegate
			{
				if (_scanCts == myCts)
				{
					_isScanning = false;
					_scanCts = null;
				}
				myCts.Dispose();
				if (AppExecutionContext.Generation != startGen || _isDemoMode)
					return;
				_dashboardView.SetScanningState(false, lastCount);
				ReloadReportAndRefresh();
				if (canceled)
					ShowToast("Scan canceled. Previous report remains intact.", "warning");
				else if (!string.IsNullOrEmpty(errorMsg))
					ShowToast("Scan failed: " + errorMsg, "critical");
				else
				{
					int folderCount = _report != null && _report.Rows != null ? _report.Rows.Count(r => !r.Removed) : 0;
					int skipped = _report != null ? _report.SkippedCount : 0;
					_dashboardView.ShowScanSummary(folderCount, skipped, lastCount);
					ShowToast("Scan complete.", "success");
				}
			}));
		});
		worker.IsBackground = true;
		worker.Start();
	}

	private void CancelFullScan()
	{
		if (_scanCts != null && !_scanCts.IsCancellationRequested)
			_scanCts.Cancel();
	}

	private void ApplyUpdatedSettings(Settings updated)
	{
		DesignTokens.ReducedMotion = updated.ReducedMotion;
		DesignTokens.SetThemeMode(updated.ThemeMode);
		_rail.SetExpanded(updated.SidebarExpanded);
		SafeSaveSettings();
		ApplyTrayConfiguration();
		ReloadReportAndRefresh();
	}

	private void ApplyTrayConfiguration()
	{
		string tip = "Storage Watch";
		if (_drives != null && _drives.Count > 0 && _drives[0].Ready)
			tip = "Storage Watch — " + AppServices.FormatGiB(_drives[0].FreeBytes) + " free on " + _drives[0].Root;
		_trayService.Configure(_settings.EnableTrayIcon, tip);
	}

	private void ShowOnboarding(int stepIndex)
	{
		_onboardingHost.Children.Clear();
		_activeOnboardingSettings = _isDemoMode && _demoEnv != null
			? DemoDataProvider.Create().Settings
			: _settings;
		OnboardingView ob = new OnboardingView(_activeOnboardingSettings, _isDemoMode);
		ob.ShowStep(stepIndex);
		ob.ThemeChangedRequested += delegate(string mode)
		{
			DesignTokens.SetThemeMode(mode);
			if (!_isDemoMode)
			{
				_settings.ThemeMode = mode;
				SafeSaveSettings();
			}
		};
		ob.Completed += delegate(bool startScan)
		{
			if (!_isDemoMode)
			{
				_settings.OnboardingCompleted = true;
				_settings.OnboardingVersion = CurrentOnboardingVersion;
				_settings.UpgradeWelcomeDismissed = true;
				SafeSaveSettings();
			}
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
			_activeOnboardingSettings = null;
			if (!_isDemoMode)
			{
				ReloadReportAndRefresh();
				if (startScan)
					StartFullScan();
			}
		};
		ob.Skipped += delegate
		{
			if (!_isDemoMode)
			{
				_settings.OnboardingCompleted = true;
				_settings.OnboardingVersion = CurrentOnboardingVersion;
				SafeSaveSettings();
			}
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
			_activeOnboardingSettings = null;
		};
		ob.StartTourRequested += delegate
		{
			if (!_isDemoMode)
			{
				_settings.OnboardingCompleted = true;
				_settings.OnboardingVersion = CurrentOnboardingVersion;
				SafeSaveSettings();
			}
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
			_activeOnboardingSettings = null;
			StartTourById(TutorialCatalog.MainTourId);
		};
		ob.StartDemoRequested += delegate
		{
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
			_activeOnboardingSettings = null;
			EnterDemoMode();
		};
		ob.OpenPrivacyHelpRequested += delegate
		{
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
			_activeOnboardingSettings = null;
			NavigateTo("Help", true);
			_helpView.OpenArticleById("auto-delete");
		};
		_onboardingHost.Children.Add(ob);
		_onboardingHost.Visibility = Visibility.Visible;
	}

	private void ShowUpgradeWelcomeBanner()
	{
		_upgradeBannerHost.Children.Clear();
		UpgradeWelcomeBanner banner = new UpgradeWelcomeBanner();
		banner.Margin = new Thickness(DesignTokens.ContentPadding, 14, DesignTokens.ContentPadding, 0);
		banner.StartTourRequested += delegate
		{
			_settings.UpgradeWelcomeDismissed = true;
			SafeSaveSettings();
			_upgradeBannerHost.Children.Clear();
			StartTourById(TutorialCatalog.MainTourId);
		};
		banner.Dismissed += delegate
		{
			_settings.UpgradeWelcomeDismissed = true;
			SafeSaveSettings();
			_upgradeBannerHost.Children.Clear();
		};
		_upgradeBannerHost.Children.Add(banner);
	}

	private void StartTourById(string tourId)
	{
		TutorialDefinition def = TutorialCatalog.FindById(tourId);
		if (def == null) def = TutorialCatalog.GetMainTour();
		_savedThemeBeforeTutorial = DesignTokens.ThemeMode;
		_tutorialOverlay.Start(def, 0);
	}

	private FrameworkElement ResolveSpotlightTarget(string key)
	{
		if (string.IsNullOrEmpty(key)) return null;
		if (key.StartsWith("dashboard.", StringComparison.OrdinalIgnoreCase))
			return _dashboardView.GetSpotlightTarget(key);
		if (key.StartsWith("explorer.", StringComparison.OrdinalIgnoreCase))
			return _explorerView.GetSpotlightTarget(key);
		if (key.StartsWith("analytics.", StringComparison.OrdinalIgnoreCase))
			return _analyticsView.GetSpotlightTarget(key);
		if (key.StartsWith("cleanup.", StringComparison.OrdinalIgnoreCase))
			return _cleanupView.GetSpotlightTarget(key);
		if (key.StartsWith("settings.", StringComparison.OrdinalIgnoreCase))
			return _settingsView.GetSpotlightTarget(key);
		if (key == "nav.duplicates")
			return _rail.GetNavElement("Duplicates");
		if (key == "nav.help")
			return _rail.GetNavElement("Help");
		return null;
	}

	private void OnTutorialAction(string actionKind)
	{
		if (actionKind == "SimulatedCleanup")
		{
			_cleanupView.ShowSimulatedTutorialExample();
		}
		else if (actionKind == "PreviewTheme")
		{
			string toggled = DesignTokens.IsDark ? "Light" : "Dark";
			DesignTokens.SetThemeMode(toggled);
			ShowToast("Previewing " + toggled + " theme (original setting restores when tour closes).", "info");
		}
	}

	private void OnTourClosed(TutorialDefinition def, bool completed)
	{
		if (!string.IsNullOrEmpty(_savedThemeBeforeTutorial) && !string.Equals(DesignTokens.ThemeMode, _savedThemeBeforeTutorial, StringComparison.OrdinalIgnoreCase))
		{
			DesignTokens.SetThemeMode(_savedThemeBeforeTutorial);
		}
		_savedThemeBeforeTutorial = null;

		if (completed && def != null && !_isDemoMode)
		{
			if (def.Id == TutorialCatalog.MainTourId)
				_settings.TourCompleted = true;
			_settings.MarkTutorialCompleted(def.Id);
			SafeSaveSettings();
			_helpView.UpdateSettings(_settings);
			ShowToast("Tutorial complete. Replay anytime from Help & tutorials.", "success");
		}
	}

	private void OnNotificationsClicked()
	{
		List<DriveMetric> activeDrives = _isDemoMode && _demoEnv != null ? _demoEnv.Drives : _drives;
		List<DriveMetric> low = activeDrives.Where(d => d.LowSpace).ToList();
		if (low.Count == 0)
			ShowToast("All monitored drives have healthy free space.", "success");
		else
			ShowToast(low.Count == 1
				? low[0].Root + " needs attention (" + AppServices.FormatGiB(low[0].FreeBytes) + " free)."
				: low.Count + " drives need attention: " + string.Join(", ", low.Select(d => d.Root).ToArray()) + ".", "warning");
	}

	private void ShowToast(string message, string tone)
	{
		_toast.SetMessage(message, tone);
		_toast.Visibility = Visibility.Visible;
	}

	private List<GlobalSearchOverlay.SearchResultItem> BuildSearchItems()
	{
		List<GlobalSearchOverlay.SearchResultItem> list = new List<GlobalSearchOverlay.SearchResultItem>();

		list.Add(new GlobalSearchOverlay.SearchResultItem
		{
			Category = "Guided",
			Title = "Help me free up space",
			Subtitle = "Step-by-step storage recovery assistant",
			Icon = "sparkles",
			Execute = delegate { OpenRecoveryWizard(null); }
		});
		list.Add(new GlobalSearchOverlay.SearchResultItem
		{
			Category = "Action",
			Title = "Scan now",
			Subtitle = "Measure monitored fixed drives (read-only)",
			Icon = "refresh-cw",
			Execute = StartFullScan
		});
		list.Add(new GlobalSearchOverlay.SearchResultItem
		{
			Category = "Action",
			Title = _isDemoMode ? "Exit sample data mode" : "Try with sample data",
			Subtitle = _isDemoMode ? "Return to your real storage reports" : "Explore features safely without scanning your PC",
			Icon = "eye",
			Execute = delegate { if (_isDemoMode) ExitDemoMode(); else EnterDemoMode(); }
		});
		list.Add(new GlobalSearchOverlay.SearchResultItem
		{
			Category = "Action",
			Title = "Start guided tour",
			Subtitle = "Interactive walkthrough of Storage Watch",
			Icon = "compass",
			Execute = delegate { StartTourById(TutorialCatalog.MainTourId); }
		});
		list.Add(new GlobalSearchOverlay.SearchResultItem
		{
			Category = "Action",
			Title = "Switch theme",
			Subtitle = DesignTokens.IsDark ? "Switch to Porcelain Light" : "Switch to Carbon Dark",
			Icon = DesignTokens.IsDark ? "sun" : "moon",
			Execute = delegate
			{
				string next = DesignTokens.IsDark ? "Light" : "Dark";
				DesignTokens.SetThemeMode(next);
				if (!_isDemoMode) { _settings.ThemeMode = next; SafeSaveSettings(); }
			}
		});

		for (int i = 0; i < NavigationRail.DefaultItems.Length; i++)
		{
			NavigationRail.NavItemDef nav = NavigationRail.DefaultItems[i];
			string k = nav.Key;
			list.Add(new GlobalSearchOverlay.SearchResultItem
			{
				Category = "Page",
				Title = nav.Label,
				Subtitle = nav.TooltipHint,
				Icon = nav.Icon,
				Execute = delegate { NavigateTo(k, true); }
			});
		}

		ReportDataset activeReport = _isDemoMode && _demoEnv != null ? _demoEnv.Report : _report;
		if (activeReport != null && activeReport.Rows != null)
		{
			foreach (ReportFolderRow row in activeReport.Rows.Where(r => !r.Removed).OrderByDescending(r => r.SizeBytes).Take(100))
			{
				string p = row.Path;
				list.Add(new GlobalSearchOverlay.SearchResultItem
				{
					Category = "Folder",
					Title = row.Name + "  (" + Analysis.Format(row.SizeBytes) + ")",
					Subtitle = p,
					Icon = "folder",
					Execute = delegate { OpenFolderInExplorer(p); }
				});
			}
		}

		foreach (HelpArticle art in HelpContent.GetArticles())
		{
			string id = art.Id;
			list.Add(new GlobalSearchOverlay.SearchResultItem
			{
				Category = "Help",
				Title = art.Title,
				Subtitle = art.Category,
				Icon = "book-open",
				Execute = delegate
				{
					NavigateTo("Help", true);
					_helpView.OpenArticleById(id);
				}
			});
		}

		return list;
	}

	private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape)
		{
			if (_searchOverlay.IsOpen) { _searchOverlay.Close(); e.Handled = true; return; }
			if (_tutorialOverlay.IsActive) { _tutorialOverlay.Skip(); e.Handled = true; return; }
			if (_onboardingHost.Visibility == Visibility.Visible)
			{
				if (!_isDemoMode)
				{
					_settings.OnboardingCompleted = true;
					_settings.OnboardingVersion = CurrentOnboardingVersion;
					SafeSaveSettings();
				}
				_onboardingHost.Visibility = Visibility.Collapsed;
				_onboardingHost.Children.Clear();
				_activeOnboardingSettings = null;
				e.Handled = true;
				return;
			}
			return;
		}

		if (e.Key == Key.F1)
		{
			OpenContextualHelp();
			e.Handled = true;
			return;
		}

		ModifierKeys mods = Keyboard.Modifiers;
		if ((mods & ModifierKeys.Control) == ModifierKeys.Control)
		{
			if (e.Key == Key.K) { _searchOverlay.Open(); e.Handled = true; }
			else if (e.Key == Key.B) { _rail.SetExpanded(!_rail.IsExpanded); e.Handled = true; }
			else if (e.Key == Key.OemComma) { NavigateTo("Settings", true); e.Handled = true; }
			else if (e.Key == Key.R)
			{
				if (_isDemoMode) { ShowToast("Sample data refreshed.", "info"); }
				else if (_currentPage == "Overview") ReloadReportAndRefresh();
				else if (_currentPage == "Analytics") _analyticsView.RefreshFromDisk(_settings, _drives);
				else if (_currentPage == "History") _historyView.UpdateData(_settings, _report);
				e.Handled = true;
			}
			else if (e.Key == Key.F)
			{
				if (_currentPage == "Overview") _dashboardView.FocusSearch();
				else if (_currentPage == "Explorer") _explorerView.FocusSearch();
				else if (_currentPage == "Developer") _developerView.FocusSearch();
				else if (_currentPage == "Cleanup") _cleanupView.FocusSearch();
				else if (_currentPage == "History") _historyView.FocusSearch();
				else if (_currentPage == "Help") _helpView.FocusSearch();
				e.Handled = true;
			}
		}
		else if ((mods & ModifierKeys.Alt) == ModifierKeys.Alt)
		{
			if (e.SystemKey == Key.Left && _navBack.Count > 0)
			{
				string prev = _navBack[_navBack.Count - 1];
				_navBack.RemoveAt(_navBack.Count - 1);
				_navForward.Add(_currentPage);
				NavigateTo(prev, false);
				e.Handled = true;
			}
			else if (e.SystemKey == Key.Right && _navForward.Count > 0)
			{
				string next = _navForward[_navForward.Count - 1];
				_navForward.RemoveAt(_navForward.Count - 1);
				_navBack.Add(_currentPage);
				NavigateTo(next, false);
				e.Handled = true;
			}
		}
	}

	private void OnWindowStateChanged(object sender, EventArgs e)
	{
		if (WindowState == WindowState.Minimized && _settings.EnableTrayIcon && _settings.MinimizeToTray)
		{
			Hide();
		}
	}

	internal void DisposeForExit()
	{
		if (_disposed) return;
		_disposed = true;
		if (_themeChangedHandler != null)
		{
			DesignTokens.ThemeChanged -= _themeChangedHandler;
			_themeChangedHandler = null;
		}
		_trayService.Dispose();
	}

	private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
	{
		_recoveryView.CancelActiveWork();
		if (!_forceExit && (_isScanning || _explorerView.IsScanning || _duplicatesView.IsScanning))
		{
			CancelFullScan();
			_explorerView.CancelScan();
			_duplicatesView.CancelScan();
			ShowToast("Canceling active scan — close again once stopped.", "warning");
			e.Cancel = true;
			return;
		}
		DisposeForExit();
	}

	private void SafeSaveSettings()
	{
		if (_isDemoMode) return;
		try { _settings.Save(); }
		catch { }
	}
}
