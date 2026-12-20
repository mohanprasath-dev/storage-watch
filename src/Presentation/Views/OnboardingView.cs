using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// First-launch 5-step onboarding wizard and compact v2.0->v3.0 upgrade welcome banner.
// Soft pastel gradient surface uses DesignTokens.OnboardingGradientBrush(DesignTokens.IsDark);
// all other UI surfaces use DynamicResource tokens. Safe C# 5 syntax.

internal sealed class OnboardingView : Grid
{
	private const int StepCount = 5;

	private readonly Settings _settings;
	private readonly Border _card;
	private readonly ContentControl _stepHost;
	private readonly TextBlock _stepLabel;
	private readonly StackPanel _dotsPanel;
	private readonly Button _skipBtn;
	private readonly Button _backBtn;
	private readonly Button _nextBtn;
	private readonly Grid _footerBar;

	private int _currentStep;
	private bool _suppressThemeEvent;
	private bool _themeHooked;
	private bool _isDemoMode;

	// Step-specific interactive controls retained while moving across steps
	private ContentControl _logoHost;
	private SegmentedControl _themeSelector;
	private List<CheckBox> _driveCheckboxes = new List<CheckBox>();
	private List<string> _driveRoots = new List<string>();
	private TextBlock _driveErrorText;
	private CheckBox _scheduledToggle;
	private ComboBox _hourCombo;
	private TextBox _intervalBox;
	private TextBox _lowSpaceBox;
	private TextBox _suddenDropBox;
	private CheckBox _quietHoursToggle;
	private TextBlock _prefErrorText;
	private List<string> _selectedDrivesCache = new List<string>();

	// Draft values cached across Back/Continue so edits are never wiped and nothing persists until Finish
	private bool _hasPrefDraft;
	private bool _draftScheduled;
	private int _draftHour;
	private string _draftIntervalText = string.Empty;
	private string _draftLowSpaceText = string.Empty;
	private string _draftSuddenDropText = string.Empty;
	private bool _draftQuietHours;
	private int _draftIntervalDays;
	private int _draftLowSpacePct;
	private double _draftSuddenDropGiB;

	private bool IsEffectivelyDemo { get { return _isDemoMode || AppExecutionContext.IsSampleMode; } }

	internal event Action<bool> Completed;
	internal event Action Skipped;
	internal event Action StartTourRequested;
	internal event Action StartDemoRequested;
	internal event Action OpenPrivacyHelpRequested;
	internal event Action<string> ThemeChangedRequested;

	internal OnboardingView(Settings settings)
		: this(settings, false)
	{
	}

	internal OnboardingView(Settings settings, bool isDemoMode)
	{
		_settings = settings ?? new Settings();
		_isDemoMode = isDemoMode;
		Panel.SetZIndex(this, 950);
		ClipToBounds = true;
		Focusable = true;
		SetResourceReference(BackgroundProperty, "ScrimBrush");
		AutomationProperties.SetName(this, "Storage Watch welcome setup");

		_card = new Border();
		_card.MaxWidth = 700;
		_card.Width = 680;
		_card.HorizontalAlignment = HorizontalAlignment.Center;
		_card.VerticalAlignment = VerticalAlignment.Center;
		_card.Margin = new Thickness(24);
		_card.CornerRadius = DesignTokens.RadiusDialog;
		_card.BorderThickness = new Thickness(1);
		_card.SnapsToDevicePixels = true;
		_card.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

		Grid cardGrid = new Grid();
		cardGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		cardGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		_stepHost = new ContentControl();
		_stepHost.Focusable = false;
		_stepHost.Margin = new Thickness(40, 32, 40, 16);

		ScrollViewer stepScroll = new ScrollViewer();
		stepScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		stepScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		stepScroll.Content = _stepHost;
		Grid.SetRow(stepScroll, 0);
		cardGrid.Children.Add(stepScroll);

		// Bottom navigation & progress bar
		_footerBar = new Grid();
		_footerBar.Margin = new Thickness(32, 8, 32, 24);
		_footerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		_footerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_footerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		_skipBtn = UiKit.MakeGhostButton("Explore without setup", null, delegate { RaiseSkipped(); });
		_skipBtn.HorizontalAlignment = HorizontalAlignment.Left;
		Grid.SetColumn(_skipBtn, 0);
		_footerBar.Children.Add(_skipBtn);

		StackPanel progressStack = new StackPanel();
		progressStack.HorizontalAlignment = HorizontalAlignment.Center;
		progressStack.VerticalAlignment = VerticalAlignment.Center;

		_dotsPanel = new StackPanel();
		_dotsPanel.Orientation = Orientation.Horizontal;
		_dotsPanel.HorizontalAlignment = HorizontalAlignment.Center;
		progressStack.Children.Add(_dotsPanel);

		_stepLabel = UiKit.MakeText(string.Empty, 11, FontWeights.Normal, "TextMutedBrush", true);
		_stepLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_stepLabel.Margin = new Thickness(0, 6, 0, 0);
		progressStack.Children.Add(_stepLabel);

		Grid.SetColumn(progressStack, 1);
		_footerBar.Children.Add(progressStack);

		StackPanel rightNav = new StackPanel();
		rightNav.Orientation = Orientation.Horizontal;
		rightNav.HorizontalAlignment = HorizontalAlignment.Right;

		_backBtn = UiKit.MakeSecondaryButton("Back", "arrow-left", delegate { OnBackClicked(); });
		_backBtn.Margin = new Thickness(0, 0, 8, 0);
		_backBtn.Height = 36;
		rightNav.Children.Add(_backBtn);

		_nextBtn = UiKit.MakePrimaryButton("Continue", null, delegate { OnNextClicked(); });
		_nextBtn.Height = 36;
		rightNav.Children.Add(_nextBtn);

		Grid.SetColumn(rightNav, 2);
		_footerBar.Children.Add(rightNav);

		Grid.SetRow(_footerBar, 1);
		cardGrid.Children.Add(_footerBar);

		_card.Child = cardGrid;
		Children.Add(_card);

		ApplyThemeVisuals();

		Loaded += delegate
		{
			HookTheme();
			Focus();
		};
		Unloaded += delegate { UnhookTheme(); };
		PreviewKeyDown += OnOnboardingKeyDown;
		HookTheme();

		ShowStep(0);
	}

