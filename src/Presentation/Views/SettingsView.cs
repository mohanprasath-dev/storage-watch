using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// Structured Settings workspace for Storage Watch v3.0 with 9 functional sections,
// live visual Theme Preview cards, scheduled task integration, exclusion validation,
// safety guarantees, and an explicit Save / Reset unsaved bar. Safe C# 5 syntax.
internal sealed class SettingsView : Grid
{
	private const string RepoUrl = "https://github.com/mohanprasath-dev/storage-watch";
	private const string DefaultSaveHint = "Changes save immediately for appearance; click Save for monitoring & numeric preferences.";
	private const string DemoSaveHint = "Sample data mode — settings, monitored drives, scheduled tasks, and exports are read-only.";

	private static readonly string[] SectionTitles = new string[]
	{
		"General",
		"Appearance",
		"Monitoring",
		"Notifications",
		"Analysis",
		"History",
		"Cleanup and safety",
		"Help and onboarding",
		"About"
	};

	private static readonly string[] SectionIcons = new string[]
	{
		"settings",
		"sun",
		"hard-drive",
		"bell",
		"layers",
		"history",
		"shield-check",
		"help-circle",
		"info"
	};

	private static readonly string[] DefaultPages = new string[]
	{
		"Overview",
		"Explorer",
		"Analytics",
		"Duplicates",
		"Developer",
		"Cleanup",
		"History"
	};

	private Settings _settings = new Settings();
	private int _selectedSection;
	private bool _loading;
	private bool _themeHooked;
	private bool _isDemoMode;
	private bool _notifyHourChangedByUser;
	private bool _schedulerBusy;
	private int _scheduleQueryGeneration;
	private bool _hasQueriedLiveSchedule;

	private bool IsEffectivelyDemo { get { return _isDemoMode || AppExecutionContext.IsSampleMode; } }

	// Shell layout controls
	private readonly List<Border> _navItems = new List<Border>();
	private readonly List<TextBlock> _navLabels = new List<TextBlock>();
	private readonly List<ContentControl> _navIcons = new List<ContentControl>();
	private readonly ScrollViewer _contentScroll;
	private readonly TextBlock _saveStatusText;
	private readonly Button _saveBtn;
	private readonly Button _resetBtn;

	// General section controls
	private ComboBox _defaultPageCombo;
	private CheckBox _minimizeToTrayToggle;
	private CheckBox _enableTrayToggle;

