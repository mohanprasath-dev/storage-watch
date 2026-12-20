using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

// Local storage trends, observed vs dashed forecast chart, accessible data table,
// forecast/sudden-drop summary, and largest snapshot changes.
internal sealed class AnalyticsView : Grid
{
	private readonly Button _tableToggleBtn;
	private readonly ComboBox _driveCombo;
	private readonly SegmentedControl _rangeToggle;
	private readonly SegmentedControl _modeToggle;

	private readonly Border _demoBanner;
	private readonly Button _exitDemoBtn;
	private readonly Button _previewDemoBtn;
	private readonly Border _chartHostCard;
	private readonly StorageChart _chart;
	private readonly Border _chartEmptyActionBar;

	private readonly Border _dataTableCard;
	private readonly StackPanel _dataTableRows;
	private readonly TextBlock _dataTableCaption;

	private readonly Border _suddenDropBanner;
	private readonly TextBlock _suddenDropText;
	private readonly TextBlock _forecastSlopeValue;
	private readonly TextBlock _forecastDaysValue;
	private readonly TextBlock _forecastSamplesValue;
	private readonly TextBlock _forecastSpanValue;
	private readonly TextBlock _forecastConfidenceText;
	private readonly Border _forecastBadge;

	private readonly StackPanel _changesGrownHost;
	private readonly StackPanel _changesShrunkHost;
	private readonly TextBlock _changesCaption;

	private Settings _settings;
	private List<DriveMetric> _drives = new List<DriveMetric>();
	private ReportDataset _report;
	private List<History.FreeSample> _realSamples = new List<History.FreeSample>();
	private string _selectedDrive = string.Empty;
	private bool _suppressEvents;
	private bool _showDataTable;
	private bool _isDemoMode;
	private bool _isGlobalDemoMode;