	internal void SetDemoMode(bool isDemo)
	{
		_isDemoMode = isDemo;
	}

	private void OnOnboardingKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape)
		{
			RaiseSkipped();
			e.Handled = true;
		}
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
		ApplyThemeVisuals();
	}

	private void ApplyThemeVisuals()
	{
		_card.Background = DesignTokens.OnboardingGradientBrush(DesignTokens.IsDark);
		if (_logoHost != null)
		{
			BrandAssets.LogoVariant variant = DesignTokens.IsDark
				? BrandAssets.LogoVariant.PastelOnCarbon
				: BrandAssets.LogoVariant.CarbonOnPorcelain;
			_logoHost.Content = BrandAssets.CreateLogo(64, variant);
		}
		RebuildDots();
	}

	internal void ShowStep(int index)
	{
		if (index < 0) index = 0;
		if (index >= StepCount) index = StepCount - 1;
		_currentStep = index;

		_logoHost = null;

		if (index == 0)
			_stepHost.Content = BuildWelcomeStep();
		else if (index == 1)
			_stepHost.Content = BuildDrivesStep();
		else if (index == 2)
			_stepHost.Content = BuildPreferencesStep();
		else if (index == 3)
			_stepHost.Content = BuildPrivacyStep();
		else
			_stepHost.Content = BuildReadyStep();

		UpdateFooter();
		RebuildDots();
	}

	private void UpdateFooter()
	{
		_stepLabel.Text = "Step " + (_currentStep + 1).ToString(CultureInfo.InvariantCulture) + " of " + StepCount.ToString(CultureInfo.InvariantCulture);

		if (_currentStep == 0)
		{
			_skipBtn.Visibility = Visibility.Hidden;
			_backBtn.Visibility = Visibility.Hidden;
			_nextBtn.Visibility = Visibility.Hidden;
		}
		else if (_currentStep == 4)
		{
			_skipBtn.Visibility = Visibility.Hidden;
			_backBtn.Visibility = Visibility.Visible;
			_nextBtn.Visibility = Visibility.Hidden;
		}
		else
		{
			_skipBtn.Visibility = Visibility.Visible;
			_backBtn.Visibility = Visibility.Visible;
			_nextBtn.Visibility = Visibility.Visible;
			SetButtonLabel(_nextBtn, _currentStep == 3 ? "Finish setup" : "Continue");
		}
	}

	private void RebuildDots()
	{
		_dotsPanel.Children.Clear();
		for (int i = 0; i < StepCount; i++)
		{
			bool active = (i == _currentStep);
			Border dot = new Border();
			dot.Width = active ? 22 : 7;
			dot.Height = 7;
			dot.CornerRadius = new CornerRadius(3.5);
			dot.Margin = i > 0 ? new Thickness(6, 0, 0, 0) : new Thickness(0);
			dot.SetResourceReference(Border.BackgroundProperty, active ? "TextPrimaryBrush" : "BorderStrongBrush");
			if (!active)
				dot.Opacity = 0.55;
			_dotsPanel.Children.Add(dot);
		}
	}

	private static void SetButtonLabel(Button btn, string label)
	{
		if (btn == null) return;
		btn.Content = label;
		AutomationProperties.SetName(btn, label);
	}

	private UIElement BuildWelcomeStep()
	{
		StackPanel sp = new StackPanel();
		sp.HorizontalAlignment = HorizontalAlignment.Center;
		sp.VerticalAlignment = VerticalAlignment.Center;
		sp.Margin = new Thickness(0, 12, 0, 8);

		_logoHost = new ContentControl();
		_logoHost.Focusable = false;
		_logoHost.HorizontalAlignment = HorizontalAlignment.Center;
		_logoHost.Margin = new Thickness(0, 0, 0, 18);
		BrandAssets.LogoVariant variant = DesignTokens.IsDark
			? BrandAssets.LogoVariant.PastelOnCarbon
			: BrandAssets.LogoVariant.CarbonOnPorcelain;
		_logoHost.Content = BrandAssets.CreateLogo(64, variant);
		sp.Children.Add(_logoHost);

		Border versionBadge = UiKit.MakeStatusBadge("Storage Watch v" + HelpContent.GetDisplayVersion(), "neutral");
		versionBadge.HorizontalAlignment = HorizontalAlignment.Center;
		versionBadge.Margin = new Thickness(0, 0, 0, 14);
		sp.Children.Add(versionBadge);

		TextBlock headline = UiKit.MakeText("Know where your space goes.", 36, FontWeights.SemiBold, "TextPrimaryBrush", false);
		headline.TextAlignment = TextAlignment.Center;
		headline.TextWrapping = TextWrapping.Wrap;
		headline.LineHeight = 42;
		sp.Children.Add(headline);

		TextBlock copy = UiKit.MakeText(
			"Find large folders, understand storage growth and review what you can safely remove.",
			15, FontWeights.Normal, "TextSecondaryBrush", false);
		copy.TextAlignment = TextAlignment.Center;
		copy.TextWrapping = TextWrapping.Wrap;
		copy.MaxWidth = 490;
		copy.LineHeight = 23;
		copy.Margin = new Thickness(0, 14, 0, 26);
		sp.Children.Add(copy);

		// Inline theme selector applying immediately
		StackPanel themeRow = new StackPanel();
		themeRow.HorizontalAlignment = HorizontalAlignment.Center;
		themeRow.Margin = new Thickness(0, 0, 0, 28);

		TextBlock themeLbl = UiKit.MakeText("Appearance", 11.5, FontWeights.Medium, "TextMutedBrush", false);
		themeLbl.HorizontalAlignment = HorizontalAlignment.Center;
		themeLbl.Margin = new Thickness(0, 0, 0, 8);
		themeRow.Children.Add(themeLbl);

		_themeSelector = new SegmentedControl("Follow system", "Light", "Dark");
		_themeSelector.HorizontalAlignment = HorizontalAlignment.Center;
		_suppressThemeEvent = true;
		_themeSelector.SelectedIndex = ModeToIndex(_settings.ThemeMode);
		_suppressThemeEvent = false;
		_themeSelector.SelectionChanged += delegate
		{
			if (_suppressThemeEvent)
				return;
			string mode = IndexToMode(_themeSelector.SelectedIndex);
			if (!IsEffectivelyDemo)
				_settings.ThemeMode = mode;
			DesignTokens.SetThemeMode(mode);
			Action<string> h = ThemeChangedRequested;
			if (h != null && !IsEffectivelyDemo)
				h(mode);
		};
		themeRow.Children.Add(_themeSelector);
		sp.Children.Add(themeRow);

		// Primary hero actions
		StackPanel actions = new StackPanel();
		actions.Orientation = Orientation.Horizontal;
		actions.HorizontalAlignment = HorizontalAlignment.Center;

		Button startBtn = UiKit.MakePrimaryButton("Get started", "arrow-right", delegate { ShowStep(1); });
		startBtn.Height = 42;
		startBtn.Padding = new Thickness(22, 0, 22, 0);
		startBtn.Margin = new Thickness(0, 0, 12, 0);
		actions.Children.Add(startBtn);

		Button skipBtn = UiKit.MakeSecondaryButton("Explore without setup", null, delegate { RaiseSkipped(); });
		skipBtn.Height = 42;
		skipBtn.Padding = new Thickness(16, 0, 16, 0);
		actions.Children.Add(skipBtn);

		sp.Children.Add(actions);

		// Subtle sample data exploration link
		Button demoLink = UiKit.MakeGhostButton("Try with sample data", "sparkles", delegate { RaiseStartDemo(); });
		demoLink.HorizontalAlignment = HorizontalAlignment.Center;
		demoLink.Margin = new Thickness(0, 12, 0, 0);
		demoLink.Height = 32;
		demoLink.Padding = new Thickness(12, 0, 12, 0);
		sp.Children.Add(demoLink);

		return sp;
	}

	private UIElement BuildDrivesStep()
	{
		StackPanel sp = new StackPanel();

		TextBlock title = UiKit.MakeText("Understand your drives", 24, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(title);

		TextBlock sub = UiKit.MakeText(
			"Pick the drives you want Storage Watch to check. Local drives are usually selected by default; removable USB drives and virtual disks are optional. You can change this anytime in Settings.",
			13.5, FontWeights.Normal, "TextSecondaryBrush", false);
		sub.TextWrapping = TextWrapping.Wrap;
		sub.LineHeight = 20;
		sub.Margin = new Thickness(0, 6, 0, 12);
		sp.Children.Add(sub);

		// Plain-language category legend
		WrapPanel legend = new WrapPanel();
		legend.Margin = new Thickness(0, 0, 0, 14);
		legend.Children.Add(MakeLegendChip("Local drive", "info", "Built-in SSD or HDD"));
		legend.Children.Add(MakeLegendChip("Removable drive", "warning", "USB or SD card"));
		legend.Children.Add(MakeLegendChip("Virtual/Other", "neutral", "Mounted or network"));
		legend.Children.Add(MakeLegendChip("Unavailable", "critical", "Disconnected or locked"));
		sp.Children.Add(legend);

		List<DriveMetric> drives = new List<DriveMetric>();
		try
		{
			drives = IsEffectivelyDemo ? DemoDataProvider.Create().Drives : AppServices.MeasureDrives(_settings, true);
		}
		catch
		{
			drives = new List<DriveMetric>();
		}

		_driveCheckboxes.Clear();
		_driveRoots.Clear();

		ScrollViewer sv = new ScrollViewer();
		sv.MaxHeight = 250;
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

		StackPanel list = new StackPanel();
		if (drives.Count == 0)
		{
			Border empty = UiKit.MakeSectionCard(
				UiKit.MakeText("No drives were detected right now. You can continue and add or scan drives later.", 13, FontWeights.Normal, "TextMutedBrush", false),
				new Thickness(18));
			list.Children.Add(empty);
		}
		else
		{
			for (int i = 0; i < drives.Count; i++)
			{
				DriveMetric dm = drives[i];
				Border rowCard = BuildDriveOptionCard(dm);
				rowCard.Margin = i > 0 ? new Thickness(0, 10, 0, 0) : new Thickness(0);
				list.Children.Add(rowCard);
			}
		}

		sv.Content = list;
		sp.Children.Add(sv);

		_driveErrorText = UiKit.MakeText(string.Empty, 12.5, FontWeights.Medium, "CriticalFgBrush", false);
		_driveErrorText.Margin = new Thickness(0, 10, 0, 0);
		_driveErrorText.Visibility = Visibility.Collapsed;
		sp.Children.Add(_driveErrorText);

		return sp;
	}

	private static StackPanel MakeLegendChip(string label, string tone, string note)
	{
		StackPanel row = new StackPanel();
		row.Orientation = Orientation.Horizontal;
		row.Margin = new Thickness(0, 0, 14, 6);
		Border badge = UiKit.MakeStatusBadge(label, tone);
		badge.VerticalAlignment = VerticalAlignment.Center;
		row.Children.Add(badge);

		TextBlock hint = UiKit.MakeText(note, 11.5, FontWeights.Normal, "TextMutedBrush", false);
		hint.VerticalAlignment = VerticalAlignment.Center;
		hint.Margin = new Thickness(6, 0, 0, 0);
		row.Children.Add(hint);
		return row;
	}

	private static void ClassifyDrive(DriveMetric dm, out string categoryLabel, out string categoryTone, out string helperText)
	{
		string dt = dm.DriveTypeText ?? string.Empty;
		if (string.Equals(dt, "Fixed", StringComparison.OrdinalIgnoreCase))
		{
			categoryLabel = "Local drive";
			categoryTone = "info";
			helperText = "Recommended for everyday space tracking";
		}
		else if (string.Equals(dt, "Removable", StringComparison.OrdinalIgnoreCase))
		{
			categoryLabel = "Removable drive";
			categoryTone = "warning";
			helperText = "Checked only when plugged in";
		}
		else
		{
			categoryLabel = "Virtual/Other";
			categoryTone = "neutral";
			helperText = "Optional virtual, network, or special volume";
		}

		if (!dm.Ready)
			helperText = string.IsNullOrEmpty(dm.StatusMessage) ? "Currently unavailable or not ready" : dm.StatusMessage;
	}

	private Border BuildDriveOptionCard(DriveMetric dm)
	{
		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusInput;
		card.Padding = new Thickness(14, 12, 14, 12);
		card.BorderThickness = new Thickness(1);
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		string categoryLabel;
		string categoryTone;
		string helperText;
		ClassifyDrive(dm, out categoryLabel, out categoryTone, out helperText);

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		CheckBox cb = new CheckBox();
		Style cbStyle = UiKit.FindStyle("SwCheckBox");
		if (cbStyle != null)
			cb.Style = cbStyle;
		bool defaultChecked = _selectedDrivesCache.Count > 0
			? ContainsIgnoreCase(_selectedDrivesCache, dm.Root)
			: (dm.Ready && (dm.IsMonitored || string.Equals(dm.DriveTypeText, "Fixed", StringComparison.OrdinalIgnoreCase)));
		cb.IsChecked = defaultChecked && dm.Ready;
		cb.IsEnabled = dm.Ready;
		cb.VerticalAlignment = VerticalAlignment.Center;
		cb.Margin = new Thickness(0, 0, 12, 0);
		AutomationProperties.SetName(cb, "Monitor " + categoryLabel + " " + dm.Root + " " + dm.Label);
		SetColumn(cb, 0);
		g.Children.Add(cb);

		_driveCheckboxes.Add(cb);
		_driveRoots.Add(dm.Root);

		StackPanel mid = new StackPanel();
		mid.VerticalAlignment = VerticalAlignment.Center;

		StackPanel topLine = new StackPanel();
		topLine.Orientation = Orientation.Horizontal;

		TextBlock lbl = UiKit.MakeText(dm.Label ?? "Drive", 13.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		lbl.VerticalAlignment = VerticalAlignment.Center;
		topLine.Children.Add(lbl);

		TextBlock rootText = UiKit.MakeText("  " + dm.Root, 12.5, FontWeights.Medium, "TextMutedBrush", true);
		rootText.VerticalAlignment = VerticalAlignment.Center;
		topLine.Children.Add(rootText);

		Border typeBadge = UiKit.MakeStatusBadge(categoryLabel, categoryTone);
		typeBadge.Margin = new Thickness(10, 0, 0, 0);
		topLine.Children.Add(typeBadge);

		if (!dm.Ready)
		{
			Border unavail = UiKit.MakeStatusBadge("Unavailable", "critical");
			unavail.Margin = new Thickness(6, 0, 0, 0);
			topLine.Children.Add(unavail);
		}
		mid.Children.Add(topLine);

		TextBlock noteText = UiKit.MakeText(helperText, 11.5, FontWeights.Normal, "TextMutedBrush", false);
		noteText.TextWrapping = TextWrapping.Wrap;
		noteText.Margin = new Thickness(0, 3, 0, 0);
		mid.Children.Add(noteText);

		if (dm.Ready)
		{
			double fraction = dm.TotalBytes > 0 ? (dm.UsedBytes * 1.0 / dm.TotalBytes) : 0.0;
			string barKey = dm.LowSpace ? "ChartWarningBrush" : "ChartCapacityBrush";
			Border bar = UiKit.MakeUsageBar(fraction, barKey, 6);
			bar.Margin = new Thickness(0, 7, 16, 0);
			mid.Children.Add(bar);
		}
		SetColumn(mid, 1);
		g.Children.Add(mid);

		StackPanel right = new StackPanel();
		right.HorizontalAlignment = HorizontalAlignment.Right;
		right.VerticalAlignment = VerticalAlignment.Center;

		if (dm.Ready)
		{
			TextBlock freeText = UiKit.MakeText(AppServices.FormatGiB(dm.FreeBytes) + " free", 13, FontWeights.SemiBold, dm.LowSpace ? "WarningFgBrush" : "TextPrimaryBrush", true);
			freeText.HorizontalAlignment = HorizontalAlignment.Right;
			right.Children.Add(freeText);

			TextBlock totalText = UiKit.MakeText("of " + AppServices.FormatGiB(dm.TotalBytes), 11.5, FontWeights.Normal, "TextMutedBrush", true);
			totalText.HorizontalAlignment = HorizontalAlignment.Right;
			totalText.Margin = new Thickness(0, 2, 0, 0);
			right.Children.Add(totalText);
		}
		else
		{
			TextBlock statusText = UiKit.MakeText("Skipped", 12, FontWeights.Normal, "TextMutedBrush", false);
			right.Children.Add(statusText);
		}
		SetColumn(right, 2);
		g.Children.Add(right);

		card.Child = g;
		return card;
	}

	private UIElement BuildPreferencesStep()
	{
		StackPanel sp = new StackPanel();

		TextBlock title = UiKit.MakeText("Choose how Storage Watch checks your drives", 23, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(title);

		TextBlock sub = UiKit.MakeText(
			"Automatic monitoring only checks space and records trends — it is opt-in, never cleans up files for you, and can be configured anytime in Settings → Monitoring.",
			13.5, FontWeights.Normal, "TextSecondaryBrush", false);
		sub.TextWrapping = TextWrapping.Wrap;
		sub.LineHeight = 20;
		sub.Margin = new Thickness(0, 6, 0, 14);
		sp.Children.Add(sub);

		// Plain-language 3-part distinction card
		StackPanel modesList = new StackPanel();
		modesList.Children.Add(MakeMonitoringModeRow("clock", "Daily free-space check (opt-in)", "Lightweight — quickly records free space once a day when enabled in Settings → Monitoring."));
		modesList.Children.Add(MakeMonitoringModeRow("folder-open", "Detailed folder scan", "Scheduled interval — updates folder sizes and growth history for Explore storage."));
		modesList.Children.Add(MakeMonitoringModeRow("shield-check", "User-initiated cleanup", "Never automatic — files only move to the Recycle Bin after you review and confirm."));

		Border modesCard = UiKit.MakeSectionCard(modesList, new Thickness(16, 10, 16, 10));
		modesCard.Margin = new Thickness(0, 0, 0, 14);
		sp.Children.Add(modesCard);

		bool initScheduled = _hasPrefDraft ? _draftScheduled : _settings.ScheduledMonitoringEnabled;
		int initHour = _hasPrefDraft ? _draftHour : _settings.PreferredNotificationHour;
		string initInterval = _hasPrefDraft ? _draftIntervalText : _settings.ScanIntervalDays.ToString(CultureInfo.InvariantCulture);
		string initLowSpace = _hasPrefDraft ? _draftLowSpaceText : _settings.LowSpacePercent.ToString(CultureInfo.InvariantCulture);
		string initSuddenDrop = _hasPrefDraft ? _draftSuddenDropText : _settings.SuddenDropGiB.ToString("0.#", CultureInfo.InvariantCulture);
		bool initQuiet = _hasPrefDraft ? _draftQuietHours : _settings.QuietHoursEnabled;

		_scheduledToggle = MakeToggle(initScheduled, "Prefer daily scheduled check (opt-in)");
		_hourCombo = MakeHourCombo(initHour);
		_intervalBox = MakeNumericBox(initInterval, 72, "Scan interval days");
		_lowSpaceBox = MakeNumericBox(initLowSpace, 72, "Low-space threshold percent");
		_suddenDropBox = MakeNumericBox(initSuddenDrop, 72, "Sudden drop threshold GiB");
		_quietHoursToggle = MakeToggle(initQuiet, "Enable quiet hours (22:00 to 07:00)");

		Border card = UiKit.MakeSettingsSection(
			null,
			null,
			UiKit.MakeSettingRow(
				"Automatic daily free-space check (opt-in)",
				"Saves your preference only — no background task is created by this wizard. Enable the per-user Windows Task Scheduler job anytime in Settings → Monitoring with no admin rights needed.",
				_scheduledToggle),
			UiKit.MakeSettingRow(
				"Preferred daily check time",
				"Suggested local hour used when you enable the scheduled task in Settings → Monitoring (default 10:00).",
				_hourCombo),
			UiKit.MakeSettingRow(
				"Detailed folder scan interval (days)",
				"How many days between full folder snapshots (1 to 90, default 7).",
				_intervalBox),
			UiKit.MakeSettingRow(
				"Low-space warning (%)",
				"Warn when free space drops below this percentage (1 to 50, default 15).",
				_lowSpaceBox),
			UiKit.MakeSettingRow(
				"Sudden drop alert (GiB)",
				"Alert when free space drops sharply between checks (0.5 to 500, default 5.0).",
				_suddenDropBox),
			UiKit.MakeSettingRow(
				"Quiet hours",
				"Silence alert notifications overnight (22:00 to 07:00).",
				_quietHoursToggle));
		sp.Children.Add(card);

		_prefErrorText = UiKit.MakeText(string.Empty, 12.5, FontWeights.Medium, "CriticalFgBrush", false);
		_prefErrorText.Margin = new Thickness(0, 10, 0, 0);
		_prefErrorText.Visibility = Visibility.Collapsed;
		sp.Children.Add(_prefErrorText);

		return sp;
	}

	private static Grid MakeMonitoringModeRow(string iconName, string title, string desc)
	{
		Grid row = new Grid();
		row.Margin = new Thickness(0, 5, 0, 5);
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		FrameworkElement ic = IconLibrary.CreateIconElement(iconName, 15, "TextPrimaryBrush", 1.8);
		ic.VerticalAlignment = VerticalAlignment.Top;
		ic.Margin = new Thickness(0, 2, 10, 0);
		SetColumn(ic, 0);
		row.Children.Add(ic);

		StackPanel txt = new StackPanel();
		txt.Children.Add(UiKit.MakeText(title, 12.5, FontWeights.SemiBold, "TextPrimaryBrush", false));
		TextBlock d = UiKit.MakeText(desc, 12, FontWeights.Normal, "TextSecondaryBrush", false);
		d.TextWrapping = TextWrapping.Wrap;
		txt.Children.Add(d);
		SetColumn(txt, 1);
		row.Children.Add(txt);

		return row;
	}

	private UIElement BuildPrivacyStep()
	{
		StackPanel sp = new StackPanel();

		TextBlock title = UiKit.MakeText("Private and safe by design.", 24, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(title);

		TextBlock sub = UiKit.MakeText(
			"Everything runs locally on your PC, and you stay in complete control of what is scanned or removed.",
			13.5, FontWeights.Normal, "TextSecondaryBrush", false);
		sub.TextWrapping = TextWrapping.Wrap;
		sub.LineHeight = 20;
		sub.Margin = new Thickness(0, 6, 0, 18);
		sp.Children.Add(sub);

		List<string> points = HelpContent.GetPrivacyPoints();
		string[] icons = new string[] { "lock", "eye-off", "shield-check", "settings" };

		Border card = UiKit.MakeSectionCard(BuildPrivacyRows(points, icons), new Thickness(20, 12, 20, 12));
		sp.Children.Add(card);

		Button learnMore = UiKit.MakeGhostButton("Learn more about privacy & safety", "book-open", delegate
		{
			Action h = OpenPrivacyHelpRequested;
			if (h != null)
				h();
		});
		learnMore.HorizontalAlignment = HorizontalAlignment.Left;
		learnMore.Margin = new Thickness(0, 14, 0, 0);
		sp.Children.Add(learnMore);

		return sp;
	}

	private static UIElement BuildPrivacyRows(List<string> points, string[] icons)
	{
		StackPanel list = new StackPanel();
		for (int i = 0; i < points.Count; i++)
		{
			if (i > 0)
			{
				Border sep = new Border();
				sep.Height = 1;
				sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
				list.Children.Add(sep);
			}

			Grid row = new Grid();
			row.Margin = new Thickness(0, 12, 0, 12);
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

			Border iconBox = new Border();
			iconBox.Width = 34;
			iconBox.Height = 34;
			iconBox.CornerRadius = new CornerRadius(10);
			iconBox.Margin = new Thickness(0, 0, 14, 0);
			iconBox.VerticalAlignment = VerticalAlignment.Top;
			iconBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			iconBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
			iconBox.BorderThickness = new Thickness(1);

			string iconName = i < icons.Length ? icons[i] : "shield-check";
			FrameworkElement ic = IconLibrary.CreateIconElement(iconName, 17, "TextPrimaryBrush", 1.7);
			ic.HorizontalAlignment = HorizontalAlignment.Center;
			ic.VerticalAlignment = VerticalAlignment.Center;
			iconBox.Child = ic;
			SetColumn(iconBox, 0);
			row.Children.Add(iconBox);

			string raw = points[i] ?? string.Empty;
			int colon = raw.IndexOf(':');
			StackPanel textStack = new StackPanel();
			textStack.VerticalAlignment = VerticalAlignment.Center;
			if (colon > 0 && colon < 48)
			{
				TextBlock head = UiKit.MakeText(raw.Substring(0, colon), 13.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
				head.TextWrapping = TextWrapping.Wrap;
				textStack.Children.Add(head);

				TextBlock desc = UiKit.MakeText(raw.Substring(colon + 1).Trim(), 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
				desc.TextWrapping = TextWrapping.Wrap;
				desc.LineHeight = 18;
				desc.Margin = new Thickness(0, 2, 0, 0);
				textStack.Children.Add(desc);
			}
			else
			{
				TextBlock desc = UiKit.MakeText(raw, 13, FontWeights.Normal, "TextPrimaryBrush", false);
				desc.TextWrapping = TextWrapping.Wrap;
				desc.LineHeight = 19;
				textStack.Children.Add(desc);
			}
			SetColumn(textStack, 1);
			row.Children.Add(textStack);
			list.Children.Add(row);
		}
		return list;
	}

	private UIElement BuildReadyStep()
	{
		StackPanel sp = new StackPanel();
		sp.HorizontalAlignment = HorizontalAlignment.Center;
		sp.VerticalAlignment = VerticalAlignment.Center;
		sp.Margin = new Thickness(0, 12, 0, 8);

		Border iconCircle = new Border();
		iconCircle.Width = 64;
		iconCircle.Height = 64;
		iconCircle.CornerRadius = new CornerRadius(32);
		iconCircle.HorizontalAlignment = HorizontalAlignment.Center;
		iconCircle.Margin = new Thickness(0, 0, 0, 18);
		iconCircle.SetResourceReference(Border.BackgroundProperty, "SuccessBgBrush");

		FrameworkElement ic = IconLibrary.CreateIconElement("check-circle-2", 32, "SuccessFgBrush", 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		iconCircle.Child = ic;
		sp.Children.Add(iconCircle);

		TextBlock title = UiKit.MakeText("You're ready to go.", 30, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextAlignment = TextAlignment.Center;
		title.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(title);

		string drivesSummary = _selectedDrivesCache.Count > 0
			? string.Join(", ", _selectedDrivesCache.ToArray())
			: "local drives";
		bool optInPref = _hasPrefDraft ? _draftScheduled : _settings.ScheduledMonitoringEnabled;
		int preferredHour = _hasPrefDraft ? _draftHour : _settings.PreferredNotificationHour;
		int lowPct = _hasPrefDraft && _draftLowSpacePct > 0 ? _draftLowSpacePct : _settings.LowSpacePercent;
		string scheduleSummary = optInPref
			? string.Format(CultureInfo.InvariantCulture, "Daily check is opt-in (enable {0:00}:00 anytime in Settings → Monitoring)", preferredHour)
			: "Manual scans only (enable scheduling anytime in Settings → Monitoring)";

		TextBlock copy = UiKit.MakeText(
			"Checking " + drivesSummary + "  ·  " + scheduleSummary + "  ·  Low-space warning below " + lowPct.ToString(CultureInfo.InvariantCulture) + "%.",
			13, FontWeights.Medium, "TextSecondaryBrush", false);
		copy.TextAlignment = TextAlignment.Center;
		copy.TextWrapping = TextWrapping.Wrap;
		copy.Margin = new Thickness(0, 10, 0, 8);
		sp.Children.Add(copy);

		TextBlock note = UiKit.MakeText(
			"Choose how you would like to begin. You can switch views, pause checks, or press F1 for help anytime.",
			13.5, FontWeights.Normal, "TextMutedBrush", false);
		note.TextAlignment = TextAlignment.Center;
		note.TextWrapping = TextWrapping.Wrap;
		note.MaxWidth = 460;
		note.LineHeight = 20;
		note.Margin = new Thickness(0, 0, 0, 24);
		sp.Children.Add(note);

		// Three clear choices
		WrapPanel choices = new WrapPanel();
		choices.HorizontalAlignment = HorizontalAlignment.Center;

		Button scanBtn = UiKit.MakePrimaryButton("Start my first scan", "play", delegate { RaiseCompleted(true); });
		scanBtn.Height = 40;
		scanBtn.Padding = new Thickness(18, 0, 18, 0);
		scanBtn.Margin = new Thickness(5, 4, 5, 4);
		choices.Children.Add(scanBtn);

		Button tourBtn = UiKit.MakeSecondaryButton("Show me how it works", "compass", delegate { RaiseStartTour(); });
		tourBtn.Height = 40;
		tourBtn.Padding = new Thickness(16, 0, 16, 0);
		tourBtn.Margin = new Thickness(5, 4, 5, 4);
		choices.Children.Add(tourBtn);

		Button exploreBtn = UiKit.MakeSecondaryButton("Explore the dashboard", "layout-grid", delegate { RaiseCompleted(false); });
		exploreBtn.Height = 40;
		exploreBtn.Padding = new Thickness(16, 0, 16, 0);
		exploreBtn.Margin = new Thickness(5, 4, 5, 4);
		choices.Children.Add(exploreBtn);

		sp.Children.Add(choices);

		Button demoLink = UiKit.MakeGhostButton("Try with sample data", "sparkles", delegate { RaiseStartDemo(); });
		demoLink.HorizontalAlignment = HorizontalAlignment.Center;
		demoLink.Margin = new Thickness(0, 14, 0, 0);
		demoLink.Height = 32;
		demoLink.Padding = new Thickness(12, 0, 12, 0);
		sp.Children.Add(demoLink);

		return sp;
	}

	private void OnBackClicked()
	{
		if (_currentStep == 1)
			CaptureDrivesSelectionDraft();
		else if (_currentStep == 2)
			CapturePreferencesDraft();
		if (_currentStep > 0)
			ShowStep(_currentStep - 1);
	}

	private void CaptureDrivesSelectionDraft()
	{
		List<string> selected = new List<string>();
		for (int i = 0; i < _driveCheckboxes.Count && i < _driveRoots.Count; i++)
		{
			if (_driveCheckboxes[i].IsChecked == true)
				selected.Add(_driveRoots[i]);
		}
		if (selected.Count > 0)
			_selectedDrivesCache = selected;
	}

	private void CapturePreferencesDraft()
	{
		if (_scheduledToggle == null || _hourCombo == null || _intervalBox == null || _lowSpaceBox == null || _suddenDropBox == null || _quietHoursToggle == null)
			return;
		_hasPrefDraft = true;
		_draftScheduled = (_scheduledToggle.IsChecked == true);
		_draftHour = _hourCombo.SelectedIndex >= 0 ? _hourCombo.SelectedIndex : 10;
		_draftIntervalText = _intervalBox.Text ?? string.Empty;
		_draftLowSpaceText = _lowSpaceBox.Text ?? string.Empty;
		_draftSuddenDropText = _suddenDropBox.Text ?? string.Empty;
		_draftQuietHours = (_quietHoursToggle.IsChecked == true);
	}

	private void OnNextClicked()
	{
		if (_currentStep == 1)
		{
			if (!CommitDrivesStep())
				return;
			ShowStep(2);
			return;
		}
		if (_currentStep == 2)
		{
			if (!CommitPreferencesStep())
				return;
			ShowStep(3);
			return;
		}
		if (_currentStep == 3)
		{
			ShowStep(4);
			return;
		}
		if (_currentStep < StepCount - 1)
			ShowStep(_currentStep + 1);
	}

	private bool CommitDrivesStep()
	{
		List<string> selected = new List<string>();
		for (int i = 0; i < _driveCheckboxes.Count && i < _driveRoots.Count; i++)
		{
			if (_driveCheckboxes[i].IsChecked == true)
				selected.Add(_driveRoots[i]);
		}

		// Allow advancing cleanly if no drives exist at all
		if (_driveRoots.Count > 0 && selected.Count == 0)
		{
			if (_driveErrorText != null)
			{
				_driveErrorText.Text = "Select at least one ready drive to monitor.";
				_driveErrorText.Visibility = Visibility.Visible;
			}
			return false;
		}

		// Defer disk persistence until onboarding completion so skipping or entering demo mode never writes files.
		_selectedDrivesCache = selected;
		if (_driveErrorText != null)
			_driveErrorText.Visibility = Visibility.Collapsed;
		return true;
	}

	private bool CommitPreferencesStep()
	{
		CapturePreferencesDraft();

		int interval;
		if (!int.TryParse(_draftIntervalText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out interval) || interval < 1 || interval > 90)
		{
			ShowPrefError("Detailed folder scan interval must be a whole number between 1 and 90 days.");
			return false;
		}

		int lowPct;
		if (!int.TryParse(_draftLowSpaceText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out lowPct) || lowPct < 1 || lowPct > 50)
		{
			ShowPrefError("Low-space warning must be a whole number between 1% and 50%.");
			return false;
		}

		double dropGiB;
		if (!double.TryParse(_draftSuddenDropText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out dropGiB) || double.IsNaN(dropGiB) || double.IsInfinity(dropGiB) || dropGiB < 0.5 || dropGiB > 500.0)
		{
			ShowPrefError("Sudden drop alert must be between 0.5 and 500 GiB.");
			return false;
		}

		_draftIntervalDays = interval;
		_draftLowSpacePct = lowPct;
		_draftSuddenDropGiB = dropGiB;

		if (_prefErrorText != null)
			_prefErrorText.Visibility = Visibility.Collapsed;
		return true;
	}

	private void CommitOnboardingOnFinish()
	{
		if (IsEffectivelyDemo)
			return;

		string blockReason;
		if (!AppExecutionContext.GuardProductionOperation("complete onboarding setup", out blockReason))
			return;

		if (_hasPrefDraft)
		{
			_settings.ScheduledMonitoringEnabled = _draftScheduled;
			_settings.PreferredNotificationHour = _draftHour;
			if (_draftIntervalDays >= 1 && _draftIntervalDays <= 90)
				_settings.ScanIntervalDays = _draftIntervalDays;
			if (_draftLowSpacePct >= 1 && _draftLowSpacePct <= 50)
				_settings.LowSpacePercent = _draftLowSpacePct;
			if (_draftSuddenDropGiB >= 0.5 && _draftSuddenDropGiB <= 500.0)
				_settings.SuddenDropGiB = _draftSuddenDropGiB;
			_settings.QuietHoursEnabled = _draftQuietHours;
		}

		if (_selectedDrivesCache.Count > 0)
		{
			try
			{
				AppServices.SaveMonitoredDrives(_selectedDrivesCache);
			}
			catch
			{
				// Caller proceeds into the dashboard cleanly even if the drive list file is read-only.
			}
		}
	}

	private void ShowPrefError(string msg)
	{
		if (_prefErrorText != null)
		{
			_prefErrorText.Text = msg;
			_prefErrorText.Visibility = Visibility.Visible;
		}
	}

	private void RaiseCompleted(bool startFirstScan)
	{
		CommitOnboardingOnFinish();
		Action<bool> h = Completed;
		if (h != null)
			h(startFirstScan);
	}

	private void RaiseSkipped()
	{
		Action h = Skipped;
		if (h != null)
			h();
	}

	private void RaiseStartTour()
	{
		CommitOnboardingOnFinish();
		Action h = StartTourRequested;
		if (h != null)
			h();
	}

	private void RaiseStartDemo()
	{
		Action h = StartDemoRequested;
		if (h != null)
			h();
	}

	private static CheckBox MakeToggle(bool value, string name)
	{
		CheckBox cb = new CheckBox();
		Style st = UiKit.FindStyle("SwToggleSwitch");
		if (st != null)
			cb.Style = st;
		cb.IsChecked = value;
		AutomationProperties.SetName(cb, name);
		return cb;
	}

	private static ComboBox MakeHourCombo(int selectedHour)
	{
		ComboBox combo = new ComboBox();
		Style st = UiKit.FindStyle("SwComboBox");
		if (st != null)
			combo.Style = st;
		combo.Width = 104;
		combo.Height = 34;
		for (int h = 0; h < 24; h++)
			combo.Items.Add(string.Format(CultureInfo.InvariantCulture, "{0:00}:00", h));
		int clamped = selectedHour < 0 ? 0 : (selectedHour > 23 ? 23 : selectedHour);
		combo.SelectedIndex = clamped;
		AutomationProperties.SetName(combo, "Daily check hour");
		return combo;
	}

	private static TextBox MakeNumericBox(string value, double width, string name)
	{
		TextBox tb = new TextBox();
		Style st = UiKit.FindStyle("SwTextBox");
		if (st != null)
			tb.Style = st;
		tb.Width = width;
		tb.Height = 34;
		tb.FontFamily = BrandFonts.Mono;
		tb.Text = value;
		tb.Padding = new Thickness(10, 4, 10, 4);
		tb.TextAlignment = TextAlignment.Right;
		AutomationProperties.SetName(tb, name);
		return tb;
	}

	private static int ModeToIndex(string mode)
	{
		string n = DesignTokens.NormalizeMode(mode);
		if (n == "Light") return 1;
		if (n == "Dark") return 2;
		return 0;
	}

	private static string IndexToMode(int index)
	{
		if (index == 1) return "Light";
		if (index == 2) return "Dark";
		return "System";
	}

	private static bool ContainsIgnoreCase(List<string> list, string target)
	{
		for (int i = 0; i < list.Count; i++)
		{
			if (string.Equals(list[i], target, StringComparison.OrdinalIgnoreCase))
				return true;
		}
		return false;
	}
}

// Compact dismissible welcome bar shown to existing Storage Watch v2.0.0 users after upgrading to v3.0.0.
internal sealed class UpgradeWelcomeBanner : Border
{
	private readonly ContentControl _logoHost;
	private bool _themeHooked;

	internal event Action StartTourRequested;
	internal event Action Dismissed;

	internal UpgradeWelcomeBanner()
	{
		CornerRadius = DesignTokens.RadiusPanel;
		BorderThickness = new Thickness(1);
		Padding = new Thickness(18, 14, 18, 14);
		SnapsToDevicePixels = true;
		SetResourceReference(BorderBrushProperty, "BorderStrongBrush");
		AutomationProperties.SetName(this, "Welcome to Storage Watch v3.0");

		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_logoHost = new ContentControl();
		_logoHost.Focusable = false;
		_logoHost.VerticalAlignment = VerticalAlignment.Center;
		_logoHost.Margin = new Thickness(0, 0, 14, 0);
		Grid.SetColumn(_logoHost, 0);
		grid.Children.Add(_logoHost);

		StackPanel textStack = new StackPanel();
		textStack.VerticalAlignment = VerticalAlignment.Center;
		textStack.Margin = new Thickness(0, 0, 16, 0);

		TextBlock title = UiKit.MakeText("Welcome to the new Storage Watch.", 14.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		textStack.Children.Add(title);

		TextBlock desc = UiKit.MakeText(
			"Explore the refreshed interface, light and dark themes, everyday help search, and guided tutorials. All of your existing reports and settings have been preserved.",
			12.5, FontWeights.Normal, "TextSecondaryBrush", false);
		desc.TextWrapping = TextWrapping.Wrap;
		desc.Margin = new Thickness(0, 2, 0, 0);
		textStack.Children.Add(desc);

		Grid.SetColumn(textStack, 1);
		grid.Children.Add(textStack);

		StackPanel actions = new StackPanel();
		actions.Orientation = Orientation.Horizontal;
		actions.VerticalAlignment = VerticalAlignment.Center;

		Button tourBtn = UiKit.MakePrimaryButton("Take a quick tour", "compass", delegate
		{
			Action h = StartTourRequested;
			if (h != null)
				h();
		});
		tourBtn.Height = 34;
		tourBtn.Padding = new Thickness(14, 0, 14, 0);
		tourBtn.Margin = new Thickness(0, 0, 8, 0);
		actions.Children.Add(tourBtn);

		Button dismissBtn = UiKit.MakeSecondaryButton("Continue to dashboard", null, delegate
		{
			Action h = Dismissed;
			if (h != null)
				h();
		});
		dismissBtn.Height = 34;
		dismissBtn.Padding = new Thickness(14, 0, 14, 0);
		actions.Children.Add(dismissBtn);

		Grid.SetColumn(actions, 2);
		grid.Children.Add(actions);

		Child = grid;
		ApplyThemeVisuals();

		Loaded += delegate { HookTheme(); };
		Unloaded += delegate { UnhookTheme(); };
		HookTheme();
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
		ApplyThemeVisuals();
	}

	private void ApplyThemeVisuals()
	{
		Background = DesignTokens.OnboardingGradientBrush(DesignTokens.IsDark);
		BrandAssets.LogoVariant variant = DesignTokens.IsDark
			? BrandAssets.LogoVariant.PastelOnCarbon
			: BrandAssets.LogoVariant.CarbonOnPorcelain;
		_logoHost.Content = BrandAssets.CreateLogo(36, variant);
	}
}
