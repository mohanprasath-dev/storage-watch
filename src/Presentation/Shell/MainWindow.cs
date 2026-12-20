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
// Hosts native WindowChrome title bar, collapsible NavigationRail, all 9 redesigned views,
// Ctrl+K Global Search, NotificationToast host, interactive TutorialOverlay, Onboarding & v2->v3 Upgrade welcome.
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

	private readonly TrayService _trayService;

	private readonly List<string> _navBack = new List<string>();
	private readonly List<string> _navForward = new List<string>();
	private string _currentPage = "Overview";
	private bool _isScanning;
	private CancellationTokenSource _scanCts;
	private bool _forceExit;
	private string _savedThemeBeforeTutorial;

	internal MainWindow(Settings settings, List<DriveMetric> initialDrives)
	{
		_settings = settings ?? new Settings();
		_drives = initialDrives ?? new List<DriveMetric>();

		Title = "Storage Watch";
		Width = 1360;
		Height = 820;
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

		// Main shell layout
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
			_settings.SidebarExpanded = expanded;
			SafeSaveSettings();
		};
		Grid.SetColumn(_rail, 0);
		body.Children.Add(_rail);

		Grid contentStack = new Grid();
		contentStack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		contentStack.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		_upgradeBannerHost = new StackPanel();
		Grid.SetRow(_upgradeBannerHost, 0);
		contentStack.Children.Add(_upgradeBannerHost);

		_pageHost = new ContentControl();
		_pageHost.Focusable = false;
		Grid.SetRow(_pageHost, 1);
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

		Content = rootLayer;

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

		DesignTokens.ThemeChanged += delegate { _trayService.UpdateThemeIcon(); };
		PreviewKeyDown += OnWindowPreviewKeyDown;
		Closing += OnWindowClosing;
		StateChanged += OnWindowStateChanged;

		// Load report & bind initial state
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

	private void WireViewEvents()
	{
		_dashboardView.ScanRequested += StartFullScan;
		_dashboardView.CancelScanRequested += CancelFullScan;
		_dashboardView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_dashboardView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };

		_developerView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_developerView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };

		_historyView.AnalyzeFolderRequested += OpenFolderInExplorer;

		_cleanupView.AnalyzeFolderRequested += OpenFolderInExplorer;
		_cleanupView.ScanRequested += StartFullScan;
		_cleanupView.ToastRequested += ShowToast;
		_cleanupView.CleanupCompleted += ReloadReportAndRefresh;

		_helpView.StartTourRequested += StartTourById;

		_settingsView.SettingsSaved += delegate(Settings updated)
		{
			ApplyUpdatedSettings(updated);
			ShowToast("Settings saved.", "success");
		};
		_settingsView.ThemePreviewRequested += delegate(string mode)
		{
			_settings.ThemeMode = mode;
			DesignTokens.SetThemeMode(mode);
			SafeSaveSettings();
		};
		_settingsView.SidebarPreferenceChanged += delegate(bool expanded)
		{
			_settings.SidebarExpanded = expanded;
			_rail.SetExpanded(expanded);
			SafeSaveSettings();
		};
		_settingsView.ReplayOnboardingRequested += delegate { ShowOnboarding(0); };
		_settingsView.StartTourRequested += delegate { StartTourById(TutorialCatalog.MainTourId); };
		_settingsView.NavigateRequested += delegate(string page) { NavigateTo(page, true); };
		_settingsView.ToastRequested += ShowToast;
	}

	internal void NavigateTo(string page, bool recordHistory)
	{
		if (string.IsNullOrEmpty(page)) page = "Overview";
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
			_analyticsView.RefreshFromDisk(_settings, _drives);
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
			_settingsView.LoadSettings(_settings);
			_pageHost.Content = _settingsView;
		}
		else if (string.Equals(page, "Help", StringComparison.OrdinalIgnoreCase))
		{
			_helpView.UpdateSettings(_settings);
			_pageHost.Content = _helpView;
		}
		else
		{
			_currentPage = "Overview";
			_rail.SetActive("Overview");
			_pageHost.Content = _dashboardView;
		}
	}

	internal void OpenFolderInExplorer(string path)
	{
		NavigateTo("Explorer", true);
		if (!string.IsNullOrEmpty(path))
			_explorerView.AnalyzePath(path);
	}

	private void ReloadReportAndRefresh()
	{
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
		if (_isScanning) return;
		_isScanning = true;
		_scanCts = new CancellationTokenSource();
		CancellationToken token = _scanCts.Token;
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
						if (_isScanning)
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
				_isScanning = false;
				if (_scanCts != null) { _scanCts.Dispose(); _scanCts = null; }
				_dashboardView.SetScanningState(false, lastCount);
				ReloadReportAndRefresh();
				if (canceled)
					ShowToast("Scan canceled. Previous report remains intact.", "warning");
				else if (!string.IsNullOrEmpty(errorMsg))
					ShowToast("Scan failed: " + errorMsg, "critical");
				else
					ShowToast("Scan complete.", "success");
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
		OnboardingView ob = new OnboardingView(_settings);
		ob.ShowStep(stepIndex);
		ob.ThemeChangedRequested += delegate(string mode)
		{
			_settings.ThemeMode = mode;
			DesignTokens.SetThemeMode(mode);
			SafeSaveSettings();
		};
		ob.Completed += delegate(bool startScan)
		{
			_settings.OnboardingCompleted = true;
			_settings.OnboardingVersion = CurrentOnboardingVersion;
			_settings.UpgradeWelcomeDismissed = true;
			SafeSaveSettings();
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
			ReloadReportAndRefresh();
			if (startScan)
				StartFullScan();
		};
		ob.Skipped += delegate
		{
			_settings.OnboardingCompleted = true;
			_settings.OnboardingVersion = CurrentOnboardingVersion;
			SafeSaveSettings();
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
		};
		ob.StartTourRequested += delegate
		{
			_settings.OnboardingCompleted = true;
			_settings.OnboardingVersion = CurrentOnboardingVersion;
			SafeSaveSettings();
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
			StartTourById(TutorialCatalog.MainTourId);
		};
		ob.OpenPrivacyHelpRequested += delegate
		{
			_onboardingHost.Visibility = Visibility.Collapsed;
			_onboardingHost.Children.Clear();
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
		banner.Margin = new Thickness(DesignTokens.ContentPadding, 16, DesignTokens.ContentPadding, 0);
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
		_savedThemeBeforeTutorial = _settings.ThemeMode;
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

		if (completed && def != null)
		{
			if (def.Id == TutorialCatalog.MainTourId)
				_settings.TourCompleted = true;
			_settings.MarkTutorialCompleted(def.Id);
			SafeSaveSettings();
			_helpView.UpdateSettings(_settings);
			ShowToast("Tutorial complete. Replay anytime from Help & Tutorials.", "success");
		}
	}

	private void OnNotificationsClicked()
	{
		List<DriveMetric> low = _drives.Where(d => d.LowSpace).ToList();
		if (low.Count == 0)
			ShowToast("All monitored drives have healthy free space.", "success");
		else
			ShowToast("You're running low on space on " + string.Join(", ", low.Select(d => d.Root).ToArray()) + ".", "warning");
	}

	private void ShowToast(string message, string tone)
	{
		_toast.SetMessage(message, tone);
		_toast.Visibility = Visibility.Visible;
	}

	private List<GlobalSearchOverlay.SearchResultItem> BuildSearchItems()
	{
		List<GlobalSearchOverlay.SearchResultItem> list = new List<GlobalSearchOverlay.SearchResultItem>();

		for (int i = 0; i < NavigationRail.DefaultItems.Length; i++)
		{
			NavigationRail.NavItemDef nav = NavigationRail.DefaultItems[i];
			string k = nav.Key;
			list.Add(new GlobalSearchOverlay.SearchResultItem
			{
				Category = "Page",
				Title = nav.Label,
				Subtitle = "Go to " + nav.Label,
				Icon = nav.Icon,
				Execute = delegate { NavigateTo(k, true); }
			});
		}

		list.Add(new GlobalSearchOverlay.SearchResultItem
		{
			Category = "Action",
			Title = "Scan now",
			Subtitle = "Measure monitored fixed drives",
			Icon = "refresh-cw",
			Execute = StartFullScan
		});
		list.Add(new GlobalSearchOverlay.SearchResultItem
		{
			Category = "Action",
			Title = "Start guided tour",
			Subtitle = "Interactive 10-step walkthrough",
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
				_settings.ThemeMode = next;
				DesignTokens.SetThemeMode(next);
				SafeSaveSettings();
			}
		});

		if (_report != null && _report.Rows != null)
		{
			foreach (ReportFolderRow row in _report.Rows.Where(r => !r.Removed).OrderByDescending(r => r.SizeBytes).Take(120))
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
			return;
		}

		if (e.Key == Key.F1)
		{
			NavigateTo("Help", true);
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
				if (_currentPage == "Overview") ReloadReportAndRefresh();
				else if (_currentPage == "Analytics") _analyticsView.RefreshFromDisk(_settings, _drives);
				else if (_currentPage == "History") _historyView.UpdateData(_settings, _report);
				ShowToast("View refreshed.", "info");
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

	private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
	{
		if (!_forceExit && (_isScanning || _explorerView.IsScanning || _duplicatesView.IsScanning))
		{
			CancelFullScan();
			_explorerView.CancelScan();
			_duplicatesView.CancelScan();
			ShowToast("Canceling active scan — close again once stopped.", "warning");
			e.Cancel = true;
			return;
		}
		_trayService.Dispose();
	}

	private void SafeSaveSettings()
	{
		try { _settings.Save(); }
		catch { }
	}
}
