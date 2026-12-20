using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// Primary Overview dashboard matching the approved Storage Watch v3.0 composition:
// 4 pastel signature metric cards above a two-column Drives + Largest Folders workspace panel.
internal sealed class DashboardView : Grid
{
	private const int MaxVisibleFolders = 15;

	private readonly TextBlock _subtitle;
	private readonly Button _scanButton;
	private readonly TextBlock _scanProgressText;
	private readonly UniformGrid _metricsGrid;
	private readonly Border _cardCapacity;
	private readonly Border _cardAvailable;
	private readonly Border _cardUsed;
	private readonly Border _cardGrowth;
	private readonly TextBlock _capValue;
	private readonly TextBlock _capSub;
	private readonly TextBlock _availValue;
	private readonly TextBlock _availSub;
	private readonly TextBlock _usedValue;
	private readonly TextBlock _usedSub;
	private readonly TextBlock _growthValue;
	private readonly TextBlock _growthSub;

	private readonly Grid _mainSplit;
	private readonly Border _drivesHostPanel;
	private readonly TextBlock _drivesCountText;
	private readonly StackPanel _drivesListHost;
	private readonly Border _lowSpaceBanner;
	private readonly TextBlock _lowSpaceText;

	private readonly Border _foldersHostPanel;
	private readonly ComboBox _driveCombo;
	private readonly TextBox _searchBox;
	private readonly TextBlock _searchPlaceholder;
	private readonly SegmentedControl _sortToggle;
	private readonly Grid _tableHeaderRow;
	private readonly StackPanel _foldersListHost;
	private readonly ContentControl _foldersEmptyHost;
	private readonly TextBlock _foldersFooterNote;

	private Settings _settings;
	private List<DriveMetric> _drives = new List<DriveMetric>();
	private ReportDataset _report;
	private string _selectedDriveRoot = string.Empty;
	private bool _suppressEvents;
	private bool _isScanning;
	private bool _twoByTwoMetrics;

	internal event Action ScanRequested;
	internal event Action CancelScanRequested;
	internal event Action<string> AnalyzeFolderRequested;
	internal event Action<string> NavigateRequested;