	// Appearance section controls
	private FrameworkElement _appearanceTarget;
	private readonly Dictionary<string, Border> _themeCards = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, string> _themeCardTitles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, Border> _themeCheckBadges = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);
	private CheckBox _sidebarExpandedToggle;
	private CheckBox _reducedMotionToggle;
	private Border _highContrastBadge;

	// Monitoring section controls
	private FrameworkElement _monitoringTarget;
	private Border _monitoringDemoNotice;
	private StackPanel _drivesListHost;
	private List<CheckBox> _driveCheckboxes = new List<CheckBox>();
	private List<string> _driveRoots = new List<string>();
	private Button _saveDrivesBtn;
	private Button _enableTaskBtn;
	private Button _disableTaskBtn;
	private TextBlock _driveStatusText;
	private TextBlock _scheduleStatusText;
	private Border _scheduleStateBadge;
	private TextBox _scanIntervalBox;
	private ComboBox _notifyHourCombo;

	// Notifications section controls
	private TextBox _lowSpaceBox;
	private TextBox _suddenDropBox;
	private TextBox _cooldownBox;
	private CheckBox _quietHoursToggle;
	private ComboBox _quietStartCombo;
	private ComboBox _quietEndCombo;

	// Analysis section controls
	private CheckBox _fastScanToggle;
	private TextBox _maxLargestBox;
	private TextBox _excludedPathsBox;
	private TextBlock _exclusionValidationText;

	// History section controls
	private TextBox _snapshotRetentionBox;
	private TextBox _freeLogDaysBox;
	private TextBox _reportsDirDisplay;
	private Button _openReportsBtn;
	private Button _exportCsvBtn;

	// Cleanup & Safety section controls
	private Button _openConfigFolderBtn;

	// Help & Onboarding section controls
	private Button _resetTutorialBtn;

	// About section controls
	private ContentControl _aboutLogoHost;
	private Button _copyDiagnosticsBtn;

	// Cached section panels
	private readonly UIElement[] _sectionPanels = new UIElement[9];

	internal event Action<Settings> SettingsSaved;
	internal event Action<string> ThemePreviewRequested;
	internal event Action<bool> SidebarPreferenceChanged;
	internal event Action ReplayOnboardingRequested;
	internal event Action StartTourRequested;
	internal event Action<string> NavigateRequested;
	internal event Action<string, string> ToastRequested;

	internal SettingsView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		UIElement header = UiKit.MakePageHeader(
			"Settings",
			"Configure appearance, monitoring, notifications, safety, and local data.",
			null);
		SetRow(header, 0);
		Children.Add(header);

		// Two-column workspace: left 200px nav + right scrollable content
		Grid workspace = new Grid();
		workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(228) });
		workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border navPanel = BuildLeftNav();
		navPanel.Margin = new Thickness(0, 0, 20, 0);
		SetColumn(navPanel, 0);
		workspace.Children.Add(navPanel);

		_contentScroll = new ScrollViewer();
		_contentScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		_contentScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		_contentScroll.Padding = new Thickness(0, 0, 8, 16);
		SetColumn(_contentScroll, 1);
		workspace.Children.Add(_contentScroll);

		SetRow(workspace, 1);
		Children.Add(workspace);

		// Explicit Save / Reset unsaved bar
		Border saveBar = new Border();
		saveBar.CornerRadius = DesignTokens.RadiusInput;
		saveBar.BorderThickness = new Thickness(1);
		saveBar.Padding = new Thickness(18, 12, 14, 12);
		saveBar.Margin = new Thickness(0, 14, 0, 0);
		saveBar.SetResourceReference(Border.BackgroundProperty, "SurfaceElevatedBrush");
		saveBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid sg = new Grid();
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_saveStatusText = UiKit.MakeText(DefaultSaveHint, 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
		_saveStatusText.TextWrapping = TextWrapping.Wrap;
		_saveStatusText.VerticalAlignment = VerticalAlignment.Center;
		_saveStatusText.Margin = new Thickness(0, 0, 16, 0);
		SetColumn(_saveStatusText, 0);
		sg.Children.Add(_saveStatusText);

		StackPanel barBtns = new StackPanel();
		barBtns.Orientation = Orientation.Horizontal;
		barBtns.VerticalAlignment = VerticalAlignment.Center;

		_resetBtn = UiKit.MakeSecondaryButton("Reset unsaved", "rotate-ccw", delegate
		{
			ApplySettingsToControls(_settings);
			SetSaveStatus(IsEffectivelyDemo ? DemoSaveHint : "Unsaved changes reverted.", "TextMutedBrush");
		});
		_resetBtn.Height = 36;
		_resetBtn.Margin = new Thickness(0, 0, 8, 0);
		barBtns.Children.Add(_resetBtn);

		_saveBtn = UiKit.MakePrimaryButton("Save", "check", delegate
		{
			SaveChanges();
		});
		_saveBtn.Height = 36;
		_saveBtn.Padding = new Thickness(18, 0, 18, 0);
		barBtns.Children.Add(_saveBtn);

		SetColumn(barBtns, 1);
		sg.Children.Add(barBtns);

		saveBar.Child = sg;
		SetRow(saveBar, 2);
		Children.Add(saveBar);

		BuildAllSections();
		LoadSettings(_settings);
		SelectSection(0);

		Loaded += delegate
		{
			HookTheme();
			ApplyDemoModeState();
			if (!IsEffectivelyDemo && !_hasQueriedLiveSchedule)
				RefreshLiveSchedulerStatusAsync();
		};
		Unloaded += delegate { UnhookTheme(); };
		HookTheme();
	}

	internal void SetDemoMode(bool isDemo)
	{
		_isDemoMode = isDemo;
		ApplyDemoModeState();
		RefreshDrivesList();
		_sectionPanels[6] = BuildCleanupSafetySection();
		if (_selectedSection == 6)
			_contentScroll.Content = _sectionPanels[6];
		UpdateReportsDirDisplay();
		if (IsEffectivelyDemo)
		{
			_scheduleQueryGeneration++;
			SetScheduleBadge("Read-only", "SurfaceSecondaryBrush", "TextMutedBrush");
			if (_scheduleStatusText != null)
			{
				_scheduleStatusText.Text = "Sample data mode: live Task Scheduler status is hidden and task changes are disabled.";
				_scheduleStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
			}
			SetSaveStatus(DemoSaveHint, "WarningFgBrush");
		}
		else
		{
			SetSaveStatus(DefaultSaveHint, "TextSecondaryBrush");
			RefreshLiveSchedulerStatusAsync();
		}
	}

	private void ApplyDemoModeState()
	{
		bool allowWrite = !IsEffectivelyDemo;
		if (_saveBtn != null) _saveBtn.IsEnabled = allowWrite;
		if (_resetBtn != null) _resetBtn.IsEnabled = allowWrite;
		if (_saveDrivesBtn != null) _saveDrivesBtn.IsEnabled = allowWrite;
		if (_enableTaskBtn != null) _enableTaskBtn.IsEnabled = allowWrite && !_schedulerBusy;
		if (_disableTaskBtn != null) _disableTaskBtn.IsEnabled = allowWrite && !_schedulerBusy;
		if (_openReportsBtn != null) _openReportsBtn.IsEnabled = allowWrite;
		if (_exportCsvBtn != null) _exportCsvBtn.IsEnabled = allowWrite;
		if (_openConfigFolderBtn != null) _openConfigFolderBtn.IsEnabled = allowWrite;
		if (_resetTutorialBtn != null) _resetTutorialBtn.IsEnabled = allowWrite;
		if (_copyDiagnosticsBtn != null) _copyDiagnosticsBtn.IsEnabled = allowWrite;
		if (_monitoringDemoNotice != null)
			_monitoringDemoNotice.Visibility = allowWrite ? Visibility.Collapsed : Visibility.Visible;
	}

	private void UpdateReportsDirDisplay()
	{
		if (_reportsDirDisplay == null)
			return;
		_reportsDirDisplay.Text = IsEffectivelyDemo ? "Sample data mode (no real report folder accessed)" : Policy.Data;
	}

	private void HookTheme()
	{
		if (_themeHooked)
			return;
		_themeHooked = true;
		DesignTokens.ThemeChanged += OnThemeChanged;
	}

	private void UnhookTheme()
	{
		if (!_themeHooked)
			return;
		_themeHooked = false;
		DesignTokens.ThemeChanged -= OnThemeChanged;
	}

	private void OnThemeChanged(object sender, EventArgs e)
	{
		UpdateThemePreviewSelection(DesignTokens.ThemeMode);
		UpdateHighContrastBadge();
		if (_aboutLogoHost != null)
		{
			BrandAssets.LogoVariant variant = DesignTokens.IsDark
				? BrandAssets.LogoVariant.PastelOnCarbon
				: BrandAssets.LogoVariant.CarbonOnPorcelain;
			_aboutLogoHost.Content = BrandAssets.CreateLogo(56, variant);
		}
		UpdateNavVisuals();
	}

	internal void LoadSettings(Settings settings)
	{
		_settings = settings ?? new Settings();
		ApplyDemoModeState();
		RefreshDrivesList();
		ApplySettingsToControls(_settings);
		UpdateReportsDirDisplay();
		_sectionPanels[6] = BuildCleanupSafetySection();
		if (_selectedSection == 6)
			_contentScroll.Content = _sectionPanels[6];
		SetSaveStatus(IsEffectivelyDemo ? DemoSaveHint : DefaultSaveHint, IsEffectivelyDemo ? "WarningFgBrush" : "TextSecondaryBrush");
		if (!IsEffectivelyDemo)
			RefreshLiveSchedulerStatusAsync();
	}

	internal void SelectSection(int index)
	{
		int clamped = index < 0 ? 0 : (index >= SectionTitles.Length ? SectionTitles.Length - 1 : index);
		_selectedSection = clamped;
		UpdateNavVisuals();
		if (_sectionPanels[clamped] != null)
		{
			_contentScroll.Content = _sectionPanels[clamped];
			_contentScroll.ScrollToTop();
		}
		if (clamped == 2 && !IsEffectivelyDemo)
			RefreshLiveSchedulerStatusAsync();
	}

	internal FrameworkElement GetSpotlightTarget(string key)
	{
		if (string.Equals(key, "settings.appearance", StringComparison.OrdinalIgnoreCase))
		{
			if (_selectedSection != 1)
				SelectSection(1);
			return _appearanceTarget;
		}
		if (string.Equals(key, "settings.monitoring", StringComparison.OrdinalIgnoreCase))
		{
			if (_selectedSection != 2)
				SelectSection(2);
			return _monitoringTarget;
		}
		return null;
	}

	private Border BuildLeftNav()
	{
		Border navWrap = new Border();
		navWrap.VerticalAlignment = VerticalAlignment.Top;
		navWrap.CornerRadius = DesignTokens.RadiusPanel;
		navWrap.BorderThickness = new Thickness(1);
		navWrap.Padding = new Thickness(6);
		navWrap.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		navWrap.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel list = new StackPanel();
		_navItems.Clear();
		_navLabels.Clear();
		_navIcons.Clear();

		for (int i = 0; i < SectionTitles.Length; i++)
		{
			int idx = i;
			Border item = new Border();
			item.CornerRadius = new CornerRadius(9);
			item.Padding = new Thickness(10, 9, 10, 9);
			item.Margin = i > 0 ? new Thickness(0, 2, 0, 0) : new Thickness(0);
			item.Cursor = Cursors.Hand;
			item.Focusable = true;
			item.Background = Brushes.Transparent;
			AutomationProperties.SetName(item, SectionTitles[i] + " settings");

			StackPanel sp = new StackPanel();
			sp.Orientation = Orientation.Horizontal;

			ContentControl icHost = new ContentControl();
			icHost.Focusable = false;
			icHost.VerticalAlignment = VerticalAlignment.Center;
			icHost.Margin = new Thickness(0, 0, 10, 0);
			sp.Children.Add(icHost);

			TextBlock lbl = UiKit.MakeText(SectionTitles[i], 13, FontWeights.Medium, "TextSecondaryBrush", false);
			lbl.VerticalAlignment = VerticalAlignment.Center;
			lbl.TextTrimming = TextTrimming.CharacterEllipsis;
			sp.Children.Add(lbl);

			item.Child = sp;
			item.MouseLeftButtonUp += delegate { SelectSection(idx); };
			item.MouseEnter += delegate
			{
				if (_selectedSection != idx)
					item.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
			};
			item.MouseLeave += delegate
			{
				if (_selectedSection != idx)
					item.Background = Brushes.Transparent;
			};
			item.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.Enter || e.Key == Key.Space)
				{
					SelectSection(idx);
					e.Handled = true;
				}
			};

			_navItems.Add(item);
			_navLabels.Add(lbl);
			_navIcons.Add(icHost);
			list.Children.Add(item);
		}

		navWrap.Child = list;
		return navWrap;
	}

	private void UpdateNavVisuals()
	{
		for (int i = 0; i < _navItems.Count; i++)
		{
			bool active = (i == _selectedSection);
			string fgKey = active ? "NavActiveFgBrush" : "TextSecondaryBrush";
			if (active)
				_navItems[i].SetResourceReference(Border.BackgroundProperty, "NavActiveBgBrush");
			else
				_navItems[i].Background = Brushes.Transparent;

			_navLabels[i].SetResourceReference(TextBlock.ForegroundProperty, fgKey);
			_navIcons[i].Content = IconLibrary.CreateIconElement(SectionIcons[i], 15, fgKey, 1.8);
			AutomationProperties.SetName(_navItems[i], SectionTitles[i] + " settings" + (active ? " (selected)" : string.Empty));
		}
	}

	private void BuildAllSections()
	{
		_sectionPanels[0] = BuildGeneralSection();
		_sectionPanels[1] = BuildAppearanceSection();
		_sectionPanels[2] = BuildMonitoringSection();
		_sectionPanels[3] = BuildNotificationsSection();
		_sectionPanels[4] = BuildAnalysisSection();
		_sectionPanels[5] = BuildHistorySection();
		_sectionPanels[6] = BuildCleanupSafetySection();
		_sectionPanels[7] = BuildHelpOnboardingSection();
		_sectionPanels[8] = BuildAboutSection();
	}

	private UIElement BuildGeneralSection()
	{
		StackPanel sp = new StackPanel();

		_defaultPageCombo = new ComboBox();
		Style comboStyle = UiKit.FindStyle("SwComboBox");
		if (comboStyle != null)
			_defaultPageCombo.Style = comboStyle;
		_defaultPageCombo.Width = 170;
		for (int i = 0; i < DefaultPages.Length; i++)
			_defaultPageCombo.Items.Add(DefaultPages[i]);
		AutomationProperties.SetName(_defaultPageCombo, "Default landing screen");

		_enableTrayToggle = MakeToggle("Enable system tray icon");
		_minimizeToTrayToggle = MakeToggle("Minimize to system tray");

		bool isPortable = AppServices.IsPortableMode();
		Border portableBadge = UiKit.MakeStatusBadge(isPortable ? "Portable mode" : "Per-user mode", isPortable ? "info" : "neutral");

		TextBlock startupNote = UiKit.MakeText(
			"Storage Watch does not add hidden Windows autorun registry keys. For background daily checks, use the per-user Task Scheduler job under Monitoring.",
			12.5, FontWeights.Normal, "TextSecondaryBrush", false);
		startupNote.TextWrapping = TextWrapping.Wrap;
		startupNote.LineHeight = 18;

		Button goMonitoringBtn = UiKit.MakeGhostButton("Open Monitoring", "arrow-right", delegate
		{
			SelectSection(2);
		});
		goMonitoringBtn.HorizontalAlignment = HorizontalAlignment.Left;
		goMonitoringBtn.Margin = new Thickness(-8, 6, 0, 0);

		StackPanel startupWrap = new StackPanel();
		startupWrap.Children.Add(startupNote);
		startupWrap.Children.Add(goMonitoringBtn);

		sp.Children.Add(UiKit.MakeSettingsSection(
			"General",
			"Startup behavior, system tray integration, and storage mode.",
			UiKit.MakeSettingRow(
				"Default landing screen",
				"Choose which workspace opens when you launch Storage Watch.",
				_defaultPageCombo),
			UiKit.MakeSettingRow(
				"Enable system tray icon",
				"Shows a monochrome tray icon for quick access and free-space checks.",
				_enableTrayToggle),
			UiKit.MakeSettingRow(
				"Minimize to system tray",
				"When the tray icon is enabled, minimizing hides the window to the notification area.",
				_minimizeToTrayToggle),
			UiKit.MakeSettingRow(
				"Start with Windows",
				"Honest scheduling using Windows Task Scheduler rather than autorun registry keys.",
				startupWrap),
			UiKit.MakeSettingRow(
				"Runtime mode",
				isPortable
					? "Detected StorageWatch.portable next to the executable; data stays inside the portable Reports folder."
					: "Data and settings are stored under your local Windows profile folder.",
				portableBadge)));

		return sp;
	}

	private UIElement BuildAppearanceSection()
	{
		StackPanel sp = new StackPanel();

		// Visual theme preview cards
		StackPanel themeCardBody = new StackPanel();

		UniformGrid swatchGrid = new UniformGrid();
		swatchGrid.Columns = 3;
		swatchGrid.Margin = new Thickness(0, 4, 0, 4);

		Border lightCard = BuildThemePreviewCard("Light", "Porcelain Light", "Bright calm neutral canvas", false);
		lightCard.Margin = new Thickness(0, 0, 8, 0);
		swatchGrid.Children.Add(lightCard);

		Border darkCard = BuildThemePreviewCard("Dark", "Carbon Dark", "Low-glare dark neutral canvas", false);
		darkCard.Margin = new Thickness(4, 0, 4, 0);
		swatchGrid.Children.Add(darkCard);

		Border systemCard = BuildThemePreviewCard("System", "Follow system", "Matches Windows appearance", true);
		systemCard.Margin = new Thickness(8, 0, 0, 0);
		swatchGrid.Children.Add(systemCard);

		themeCardBody.Children.Add(swatchGrid);

		Border themeSection = UiKit.MakeSettingsSection(
			"Theme",
			"Changes apply immediately across the application.",
			themeCardBody);
		_appearanceTarget = themeSection;
		themeSection.Margin = new Thickness(0, 0, 0, 16);
		sp.Children.Add(themeSection);

		_sidebarExpandedToggle = MakeToggle("Keep navigation sidebar expanded by default");
		_sidebarExpandedToggle.Click += delegate
		{
			if (_loading) return;
			bool expanded = (_sidebarExpandedToggle.IsChecked == true);
			_settings.SidebarExpanded = expanded;
			Action<bool> h = SidebarPreferenceChanged;
			if (h != null)
				h(expanded);
		};

		_reducedMotionToggle = MakeToggle("Reduced motion");
		_reducedMotionToggle.Click += delegate
		{
			if (_loading) return;
			bool rm = (_reducedMotionToggle.IsChecked == true);
			DesignTokens.ReducedMotion = rm;
			if (IsEffectivelyDemo)
			{
				RaiseToast(rm ? "Reduced motion preview enabled (not saved in sample mode)." : "Standard transitions preview enabled (not saved in sample mode).", "info");
				return;
			}
			string blockReason;
			if (!AppExecutionContext.GuardProductionOperation("save reduced motion preference", out blockReason))
			{
				RaiseToast(blockReason, "warning");
				return;
			}
			_settings.ReducedMotion = rm;
			try { _settings.Save(); } catch { }
			RaiseToast(rm ? "Reduced motion enabled." : "Standard transitions enabled.", "info");
		};

		_highContrastBadge = UiKit.MakeStatusBadge(
			DesignTokens.IsHighContrast ? "High Contrast active" : "Standard contrast",
			DesignTokens.IsHighContrast ? "warning" : "neutral");

		sp.Children.Add(UiKit.MakeSettingsSection(
			"Layout & Accessibility",
			"Navigation rail width, animations, and Windows contrast mode.",
			UiKit.MakeSettingRow(
				"Sidebar expanded by default",
				"Show full text labels next to icons in the left navigation rail.",
				_sidebarExpandedToggle),
			UiKit.MakeSettingRow(
				"Reduced motion",
				"Disable non-essential transition animations across views and dialogs.",
				_reducedMotionToggle),
			UiKit.MakeSettingRow(
				"High-contrast detection",
				"Storage Watch automatically adapts to Windows High Contrast themes when enabled.",
				_highContrastBadge)));

		return sp;
	}

	private Border BuildThemePreviewCard(string mode, string title, string subtitle, bool splitPreview)
	{
		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusPanel;
		card.BorderThickness = new Thickness(2);
		card.Padding = new Thickness(12);
		card.Cursor = Cursors.Hand;
		card.Focusable = true;
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		AutomationProperties.SetName(card, title + " theme");

		StackPanel sp = new StackPanel();

		// Mini UI preview swatch using exact approved brand palette hex colors
		Border preview = new Border();
		preview.Height = 76;
		preview.CornerRadius = new CornerRadius(10);
		preview.ClipToBounds = true;
		preview.BorderThickness = new Thickness(1);
		preview.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		if (splitPreview)
		{
			Grid split = new Grid();
			split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

			FrameworkElement leftHalf = BuildMiniAppSwatch(false);
			SetColumn(leftHalf, 0);
			split.Children.Add(leftHalf);

			FrameworkElement rightHalf = BuildMiniAppSwatch(true);
			SetColumn(rightHalf, 1);
			split.Children.Add(rightHalf);

			Border midLine = new Border();
			midLine.Width = 1;
			midLine.HorizontalAlignment = HorizontalAlignment.Right;
			midLine.Background = DesignTokens.BrushFromHex("#888A90");
			SetColumn(midLine, 0);
			split.Children.Add(midLine);

			preview.Child = split;
		}
		else
		{
			preview.Child = BuildMiniAppSwatch(string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase));
		}

		sp.Children.Add(preview);

		// Title + active check badge
		Grid bottom = new Grid();
		bottom.Margin = new Thickness(2, 10, 2, 0);
		bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel labels = new StackPanel();
		labels.Children.Add(UiKit.MakeText(title, 13, FontWeights.SemiBold, "TextPrimaryBrush", false));
		TextBlock sub = UiKit.MakeText(subtitle, 11, FontWeights.Normal, "TextMutedBrush", false);
		sub.TextWrapping = TextWrapping.Wrap;
		sub.Margin = new Thickness(0, 1, 0, 0);
		labels.Children.Add(sub);
		SetColumn(labels, 0);
		bottom.Children.Add(labels);

		Border checkBadge = new Border();
		checkBadge.Width = 20;
		checkBadge.Height = 20;
		checkBadge.CornerRadius = new CornerRadius(10);
		checkBadge.VerticalAlignment = VerticalAlignment.Top;
		checkBadge.SetResourceReference(Border.BackgroundProperty, "NavActiveBgBrush");
		FrameworkElement ck = IconLibrary.CreateIconElement("check", 12, "NavActiveFgBrush", 2.4);
		ck.HorizontalAlignment = HorizontalAlignment.Center;
		ck.VerticalAlignment = VerticalAlignment.Center;
		checkBadge.Child = ck;
		checkBadge.Visibility = Visibility.Collapsed;
		SetColumn(checkBadge, 1);
		bottom.Children.Add(checkBadge);

		sp.Children.Add(bottom);
		card.Child = sp;

		card.MouseLeftButtonUp += delegate { ApplyThemeSelection(mode); };
		card.KeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.Key == Key.Enter || e.Key == Key.Space)
			{
				ApplyThemeSelection(mode);
				e.Handled = true;
			}
		};

		_themeCards[mode] = card;
		_themeCardTitles[mode] = title;
		_themeCheckBadges[mode] = checkBadge;
		return card;
	}

	private static FrameworkElement BuildMiniAppSwatch(bool dark)
	{
		Grid g = new Grid();
		g.Background = DesignTokens.BrushFromHex(dark ? "#191A1D" : "#F7F8F6");
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border rail = new Border();
		rail.Background = DesignTokens.BrushFromHex(dark ? "#232426" : "#EFF1EE");
		StackPanel railDots = new StackPanel { Margin = new Thickness(6, 10, 6, 0) };
		for (int i = 0; i < 3; i++)
		{
			Border d = new Border();
			d.Height = 4;
			d.CornerRadius = new CornerRadius(2);
			d.Margin = new Thickness(0, 0, 0, 6);
			d.Background = DesignTokens.BrushFromHex(i == 0 ? (dark ? "#F5F5F3" : "#191A1D") : (dark ? "#4A4B52" : "#CFD2CF"));
			railDots.Children.Add(d);
		}
		rail.Child = railDots;
		SetColumn(rail, 0);
		g.Children.Add(rail);

		Grid main = new Grid { Margin = new Thickness(8, 10, 8, 8) };
		main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
		main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		UniformGrid kpis = new UniformGrid { Columns = 2 };
		Border k1 = new Border
		{
			CornerRadius = new CornerRadius(4),
			Margin = new Thickness(0, 0, 3, 0),
			Background = DesignTokens.BrushFromHex(DesignTokens.PowderBlueHex)
		};
		Border k2 = new Border
		{
			CornerRadius = new CornerRadius(4),
			Margin = new Thickness(3, 0, 0, 0),
			Background = DesignTokens.BrushFromHex(DesignTokens.SoftSageHex)
		};
		kpis.Children.Add(k1);
		kpis.Children.Add(k2);
		SetRow(kpis, 0);
		main.Children.Add(kpis);

		Border surface = new Border();
		surface.CornerRadius = new CornerRadius(4);
		surface.Margin = new Thickness(0, 6, 0, 0);
		surface.Background = DesignTokens.BrushFromHex(dark ? "#222326" : "#FFFFFF");
		surface.BorderBrush = DesignTokens.BrushFromHex(dark ? "#38393E" : "#E6E8E5");
		surface.BorderThickness = new Thickness(1);
		SetRow(surface, 1);
		main.Children.Add(surface);

		SetColumn(main, 1);
		g.Children.Add(main);
		return g;
	}

	private void ApplyThemeSelection(string mode)
	{
		string normalized = DesignTokens.NormalizeMode(mode);
		_settings.ThemeMode = normalized;
		DesignTokens.SetThemeMode(normalized);
		UpdateThemePreviewSelection(normalized);
		Action<string> h = ThemePreviewRequested;
		if (h != null)
			h(normalized);
	}

	private void UpdateThemePreviewSelection(string mode)
	{
		string normalized = DesignTokens.NormalizeMode(mode);
		foreach (KeyValuePair<string, Border> kv in _themeCards)
		{
			bool active = string.Equals(kv.Key, normalized, StringComparison.OrdinalIgnoreCase);
			kv.Value.SetResourceReference(Border.BorderBrushProperty, active ? "FocusRingBrush" : "BorderSubtleBrush");
			Border badge;
			if (_themeCheckBadges.TryGetValue(kv.Key, out badge))
				badge.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
			string cardTitle;
			if (_themeCardTitles.TryGetValue(kv.Key, out cardTitle))
				AutomationProperties.SetName(kv.Value, cardTitle + " theme" + (active ? " (selected)" : string.Empty));
		}
	}

	private void UpdateHighContrastBadge()
	{
		if (_highContrastBadge == null)
			return;
		bool hc = DesignTokens.IsHighContrast;
		TextBlock tb = _highContrastBadge.Child as TextBlock;
		if (tb != null)
			tb.Text = hc ? "High Contrast active" : "Standard contrast";
		_highContrastBadge.SetResourceReference(Border.BackgroundProperty, hc ? "WarningBgBrush" : "SurfaceSecondaryBrush");
		if (tb != null)
			tb.SetResourceReference(TextBlock.ForegroundProperty, hc ? "WarningFgBrush" : "TextSecondaryBrush");
	}

	private UIElement BuildMonitoringSection()
	{
		StackPanel sp = new StackPanel();

		// Read-only notice displayed when exploring sample data mode
		_monitoringDemoNotice = new Border();
		_monitoringDemoNotice.CornerRadius = DesignTokens.RadiusInput;
		_monitoringDemoNotice.BorderThickness = new Thickness(1);
		_monitoringDemoNotice.Padding = new Thickness(14, 10, 14, 10);
		_monitoringDemoNotice.Margin = new Thickness(0, 0, 0, 16);
		_monitoringDemoNotice.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
		_monitoringDemoNotice.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		_monitoringDemoNotice.Visibility = IsEffectivelyDemo ? Visibility.Visible : Visibility.Collapsed;

		StackPanel noticeRow = new StackPanel();
		noticeRow.Orientation = Orientation.Horizontal;
		FrameworkElement noticeIcon = IconLibrary.CreateIconElement("eye", 15, "WarningFgBrush", 1.8);
		noticeIcon.VerticalAlignment = VerticalAlignment.Center;
		noticeIcon.Margin = new Thickness(0, 0, 8, 0);
		noticeRow.Children.Add(noticeIcon);
		TextBlock noticeTxt = UiKit.MakeText(
			"Sample data mode is read-only. Saving monitored drives or changing Windows Task Scheduler is disabled.",
			12.5, FontWeights.Medium, "WarningFgBrush", false);
		noticeTxt.TextWrapping = TextWrapping.Wrap;
		noticeTxt.VerticalAlignment = VerticalAlignment.Center;
		noticeRow.Children.Add(noticeTxt);
		_monitoringDemoNotice.Child = noticeRow;
		sp.Children.Add(_monitoringDemoNotice);

		// Monitored drives card
		StackPanel drivesWrap = new StackPanel();
		_drivesListHost = new StackPanel();
		drivesWrap.Children.Add(_drivesListHost);

		StackPanel drivesFooter = new StackPanel();
		drivesFooter.Orientation = Orientation.Horizontal;
		drivesFooter.Margin = new Thickness(0, 12, 0, 0);

		_saveDrivesBtn = UiKit.MakeSecondaryButton("Save monitored drives", "hard-drive", delegate
		{
			SaveSelectedDrives(true);
		});
		_saveDrivesBtn.Height = 34;
		drivesFooter.Children.Add(_saveDrivesBtn);

		_driveStatusText = UiKit.MakeText(string.Empty, 12, FontWeights.Normal, "TextMutedBrush", false);
		_driveStatusText.VerticalAlignment = VerticalAlignment.Center;
		_driveStatusText.Margin = new Thickness(12, 0, 0, 0);
		drivesFooter.Children.Add(_driveStatusText);

		drivesWrap.Children.Add(drivesFooter);

		Border drivesCard = UiKit.MakeSettingsSection(
			"Monitored drives",
			"Selected drives are checked during scheduled runs and low-space alerts.",
			drivesWrap);
		drivesCard.Margin = new Thickness(0, 0, 0, 16);
		sp.Children.Add(drivesCard);

		// Scheduled daily check controls
		_notifyHourCombo = MakeHourCombo("Preferred notification hour");
		_notifyHourCombo.SelectionChanged += delegate
		{
			if (!_loading)
				_notifyHourChangedByUser = true;
		};
		_scanIntervalBox = MakeNumericBox(82, "Scan interval days (1 to 90)");

		_scheduleStateBadge = UiKit.MakeStatusBadge("Checking...", "neutral");

		StackPanel taskBtns = new StackPanel();
		taskBtns.Orientation = Orientation.Horizontal;
		taskBtns.Children.Add(_scheduleStateBadge);

		_enableTaskBtn = UiKit.MakeSecondaryButton("Enable task", "check", delegate
		{
			ConfigureScheduledTask(true);
		});
		_enableTaskBtn.Height = 32;
		_enableTaskBtn.Margin = new Thickness(10, 0, 6, 0);
		taskBtns.Children.Add(_enableTaskBtn);

		_disableTaskBtn = UiKit.MakeGhostButton("Disable task", "x", delegate
		{
			ConfigureScheduledTask(false);
		});
		_disableTaskBtn.Height = 32;
		taskBtns.Children.Add(_disableTaskBtn);

		_scheduleStatusText = UiKit.MakeText(
			"Checking Windows Task Scheduler status...",
			12, FontWeights.Normal, "TextMutedBrush", false);
		_scheduleStatusText.TextWrapping = TextWrapping.Wrap;

		Border scheduleCard = UiKit.MakeSettingsSection(
			"Scheduled monitoring",
			"Optional per-user background free-space logging and periodic snapshots.",
			UiKit.MakeSettingRow(
				"Daily scheduled check",
				"Enable or pause the per-user Windows Task Scheduler job — no admin rights needed.",
				taskBtns),
			_scheduleStatusText,
			UiKit.MakeSettingRow(
				"Preferred notification hour (0–23)",
				"Leave unchanged to preserve an existing custom trigger time (for example 09:30).",
				_notifyHourCombo),
			UiKit.MakeSettingRow(
				"Scan interval (days)",
				"Full snapshot cadence between 1 and 90 days (default 7).",
				_scanIntervalBox));
		_monitoringTarget = scheduleCard;
		sp.Children.Add(scheduleCard);

		return sp;
	}

	private void RefreshDrivesList()
	{
		if (_drivesListHost == null)
			return;

		_drivesListHost.Children.Clear();
		_driveCheckboxes.Clear();
		_driveRoots.Clear();

		List<DriveMetric> drives = new List<DriveMetric>();
		try
		{
			drives = IsEffectivelyDemo ? DemoDataProvider.Create().Drives : AppServices.MeasureDrives(_settings, true);
		}
		catch
		{
			drives = new List<DriveMetric>();
		}

		if (drives.Count == 0)
		{
			_drivesListHost.Children.Add(UiKit.MakeText("No fixed or removable drives detected.", 12.5, FontWeights.Normal, "TextMutedBrush", false));
			return;
		}

		for (int i = 0; i < drives.Count; i++)
		{
			DriveMetric dm = drives[i];
			Grid row = new Grid();
			row.Margin = i > 0 ? new Thickness(0, 8, 0, 0) : new Thickness(0);
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			CheckBox cb = new CheckBox();
			Style cbStyle = UiKit.FindStyle("SwCheckBox");
			if (cbStyle != null)
				cb.Style = cbStyle;
			cb.IsChecked = dm.Ready && dm.IsMonitored;
			cb.IsEnabled = dm.Ready && !IsEffectivelyDemo;
			cb.VerticalAlignment = VerticalAlignment.Center;
			cb.Margin = new Thickness(0, 0, 10, 0);
			AutomationProperties.SetName(cb, "Monitor drive " + dm.Root);
			SetColumn(cb, 0);
			row.Children.Add(cb);

			_driveCheckboxes.Add(cb);
			_driveRoots.Add(dm.Root);

			StackPanel mid = new StackPanel();
			mid.Orientation = Orientation.Horizontal;
			mid.VerticalAlignment = VerticalAlignment.Center;
			mid.Children.Add(UiKit.MakeText(dm.Label ?? "Drive", 13, FontWeights.Medium, "TextPrimaryBrush", false));
			TextBlock rTxt = UiKit.MakeText("  " + dm.Root, 12.5, FontWeights.Normal, "TextMutedBrush", true);
			mid.Children.Add(rTxt);
			bool isRemovable = string.Equals(dm.DriveTypeText, "Removable", StringComparison.OrdinalIgnoreCase);
			Border tb = UiKit.MakeStatusBadge(isRemovable ? "Removable" : "Fixed", isRemovable ? "warning" : "neutral");
			tb.Margin = new Thickness(8, 0, 0, 0);
			mid.Children.Add(tb);
			SetColumn(mid, 1);
			row.Children.Add(mid);

			TextBlock sizeTxt = UiKit.MakeText(
				dm.Ready ? (AppServices.FormatGiB(dm.FreeBytes) + " free / " + AppServices.FormatGiB(dm.TotalBytes)) : "Unavailable",
				12, FontWeights.Normal, dm.LowSpace && dm.Ready ? "WarningFgBrush" : "TextMutedBrush", true);
			sizeTxt.VerticalAlignment = VerticalAlignment.Center;
			SetColumn(sizeTxt, 2);
			row.Children.Add(sizeTxt);

			_drivesListHost.Children.Add(row);
		}
	}

	private bool SaveSelectedDrives(bool showToast)
	{
		if (IsEffectivelyDemo)
		{
			if (_driveStatusText != null)
			{
				_driveStatusText.Text = "Read-only in sample data mode.";
				_driveStatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningFgBrush");
			}
			if (showToast)
				RaiseToast(DemoSaveHint, "warning");
			return false;
		}
		string blockReason;
		if (!AppExecutionContext.GuardProductionOperation("save monitored drives", out blockReason))
		{
			if (_driveStatusText != null)
			{
				_driveStatusText.Text = blockReason;
				_driveStatusText.SetResourceReference(TextBlock.ForegroundProperty, "WarningFgBrush");
			}
			if (showToast)
				RaiseToast(blockReason, "warning");
			return false;
		}

		List<string> selected = new List<string>();
		for (int i = 0; i < _driveCheckboxes.Count && i < _driveRoots.Count; i++)
		{
			if (_driveCheckboxes[i].IsChecked == true)
				selected.Add(_driveRoots[i]);
		}
		if (_driveRoots.Count == 0)
			return true;

		if (selected.Count == 0)
		{
			_driveStatusText.Text = "Select at least one drive.";
			_driveStatusText.SetResourceReference(TextBlock.ForegroundProperty, "CriticalFgBrush");
			return false;
		}
		try
		{
			AppServices.SaveMonitoredDrives(selected);
			_driveStatusText.Text = "Saved (" + string.Join(", ", selected.ToArray()) + ").";
			_driveStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessFgBrush");
			if (showToast)
				RaiseToast("Monitored drives saved.", "success");
			return true;
		}
		catch (Exception ex)
		{
			_driveStatusText.Text = ex.Message;
			_driveStatusText.SetResourceReference(TextBlock.ForegroundProperty, "CriticalFgBrush");
			return false;
		}
	}

	private sealed class LiveScheduleViewState
	{
		internal string BadgeText;
		internal string BgKey;
		internal string FgKey;
		internal string DetailText;
		internal bool IsEnabled;
		internal int? ParsedHour;
	}

	private void RefreshLiveSchedulerStatusAsync()
	{
		if (IsEffectivelyDemo)
			return;
		_hasQueriedLiveSchedule = true;
		int gen = ++_scheduleQueryGeneration;

		if (!_schedulerBusy)
		{
			SetScheduleBadge("Checking...", "SurfaceSecondaryBrush", "TextMutedBrush");
			if (_scheduleStatusText != null)
			{
				_scheduleStatusText.Text = "Querying Windows Task Scheduler...";
				_scheduleStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
			}
		}

		Task.Run(delegate
		{
			ScheduledTaskStatus liveStatus = SchedulerService.GetLiveStatus();
			LiveScheduleViewState parsed = MapLiveScheduleStatus(liveStatus);
			Dispatcher.BeginInvoke(new Action(delegate
			{
				if (gen != _scheduleQueryGeneration || IsEffectivelyDemo)
					return;
				SetScheduleBadge(parsed.BadgeText, parsed.BgKey, parsed.FgKey);
				if (_scheduleStatusText != null)
				{
					_scheduleStatusText.Text = parsed.DetailText;
					_scheduleStatusText.SetResourceReference(TextBlock.ForegroundProperty, parsed.FgKey == "TextSecondaryBrush" ? "TextMutedBrush" : parsed.FgKey);
				}
				if (parsed.ParsedHour.HasValue && !_notifyHourChangedByUser && _notifyHourCombo != null)
				{
					bool prev = _loading;
					_loading = true;
					try { _notifyHourCombo.SelectedIndex = ClampHour(parsed.ParsedHour.Value); }
					finally { _loading = prev; }
				}
			}));
		});
	}

	private static LiveScheduleViewState MapLiveScheduleStatus(ScheduledTaskStatus status)
	{
		LiveScheduleViewState state = new LiveScheduleViewState();
		state.BadgeText = "Unavailable";
		state.BgKey = "WarningBgBrush";
		state.FgKey = "WarningFgBrush";
		state.DetailText = "Could not determine scheduled task status.";

		if (status == null)
			return state;

		if (!string.IsNullOrEmpty(status.DailyTime))
		{
			Match tm = Regex.Match(status.DailyTime, @"^(\d{1,2}):(\d{2})");
			if (tm.Success)
			{
				int h;
				if (int.TryParse(tm.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out h) && h >= 0 && h <= 23)
					state.ParsedHour = h;
			}
		}

		if (status.DuplicateDetected || string.Equals(status.ActionKind, "ReportDuplicate", StringComparison.OrdinalIgnoreCase))
		{
			state.BadgeText = "Duplicate detected";
			state.BgKey = "WarningBgBrush";
			state.FgKey = "WarningFgBrush";
			state.DetailText = string.IsNullOrEmpty(status.Summary)
				? "Multiple compatible Storage Watch scheduled tasks were found. Review them in Windows Task Scheduler."
				: status.Summary;
			return state;
		}

		if (!status.QuerySucceeded || string.Equals(status.ActionKind, "Error", StringComparison.OrdinalIgnoreCase) || string.Equals(status.ActionKind, "NoneFound", StringComparison.OrdinalIgnoreCase))
		{
			state.BadgeText = "Unavailable";
			state.BgKey = "WarningBgBrush";
			state.FgKey = "WarningFgBrush";
			state.DetailText = string.IsNullOrEmpty(status.Summary)
				? "Scheduled task status is unavailable."
				: status.Summary;
			return state;
		}

		if (status.MatchedCount == 0)
		{
			state.BadgeText = "Not configured";
			state.BgKey = "SurfaceSecondaryBrush";
			state.FgKey = "TextSecondaryBrush";
			state.DetailText = string.IsNullOrEmpty(status.Summary)
				? "No daily scheduled check is configured yet. Click Enable task to register a per-user job."
				: status.Summary;
			return state;
		}

		state.IsEnabled = status.Enabled;
		if (status.Enabled)
		{
			state.BadgeText = "Enabled";
			state.BgKey = "SuccessBgBrush";
			state.FgKey = "SuccessFgBrush";
		}
		else
		{
			state.BadgeText = "Disabled";
			state.BgKey = "SurfaceSecondaryBrush";
			state.FgKey = "TextSecondaryBrush";
		}

		string detail = string.Empty;
		if (!string.IsNullOrEmpty(status.TaskName))
			detail = "Task: " + status.TaskName;
		if (!string.IsNullOrEmpty(status.DailyTime))
			detail = (detail.Length > 0 ? detail + " · " : string.Empty) + "Daily at " + status.DailyTime;
		if (!string.IsNullOrEmpty(status.Summary))
			detail = detail.Length > 0 ? detail + " — " + status.Summary : status.Summary;
		state.DetailText = detail.Length > 0 ? detail : (status.Enabled ? "Daily scheduled check is enabled." : "Daily scheduled check is disabled.");
		return state;
	}

	private void ConfigureScheduledTask(bool enable)
	{
		if (IsEffectivelyDemo)
		{
			RaiseToast(DemoSaveHint, "warning");
			return;
		}
		string blockReason;
		if (!AppExecutionContext.GuardProductionOperation(enable ? "enable scheduled task" : "disable scheduled task", out blockReason))
		{
			RaiseToast(blockReason, "warning");
			return;
		}
		if (_schedulerBusy)
			return;

		int selectedHour = _notifyHourCombo.SelectedIndex >= 0 ? _notifyHourCombo.SelectedIndex : 10;
		// Preserve custom trigger times (e.g. 09:30) unless the user explicitly changed the hour selector.
		int? hourArg = (enable && _notifyHourChangedByUser) ? (int?)selectedHour : null;

		_schedulerBusy = true;
		_scheduleQueryGeneration++;
		if (_enableTaskBtn != null) _enableTaskBtn.IsEnabled = false;
		if (_disableTaskBtn != null) _disableTaskBtn.IsEnabled = false;
		SetScheduleBadge("Updating...", "SurfaceSecondaryBrush", "TextMutedBrush");
		if (_scheduleStatusText != null)
		{
			_scheduleStatusText.Text = enable ? "Updating scheduled task..." : "Disabling scheduled task...";
			_scheduleStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		}

		int runGen = AppExecutionContext.Generation;
		Task.Run(delegate
		{
			string message;
			bool ok = SchedulerService.Apply(enable, hourArg, out message);
			Dispatcher.BeginInvoke(new Action(delegate
			{
				_schedulerBusy = false;
				if (runGen != AppExecutionContext.Generation || IsEffectivelyDemo)
				{
					ApplyDemoModeState();
					return;
				}
				ApplyDemoModeState();
				string displayMsg = message ?? (ok ? "Updated." : "Failed to update task.");
				if (_scheduleStatusText != null)
				{
					_scheduleStatusText.Text = displayMsg;
					_scheduleStatusText.SetResourceReference(TextBlock.ForegroundProperty, ok ? "SuccessFgBrush" : "WarningFgBrush");
				}
				if (ok)
				{
					_settings.ScheduledMonitoringEnabled = enable;
					if (enable && _notifyHourChangedByUser)
					{
						_settings.PreferredNotificationHour = selectedHour;
						_notifyHourChangedByUser = false;
					}
					RaiseToast(displayMsg, "success");
				}
				else
				{
					RaiseToast(displayMsg, "warning");
				}
				RefreshLiveSchedulerStatusAsync();
			}));
		});
	}

	private void SetScheduleBadge(string text, string bgKey, string fgKey)
	{
		if (_scheduleStateBadge == null)
			return;
		TextBlock tb = _scheduleStateBadge.Child as TextBlock;
		if (tb != null)
		{
			tb.Text = text ?? string.Empty;
			tb.SetResourceReference(TextBlock.ForegroundProperty, fgKey);
		}
		_scheduleStateBadge.SetResourceReference(Border.BackgroundProperty, bgKey);
	}

	private UIElement BuildNotificationsSection()
	{
		StackPanel sp = new StackPanel();

		_lowSpaceBox = MakeNumericBox(82, "Low-space threshold percent (1 to 50)");
		_suddenDropBox = MakeNumericBox(82, "Sudden drop alert GiB (0.5 to 500)");
		_cooldownBox = MakeNumericBox(82, "Notification cooldown days (1 to 90)");
		_quietHoursToggle = MakeToggle("Enable quiet hours");
		_quietStartCombo = MakeHourCombo("Quiet hours start");
		_quietEndCombo = MakeHourCombo("Quiet hours end");

		Button previewBtn = UiKit.MakeSecondaryButton("Preview notification", "bell", delegate
		{
			RaiseToast("Low space preview: C: has 18.4 GiB free (12.1%).", "warning");
		});
		previewBtn.Height = 36;

		sp.Children.Add(UiKit.MakeSettingsSection(
			"Alerts & Quiet Hours",
			"Control when Storage Watch notifies you about low or rapidly shrinking free space.",
			UiKit.MakeSettingRow(
				"Low-space threshold (%)",
				"Alert when free space falls below this percentage (1 to 50, default 15).",
				_lowSpaceBox),
			UiKit.MakeSettingRow(
				"Sudden drop alert (GiB)",
				"Notify if free space drops sharply between checks (0.5 to 500, default 5.0).",
				_suddenDropBox),
			UiKit.MakeSettingRow(
				"Notification cooldown (days)",
				"Minimum days before repeating the same warning (1 to 90, default 7).",
				_cooldownBox),
			UiKit.MakeSettingRow(
				"Quiet hours",
				"Silence alert notifications during your configured overnight window.",
				_quietHoursToggle),
			UiKit.MakeSettingRow(
				"Quiet hours start (0–23)",
				"Hour when notifications pause (default 22:00).",
				_quietStartCombo),
			UiKit.MakeSettingRow(
				"Quiet hours end (0–23)",
				"Hour when notifications resume (default 07:00).",
				_quietEndCombo),
			UiKit.MakeSettingRow(
				"Test notification banner",
				"Show a non-intrusive preview toast inside the app.",
				previewBtn)));

		return sp;
	}

	private UIElement BuildAnalysisSection()
	{
		StackPanel sp = new StackPanel();

		_fastScanToggle = MakeToggle("Fast scan default");
		_maxLargestBox = MakeNumericBox(90, "Maximum largest files (25 to 1000)");

		_excludedPathsBox = new TextBox();
		Style tbStyle = UiKit.FindStyle("SwTextBox");
		if (tbStyle != null)
			_excludedPathsBox.Style = tbStyle;
		_excludedPathsBox.AcceptsReturn = true;
		_excludedPathsBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		_excludedPathsBox.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
		_excludedPathsBox.VerticalContentAlignment = VerticalAlignment.Top;
		_excludedPathsBox.Height = 140;
		_excludedPathsBox.FontFamily = BrandFonts.Mono;
		_excludedPathsBox.FontSize = 12.5;
		_excludedPathsBox.Padding = new Thickness(12, 10, 12, 10);
		_excludedPathsBox.TextChanged += delegate { ValidateExclusionsLive(); };
		AutomationProperties.SetName(_excludedPathsBox, "Excluded folder paths");

		_exclusionValidationText = UiKit.MakeText("One absolute local path per line. Semicolons are not allowed.", 12, FontWeights.Normal, "TextMutedBrush", false);
		_exclusionValidationText.TextWrapping = TextWrapping.Wrap;
		_exclusionValidationText.Margin = new Thickness(0, 8, 0, 0);

		StackPanel exclWrap = new StackPanel();
		exclWrap.Children.Add(UiKit.MakeText("Excluded folder paths", 13.5, FontWeights.Medium, "TextPrimaryBrush", false));
		TextBlock exclDesc = UiKit.MakeText(
			"Folders listed here are skipped during manual and scheduled scans. One local path per line (for example D:\\Backups).",
			12, FontWeights.Normal, "TextMutedBrush", false);
		exclDesc.TextWrapping = TextWrapping.Wrap;
		exclDesc.Margin = new Thickness(0, 2, 0, 10);
		exclWrap.Children.Add(exclDesc);
		exclWrap.Children.Add(_excludedPathsBox);
		exclWrap.Children.Add(_exclusionValidationText);

		sp.Children.Add(UiKit.MakeSettingsSection(
			"Scan & Explorer preferences",
			"Adjust analysis defaults and folder exclusions.",
			UiKit.MakeSettingRow(
				"Fast scan default",
				"Favor quicker scans by skipping deeper metadata passes where possible.",
				_fastScanToggle),
			UiKit.MakeSettingRow(
				"Max largest files",
				"Maximum number of largest files tracked in reports (25 to 1000, default 100).",
				_maxLargestBox),
			exclWrap));

		return sp;
	}

	private bool ValidateExclusionsLive()
	{
		if (_excludedPathsBox == null || _exclusionValidationText == null)
			return true;

		List<string> parsed;
		string err;
		if (!TryParseExcludedPaths(_excludedPathsBox.Text, out parsed, out err))
		{
			_exclusionValidationText.Text = err;
			_exclusionValidationText.SetResourceReference(TextBlock.ForegroundProperty, "CriticalFgBrush");
			return false;
		}
		_exclusionValidationText.Text = parsed.Count == 0
			? "No folders excluded. One absolute local path per line."
			: parsed.Count.ToString() + (parsed.Count == 1 ? " valid exclusion path." : " valid exclusion paths.");
		_exclusionValidationText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		return true;
	}

	private static bool TryParseExcludedPaths(string text, out List<string> paths, out string error)
	{
		paths = new List<string>();
		error = null;
		if (string.IsNullOrEmpty(text))
			return true;

		string[] lines = text.Replace("\r\n", "\n").Split('\n');
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		char[] invalid = Path.GetInvalidPathChars();

		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i] == null ? string.Empty : lines[i].Trim();
			if (line.Length == 0)
				continue;
			if (line.IndexOf(';') >= 0)
			{
				error = "Line " + (i + 1).ToString() + ": Remove semicolons (;) from excluded paths.";
				return false;
			}
			if (line.IndexOfAny(invalid) >= 0)
			{
				error = "Line " + (i + 1).ToString() + ": Contains invalid path characters.";
				return false;
			}
			if (line.Length < 3 || !char.IsLetter(line[0]) || line[1] != ':' || line[2] != '\\')
			{
				error = "Line " + (i + 1).ToString() + ": Enter a full local path such as C:\\Folder.";
				return false;
			}
			if (seen.Add(line))
				paths.Add(line);
		}
		return true;
	}

	private UIElement BuildHistorySection()
	{
		StackPanel sp = new StackPanel();

		_snapshotRetentionBox = MakeNumericBox(82, "Snapshot retention count (2 to 100)");
		_freeLogDaysBox = MakeNumericBox(82, "Free-space log retention days (7 to 1825)");

		_reportsDirDisplay = new TextBox();
		Style tbStyle = UiKit.FindStyle("SwTextBox");
		if (tbStyle != null)
			_reportsDirDisplay.Style = tbStyle;
		_reportsDirDisplay.Text = IsEffectivelyDemo ? "Sample data mode (no real report folder accessed)" : Policy.Data;
		_reportsDirDisplay.IsReadOnly = true;
		_reportsDirDisplay.FontFamily = BrandFonts.Mono;
		_reportsDirDisplay.FontSize = 12;
		_reportsDirDisplay.Height = 36;
		_reportsDirDisplay.Margin = new Thickness(0, 6, 0, 10);
		AutomationProperties.SetName(_reportsDirDisplay, "Reports folder path");

		StackPanel actionRow = new StackPanel();
		actionRow.Orientation = Orientation.Horizontal;

		_openReportsBtn = UiKit.MakeSecondaryButton("Open reports folder", "folder-open", delegate
		{
			if (IsEffectivelyDemo)
			{
				RaiseToast(DemoSaveHint, "warning");
				return;
			}
			string blockReason;
			if (!AppExecutionContext.GuardProductionOperation("open reports folder", out blockReason))
			{
				RaiseToast(blockReason, "warning");
				return;
			}
			AppServices.OpenDataFolder();
		});
		_openReportsBtn.Height = 34;
		_openReportsBtn.Margin = new Thickness(0, 0, 10, 0);
		actionRow.Children.Add(_openReportsBtn);

		_exportCsvBtn = UiKit.MakeSecondaryButton("Export history CSV", "download", delegate
		{
			ExportHistoryCsv();
		});
		_exportCsvBtn.Height = 34;
		actionRow.Children.Add(_exportCsvBtn);

		StackPanel dataWrap = new StackPanel();
		dataWrap.Children.Add(UiKit.MakeText("Report directory", 13.5, FontWeights.Medium, "TextPrimaryBrush", false));
		dataWrap.Children.Add(_reportsDirDisplay);
		dataWrap.Children.Add(actionRow);

		sp.Children.Add(UiKit.MakeSettingsSection(
			"History & Retention",
			"All snapshots and free-space logs stay locally in plain text.",
			UiKit.MakeSettingRow(
				"Snapshot retention",
				"Number of historical TSV snapshots to retain (2 to 100, default 12).",
				_snapshotRetentionBox),
			UiKit.MakeSettingRow(
				"Free-space log retention (days)",
				"Days of free-space trend history to keep (7 to 1825, default 365).",
				_freeLogDaysBox),
			dataWrap));

		return sp;
	}

	private void ExportHistoryCsv()
	{
		if (IsEffectivelyDemo)
		{
			RaiseToast(DemoSaveHint, "warning");
			return;
		}
		string blockReason;
		if (!AppExecutionContext.GuardProductionOperation("export history CSV", out blockReason))
		{
			RaiseToast(blockReason, "warning");
			return;
		}
		try
		{
			List<History.FreeSample> samples = History.LoadFreeSamples();
			if (samples.Count == 0)
			{
				RaiseToast("No free-space history samples recorded yet.", "warning");
				return;
			}
			string[] headers = new string[] { "Timestamp (UTC)", "Drive", "Free Bytes", "Total Bytes", "Free GiB", "Used GiB" };
			List<string[]> rows = new List<string[]>();
			for (int i = 0; i < samples.Count; i++)
			{
				History.FreeSample s = samples[i];
				double freeGiB = s.FreeBytes / History.BytesPerGiB;
				double usedGiB = Math.Max(0, s.TotalBytes - s.FreeBytes) / History.BytesPerGiB;
				rows.Add(new string[]
				{
					s.Timestamp.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
					s.Drive ?? string.Empty,
					s.FreeBytes.ToString(CultureInfo.InvariantCulture),
					s.TotalBytes.ToString(CultureInfo.InvariantCulture),
					freeGiB.ToString("F2", CultureInfo.InvariantCulture),
					usedGiB.ToString("F2", CultureInfo.InvariantCulture)
				});
			}
			AppServices.SaveCsvWithDialog(Window.GetWindow(this), "storage-watch-free-space-history.csv", headers, rows);
			RaiseToast("History CSV exported.", "success");
		}
		catch (Exception ex)
		{
			RaiseToast("Export failed: " + ex.Message, "critical");
		}
	}

	private UIElement BuildCleanupSafetySection()
	{
		StackPanel sp = new StackPanel();

		// Mandatory confirmation locked badge
		Border lockBadge = new Border();
		lockBadge.CornerRadius = DesignTokens.RadiusBadge;
		lockBadge.Padding = new Thickness(10, 5, 10, 5);
		lockBadge.SetResourceReference(Border.BackgroundProperty, "SuccessBgBrush");
		StackPanel lockRow = new StackPanel { Orientation = Orientation.Horizontal };
		FrameworkElement lockIc = IconLibrary.CreateIconElement("lock", 13, "SuccessFgBrush", 2.0);
		lockIc.VerticalAlignment = VerticalAlignment.Center;
		lockIc.Margin = new Thickness(0, 0, 6, 0);
		lockRow.Children.Add(lockIc);
		lockRow.Children.Add(UiKit.MakeText("Always required — cannot be disabled", 11.5, FontWeights.SemiBold, "SuccessFgBrush", false));
		lockBadge.Child = lockRow;

		// Read-only allowed project folders display (never touches real disk in sample mode)
		string[] roots = IsEffectivelyDemo ? new string[0] : AppServices.ReadCleanupRoots();
		StackPanel rootsStack = new StackPanel();
		rootsStack.Children.Add(UiKit.MakeText("Allowed project folders (read-only)", 13.5, FontWeights.Medium, "TextPrimaryBrush", false));
		TextBlock rootsNote = UiKit.MakeText(
			"Manage these safely in Review cleanup → Allowed project folders.",
			12, FontWeights.Normal, "TextMutedBrush", false);
		rootsNote.TextWrapping = TextWrapping.Wrap;
		rootsNote.Margin = new Thickness(0, 2, 0, 8);
		rootsStack.Children.Add(rootsNote);

		TextBox rootsDisplay = new TextBox();
		Style tbStyle = UiKit.FindStyle("SwTextBox");
		if (tbStyle != null)
			rootsDisplay.Style = tbStyle;
		rootsDisplay.IsReadOnly = true;
		rootsDisplay.AcceptsReturn = true;
		rootsDisplay.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		rootsDisplay.VerticalContentAlignment = VerticalAlignment.Top;
		rootsDisplay.FontFamily = BrandFonts.Mono;
		rootsDisplay.FontSize = 12;
		rootsDisplay.Height = 96;
		rootsDisplay.Padding = new Thickness(12, 8, 12, 8);
		AutomationProperties.SetName(rootsDisplay, "Allowed project folders (read-only)");
		if (IsEffectivelyDemo)
		{
			rootsDisplay.Text = "Sample data mode: real allowed project folders are hidden.";
		}
		else
		{
			rootsDisplay.Text = roots.Length > 0
				? string.Join(Environment.NewLine, roots)
				: "No allowed project folders configured yet. Go to Review cleanup → Allowed project folders to approve local project folders for safe Recycle Bin review.";
		}
		rootsStack.Children.Add(rootsDisplay);

		StackPanel rootsBtns = new StackPanel();
		rootsBtns.Orientation = Orientation.Horizontal;
		rootsBtns.Margin = new Thickness(0, 10, 0, 0);

		Button manageBtn = UiKit.MakeSecondaryButton("Manage in Review cleanup", "sparkles", delegate
		{
			Action<string> nav = NavigateRequested;
			if (nav != null)
				nav("Cleanup");
		});
		manageBtn.Height = 34;
		manageBtn.Margin = new Thickness(0, 0, 10, 0);
		rootsBtns.Children.Add(manageBtn);

		_openConfigFolderBtn = UiKit.MakeGhostButton("Open data folder", "folder-open", delegate
		{
			if (IsEffectivelyDemo)
			{
				RaiseToast(DemoSaveHint, "warning");
				return;
			}
			string blockReason;
			if (!AppExecutionContext.GuardProductionOperation("open data folder", out blockReason))
			{
				RaiseToast(blockReason, "warning");
				return;
			}
			AppServices.OpenDataFolder();
		});
		_openConfigFolderBtn.Height = 34;
		rootsBtns.Children.Add(_openConfigFolderBtn);
		rootsStack.Children.Add(rootsBtns);

		TextBlock protectedText = UiKit.MakeText(
			"Windows system folders, Program Files, ProgramData, AppData, user profile roots, Git repositories (.git), virtual disk images (.vhdx, .vdi, .vmdk), and database files (.sqlite, .sqlite3, .db, .mdf, .ldf) are permanently protected from cleanup.",
			12.5, FontWeights.Normal, "TextSecondaryBrush", false);
		protectedText.TextWrapping = TextWrapping.Wrap;
		protectedText.LineHeight = 19;

		sp.Children.Add(UiKit.MakeSettingsSection(
			"Cleanup & Safety Guarantees",
			"Storage Watch is read-only by default and never deletes files automatically.",
			UiKit.MakeSettingRow(
				"Explicit confirmation & Recycle Bin",
				"Every cleanup action revalidates eligibility immediately before sending items to the Windows Recycle Bin.",
				lockBadge),
			rootsStack,
			UiKit.MakeSettingRow(
				"Protected locations & file types",
				null,
				protectedText)));

		return sp;
	}

	private UIElement BuildHelpOnboardingSection()
	{
		StackPanel sp = new StackPanel();

		_resetTutorialBtn = UiKit.MakeSecondaryButton("Reset tutorial progress", "rotate-ccw", delegate
		{
			if (IsEffectivelyDemo)
			{
				RaiseToast(DemoSaveHint, "warning");
				return;
			}
			string blockReason;
			if (!AppExecutionContext.GuardProductionOperation("reset tutorial progress", out blockReason))
			{
				RaiseToast(blockReason, "warning");
				return;
			}
			_settings.TourCompleted = false;
			_settings.CompletedTutorials.Clear();
			Action<Settings> saved = SettingsSaved;
			if (saved != null)
				saved(_settings);
			RaiseToast("Tutorial progress reset.", "success");
		});

		sp.Children.Add(UiKit.MakeSettingsSection(
			"Help & Onboarding",
			"Revisit the welcome setup, guided tours, or offline documentation anytime.",
			UiKit.MakeSettingRow(
				"Welcome setup",
				"Walk through the 5-step onboarding wizard again without losing reports or exclusions.",
				UiKit.MakeSecondaryButton("Replay welcome setup", "sparkles", delegate
				{
					Action h = ReplayOnboardingRequested;
					if (h != null)
						h();
				})),
			UiKit.MakeSettingRow(
				"Guided spotlight tour",
				"Take the interactive 10-step walkthrough across every major screen.",
				UiKit.MakeSecondaryButton("Start guided tour", "compass", delegate
				{
					Action h = StartTourRequested;
					if (h != null)
						h();
				})),
			UiKit.MakeSettingRow(
				"Tutorial progress",
				"Clear completion badges so all guided tours appear ready to replay.",
				_resetTutorialBtn),
			UiKit.MakeSettingRow(
				"Offline Help Center",
				"Browse all " + HelpContent.GetArticles().Count.ToString() + " bundled guides, FAQs, and privacy documentation (shortcut: F1).",
				UiKit.MakeSecondaryButton("View help center", "book-open", delegate
				{
					Action<string> nav = NavigateRequested;
					if (nav != null)
						nav("Help");
				})),
			UiKit.MakeSettingRow(
				"Keyboard shortcuts",
				"Open Help Center to view Ctrl+K search, Ctrl+F filtering, navigation, and tour shortcuts.",
				UiKit.MakeSecondaryButton("Keyboard shortcuts", "keyboard", delegate
				{
					Action<string> nav = NavigateRequested;
					if (nav != null)
						nav("Help");
				}))));

		return sp;
	}

	private UIElement BuildAboutSection()
	{
		StackPanel sp = new StackPanel();

		// Brand header card
		Grid brandGrid = new Grid();
		brandGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		brandGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		brandGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_aboutLogoHost = new ContentControl();
		_aboutLogoHost.Focusable = false;
		_aboutLogoHost.VerticalAlignment = VerticalAlignment.Center;
		_aboutLogoHost.Margin = new Thickness(0, 0, 16, 0);
		BrandAssets.LogoVariant variant = DesignTokens.IsDark
			? BrandAssets.LogoVariant.PastelOnCarbon
			: BrandAssets.LogoVariant.CarbonOnPorcelain;
		_aboutLogoHost.Content = BrandAssets.CreateLogo(56, variant);
		SetColumn(_aboutLogoHost, 0);
		brandGrid.Children.Add(_aboutLogoHost);

		StackPanel meta = new StackPanel();
		meta.VerticalAlignment = VerticalAlignment.Center;
		StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal };
		titleRow.Children.Add(UiKit.MakeText("Storage Watch", 20, FontWeights.SemiBold, "TextPrimaryBrush", false));
		Border vBadge = UiKit.MakeStatusBadge("Version " + HelpContent.GetDisplayVersion(), "blue");
		vBadge.Margin = new Thickness(10, 0, 0, 0);
		titleRow.Children.Add(vBadge);
		Border licBadge = UiKit.MakeStatusBadge("MIT License", "neutral");
		licBadge.Margin = new Thickness(6, 0, 0, 0);
		titleRow.Children.Add(licBadge);
		meta.Children.Add(titleRow);

		TextBlock tag = UiKit.MakeText("Know where your space goes.", 13.5, FontWeights.Normal, "TextSecondaryBrush", false);
		tag.Margin = new Thickness(0, 3, 0, 0);
		meta.Children.Add(tag);

		TextBlock privacy = UiKit.MakeText("100% offline · Read-only by default · Zero telemetry", 12, FontWeights.Normal, "TextMutedBrush", false);
		privacy.Margin = new Thickness(0, 3, 0, 0);
		meta.Children.Add(privacy);
		SetColumn(meta, 1);
		brandGrid.Children.Add(meta);

		StackPanel rightBtns = new StackPanel();
		rightBtns.Orientation = Orientation.Horizontal;
		rightBtns.VerticalAlignment = VerticalAlignment.Center;

		_copyDiagnosticsBtn = UiKit.MakeSecondaryButton("Copy diagnostics", "copy", delegate
		{
			if (IsEffectivelyDemo)
			{
				RaiseToast(DemoSaveHint, "warning");
				return;
			}
			string blockReason;
			if (!AppExecutionContext.GuardProductionOperation("copy diagnostics", out blockReason))
			{
				RaiseToast(blockReason, "warning");
				return;
			}
			string report = AppServices.BuildDiagnosticsReport(_settings);
			AppServices.CopyToClipboard(report);
			RaiseToast("Diagnostics copied to clipboard.", "success");
		});
		_copyDiagnosticsBtn.Height = 36;
		_copyDiagnosticsBtn.Margin = new Thickness(0, 0, 8, 0);
		rightBtns.Children.Add(_copyDiagnosticsBtn);

		Button repoBtn = UiKit.MakeSecondaryButton("GitHub", "external-link", delegate
		{
			AppServices.OpenUrl(RepoUrl);
		});
		repoBtn.Height = 36;
		rightBtns.Children.Add(repoBtn);

		SetColumn(rightBtns, 2);
		brandGrid.Children.Add(rightBtns);

		Border brandCard = UiKit.MakeSectionCard(brandGrid, new Thickness(20));
		brandCard.Margin = new Thickness(0, 0, 0, 16);
		sp.Children.Add(brandCard);

		// Release history
		List<string> releases = HelpContent.GetReleaseNotes();
		UIElement[] relRows = new UIElement[releases.Count];
		for (int i = 0; i < releases.Count; i++)
		{
			TextBlock rt = UiKit.MakeText(releases[i], 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
			rt.TextWrapping = TextWrapping.Wrap;
			rt.LineHeight = 19;
			relRows[i] = rt;
		}
		Border relCard = UiKit.MakeSettingsSection("Release history", "Major Storage Watch releases.", relRows);
		relCard.Margin = new Thickness(0, 0, 0, 16);
		sp.Children.Add(relCard);

		// Third-party notices
		List<ThirdPartyNotice> notices = HelpContent.GetThirdPartyNotices();
		UIElement[] noticeRows = new UIElement[notices.Count];
		for (int i = 0; i < notices.Count; i++)
		{
			ThirdPartyNotice n = notices[i];
			StackPanel nsp = new StackPanel();
			StackPanel head = new StackPanel { Orientation = Orientation.Horizontal };
			head.Children.Add(UiKit.MakeText(n.Name, 13, FontWeights.SemiBold, "TextPrimaryBrush", false));
			Border nLic = UiKit.MakeStatusBadge(n.License, "neutral");
			nLic.Margin = new Thickness(8, 0, 0, 0);
			head.Children.Add(nLic);
			nsp.Children.Add(head);

			TextBlock ns = UiKit.MakeText(n.Summary, 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
			ns.TextWrapping = TextWrapping.Wrap;
			ns.Margin = new Thickness(0, 3, 0, 0);
			nsp.Children.Add(ns);
			noticeRows[i] = nsp;
		}
		sp.Children.Add(UiKit.MakeSettingsSection("Third-party notices", "Bundled fonts, icons, and runtime components.", noticeRows));

		return sp;
	}

	private void ApplySettingsToControls(Settings s)
	{
		if (s == null) return;
		_loading = true;
		try
		{
			// General
			int pageIdx = 0;
			for (int i = 0; i < DefaultPages.Length; i++)
			{
				if (string.Equals(DefaultPages[i], s.DefaultPage, StringComparison.OrdinalIgnoreCase))
				{
					pageIdx = i;
					break;
				}
			}
			_defaultPageCombo.SelectedIndex = pageIdx;
			_enableTrayToggle.IsChecked = s.EnableTrayIcon;
			_minimizeToTrayToggle.IsChecked = s.MinimizeToTray;

			// Appearance
			UpdateThemePreviewSelection(s.ThemeMode);
			_sidebarExpandedToggle.IsChecked = s.SidebarExpanded;
			_reducedMotionToggle.IsChecked = s.ReducedMotion;
			UpdateHighContrastBadge();

			// Monitoring
			_scanIntervalBox.Text = s.ScanIntervalDays.ToString(CultureInfo.InvariantCulture);
			_notifyHourCombo.SelectedIndex = ClampHour(s.PreferredNotificationHour);
			_notifyHourChangedByUser = false;

			// Notifications
			_lowSpaceBox.Text = s.LowSpacePercent.ToString(CultureInfo.InvariantCulture);
			_suddenDropBox.Text = s.SuddenDropGiB.ToString("0.###", CultureInfo.InvariantCulture);
			_cooldownBox.Text = s.NotificationCooldownDays.ToString(CultureInfo.InvariantCulture);
			_quietHoursToggle.IsChecked = s.QuietHoursEnabled;
			_quietStartCombo.SelectedIndex = ClampHour(s.QuietHoursStart);
			_quietEndCombo.SelectedIndex = ClampHour(s.QuietHoursEnd);

			// Analysis
			_fastScanToggle.IsChecked = s.FastScanDefault;
			_maxLargestBox.Text = s.MaxLargestFiles.ToString(CultureInfo.InvariantCulture);
			_excludedPathsBox.Text = s.ExcludedPaths != null && s.ExcludedPaths.Count > 0
				? string.Join(Environment.NewLine, s.ExcludedPaths.ToArray())
				: string.Empty;
			ValidateExclusionsLive();

			// History
			_snapshotRetentionBox.Text = s.SnapshotRetention.ToString(CultureInfo.InvariantCulture);
			_freeLogDaysBox.Text = s.FreeSpaceLogDays.ToString(CultureInfo.InvariantCulture);
		}
		finally
		{
			_loading = false;
		}
	}

	private void SaveChanges()
	{
		if (IsEffectivelyDemo)
		{
			SetSaveStatus(DemoSaveHint, "WarningFgBrush");
			RaiseToast(DemoSaveHint, "warning");
			return;
		}
		string blockReason;
		if (!AppExecutionContext.GuardProductionOperation("save settings", out blockReason))
		{
			SetSaveStatus(blockReason, "WarningFgBrush");
			RaiseToast(blockReason, "warning");
			return;
		}

		int scanInterval;
		if (!TryParseIntRange(_scanIntervalBox.Text, 1, 90, out scanInterval))
		{
			FailValidation("Scan interval days must be between 1 and 90.", 2);
			return;
		}

		int lowSpace;
		if (!TryParseIntRange(_lowSpaceBox.Text, 1, 50, out lowSpace))
		{
			FailValidation("Low-space threshold must be between 1% and 50%.", 3);
			return;
		}

		double suddenDrop;
		if (!TryParseDoubleRange(_suddenDropBox.Text, 0.5, 500.0, out suddenDrop))
		{
			FailValidation("Sudden drop threshold must be between 0.5 and 500 GiB.", 3);
			return;
		}

		int cooldown;
		if (!TryParseIntRange(_cooldownBox.Text, 1, 90, out cooldown))
		{
			FailValidation("Notification cooldown days must be between 1 and 90.", 3);
			return;
		}

		int maxLargest;
		if (!TryParseIntRange(_maxLargestBox.Text, 25, 1000, out maxLargest))
		{
			FailValidation("Max largest files must be between 25 and 1000.", 4);
			return;
		}

		List<string> exclusions;
		string exclError;
		if (!TryParseExcludedPaths(_excludedPathsBox.Text, out exclusions, out exclError))
		{
			FailValidation(exclError, 4);
			return;
		}

		int snapRetention;
		if (!TryParseIntRange(_snapshotRetentionBox.Text, 2, 100, out snapRetention))
		{
			FailValidation("Snapshot retention must be between 2 and 100.", 5);
			return;
		}

		int logDays;
		if (!TryParseIntRange(_freeLogDaysBox.Text, 7, 1825, out logDays))
		{
			FailValidation("Free-space log retention days must be between 7 and 1825.", 5);
			return;
		}

		// Save monitored drives if valid
		if (!SaveSelectedDrives(false))
		{
			FailValidation("Select at least one monitored drive.", 2);
			return;
		}

		// Commit validated values directly onto _settings so MainWindow persists the exact instance
		_settings.DefaultPage = _defaultPageCombo.SelectedIndex >= 0 ? DefaultPages[_defaultPageCombo.SelectedIndex] : "Overview";
		_settings.EnableTrayIcon = (_enableTrayToggle.IsChecked == true);
		_settings.MinimizeToTray = (_minimizeToTrayToggle.IsChecked == true);
		_settings.SidebarExpanded = (_sidebarExpandedToggle.IsChecked == true);
		_settings.ReducedMotion = (_reducedMotionToggle.IsChecked == true);
		_settings.ScanIntervalDays = scanInterval;
		_settings.PreferredNotificationHour = _notifyHourCombo.SelectedIndex >= 0 ? _notifyHourCombo.SelectedIndex : 10;
		_settings.LowSpacePercent = lowSpace;
		_settings.SuddenDropGiB = suddenDrop;
		_settings.NotificationCooldownDays = cooldown;
		_settings.QuietHoursEnabled = (_quietHoursToggle.IsChecked == true);
		_settings.QuietHoursStart = _quietStartCombo.SelectedIndex >= 0 ? _quietStartCombo.SelectedIndex : 22;
		_settings.QuietHoursEnd = _quietEndCombo.SelectedIndex >= 0 ? _quietEndCombo.SelectedIndex : 7;
		_settings.FastScanDefault = (_fastScanToggle.IsChecked == true);
		_settings.MaxLargestFiles = maxLargest;
		_settings.ExcludedPaths = exclusions;
		_settings.SnapshotRetention = snapRetention;
		_settings.FreeSpaceLogDays = logDays;

		SetSaveStatus("Settings saved.", "SuccessFgBrush");
		Action<Settings> saved = SettingsSaved;
		if (saved != null)
			saved(_settings);
	}

	private void FailValidation(string message, int targetSection)
	{
		SelectSection(targetSection);
		SetSaveStatus(message, "CriticalFgBrush");
		RaiseToast(message, "critical");
	}

	private void SetSaveStatus(string message, string brushKey)
	{
		_saveStatusText.Text = message ?? string.Empty;
		_saveStatusText.SetResourceReference(TextBlock.ForegroundProperty, string.IsNullOrEmpty(brushKey) ? "TextSecondaryBrush" : brushKey);
	}

	private void RaiseToast(string message, string tone)
	{
		Action<string, string> h = ToastRequested;
		if (h != null)
			h(message, tone);
	}

	private static CheckBox MakeToggle(string name)
	{
		CheckBox cb = new CheckBox();
		Style st = UiKit.FindStyle("SwToggleSwitch");
		if (st != null)
			cb.Style = st;
		AutomationProperties.SetName(cb, name);
		return cb;
	}

	private static TextBox MakeNumericBox(double width, string name)
	{
		TextBox tb = new TextBox();
		Style st = UiKit.FindStyle("SwTextBox");
		if (st != null)
			tb.Style = st;
		tb.Width = width;
		tb.Height = 36;
		tb.FontFamily = BrandFonts.Mono;
		tb.Padding = new Thickness(10, 4, 10, 4);
		tb.TextAlignment = TextAlignment.Right;
		AutomationProperties.SetName(tb, name);
		return tb;
	}

	private static ComboBox MakeHourCombo(string name)
	{
		ComboBox cb = new ComboBox();
		Style st = UiKit.FindStyle("SwComboBox");
		if (st != null)
			cb.Style = st;
		cb.Width = 104;
		cb.Height = 36;
		for (int h = 0; h < 24; h++)
			cb.Items.Add(string.Format(CultureInfo.InvariantCulture, "{0:00}:00", h));
		AutomationProperties.SetName(cb, name);
		return cb;
	}

	private static int ClampHour(int hour)
	{
		if (hour < 0) return 0;
		if (hour > 23) return 23;
		return hour;
	}

	private static bool TryParseIntRange(string raw, int min, int max, out int value)
	{
		if (int.TryParse((raw ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
			return value >= min && value <= max;
		return false;
	}

	private static bool TryParseDoubleRange(string raw, double min, double max, out double value)
	{
		if (double.TryParse((raw ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
			return !double.IsNaN(value) && !double.IsInfinity(value) && value >= min && value <= max;
		return false;
	}
}