	internal AnalyticsView()
	{
		ScrollViewer scroller = new ScrollViewer();
		scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

		StackPanel root = new StackPanel();
		root.Margin = new Thickness(DesignTokens.ContentPadding);

		// Header
		StackPanel headerActions = new StackPanel();
		headerActions.Orientation = Orientation.Horizontal;
		headerActions.VerticalAlignment = VerticalAlignment.Center;

		Button refreshBtn = UiKit.MakeSecondaryButton("Refresh", "refresh-cw", delegate
		{
			RefreshFromDisk(_settings, _drives);
		});
		refreshBtn.Margin = new Thickness(0, 0, 10, 0);
		headerActions.Children.Add(refreshBtn);

		_tableToggleBtn = UiKit.MakeSecondaryButton("Data table", "file-text", delegate
		{
			_showDataTable = !_showDataTable;
			_dataTableCard.Visibility = _showDataTable ? Visibility.Visible : Visibility.Collapsed;
			UpdateTableToggleLabel();
		});
		headerActions.Children.Add(_tableToggleBtn);

		Grid header = UiKit.MakePageHeader(
			"Analytics",
			"Local storage trends, snapshots, and forecasts",
			headerActions);
		root.Children.Add(header);

		// Demo banner (only visible during safe example preview)
		_demoBanner = new Border();
		_demoBanner.CornerRadius = DesignTokens.RadiusInput;
		_demoBanner.Padding = new Thickness(14, 10, 14, 10);
		_demoBanner.Margin = new Thickness(0, 0, 0, 14);
		_demoBanner.BorderThickness = new Thickness(1);
		_demoBanner.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
		_demoBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		_demoBanner.Visibility = Visibility.Collapsed;

		Grid demoGrid = new Grid();
		demoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		demoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		demoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement demoIcon = IconLibrary.CreateIconElement("info", 16, "WarningFgBrush", 1.8);
		demoIcon.VerticalAlignment = VerticalAlignment.Center;
		demoIcon.Margin = new Thickness(0, 0, 10, 0);
		SetColumn(demoIcon, 0);
		demoGrid.Children.Add(demoIcon);

		TextBlock demoMsg = UiKit.MakeText(
			"Showing isolated demonstration data for preview only. Your real reports and history files are never modified.",
			12.5, FontWeights.Medium, "WarningFgBrush", false);
		demoMsg.TextWrapping = TextWrapping.Wrap;
		demoMsg.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(demoMsg, 1);
		demoGrid.Children.Add(demoMsg);

		_exitDemoBtn = UiKit.MakeGhostButton("Exit preview", "x", delegate
		{
			ShowDemoPreview(false);
		});
		SetColumn(_exitDemoBtn, 2);
		demoGrid.Children.Add(_exitDemoBtn);
		_demoBanner.Child = demoGrid;
		root.Children.Add(_demoBanner);

		// Filter toolbar: Drive selector, Time range, Used/Free toggle
		Grid toolbar = new Grid();
		toolbar.Margin = new Thickness(0, 0, 0, 16);
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_driveCombo = new ComboBox();
		Style comboStyle = UiKit.FindStyle("SwComboBox");
		if (comboStyle != null) _driveCombo.Style = comboStyle;
		_driveCombo.MinWidth = 170;
		_driveCombo.MaxWidth = 240;
		_driveCombo.VerticalAlignment = VerticalAlignment.Center;
		AutomationProperties.SetName(_driveCombo, "Select drive for trend chart");
		_driveCombo.SelectionChanged += OnDriveChanged;
		SetColumn(_driveCombo, 0);
		toolbar.Children.Add(_driveCombo);

		_rangeToggle = new SegmentedControl("7 days", "30 days", "90 days", "1 year");
		_rangeToggle.SelectedIndex = 1; // Default 30 days
		_rangeToggle.Margin = new Thickness(0, 0, 12, 0);
		_rangeToggle.SelectionChanged += delegate { RenderAll(); };
		AutomationProperties.SetName(_rangeToggle, "Select chart time range");
		SetColumn(_rangeToggle, 2);
		toolbar.Children.Add(_rangeToggle);

		_modeToggle = new SegmentedControl("Free", "Used");
		_modeToggle.SelectedIndex = 0;
		_modeToggle.SelectionChanged += delegate { RenderAll(); };
		AutomationProperties.SetName(_modeToggle, "Toggle free or used space series");
		SetColumn(_modeToggle, 3);
		toolbar.Children.Add(_modeToggle);

		root.Children.Add(toolbar);

		// Main chart host (spotlight target: analytics.chart)
		_chartHostCard = new Border();
		_chartHostCard.Margin = new Thickness(0, 0, 0, 18);

		StackPanel chartStack = new StackPanel();
		_chart = new StorageChart();
		_chart.Height = 310;
		chartStack.Children.Add(_chart);

		// Empty-state helper bar to safely toggle example preview
		_chartEmptyActionBar = new Border();
		_chartEmptyActionBar.CornerRadius = new CornerRadius(12);
		_chartEmptyActionBar.Padding = new Thickness(16, 12, 16, 12);
		_chartEmptyActionBar.Margin = new Thickness(0, 10, 0, 0);
		_chartEmptyActionBar.BorderThickness = new Thickness(1);
		_chartEmptyActionBar.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		_chartEmptyActionBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		_chartEmptyActionBar.Visibility = Visibility.Collapsed;

		Grid emptyBarGrid = new Grid();
		emptyBarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		emptyBarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock emptyBarText = UiKit.MakeText(
			"Need at least 2 scans to draw a real trend line. You can preview how trends and forecasts look using labeled example data.",
			12.5, FontWeights.Normal, "TextSecondaryBrush", false);
		emptyBarText.TextWrapping = TextWrapping.Wrap;
		emptyBarText.VerticalAlignment = VerticalAlignment.Center;
		emptyBarText.Margin = new Thickness(0, 0, 14, 0);
		SetColumn(emptyBarText, 0);
		emptyBarGrid.Children.Add(emptyBarText);

		_previewDemoBtn = UiKit.MakeSecondaryButton("Preview example chart", "line-chart", delegate
		{
			ShowDemoPreview(true);
		});
		SetColumn(_previewDemoBtn, 1);
		emptyBarGrid.Children.Add(_previewDemoBtn);

		_chartEmptyActionBar.Child = emptyBarGrid;
		chartStack.Children.Add(_chartEmptyActionBar);

		_chartHostCard.Child = chartStack;
		root.Children.Add(_chartHostCard);

		// Collapsible Accessible Data Table Card
		StackPanel dtContent = new StackPanel();
		Grid dtHead = new Grid();
		dtHead.Margin = new Thickness(0, 0, 0, 12);
		dtHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		dtHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock dtTitle = UiKit.MakeText("Recorded samples", 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		SetColumn(dtTitle, 0);
		dtHead.Children.Add(dtTitle);

		_dataTableCaption = UiKit.MakeText(string.Empty, 12, FontWeights.Normal, "TextMutedBrush", false);
		_dataTableCaption.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_dataTableCaption, 1);
		dtHead.Children.Add(_dataTableCaption);
		dtContent.Children.Add(dtHead);

		Grid dtColHead = BuildDataTableHeader();
		dtContent.Children.Add(dtColHead);

		Border dtRule = new Border();
		dtRule.Height = 1;
		dtRule.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		dtContent.Children.Add(dtRule);

		ScrollViewer dtScroll = new ScrollViewer();
		dtScroll.MaxHeight = 260;
		dtScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		dtScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		_dataTableRows = new StackPanel();
		dtScroll.Content = _dataTableRows;
		dtContent.Children.Add(dtScroll);

		_dataTableCard = UiKit.MakeSectionCard(dtContent, new Thickness(20, 16, 20, 16));
		_dataTableCard.Margin = new Thickness(0, 0, 0, 18);
		_dataTableCard.Visibility = Visibility.Collapsed;
		root.Children.Add(_dataTableCard);

		// Two-column bottom cards: Forecast Summary + Largest Changes
		Grid bottomGrid = new Grid();
		bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
		bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		// Card 1: Forecast & Growth Summary
		StackPanel fcStack = new StackPanel();
		Grid fcHead = new Grid();
		fcHead.Margin = new Thickness(0, 0, 0, 14);
		fcHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		fcHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock fcTitle = UiKit.MakeText("Forecast & growth summary", 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		fcTitle.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(fcTitle, 0);
		fcHead.Children.Add(fcTitle);

		_forecastBadge = UiKit.MakeStatusBadge("Insufficient data", "neutral");
		SetColumn(_forecastBadge, 1);
		fcHead.Children.Add(_forecastBadge);
		fcStack.Children.Add(fcHead);

		// Sudden drop warning banner
		_suddenDropBanner = new Border();
		_suddenDropBanner.CornerRadius = new CornerRadius(10);
		_suddenDropBanner.Padding = new Thickness(12, 9, 12, 9);
		_suddenDropBanner.Margin = new Thickness(0, 0, 0, 14);
		_suddenDropBanner.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
		_suddenDropBanner.Visibility = Visibility.Collapsed;

		Grid dropRow = new Grid();
		dropRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		dropRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		FrameworkElement dropIc = IconLibrary.CreateIconElement("alert-triangle", 15, "WarningFgBrush", 1.8);
		dropIc.VerticalAlignment = VerticalAlignment.Center;
		dropIc.Margin = new Thickness(0, 0, 8, 0);
		SetColumn(dropIc, 0);
		dropRow.Children.Add(dropIc);

		_suddenDropText = UiKit.MakeText(string.Empty, 12, FontWeights.Medium, "WarningFgBrush", false);
		_suddenDropText.TextWrapping = TextWrapping.Wrap;
		SetColumn(_suddenDropText, 1);
		dropRow.Children.Add(_suddenDropText);
		_suddenDropBanner.Child = dropRow;
		fcStack.Children.Add(_suddenDropBanner);

		// 2x2 Key Forecast Stats
		Grid statsGrid = new Grid();
		statsGrid.Margin = new Thickness(0, 0, 0, 14);
		statsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		statsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		statsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		UIElement stat1 = BuildMiniStat("Daily change (free space)", out _forecastSlopeValue);
		SetRow(stat1, 0);
		SetColumn(stat1, 0);
		statsGrid.Children.Add(stat1);

		UIElement stat2 = BuildMiniStat("Estimated days to full", out _forecastDaysValue);
		SetRow(stat2, 0);
		SetColumn(stat2, 1);
		statsGrid.Children.Add(stat2);

		UIElement stat3 = BuildMiniStat("Samples in range", out _forecastSamplesValue);
		SetRow(stat3, 1);
		SetColumn(stat3, 0);
		statsGrid.Children.Add(stat3);

		UIElement stat4 = BuildMiniStat("Observed span", out _forecastSpanValue);
		SetRow(stat4, 1);
		SetColumn(stat4, 1);
		statsGrid.Children.Add(stat4);

		fcStack.Children.Add(statsGrid);

		Border fcNoteBox = new Border();
		fcNoteBox.CornerRadius = new CornerRadius(10);
		fcNoteBox.Padding = new Thickness(12, 10, 12, 10);
		fcNoteBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		_forecastConfidenceText = UiKit.MakeText("Not enough history collected yet.", 12, FontWeights.Normal, "TextSecondaryBrush", false);
		_forecastConfidenceText.TextWrapping = TextWrapping.Wrap;
		_forecastConfidenceText.LineHeight = 18;
		fcNoteBox.Child = _forecastConfidenceText;
		fcStack.Children.Add(fcNoteBox);

		Border forecastCard = UiKit.MakeSectionCard(fcStack, new Thickness(20));
		SetColumn(forecastCard, 0);
		bottomGrid.Children.Add(forecastCard);

		// Card 2: Largest Changes (from previous snapshot)
		StackPanel chStack = new StackPanel();
		Grid chHead = new Grid();
		chHead.Margin = new Thickness(0, 0, 0, 12);
		chHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		chHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock chTitle = UiKit.MakeText("Largest changes", 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		chTitle.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(chTitle, 0);
		chHead.Children.Add(chTitle);

		_changesCaption = UiKit.MakeText("Since last scan", 12, FontWeights.Normal, "TextMutedBrush", false);
		_changesCaption.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_changesCaption, 1);
		chHead.Children.Add(_changesCaption);
		chStack.Children.Add(chHead);

		TextBlock grownLbl = UiKit.MakeText("TOP INCREASES", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		grownLbl.Margin = new Thickness(0, 0, 0, 6);
		chStack.Children.Add(grownLbl);

		_changesGrownHost = new StackPanel();
		_changesGrownHost.Margin = new Thickness(0, 0, 0, 12);
		chStack.Children.Add(_changesGrownHost);

		TextBlock shrunkLbl = UiKit.MakeText("TOP DECREASES", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		shrunkLbl.Margin = new Thickness(0, 0, 0, 6);
		chStack.Children.Add(shrunkLbl);

		_changesShrunkHost = new StackPanel();
		chStack.Children.Add(_changesShrunkHost);

		Border changesCard = UiKit.MakeSectionCard(chStack, new Thickness(20));
		SetColumn(changesCard, 2);
		bottomGrid.Children.Add(changesCard);

		root.Children.Add(bottomGrid);

		scroller.Content = root;
		Children.Add(scroller);
	}

	internal void UpdateData(Settings settings, IList<DriveMetric> drives, ReportDataset report)
	{
		_settings = settings;
		_drives = drives != null ? new List<DriveMetric>(drives) : new List<DriveMetric>();
		_report = report;
		_realSamples = (_isGlobalDemoMode || AppExecutionContext.IsSampleMode)
			? new List<History.FreeSample>()
			: History.LoadFreeSamples();

		PopulateDriveCombo();
		RenderAll();
	}

	internal void RefreshFromDisk(Settings settings, IList<DriveMetric> drives)
	{
		_settings = settings;
		if (drives != null)
			_drives = new List<DriveMetric>(drives);
		_realSamples = (_isGlobalDemoMode || AppExecutionContext.IsSampleMode)
			? new List<History.FreeSample>()
			: History.LoadFreeSamples();

		PopulateDriveCombo();
		RenderAll();
	}

	internal void SetGlobalDemoMode(bool isDemo)
	{
		_isGlobalDemoMode = isDemo;
		_exitDemoBtn.Visibility = _isGlobalDemoMode ? Visibility.Collapsed : Visibility.Visible;
		_isDemoMode = isDemo;
		_demoBanner.Visibility = _isDemoMode ? Visibility.Visible : Visibility.Collapsed;
		if (isDemo)
			_realSamples = new List<History.FreeSample>();
		RenderAll();
	}

	internal void ShowDemoPreview(bool enable)
	{
		if (!enable && _isGlobalDemoMode)
			return;
		_isDemoMode = enable;
		_exitDemoBtn.Visibility = _isGlobalDemoMode ? Visibility.Collapsed : Visibility.Visible;
		_demoBanner.Visibility = _isDemoMode ? Visibility.Visible : Visibility.Collapsed;
		RenderAll();
	}

	internal FrameworkElement GetSpotlightTarget(string key)
	{
		if (string.Equals(key, "analytics.chart", StringComparison.OrdinalIgnoreCase))
			return _chartHostCard;
		return null;
	}

	private void PopulateDriveCombo()
	{
		_suppressEvents = true;
		try
		{
			List<string> roots = new List<string>();
			for (int i = 0; i < _drives.Count; i++)
			{
				if (!string.IsNullOrEmpty(_drives[i].Root) && !roots.Contains(_drives[i].Root, StringComparer.OrdinalIgnoreCase))
					roots.Add(_drives[i].Root);
			}
			for (int i = 0; i < _realSamples.Count; i++)
			{
				string d = _realSamples[i].Drive;
				if (!string.IsNullOrEmpty(d) && !roots.Contains(d, StringComparer.OrdinalIgnoreCase))
					roots.Add(d);
			}

			if (string.IsNullOrEmpty(_selectedDrive) || !roots.Contains(_selectedDrive, StringComparer.OrdinalIgnoreCase))
			{
				if (_settings != null && !string.IsNullOrEmpty(_settings.SelectedDrive) && roots.Contains(_settings.SelectedDrive, StringComparer.OrdinalIgnoreCase))
					_selectedDrive = _settings.SelectedDrive;
				else if (roots.Count > 0)
					_selectedDrive = roots[0];
				else
					_selectedDrive = "C:";
			}

			_driveCombo.Items.Clear();
			int selIdx = 0;
			for (int i = 0; i < roots.Count; i++)
			{
				string r = roots[i];
				DriveMetric dm = _drives.FirstOrDefault(d => string.Equals(d.Root, r, StringComparison.OrdinalIgnoreCase));
				ComboBoxItem item = new ComboBoxItem();
				item.Content = dm != null && !string.IsNullOrEmpty(dm.Label) ? r + "  " + dm.Label : r;
				item.Tag = r;
				_driveCombo.Items.Add(item);
				if (string.Equals(r, _selectedDrive, StringComparison.OrdinalIgnoreCase))
					selIdx = i;
			}
			if (_driveCombo.Items.Count == 0)
			{
				ComboBoxItem fallback = new ComboBoxItem();
				fallback.Content = "C:";
				fallback.Tag = "C:";
				_driveCombo.Items.Add(fallback);
			}
			_driveCombo.SelectedIndex = selIdx;
		}
		finally
		{
			_suppressEvents = false;
		}
	}

	private void OnDriveChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_suppressEvents) return;
		ComboBoxItem item = _driveCombo.SelectedItem as ComboBoxItem;
		if (item != null && item.Tag is string)
			_selectedDrive = (string)item.Tag;
		RenderAll();
	}

	private void UpdateTableToggleLabel()
	{
		StackPanel sp = new StackPanel();
		sp.Orientation = Orientation.Horizontal;
		sp.VerticalAlignment = VerticalAlignment.Center;
		sp.HorizontalAlignment = HorizontalAlignment.Center;
		FrameworkElement ic = IconLibrary.CreateIconElement("file-text", 15, "TextPrimaryBrush", 1.8);
		ic.VerticalAlignment = VerticalAlignment.Center;
		sp.Children.Add(ic);
		TextBlock tb = new TextBlock();
		tb.Text = _showDataTable ? "Hide table" : "Data table";
		tb.VerticalAlignment = VerticalAlignment.Center;
		tb.Margin = new Thickness(8, 0, 0, 0);
		sp.Children.Add(tb);
		_tableToggleBtn.Content = sp;
		AutomationProperties.SetName(_tableToggleBtn, tb.Text);
	}

	private int SelectedRangeDays()
	{
		int idx = _rangeToggle.SelectedIndex;
		if (idx == 0) return 7;
		if (idx == 2) return 90;
		if (idx == 3) return 365;
		return 30;
	}

	private void RenderAll()
	{
		int rangeDays = SelectedRangeDays();
		bool showUsed = (_modeToggle.SelectedIndex == 1);
		double dropThreshold = _settings != null ? _settings.SuddenDropGiB : 5.0;

		List<History.FreeSample> activeSamples;
		string activeDrive = string.IsNullOrEmpty(_selectedDrive) ? "C:" : _selectedDrive;

		if (_isDemoMode)
		{
			activeSamples = BuildDemoSamples(activeDrive, rangeDays);
		}
		else
		{
			DateTime cutoffUtc = DateTime.UtcNow.AddDays(-rangeDays);
			activeSamples = _realSamples
				.Where(s => string.Equals(s.Drive, activeDrive, StringComparison.OrdinalIgnoreCase) && EnsureUtc(s.Timestamp) >= cutoffUtc)
				.OrderBy(s => s.Timestamp)
				.ToList();
		}

		History.TrendResult trend = History.AnalyzeTrend(activeDrive, activeSamples, dropThreshold);

		_chart.ShowUsedSpace = showUsed;
		_chart.SeriesLabel = activeDrive + (showUsed ? " used space" : " free space");
		_chart.SetData(activeSamples, trend, _isDemoMode);

		_chartEmptyActionBar.Visibility = (!_isDemoMode && activeSamples.Count < 2) ? Visibility.Visible : Visibility.Collapsed;

		RenderDataTable(activeSamples);
		RenderForecastSummary(trend);
		RenderLargestChanges();
	}

	private List<History.FreeSample> BuildDemoSamples(string drive, int rangeDays)
	{
		List<History.FreeSample> demo = new List<History.FreeSample>();
		int points = rangeDays <= 7 ? 8 : (rangeDays <= 30 ? 15 : 20);
		long totalBytes = (long)(512.0 * History.BytesPerGiB);
		double startFreeGiB = 118.0;
		double dailyDecline = rangeDays <= 7 ? 1.4 : (rangeDays <= 30 ? 0.9 : 0.45);
		DateTime endUtc = DateTime.UtcNow;

		for (int i = 0; i < points; i++)
		{
			double frac = (double)i / (points - 1);
			double daysAgo = rangeDays * (1.0 - frac);
			DateTime ts = endUtc.AddDays(-daysAgo);
			double wave = Math.Sin(i * 1.15) * 2.4;
			double freeGiB = startFreeGiB - (frac * rangeDays * dailyDecline) + wave;
			if (freeGiB < 24.0) freeGiB = 24.0;
			demo.Add(new History.FreeSample
			{
				Timestamp = ts,
				Drive = drive,
				FreeBytes = (long)(freeGiB * History.BytesPerGiB),
				TotalBytes = totalBytes
			});
		}
		return demo;
	}

	private void RenderDataTable(IList<History.FreeSample> samples)
	{
		_dataTableRows.Children.Clear();
		_dataTableCaption.Text = samples.Count == 1
			? "1 sample"
			: samples.Count.ToString(CultureInfo.InvariantCulture) + " samples" + (_isDemoMode ? " (demonstration)" : string.Empty);

		if (samples.Count == 0)
		{
			TextBlock none = UiKit.MakeText("No recorded free-space samples in this range.", 12.5, FontWeights.Normal, "TextMutedBrush", false);
			none.Margin = new Thickness(0, 14, 0, 10);
			_dataTableRows.Children.Add(none);
			return;
		}

		for (int i = samples.Count - 1; i >= 0; i--)
		{
			History.FreeSample s = samples[i];
			bool isLast = (i == 0);
			double freeGiB = s.FreeBytes / History.BytesPerGiB;
			double totalGiB = s.TotalBytes / History.BytesPerGiB;
			double usedGiB = totalGiB > 0 ? Math.Max(0, totalGiB - freeGiB) : 0;
			double freePct = totalGiB > 0 ? (freeGiB * 100.0 / totalGiB) : 0;

			Border rowBorder = new Border();
			rowBorder.Padding = new Thickness(4, 9, 4, 9);
			rowBorder.BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1);
			rowBorder.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

			Grid r = new Grid();
			AddDataTableColumns(r);

			TextBlock ts = UiKit.MakeText(EnsureUtc(s.Timestamp).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture), 12, FontWeights.Normal, "TextPrimaryBrush", true);
			SetColumn(ts, 0);
			r.Children.Add(ts);

			TextBlock dr = UiKit.MakeText(s.Drive, 12, FontWeights.Medium, "TextSecondaryBrush", true);
			SetColumn(dr, 1);
			r.Children.Add(dr);

			TextBlock fr = UiKit.MakeText(freeGiB.ToString("0.0", CultureInfo.InvariantCulture) + " GiB", 12, FontWeights.Medium, "TextPrimaryBrush", true);
			fr.TextAlignment = TextAlignment.Right;
			SetColumn(fr, 2);
			r.Children.Add(fr);

			TextBlock us = UiKit.MakeText(totalGiB > 0 ? usedGiB.ToString("0.0", CultureInfo.InvariantCulture) + " GiB" : "—", 12, FontWeights.Normal, "TextSecondaryBrush", true);
			us.TextAlignment = TextAlignment.Right;
			SetColumn(us, 3);
			r.Children.Add(us);

			TextBlock tot = UiKit.MakeText(totalGiB > 0 ? totalGiB.ToString("0.0", CultureInfo.InvariantCulture) + " GiB" : "—", 12, FontWeights.Normal, "TextMutedBrush", true);
			tot.TextAlignment = TextAlignment.Right;
			SetColumn(tot, 4);
			r.Children.Add(tot);

			TextBlock pct = UiKit.MakeText(totalGiB > 0 ? freePct.ToString("0.0", CultureInfo.InvariantCulture) + "%" : "—", 12, FontWeights.Normal, "TextSecondaryBrush", true);
			pct.TextAlignment = TextAlignment.Right;
			SetColumn(pct, 5);
			r.Children.Add(pct);

			rowBorder.Child = r;
			_dataTableRows.Children.Add(rowBorder);
		}
	}

	private Grid BuildDataTableHeader()
	{
		Grid h = new Grid();
		h.Margin = new Thickness(4, 0, 4, 6);
		AddDataTableColumns(h);

		string[] labels = new string[] { "TIMESTAMP", "DRIVE", "FREE", "USED", "TOTAL", "% FREE" };
		for (int i = 0; i < labels.Length; i++)
		{
			TextBlock tb = UiKit.MakeText(labels[i], 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
			if (i >= 2) tb.TextAlignment = TextAlignment.Right;
			SetColumn(tb, i);
			h.Children.Add(tb);
		}
		return h;
	}

	private static void AddDataTableColumns(Grid g)
	{
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
	}

	private void RenderForecastSummary(History.TrendResult trend)
	{
		if (trend == null)
			return;

		// Badge text & tone
		TextBlock badgeText = _forecastBadge.Child as TextBlock;
		if (_isDemoMode)
		{
			if (badgeText != null) badgeText.Text = "Example estimate";
			_forecastBadge.SetResourceReference(Border.BackgroundProperty, "BrandButterYellowBrush");
			if (badgeText != null) badgeText.SetResourceReference(TextBlock.ForegroundProperty, "BrandCardInkBrush");
		}
		else if (trend.SufficientData)
		{
			if (badgeText != null) badgeText.Text = trend.Classification;
			_forecastBadge.SetResourceReference(Border.BackgroundProperty, "InfoBgBrush");
			if (badgeText != null) badgeText.SetResourceReference(TextBlock.ForegroundProperty, "InfoFgBrush");
		}
		else
		{
			if (badgeText != null) badgeText.Text = "Insufficient data";
			_forecastBadge.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			if (badgeText != null) badgeText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
		}

		if (trend.SuddenDropDetected && !_isDemoMode)
		{
			_suddenDropText.Text = string.Format(
				CultureInfo.CurrentCulture,
				"Sudden drop detected: free space fell by {0:0.0} GiB between the last two recorded readings.",
				trend.RecentDropGiB);
			_suddenDropBanner.Visibility = Visibility.Visible;
		}
		else
		{
			_suddenDropBanner.Visibility = Visibility.Collapsed;
		}

		if (trend.SufficientData)
		{
			double gibPerDay = trend.BytesPerDayChange / History.BytesPerGiB;
			_forecastSlopeValue.Text = (gibPerDay >= 0 ? "+" : "") + gibPerDay.ToString("0.00", CultureInfo.InvariantCulture) + " GiB/d";
			if (trend.EstimatedDaysToFull.HasValue)
			{
				double d = trend.EstimatedDaysToFull.Value;
				_forecastDaysValue.Text = d > 3650 ? "10+ years" : Math.Max(1, Math.Round(d)).ToString("0", CultureInfo.InvariantCulture) + " days";
			}
			else
			{
				_forecastDaysValue.Text = "Not filling";
			}
		}
		else
		{
			_forecastSlopeValue.Text = "Unavailable";
			_forecastDaysValue.Text = "Unavailable";
		}

		_forecastSamplesValue.Text = trend.SampleCount.ToString(CultureInfo.InvariantCulture);
		_forecastSpanValue.Text = trend.SpanDays > 0
			? trend.SpanDays.ToString("0.0", CultureInfo.InvariantCulture) + " days"
			: "—";
		_forecastConfidenceText.Text = _isDemoMode
			? "Demonstration forecast calculated from synthetic sample points. Switch back to real data once you have 3+ scans across 2+ days."
			: (string.IsNullOrEmpty(trend.ConfidenceNote) ? "Not enough history collected yet." : trend.ConfidenceNote);
	}

	private void RenderLargestChanges()
	{
		_changesGrownHost.Children.Clear();
		_changesShrunkHost.Children.Clear();

		if (_isDemoMode && !_isGlobalDemoMode)
		{
			_changesCaption.Text = "Hidden in preview";
			TextBlock p1 = UiKit.MakeText("Real folder changes are hidden during example chart preview.", 12, FontWeights.Normal, "TextMutedBrush", false);
			p1.TextWrapping = TextWrapping.Wrap;
			_changesGrownHost.Children.Add(p1);
			TextBlock p2 = UiKit.MakeText("Exit preview to view changes from your real scan snapshots.", 12, FontWeights.Normal, "TextMutedBrush", false);
			p2.TextWrapping = TextWrapping.Wrap;
			_changesShrunkHost.Children.Add(p2);
			return;
		}

		if (_report == null || !_report.HasBaseline || _report.Rows == null)
		{
			_changesCaption.Text = "Needs 2+ scans";
			TextBlock msg1 = UiKit.MakeText("No previous scan baseline available yet.", 12, FontWeights.Normal, "TextMutedBrush", false);
			_changesGrownHost.Children.Add(msg1);
			TextBlock msg2 = UiKit.MakeText("Run another scan to compare folder growth and reductions.", 12, FontWeights.Normal, "TextMutedBrush", false);
			_changesShrunkHost.Children.Add(msg2);
			return;
		}

		_changesCaption.Text = string.IsNullOrEmpty(_report.BaselineLabel) ? "Since last scan" : "vs " + _report.BaselineLabel;

		List<ReportFolderRow> grown = _report.Rows
			.Where(r => !r.Removed && r.HasPrevious && r.DeltaBytes > 0)
			.OrderByDescending(r => r.DeltaBytes)
			.Take(4)
			.ToList();

		List<ReportFolderRow> shrunk = _report.Rows
			.Where(r => !r.Removed && r.HasPrevious && r.DeltaBytes < 0)
			.OrderBy(r => r.DeltaBytes)
			.Take(4)
			.ToList();

		if (grown.Count == 0)
		{
			_changesGrownHost.Children.Add(UiKit.MakeText("No folder increases detected.", 12, FontWeights.Normal, "TextMutedBrush", false));
		}
		else
		{
			for (int i = 0; i < grown.Count; i++)
				_changesGrownHost.Children.Add(BuildChangeRow(grown[i], "WarningFgBrush", i == grown.Count - 1));
		}

		if (shrunk.Count == 0)
		{
			_changesShrunkHost.Children.Add(UiKit.MakeText("No folder decreases detected.", 12, FontWeights.Normal, "TextMutedBrush", false));
		}
		else
		{
			for (int i = 0; i < shrunk.Count; i++)
				_changesShrunkHost.Children.Add(BuildChangeRow(shrunk[i], "SuccessFgBrush", i == shrunk.Count - 1));
		}
	}

	private static FrameworkElement BuildChangeRow(ReportFolderRow row, string deltaBrushKey, bool isLast)
	{
		Border b = new Border();
		b.Padding = new Thickness(0, 7, 0, 7);
		b.BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1);
		b.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel left = new StackPanel();
		left.Margin = new Thickness(0, 0, 12, 0);
		TextBlock name = UiKit.MakeText(row.Name, 12.5, FontWeights.Medium, "TextPrimaryBrush", false);
		name.TextTrimming = TextTrimming.CharacterEllipsis;
		left.Children.Add(name);

		TextBlock path = UiKit.MakeText(row.Path, 11, FontWeights.Normal, "TextMutedBrush", false);
		path.TextTrimming = TextTrimming.CharacterEllipsis;
		left.Children.Add(path);

		SetColumn(left, 0);
		g.Children.Add(left);

		TextBlock delta = UiKit.MakeText(AppServices.FormatSignedBytes(row.DeltaBytes), 12.5, FontWeights.Medium, deltaBrushKey, true);
		delta.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(delta, 1);
		g.Children.Add(delta);

		b.Child = g;
		return b;
	}

	private static UIElement BuildMiniStat(string label, out TextBlock valueBlock)
	{
		StackPanel sp = new StackPanel();
		sp.Margin = new Thickness(0, 0, 12, 12);
		TextBlock lbl = UiKit.MakeText(label, 11.5, FontWeights.Normal, "TextMutedBrush", false);
		sp.Children.Add(lbl);
		valueBlock = UiKit.MakeText("—", 18, FontWeights.SemiBold, "TextPrimaryBrush", true);
		valueBlock.Margin = new Thickness(0, 3, 0, 0);
		sp.Children.Add(valueBlock);
		return sp;
	}

	private static DateTime EnsureUtc(DateTime dt)
	{
		if (dt.Kind == DateTimeKind.Unspecified)
			return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
		return dt.ToUniversalTime();
	}
}