	internal DashboardView()
	{
		ScrollViewer scroller = new ScrollViewer();
		scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

		StackPanel root = new StackPanel();
		root.Margin = new Thickness(DesignTokens.ContentPadding);

		// Header
		StackPanel headerRight = new StackPanel();
		headerRight.Orientation = Orientation.Horizontal;
		headerRight.VerticalAlignment = VerticalAlignment.Center;

		_scanProgressText = UiKit.MakeText(string.Empty, 12.5, FontWeights.Normal, "TextMutedBrush", true);
		_scanProgressText.VerticalAlignment = VerticalAlignment.Center;
		_scanProgressText.Margin = new Thickness(0, 0, 12, 0);
		_scanProgressText.Visibility = Visibility.Collapsed;
		headerRight.Children.Add(_scanProgressText);

		_scanButton = UiKit.MakePrimaryButton("Scan now", "refresh-cw", OnScanButtonClicked);
		headerRight.Children.Add(_scanButton);

		Grid header = UiKit.MakePageHeader("Overview", "Not scanned yet", headerRight);
		_subtitle = FindSubtitle(header);
		root.Children.Add(header);

		// 4 Signature Pastel Metric Cards
		_metricsGrid = new UniformGrid();
		_metricsGrid.Columns = 4;
		_metricsGrid.Margin = new Thickness(0, 0, 0, 20);

		TextBlock ignoredLabel1;
		_cardCapacity = UiKit.MakeMetricCard(
			"BrandPowderBlueBrush",
			"hard-drive",
			"—",
			"Total capacity",
			"No drives detected",
			out _capValue,
			out ignoredLabel1,
			out _capSub);
		AutomationProperties.SetName(_cardCapacity, "Total capacity metric card");

		TextBlock ignoredLabel2;
		_cardAvailable = UiKit.MakeMetricCard(
			"BrandSoftSageBrush",
			"database",
			"—",
			"Available space",
			"Waiting for drive data",
			out _availValue,
			out ignoredLabel2,
			out _availSub);
		AutomationProperties.SetName(_cardAvailable, "Available space metric card");

		TextBlock ignoredLabel3;
		_cardUsed = UiKit.MakeMetricCard(
			"BrandButterYellowBrush",
			"layers",
			"—",
			"Used space",
			"Waiting for drive data",
			out _usedValue,
			out ignoredLabel3,
			out _usedSub);
		AutomationProperties.SetName(_cardUsed, "Used space metric card");

		TextBlock ignoredLabel4;
		_cardGrowth = UiKit.MakeMetricCard(
			"BrandMistLavenderBrush",
			"trending-up",
			"Unavailable",
			"7-day growth",
			"Needs 2+ scans",
			out _growthValue,
			out ignoredLabel4,
			out _growthSub);
		AutomationProperties.SetName(_cardGrowth, "7-day growth metric card");

		_metricsGrid.Children.Add(_cardCapacity);
		_metricsGrid.Children.Add(_cardAvailable);
		_metricsGrid.Children.Add(_cardUsed);
		_metricsGrid.Children.Add(_cardGrowth);
		ApplyMetricCardLayout(false);
		root.Children.Add(_metricsGrid);

		// Main Two-Column Rounded Panel
		Border mainPanel = new Border();
		mainPanel.CornerRadius = DesignTokens.RadiusPanel;
		mainPanel.BorderThickness = new Thickness(1);
		mainPanel.SnapsToDevicePixels = true;
		mainPanel.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		mainPanel.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		_mainSplit = new Grid();
		_mainSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(35, GridUnitType.Star), MinWidth = 260 });
		_mainSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_mainSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(65, GridUnitType.Star), MinWidth = 360 });

		// Left Column: Drives
		_drivesHostPanel = new Border();
		_drivesHostPanel.Padding = new Thickness(20, 20, 20, 20);
		_drivesHostPanel.Background = Brushes.Transparent;

		StackPanel drivesCol = new StackPanel();
		Grid drivesHeader = new Grid();
		drivesHeader.Margin = new Thickness(0, 0, 0, 14);
		drivesHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		drivesHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock drivesTitle = UiKit.MakeText("Drives", 16, FontWeights.SemiBold, "TextPrimaryBrush", false);
		drivesTitle.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(drivesTitle, 0);
		drivesHeader.Children.Add(drivesTitle);

		_drivesCountText = UiKit.MakeText("0 monitored", 12, FontWeights.Normal, "TextMutedBrush", false);
		_drivesCountText.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_drivesCountText, 1);
		drivesHeader.Children.Add(_drivesCountText);
		drivesCol.Children.Add(drivesHeader);

		_drivesListHost = new StackPanel();
		drivesCol.Children.Add(_drivesListHost);

		// Low-space warning callout
		_lowSpaceBanner = new Border();
		_lowSpaceBanner.CornerRadius = new CornerRadius(12);
		_lowSpaceBanner.Padding = new Thickness(14, 12, 14, 12);
		_lowSpaceBanner.Margin = new Thickness(0, 12, 0, 0);
		_lowSpaceBanner.BorderThickness = new Thickness(1);
		_lowSpaceBanner.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
		_lowSpaceBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		_lowSpaceBanner.Visibility = Visibility.Collapsed;

		StackPanel warnStack = new StackPanel();
		Grid warnTop = new Grid();
		warnTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		warnTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		FrameworkElement warnIcon = IconLibrary.CreateIconElement("alert-triangle", 16, "WarningFgBrush", 1.8);
		warnIcon.VerticalAlignment = VerticalAlignment.Top;
		warnIcon.Margin = new Thickness(0, 2, 8, 0);
		SetColumn(warnIcon, 0);
		warnTop.Children.Add(warnIcon);

		_lowSpaceText = UiKit.MakeText(string.Empty, 12.5, FontWeights.Medium, "WarningFgBrush", false);
		_lowSpaceText.TextWrapping = TextWrapping.Wrap;
		SetColumn(_lowSpaceText, 1);
		warnTop.Children.Add(_lowSpaceText);
		warnStack.Children.Add(warnTop);

		Button reviewBtn = UiKit.MakeGhostButton("Review storage", "arrow-right", delegate
		{
			Action<string> h = NavigateRequested;
			if (h != null) h("Cleanup");
		});
		reviewBtn.HorizontalAlignment = HorizontalAlignment.Left;
		reviewBtn.Margin = new Thickness(16, 6, 0, 0);
		warnStack.Children.Add(reviewBtn);

		_lowSpaceBanner.Child = warnStack;
		drivesCol.Children.Add(_lowSpaceBanner);

		_drivesHostPanel.Child = drivesCol;
		SetColumn(_drivesHostPanel, 0);
		_mainSplit.Children.Add(_drivesHostPanel);

		// Vertical divider
		Border divider = new Border();
		divider.Width = 1;
		divider.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		SetColumn(divider, 1);
		_mainSplit.Children.Add(divider);

		// Right Column: Largest Folders
		_foldersHostPanel = new Border();
		_foldersHostPanel.Padding = new Thickness(20, 20, 20, 16);
		_foldersHostPanel.Background = Brushes.Transparent;

		StackPanel foldersCol = new StackPanel();

		// Title + "View all folders"
		Grid foldersHeader = new Grid();
		foldersHeader.Margin = new Thickness(0, 0, 0, 14);
		foldersHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		foldersHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock foldersTitle = UiKit.MakeText("Largest folders", 16, FontWeights.SemiBold, "TextPrimaryBrush", false);
		foldersTitle.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(foldersTitle, 0);
		foldersHeader.Children.Add(foldersTitle);

		Button viewAllBtn = UiKit.MakeGhostButton("View all folders", "arrow-right", delegate
		{
			Action<string> h = NavigateRequested;
			if (h != null) h("Explorer");
		});
		SetColumn(viewAllBtn, 1);
		foldersHeader.Children.Add(viewAllBtn);
		foldersCol.Children.Add(foldersHeader);

		// Controls toolbar: Drive dropdown, Search box, Sort toggle
		Grid toolbar = new Grid();
		toolbar.Margin = new Thickness(0, 0, 0, 14);
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_driveCombo = new ComboBox();
		Style comboStyle = UiKit.FindStyle("SwComboBox");
		if (comboStyle != null) _driveCombo.Style = comboStyle;
		_driveCombo.MinWidth = 136;
		_driveCombo.MaxWidth = 200;
		_driveCombo.Margin = new Thickness(0, 0, 10, 0);
		_driveCombo.VerticalAlignment = VerticalAlignment.Center;
		AutomationProperties.SetName(_driveCombo, "Filter folders by drive");
		_driveCombo.SelectionChanged += OnDriveComboChanged;
		SetColumn(_driveCombo, 0);
		toolbar.Children.Add(_driveCombo);

		// Search input with inline icon & placeholder
		Grid searchHost = new Grid();
		searchHost.Margin = new Thickness(0, 0, 10, 0);
		searchHost.VerticalAlignment = VerticalAlignment.Center;

		_searchBox = new TextBox();
		Style tbStyle = UiKit.FindStyle("SwTextBox");
		if (tbStyle != null) _searchBox.Style = tbStyle;
		_searchBox.Height = 36;
		_searchBox.Padding = new Thickness(32, 6, 10, 6);
		AutomationProperties.SetName(_searchBox, "Search largest folders");
		_searchBox.TextChanged += OnSearchTextChanged;
		searchHost.Children.Add(_searchBox);

		FrameworkElement searchIcon = IconLibrary.CreateIconElement("search", 15, "TextMutedBrush", 1.8);
		searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
		searchIcon.VerticalAlignment = VerticalAlignment.Center;
		searchIcon.Margin = new Thickness(11, 0, 0, 0);
		searchIcon.IsHitTestVisible = false;
		searchHost.Children.Add(searchIcon);

		_searchPlaceholder = UiKit.MakeText("Search folders...", 13, FontWeights.Normal, "TextMutedBrush", false);
		_searchPlaceholder.HorizontalAlignment = HorizontalAlignment.Left;
		_searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
		_searchPlaceholder.Margin = new Thickness(34, 0, 0, 0);
		_searchPlaceholder.IsHitTestVisible = false;
		searchHost.Children.Add(_searchPlaceholder);

		SetColumn(searchHost, 1);
		toolbar.Children.Add(searchHost);

		_sortToggle = new SegmentedControl("Size", "Growth");
		_sortToggle.VerticalAlignment = VerticalAlignment.Center;
		_sortToggle.SelectionChanged += delegate { RenderFolders(); };
		AutomationProperties.SetName(_sortToggle, "Sort largest folders by");
		SetColumn(_sortToggle, 2);
		toolbar.Children.Add(_sortToggle);

		foldersCol.Children.Add(toolbar);

		// Table header row
		_tableHeaderRow = new Grid();
		_tableHeaderRow.Margin = new Thickness(10, 0, 10, 6);
		_tableHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		_tableHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		_tableHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
		_tableHeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });

		TextBlock hFolder = UiKit.MakeText("FOLDER", 11, FontWeights.SemiBold, "TextMutedBrush", false);
		SetColumn(hFolder, 0);
		_tableHeaderRow.Children.Add(hFolder);

		TextBlock hSize = UiKit.MakeText("SIZE", 11, FontWeights.SemiBold, "TextMutedBrush", false);
		hSize.TextAlignment = TextAlignment.Right;
		SetColumn(hSize, 1);
		_tableHeaderRow.Children.Add(hSize);

		TextBlock hDelta = UiKit.MakeText("CHANGE", 11, FontWeights.SemiBold, "TextMutedBrush", false);
		hDelta.TextAlignment = TextAlignment.Right;
		SetColumn(hDelta, 2);
		_tableHeaderRow.Children.Add(hDelta);

		TextBlock hActions = UiKit.MakeText("OPEN", 11, FontWeights.SemiBold, "TextMutedBrush", false);
		hActions.TextAlignment = TextAlignment.Right;
		SetColumn(hActions, 3);
		_tableHeaderRow.Children.Add(hActions);

		foldersCol.Children.Add(_tableHeaderRow);

		Border headerRule = new Border();
		headerRule.Height = 1;
		headerRule.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		foldersCol.Children.Add(headerRule);

		_foldersListHost = new StackPanel();
		foldersCol.Children.Add(_foldersListHost);

		_foldersEmptyHost = new ContentControl();
		_foldersEmptyHost.Visibility = Visibility.Collapsed;
		foldersCol.Children.Add(_foldersEmptyHost);

		_foldersFooterNote = UiKit.MakeText(string.Empty, 12, FontWeights.Normal, "TextMutedBrush", false);
		_foldersFooterNote.Margin = new Thickness(10, 12, 10, 0);
		_foldersFooterNote.Visibility = Visibility.Collapsed;
		foldersCol.Children.Add(_foldersFooterNote);

		_foldersHostPanel.Child = foldersCol;
		SetColumn(_foldersHostPanel, 2);
		_mainSplit.Children.Add(_foldersHostPanel);

		mainPanel.Child = _mainSplit;
		root.Children.Add(mainPanel);

		scroller.Content = root;
		Children.Add(scroller);

		SizeChanged += OnViewSizeChanged;
	}

	internal void UpdateData(Settings settings, IList<DriveMetric> drives, ReportDataset report)
	{
		_settings = settings;
		_drives = drives != null ? new List<DriveMetric>(drives) : new List<DriveMetric>();
		_report = report;

		if (_subtitle != null)
		{
			_subtitle.Text = AppServices.FormatRelativeTime(_report != null ? _report.LastScanUtc : (DateTime?)null);
		}

		// Preserve valid selected drive or fall back to Settings.SelectedDrive / first ready drive
		if (!string.IsNullOrEmpty(_selectedDriveRoot))
		{
			bool stillExists = _drives.Any(d => string.Equals(d.Root, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase));
			if (!stillExists)
				_selectedDriveRoot = string.Empty;
		}
		if (string.IsNullOrEmpty(_selectedDriveRoot) && _settings != null && !string.IsNullOrEmpty(_settings.SelectedDrive))
		{
			if (_drives.Any(d => string.Equals(d.Root, _settings.SelectedDrive, StringComparison.OrdinalIgnoreCase)))
				_selectedDriveRoot = _settings.SelectedDrive;
		}

		PopulateDriveCombo();
		UpdateMetrics();
		RenderDrives();
		RenderFolders();
	}

	internal void SetScanningState(bool scanning, long filesScanned)
	{
		_isScanning = scanning;
		if (scanning)
		{
			SetScanButtonContent("Cancel scan", "square");
			_scanProgressText.Text = filesScanned > 0
				? string.Format(CultureInfo.CurrentCulture, "Scanning... {0:N0} files", filesScanned)
				: "Starting scan...";
			_scanProgressText.Visibility = Visibility.Visible;
		}
		else
		{
			SetScanButtonContent("Scan now", "refresh-cw");
			_scanProgressText.Text = string.Empty;
			_scanProgressText.Visibility = Visibility.Collapsed;
		}
	}

	internal void FocusSearch()
	{
		_searchBox.Focus();
		_searchBox.SelectAll();
	}

	internal FrameworkElement GetSpotlightTarget(string key)
	{
		if (string.Equals(key, "dashboard.metrics", StringComparison.OrdinalIgnoreCase))
			return _metricsGrid;
		if (string.Equals(key, "dashboard.drives", StringComparison.OrdinalIgnoreCase))
			return _drivesHostPanel;
		if (string.Equals(key, "dashboard.scan", StringComparison.OrdinalIgnoreCase))
			return _scanButton;
		if (string.Equals(key, "dashboard.folders", StringComparison.OrdinalIgnoreCase))
			return _foldersHostPanel;
		return null;
	}

	private void SetScanButtonContent(string label, string iconName)
	{
		StackPanel sp = new StackPanel();
		sp.Orientation = Orientation.Horizontal;
		sp.VerticalAlignment = VerticalAlignment.Center;
		sp.HorizontalAlignment = HorizontalAlignment.Center;

		FrameworkElement ic = IconLibrary.CreateIconElement(iconName, 15, "PrimaryBtnFgBrush", 1.8);
		ic.VerticalAlignment = VerticalAlignment.Center;
		sp.Children.Add(ic);

		TextBlock tb = new TextBlock();
		tb.Text = label;
		tb.VerticalAlignment = VerticalAlignment.Center;
		tb.Margin = new Thickness(8, 0, 0, 0);
		sp.Children.Add(tb);

		_scanButton.Content = sp;
		AutomationProperties.SetName(_scanButton, label);
	}

	private void OnScanButtonClicked(object sender, RoutedEventArgs e)
	{
		if (_isScanning)
		{
			Action h = CancelScanRequested;
			if (h != null) h();
		}
		else
		{
			Action h = ScanRequested;
			if (h != null) h();
		}
	}

	private void OnViewSizeChanged(object sender, SizeChangedEventArgs e)
	{
		bool compact = e.NewSize.Width < 860;
		if (compact != _twoByTwoMetrics)
		{
			_twoByTwoMetrics = compact;
			ApplyMetricCardLayout(compact);
		}
	}

	private void ApplyMetricCardLayout(bool twoByTwo)
	{
		if (twoByTwo)
		{
			_metricsGrid.Columns = 2;
			_cardCapacity.Margin = new Thickness(0, 0, 8, 12);
			_cardAvailable.Margin = new Thickness(8, 0, 0, 12);
			_cardUsed.Margin = new Thickness(0, 0, 8, 0);
			_cardGrowth.Margin = new Thickness(8, 0, 0, 0);
		}
		else
		{
			_metricsGrid.Columns = 4;
			_cardCapacity.Margin = new Thickness(0, 0, 12, 0);
			_cardAvailable.Margin = new Thickness(4, 0, 8, 0);
			_cardUsed.Margin = new Thickness(8, 0, 4, 0);
			_cardGrowth.Margin = new Thickness(12, 0, 0, 0);
		}
	}

	private void PopulateDriveCombo()
	{
		_suppressEvents = true;
		try
		{
			_driveCombo.Items.Clear();

			ComboBoxItem allItem = new ComboBoxItem();
			allItem.Content = "All drives";
			allItem.Tag = string.Empty;
			_driveCombo.Items.Add(allItem);

			int selectedIdx = 0;
			for (int i = 0; i < _drives.Count; i++)
			{
				DriveMetric dm = _drives[i];
				ComboBoxItem item = new ComboBoxItem();
				item.Content = string.IsNullOrEmpty(dm.Label) ? dm.Root : dm.Root + "  " + dm.Label;
				item.Tag = dm.Root;
				_driveCombo.Items.Add(item);
				if (!string.IsNullOrEmpty(_selectedDriveRoot) && string.Equals(dm.Root, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase))
					selectedIdx = i + 1;
			}
			_driveCombo.SelectedIndex = selectedIdx;
		}
		finally
		{
			_suppressEvents = false;
		}
	}

	private void OnDriveComboChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_suppressEvents) return;
		ComboBoxItem item = _driveCombo.SelectedItem as ComboBoxItem;
		_selectedDriveRoot = item != null && item.Tag is string ? (string)item.Tag : string.Empty;
		UpdateMetrics();
		RenderDrives();
		RenderFolders();
	}

	private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
	{
		_searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
		RenderFolders();
	}

	private void SelectDrive(string driveRoot)
	{
		_selectedDriveRoot = driveRoot ?? string.Empty;
		PopulateDriveCombo();
		UpdateMetrics();
		RenderDrives();
		RenderFolders();
	}

	private void UpdateMetrics()
	{
		List<DriveMetric> scope = new List<DriveMetric>();
		if (!string.IsNullOrEmpty(_selectedDriveRoot))
		{
			DriveMetric match = _drives.FirstOrDefault(d => string.Equals(d.Root, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase) && d.Ready);
			if (match != null) scope.Add(match);
		}
		else
		{
			scope.AddRange(_drives.Where(d => d.Ready));
		}

		if (scope.Count == 0)
		{
			_capValue.Text = "—";
			_capSub.Text = "No ready drives";
			_capSub.Visibility = Visibility.Visible;

			_availValue.Text = "—";
			_availSub.Text = "Unavailable";
			_availSub.Visibility = Visibility.Visible;

			_usedValue.Text = "—";
			_usedSub.Text = "Unavailable";
			_usedSub.Visibility = Visibility.Visible;

			_growthValue.Text = "Unavailable";
			_growthSub.Text = "Needs 2+ scans";
			_growthSub.Visibility = Visibility.Visible;
			return;
		}

		long total = 0;
		long free = 0;
		long used = 0;
		bool anyGrowth = false;
		double growthSum = 0;
		bool anyLow = false;

		for (int i = 0; i < scope.Count; i++)
		{
			DriveMetric d = scope[i];
			total += d.TotalBytes;
			free += d.FreeBytes;
			used += d.UsedBytes;
			if (d.LowSpace) anyLow = true;
			if (d.GrowthWeekBytes.HasValue)
			{
				anyGrowth = true;
				growthSum += d.GrowthWeekBytes.Value;
			}
		}

		double freePct = total > 0 ? (free * 100.0 / total) : 0;
		double usedPct = total > 0 ? (used * 100.0 / total) : 0;

		_capValue.Text = AppServices.FormatGiB(total);
		_capSub.Text = scope.Count == 1
			? scope[0].Root + " · " + scope[0].Label
			: scope.Count.ToString(CultureInfo.InvariantCulture) + " monitored drives";
		_capSub.Visibility = Visibility.Visible;

		_availValue.Text = AppServices.FormatGiB(free);
		_availSub.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}% free{1}", freePct, anyLow ? " · Low space" : string.Empty);
		_availSub.Visibility = Visibility.Visible;

		_usedValue.Text = AppServices.FormatGiB(used);
		_usedSub.Text = string.Format(CultureInfo.InvariantCulture, "{0:0.0}% used", usedPct);
		_usedSub.Visibility = Visibility.Visible;

		if (anyGrowth)
		{
			long rounded = (long)Math.Round(growthSum);
			_growthValue.Text = AppServices.FormatSignedBytes(rounded);
			_growthSub.Text = "Past 7 days";
		}
		else
		{
			_growthValue.Text = "Unavailable";
			_growthSub.Text = "Needs 2+ scans";
		}
		_growthSub.Visibility = Visibility.Visible;
	}

	private void RenderDrives()
	{
		_drivesListHost.Children.Clear();
		_drivesCountText.Text = _drives.Count == 1 ? "1 monitored" : _drives.Count.ToString(CultureInfo.InvariantCulture) + " monitored";

		if (_drives.Count == 0)
		{
			Border empty = UiKit.MakeEmptyState("hard-drive", "No drives monitored", "Choose drives in Settings to start monitoring free space.", null, null);
			empty.Padding = new Thickness(12, 24, 12, 24);
			_drivesListHost.Children.Add(empty);
			_lowSpaceBanner.Visibility = Visibility.Collapsed;
			return;
		}

		string[] barColors = new string[] { "ChartCapacityBrush", "ChartAvailableBrush", "ChartGrowthBrush" };
		List<string> lowRoots = new List<string>();

		for (int i = 0; i < _drives.Count; i++)
		{
			DriveMetric dm = _drives[i];
			if (dm.Ready && dm.LowSpace)
				lowRoots.Add(dm.Root);

			bool isSelected = !string.IsNullOrEmpty(_selectedDriveRoot) && string.Equals(dm.Root, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase);

			Border card = new Border();
			card.CornerRadius = new CornerRadius(12);
			card.Padding = new Thickness(14, 12, 14, 12);
			card.Margin = new Thickness(0, 0, 0, 10);
			card.BorderThickness = new Thickness(1);
			card.Cursor = Cursors.Hand;
			card.SnapsToDevicePixels = true;
			AutomationProperties.SetName(card, dm.Root + " " + dm.Label + (dm.Ready ? ", " + AppServices.FormatGiB(dm.FreeBytes) + " free" : ", unavailable"));

			if (isSelected)
			{
				card.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
				card.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
			}
			else
			{
				card.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
				card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
			}

			string capturedRoot = dm.Root;
			card.MouseEnter += delegate
			{
				if (!string.Equals(capturedRoot, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase))
					card.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
			};
			card.MouseLeave += delegate
			{
				if (!string.Equals(capturedRoot, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase))
					card.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			};
			card.MouseLeftButtonUp += delegate
			{
				if (string.Equals(capturedRoot, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase) && _drives.Count > 1)
					SelectDrive(string.Empty);
				else
					SelectDrive(capturedRoot);
			};

			StackPanel stack = new StackPanel();

			// Top row: icon + label/letter + status badge
			Grid top = new Grid();
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			Border iconBox = new Border();
			iconBox.Width = 34;
			iconBox.Height = 34;
			iconBox.CornerRadius = new CornerRadius(9);
			iconBox.Margin = new Thickness(0, 0, 10, 0);
			iconBox.VerticalAlignment = VerticalAlignment.Center;
			iconBox.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
			iconBox.BorderThickness = new Thickness(1);
			iconBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
			FrameworkElement ic = IconLibrary.CreateIconElement("hard-drive", 16, "TextPrimaryBrush", 1.8);
			ic.HorizontalAlignment = HorizontalAlignment.Center;
			ic.VerticalAlignment = VerticalAlignment.Center;
			iconBox.Child = ic;
			SetColumn(iconBox, 0);
			top.Children.Add(iconBox);

			StackPanel titleStack = new StackPanel();
			titleStack.VerticalAlignment = VerticalAlignment.Center;
			TextBlock lbl = UiKit.MakeText(dm.Label, 13.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
			lbl.TextTrimming = TextTrimming.CharacterEllipsis;
			titleStack.Children.Add(lbl);

			TextBlock rootText = UiKit.MakeText(dm.Root, 11.5, FontWeights.Normal, "TextMutedBrush", true);
			titleStack.Children.Add(rootText);
			SetColumn(titleStack, 1);
			top.Children.Add(titleStack);

			Border badge;
			if (!dm.Ready)
				badge = UiKit.MakeStatusBadge("Unavailable", "critical");
			else if (dm.LowSpace)
				badge = UiKit.MakeStatusBadge("Low space", "warning");
			else
				badge = UiKit.MakeStatusBadge("Healthy", "success");
			badge.Margin = new Thickness(8, 0, 0, 0);
			SetColumn(badge, 2);
			top.Children.Add(badge);

			stack.Children.Add(top);

			if (dm.Ready)
			{
				// Usage bar
				string barKey = dm.LowSpace ? "ChartWarningBrush" : barColors[i % barColors.Length];
				Border bar = UiKit.MakeUsageBar(dm.UsedPercent / 100.0, barKey, 7);
				bar.Margin = new Thickness(0, 12, 0, 8);
				stack.Children.Add(bar);

				// Free / used readout
				Grid stats = new Grid();
				stats.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
				stats.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

				TextBlock freeText = UiKit.MakeText(AppServices.FormatGiB(dm.FreeBytes) + " free", 12, FontWeights.Medium, "TextPrimaryBrush", true);
				SetColumn(freeText, 0);
				stats.Children.Add(freeText);

				TextBlock capText = UiKit.MakeText(AppServices.FormatGiB(dm.UsedBytes) + " / " + AppServices.FormatGiB(dm.TotalBytes), 11.5, FontWeights.Normal, "TextMutedBrush", true);
				SetColumn(capText, 1);
				stats.Children.Add(capText);

				stack.Children.Add(stats);
			}
			else
			{
				TextBlock unavail = UiKit.MakeText(string.IsNullOrEmpty(dm.StatusMessage) ? "Drive not ready" : dm.StatusMessage, 12, FontWeights.Normal, "TextMutedBrush", false);
				unavail.Margin = new Thickness(0, 8, 0, 0);
				unavail.TextWrapping = TextWrapping.Wrap;
				stack.Children.Add(unavail);
			}

			card.Child = stack;
			_drivesListHost.Children.Add(card);
		}

		if (lowRoots.Count > 0)
		{
			_lowSpaceText.Text = lowRoots.Count == 1
				? lowRoots[0] + " is running low on free space."
				: string.Join(", ", lowRoots.ToArray()) + " are running low on free space.";
			_lowSpaceBanner.Visibility = Visibility.Visible;
		}
		else
		{
			_lowSpaceBanner.Visibility = Visibility.Collapsed;
		}
	}

	private void RenderFolders()
	{
		_foldersListHost.Children.Clear();
		_foldersFooterNote.Visibility = Visibility.Collapsed;

		if (_report == null || _report.Rows == null || _report.Rows.Count == 0)
		{
			_tableHeaderRow.Visibility = Visibility.Collapsed;
			_foldersListHost.Visibility = Visibility.Collapsed;
			_foldersEmptyHost.Visibility = Visibility.Visible;
			_foldersEmptyHost.Content = UiKit.MakeEmptyState(
				"folder",
				"No folder scan yet",
				"Run your first scan to inspect largest folders and compare growth over time.",
				"Scan now",
				delegate
				{
					Action h = ScanRequested;
					if (h != null) h();
				});
			return;
		}

		IEnumerable<ReportFolderRow> query = _report.Rows.Where(r => !r.Removed);
		if (!string.IsNullOrEmpty(_selectedDriveRoot))
			query = query.Where(r => string.Equals(r.DriveRoot, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase));

		string search = _searchBox.Text != null ? _searchBox.Text.Trim() : string.Empty;
		if (search.Length > 0)
		{
			query = query.Where(r =>
				(!string.IsNullOrEmpty(r.Name) && r.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) ||
				(!string.IsNullOrEmpty(r.Path) && r.Path.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));
		}

		bool sortByGrowth = (_sortToggle.SelectedIndex == 1);
		List<ReportFolderRow> rows;
		if (sortByGrowth)
		{
			rows = query
				.OrderByDescending(r => r.HasPrevious ? r.DeltaBytes : long.MinValue)
				.ThenByDescending(r => r.SizeBytes)
				.Take(MaxVisibleFolders)
				.ToList();
		}
		else
		{
			rows = query
				.OrderByDescending(r => r.SizeBytes)
				.Take(MaxVisibleFolders)
				.ToList();
		}

		if (rows.Count == 0)
		{
			_tableHeaderRow.Visibility = Visibility.Collapsed;
			_foldersListHost.Visibility = Visibility.Collapsed;
			_foldersEmptyHost.Visibility = Visibility.Visible;
			_foldersEmptyHost.Content = UiKit.MakeEmptyState(
				"search",
				"No matching folders",
				search.Length > 0
					? "Try a different search term or clear the drive filter."
					: "No scanned folders are listed for this drive yet.",
				null,
				null);
			return;
		}

		_tableHeaderRow.Visibility = Visibility.Visible;
		_foldersListHost.Visibility = Visibility.Visible;
		_foldersEmptyHost.Visibility = Visibility.Collapsed;

		string[] pastelKeys = DesignTokens.PastelFolderKeys();
		for (int i = 0; i < rows.Count; i++)
		{
			ReportFolderRow row = rows[i];
			string badgeBrush = pastelKeys[i % pastelKeys.Length];
			_foldersListHost.Children.Add(BuildFolderRow(row, badgeBrush, i == rows.Count - 1));
		}

		if (_report.SkippedCount > 0)
		{
			_foldersFooterNote.Text = string.Format(
				CultureInfo.CurrentCulture,
				"Note: {0:N0} protected or inaccessible folder entries were skipped during the last scan.",
				_report.SkippedCount);
			_foldersFooterNote.Visibility = Visibility.Visible;
		}
	}

	private FrameworkElement BuildFolderRow(ReportFolderRow row, string folderBrushKey, bool isLast)
	{
		Border container = new Border();
		container.MinHeight = DesignTokens.TableRowHeight;
		container.Padding = new Thickness(10, 6, 10, 6);
		container.Background = Brushes.Transparent;
		container.Cursor = Cursors.Hand;
		container.BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1);
		container.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		AutomationProperties.SetName(container, row.Name + ", " + Analysis.Format(row.SizeBytes));

		container.MouseEnter += delegate { container.SetResourceReference(Border.BackgroundProperty, "HoverBrush"); };
		container.MouseLeave += delegate { container.Background = Brushes.Transparent; };

		string capturedPath = row.Path;
		container.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (e.ClickCount == 2 && !string.IsNullOrEmpty(capturedPath))
			{
				Action<string> h = AnalyzeFolderRequested;
				if (h != null) h(capturedPath);
				e.Handled = true;
			}
		};

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });

		// Col 0: Folder icon badge + name + path
		Grid info = new Grid();
		info.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		info.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border folderBadge = UiKit.MakeFolderIconBadge(folderBrushKey, 34);
		folderBadge.Margin = new Thickness(0, 0, 12, 0);
		SetColumn(folderBadge, 0);
		info.Children.Add(folderBadge);

		StackPanel textStack = new StackPanel();
		textStack.VerticalAlignment = VerticalAlignment.Center;
		TextBlock nameBlock = UiKit.MakeText(row.Name, 13.5, FontWeights.Medium, "TextPrimaryBrush", false);
		nameBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		textStack.Children.Add(nameBlock);

		string parentPath = AppServices.SafeParent(row.Path);
		if (!string.IsNullOrEmpty(parentPath))
		{
			TextBlock pathBlock = UiKit.MakeText(parentPath, 11.5, FontWeights.Normal, "TextMutedBrush", false);
			pathBlock.TextTrimming = TextTrimming.CharacterEllipsis;
			textStack.Children.Add(pathBlock);
		}
		SetColumn(textStack, 1);
		info.Children.Add(textStack);

		SetColumn(info, 0);
		g.Children.Add(info);

		// Col 1: Size
		TextBlock sizeBlock = UiKit.MakeText(Analysis.Format(row.SizeBytes), 13, FontWeights.Medium, "TextPrimaryBrush", true);
		sizeBlock.VerticalAlignment = VerticalAlignment.Center;
		sizeBlock.TextAlignment = TextAlignment.Right;
		SetColumn(sizeBlock, 1);
		g.Children.Add(sizeBlock);

		// Col 2: Signed delta
		string deltaText = "—";
		string deltaColor = "TextMutedBrush";
		if (row.HasPrevious)
		{
			deltaText = AppServices.FormatSignedBytes(row.DeltaBytes);
			if (row.DeltaBytes < 0)
				deltaColor = "SuccessFgBrush";
			else if (row.DeltaBytes > 0)
				deltaColor = "WarningFgBrush";
		}
		TextBlock deltaBlock = UiKit.MakeText(deltaText, 12.5, FontWeights.Normal, deltaColor, true);
		deltaBlock.VerticalAlignment = VerticalAlignment.Center;
		deltaBlock.TextAlignment = TextAlignment.Right;
		SetColumn(deltaBlock, 2);
		g.Children.Add(deltaBlock);

		// Col 3: Action buttons
		StackPanel actions = new StackPanel();
		actions.Orientation = Orientation.Horizontal;
		actions.HorizontalAlignment = HorizontalAlignment.Right;
		actions.VerticalAlignment = VerticalAlignment.Center;

		Button analyzeBtn = UiKit.MakeIconButton("compass", "Analyze in Storage Explorer", delegate
		{
			Action<string> h = AnalyzeFolderRequested;
			if (h != null && !string.IsNullOrEmpty(capturedPath))
				h(capturedPath);
		});
		analyzeBtn.Width = 32;
		analyzeBtn.Height = 32;
		actions.Children.Add(analyzeBtn);

		Button openBtn = UiKit.MakeIconButton("external-link", "Open in File Explorer", delegate
		{
			AppServices.RevealInExplorer(capturedPath);
		});
		openBtn.Width = 32;
		openBtn.Height = 32;
		openBtn.Margin = new Thickness(4, 0, 0, 0);
		actions.Children.Add(openBtn);

		SetColumn(actions, 3);
		g.Children.Add(actions);

		container.Child = g;
		return container;
	}

	private static TextBlock FindSubtitle(Grid header)
	{
		if (header == null || header.Children.Count == 0)
			return null;
		StackPanel left = header.Children[0] as StackPanel;
		if (left != null && left.Children.Count >= 2)
			return left.Children[1] as TextBlock;
		return null;
	}
}
