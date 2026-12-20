using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

// Full desktop storage exploration experience with virtualized ListView, interactive StorageTreemap,
// clickable breadcrumbs, async Analysis.Run cancellation, CSV export, and contextual DetailsDrawer.
// Strictly read-only: never modifies or deletes files.
internal sealed class ExplorerView : Grid
{
	private sealed class ExplorerRow
	{
		public string DisplayName { get; set; }
		public string FullPath { get; set; }
		public string BadgeIcon { get; set; }
		public Geometry BadgeGeometry { get; set; }
		public Brush BadgeBrush { get; set; }
		public Brush BadgeInkBrush { get; set; }
		public string BadgeBrushKey { get; set; }
		public long Files { get; set; }
		public string FilesText { get; set; }
		public long Logical { get; set; }
		public string LogicalText { get; set; }
		public long Allocated { get; set; }
		public string AllocatedText { get; set; }
		public long Shared { get; set; }
		public long Unknown { get; set; }
		public long CloudPlaceholders { get; set; }
		public long CompressedFiles { get; set; }
		public long SparseFiles { get; set; }
		public long LastWriteTicks { get; set; }
		public string ModifiedText { get; set; }
		public double Share { get; set; }
		public string ShareText { get; set; }
		public double ShareBarWidth { get; set; }
		public bool IsDirectory { get; set; }
		public bool IsDirect { get; set; }
		public bool IsFile { get; set; }
		public string ClassificationLabel { get; set; }
		public string ClassificationTone { get; set; }
		public Brush ClassificationBgBrush { get; set; }
		public Brush ClassificationFgBrush { get; set; }
		public ArtifactInfo Artifact { get; set; }
	}

	private const int ModeFolders = 0;
	private const int ModeTypes = 1;
	private const int ModeLargest = 2;
	private const int ModeRecent = 3;
	private const int ModeDevArtifacts = 4;

	private readonly Button _browseBtn;
	private readonly CheckBox _fastScanToggle;
	private readonly Button _rescanBtn;
	private readonly Button _cancelBtn;
	private readonly Button _toggleTreemapBtn;
	private readonly Button _exportCsvBtn;

	private readonly Button _backBtn;
	private readonly Button _forwardBtn;
	private readonly Button _upBtn;
	private readonly ComboBox _driveCombo;
	private readonly StackPanel _breadcrumbPanel;
	private readonly TextBox _searchBox;

	private readonly Border _progressBanner;
	private readonly TextBlock _progressText;
	private readonly TextBlock _progressCountText;

	private readonly SegmentedControl _modeBar;
	private readonly WrapPanel _summaryStrip;

	private readonly Grid _workspaceHost;
	private readonly RowDefinition _listRowDef;
	private readonly RowDefinition _splitterRowDef;
	private readonly RowDefinition _treemapRowDef;
	private readonly ListView _listView;
	private readonly GridView _gridView;
	private readonly GridSplitter _splitter;
	private readonly Border _treemapCard;
	private readonly Button _maximizeTreemapBtn;
	private readonly TextBlock _treemapCaption;
	private readonly StorageTreemap _treemap;
	private readonly ContentControl _stateOverlay;
	private readonly ContentControl _drawerHost;

	private Settings _settings;
	private IList<DriveMetric> _drives;
	private Analysis _analysis;
	private string _currentPath = string.Empty;
	private bool _suppressDriveEvent;
	private bool _treemapVisible = true;
	private bool _treemapMaximized;
	private int _currentMode = ModeFolders;
	private string _sortColumn = "Allocated";
	private bool _sortDescending = true;
	private bool _isScanning;
	private bool _isDemoMode;
	private CancellationTokenSource _scanCts;
	private int _lastProgressTick;
	private bool _themeSubscribed;

	internal event Action<string, string> ToastRequested;

	private readonly List<string> _historyBack = new List<string>();
	private readonly List<string> _historyForward = new List<string>();
	private bool _navigatingHistory;

	private List<ExplorerRow> _currentRows = new List<ExplorerRow>();
	private ExplorerRow _selectedRow;

	internal bool IsScanning
	{
		get { return _isScanning; }
	}

	internal ExplorerView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Header
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Nav bar
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Progress banner
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: Mode bar & summary
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 4: Workspace + Drawer

		// Header actions
		WrapPanel headerActions = new WrapPanel();
		headerActions.VerticalAlignment = VerticalAlignment.Center;

		_browseBtn = UiKit.MakePrimaryButton("Choose folder...", "folder-open", OnBrowseClicked);
		_browseBtn.Margin = new Thickness(0, 0, 12, 0);
		headerActions.Children.Add(_browseBtn);

		_fastScanToggle = new CheckBox();
		_fastScanToggle.Style = UiKit.FindStyle("SwToggleSwitch");
		_fastScanToggle.Content = "Fast scan";
		_fastScanToggle.VerticalAlignment = VerticalAlignment.Center;
		_fastScanToggle.Margin = new Thickness(0, 0, 12, 0);
		_fastScanToggle.ToolTip = "Skips per-file disk allocation lookup for faster scans (shows logical sizes only).";
		headerActions.Children.Add(_fastScanToggle);

		_rescanBtn = UiKit.MakeSecondaryButton("Rescan", "refresh-cw", OnRescanClicked);
		_rescanBtn.Margin = new Thickness(0, 0, 8, 0);
		_rescanBtn.IsEnabled = false;
		headerActions.Children.Add(_rescanBtn);

		_cancelBtn = UiKit.MakeSecondaryButton("Cancel", "square", delegate { CancelScan(); });
		_cancelBtn.Margin = new Thickness(0, 0, 8, 0);
		_cancelBtn.Visibility = Visibility.Collapsed;
		headerActions.Children.Add(_cancelBtn);

		_toggleTreemapBtn = UiKit.MakeSecondaryButton("Hide Treemap", "layers", OnToggleTreemapClicked);
		_toggleTreemapBtn.Margin = new Thickness(0, 0, 8, 0);
		headerActions.Children.Add(_toggleTreemapBtn);

		_exportCsvBtn = UiKit.MakeSecondaryButton("Export CSV", "download", OnExportCsvClicked);
		_exportCsvBtn.IsEnabled = false;
		headerActions.Children.Add(_exportCsvBtn);

		UIElement header = UiKit.MakePageHeader(
			"Storage Explorer",
			"Logical size reflects file contents; allocated size reflects real space on disk (accounting for hard links, compression, and cloud placeholders).",
			headerActions);
		SetRow(header, 0);
		Children.Add(header);

		// Navigation bar card
		Grid navGrid = new Grid();
		navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Back/Fwd/Up
		navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Drive combo
		navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Breadcrumbs
		navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) }); // Search

		StackPanel navBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		_backBtn = UiKit.MakeIconButton("chevron-left", "Back", OnBackClicked);
		_backBtn.Width = 34;
		_backBtn.Height = 34;
		_backBtn.IsEnabled = false;
		navBtns.Children.Add(_backBtn);

		_forwardBtn = UiKit.MakeIconButton("chevron-right", "Forward", OnForwardClicked);
		_forwardBtn.Width = 34;
		_forwardBtn.Height = 34;
		_forwardBtn.Margin = new Thickness(2, 0, 0, 0);
		_forwardBtn.IsEnabled = false;
		navBtns.Children.Add(_forwardBtn);

		_upBtn = UiKit.MakeIconButton("chevron-up", "Up to parent folder", OnUpClicked);
		_upBtn.Width = 34;
		_upBtn.Height = 34;
		_upBtn.Margin = new Thickness(2, 0, 8, 0);
		_upBtn.IsEnabled = false;
		navBtns.Children.Add(_upBtn);

		SetColumn(navBtns, 0);
		navGrid.Children.Add(navBtns);

		_driveCombo = new ComboBox();
		_driveCombo.Style = UiKit.FindStyle("SwComboBox");
		_driveCombo.Width = 116;
		_driveCombo.Margin = new Thickness(0, 0, 12, 0);
		_driveCombo.ToolTip = "Select a local drive to analyze";
		_driveCombo.SelectionChanged += OnDriveSelectionChanged;
		SetColumn(_driveCombo, 1);
		navGrid.Children.Add(_driveCombo);

		Border crumbFrame = new Border();
		crumbFrame.CornerRadius = DesignTokens.RadiusInput;
		crumbFrame.BorderThickness = new Thickness(1);
		crumbFrame.Height = 36;
		crumbFrame.Padding = new Thickness(6, 0, 6, 0);
		crumbFrame.Margin = new Thickness(0, 0, 12, 0);
		crumbFrame.SetResourceReference(Border.BackgroundProperty, "InputBgBrush");
		crumbFrame.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		ScrollViewer crumbScroll = new ScrollViewer();
		crumbScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
		crumbScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
		crumbScroll.VerticalAlignment = VerticalAlignment.Center;
		_breadcrumbPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		crumbScroll.Content = _breadcrumbPanel;
		crumbFrame.Child = crumbScroll;
		SetColumn(crumbFrame, 2);
		navGrid.Children.Add(crumbFrame);

		Grid searchWrap = new Grid();
		_searchBox = new TextBox();
		_searchBox.Style = UiKit.FindStyle("SwTextBox");
		_searchBox.Height = 36;
		_searchBox.Padding = new Thickness(32, 0, 10, 0);
		_searchBox.ToolTip = "Filter current view by name or path";
		AutomationProperties.SetName(_searchBox, "Filter items");
		_searchBox.TextChanged += delegate { ApplyFilterAndRender(); };
		searchWrap.Children.Add(_searchBox);

		FrameworkElement searchIcon = IconLibrary.CreateIconElement("search", 15, "TextMutedBrush", 1.8);
		searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
		searchIcon.VerticalAlignment = VerticalAlignment.Center;
		searchIcon.Margin = new Thickness(10, 0, 0, 0);
		searchIcon.IsHitTestVisible = false;
		searchWrap.Children.Add(searchIcon);

		SetColumn(searchWrap, 3);
		navGrid.Children.Add(searchWrap);

		Border navCard = UiKit.MakeSectionCard(navGrid, new Thickness(12, 10, 12, 10));
		navCard.Margin = new Thickness(0, 0, 0, 12);
		SetRow(navCard, 1);
		Children.Add(navCard);

		// Progress banner (no fake percentages)
		_progressBanner = new Border();
		_progressBanner.CornerRadius = DesignTokens.RadiusInput;
		_progressBanner.BorderThickness = new Thickness(1);
		_progressBanner.Padding = new Thickness(16, 10, 16, 10);
		_progressBanner.Margin = new Thickness(0, 0, 0, 12);
		_progressBanner.Visibility = Visibility.Collapsed;
		_progressBanner.SetResourceReference(Border.BackgroundProperty, "InfoBgBrush");
		_progressBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid progGrid = new Grid();
		progGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		progGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		Grid progTop = new Grid();
		progTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		progTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		progTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_progressText = UiKit.MakeText("Analyzing folder...", 13, FontWeights.Medium, "InfoFgBrush", false);
		_progressText.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_progressText, 0);
		progTop.Children.Add(_progressText);

		_progressCountText = UiKit.MakeText("0 files scanned", 12, FontWeights.Medium, "InfoFgBrush", true);
		_progressCountText.VerticalAlignment = VerticalAlignment.Center;
		_progressCountText.Margin = new Thickness(12, 0, 12, 0);
		SetColumn(_progressCountText, 1);
		progTop.Children.Add(_progressCountText);

		Button bannerCancel = UiKit.MakeGhostButton("Cancel", "x", delegate { CancelScan(); });
		bannerCancel.Height = 28;
		SetColumn(bannerCancel, 2);
		progTop.Children.Add(bannerCancel);

		SetRow(progTop, 0);
		progGrid.Children.Add(progTop);

		ProgressBar pb = new ProgressBar();
		pb.Style = UiKit.FindStyle("SwProgressBar");
		pb.IsIndeterminate = true;
		pb.Height = 5;
		pb.Margin = new Thickness(0, 8, 0, 0);
		SetRow(pb, 1);
		progGrid.Children.Add(pb);

		_progressBanner.Child = progGrid;
		SetRow(_progressBanner, 2);
		Children.Add(_progressBanner);

		// Mode segmented bar & summary metrics strip
		Grid modeRow = new Grid();
		modeRow.Margin = new Thickness(0, 0, 0, 12);
		modeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		modeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		_modeBar = new SegmentedControl("Folders", "File types", "Largest files", "Recent", "Dev artifacts");
		_modeBar.SelectionChanged += OnModeSelectionChanged;
		SetColumn(_modeBar, 0);
		modeRow.Children.Add(_modeBar);

		_summaryStrip = new WrapPanel();
		_summaryStrip.HorizontalAlignment = HorizontalAlignment.Right;
		_summaryStrip.VerticalAlignment = VerticalAlignment.Center;
		_summaryStrip.Margin = new Thickness(16, 0, 0, 0);
		SetColumn(_summaryStrip, 1);
		modeRow.Children.Add(_summaryStrip);

		SetRow(modeRow, 3);
		Children.Add(modeRow);

		// Main body: split workspace + right details drawer
		Grid body = new Grid();
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_workspaceHost = new Grid();
		_listRowDef = new RowDefinition { Height = new GridLength(1.15, GridUnitType.Star), MinHeight = 140 };
		_splitterRowDef = new RowDefinition { Height = new GridLength(10) };
		_treemapRowDef = new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star), MinHeight = 180 };
		_workspaceHost.RowDefinitions.Add(_listRowDef);
		_workspaceHost.RowDefinitions.Add(_splitterRowDef);
		_workspaceHost.RowDefinitions.Add(_treemapRowDef);

		// Virtualized ListView inside rounded section card
		_gridView = new GridView();
		_gridView.AllowsColumnReorder = false;
		BuildGridViewColumns();

		_listView = new ListView();
		_listView.View = _gridView;
		_listView.BorderThickness = new Thickness(0);
		_listView.Background = Brushes.Transparent;
		_listView.SelectionMode = SelectionMode.Single;
		_listView.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		_listView.SetValue(VirtualizingPanel.IsVirtualizingProperty, true);
		_listView.SetValue(VirtualizingPanel.VirtualizationModeProperty, VirtualizationMode.Recycling);
		_listView.SetValue(ScrollViewer.CanContentScrollProperty, true);
		_listView.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
		_listView.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
		_listView.ItemContainerStyle = CreateListViewItemStyle();
		_listView.SelectionChanged += OnListSelectionChanged;
		_listView.MouseDoubleClick += OnListDoubleClick;
		_listView.KeyDown += OnListKeyDown;
		_listView.AddHandler(GridViewColumnHeader.ClickEvent, new RoutedEventHandler(OnColumnHeaderClick));
		_listView.Resources[typeof(GridViewColumnHeader)] = CreateColumnHeaderStyle();

		Border listCard = UiKit.MakeSectionCard(_listView, new Thickness(0));
		listCard.ClipToBounds = true;
		SetRow(listCard, 0);
		_workspaceHost.Children.Add(listCard);

		// Horizontal splitter
		_splitter = new GridSplitter();
		_splitter.Height = 6;
		_splitter.HorizontalAlignment = HorizontalAlignment.Stretch;
		_splitter.VerticalAlignment = VerticalAlignment.Center;
		_splitter.ResizeDirection = GridResizeDirection.Rows;
		_splitter.ResizeBehavior = GridResizeBehavior.PreviousAndNext;
		_splitter.Background = Brushes.Transparent;
		_splitter.Cursor = Cursors.SizeNS;
		_splitter.ToolTip = "Drag to resize table and treemap";
		Border grip = new Border();
		grip.Width = 44;
		grip.Height = 3;
		grip.CornerRadius = new CornerRadius(1.5);
		grip.HorizontalAlignment = HorizontalAlignment.Center;
		grip.VerticalAlignment = VerticalAlignment.Center;
		grip.SetResourceReference(Border.BackgroundProperty, "BorderStrongBrush");
		Grid splitterWrap = new Grid();
		splitterWrap.Children.Add(grip);
		splitterWrap.Children.Add(_splitter);
		SetRow(splitterWrap, 1);
		_workspaceHost.Children.Add(splitterWrap);

		// Treemap panel with header strip (Maximize / Hide)
		Grid tmGrid = new Grid();
		tmGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		tmGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		Border tmHeader = new Border();
		tmHeader.Padding = new Thickness(14, 8, 10, 8);
		tmHeader.BorderThickness = new Thickness(0, 0, 0, 1);
		tmHeader.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid tmhg = new Grid();
		tmhg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		tmhg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_treemapCaption = UiKit.MakeText("Treemap · double-click a tile to drill down", 12, FontWeights.Medium, "TextSecondaryBrush", false);
		_treemapCaption.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_treemapCaption, 0);
		tmhg.Children.Add(_treemapCaption);

		StackPanel tmActions = new StackPanel { Orientation = Orientation.Horizontal };
		_maximizeTreemapBtn = UiKit.MakeIconButton("maximize-2", "Maximize treemap", OnMaximizeTreemapClicked);
		_maximizeTreemapBtn.Width = 28;
		_maximizeTreemapBtn.Height = 28;
		tmActions.Children.Add(_maximizeTreemapBtn);

		Button hideTmBtn = UiKit.MakeIconButton("x", "Hide treemap", OnToggleTreemapClicked);
		hideTmBtn.Width = 28;
		hideTmBtn.Height = 28;
		hideTmBtn.Margin = new Thickness(4, 0, 0, 0);
		tmActions.Children.Add(hideTmBtn);

		SetColumn(tmActions, 1);
		tmhg.Children.Add(tmActions);
		tmHeader.Child = tmhg;
		SetRow(tmHeader, 0);
		tmGrid.Children.Add(tmHeader);

		_treemap = new StorageTreemap();
		_treemap.BorderThickness = new Thickness(0);
		_treemap.CornerRadius = new CornerRadius(0, 0, 16, 16);
		_treemap.ItemSelected += OnTreemapItemSelected;
		_treemap.ItemActivated += OnTreemapItemActivated;
		SetRow(_treemap, 1);
		tmGrid.Children.Add(_treemap);

		_treemapCard = UiKit.MakeSectionCard(tmGrid, new Thickness(0));
		_treemapCard.ClipToBounds = true;
		SetRow(_treemapCard, 2);
		_workspaceHost.Children.Add(_treemapCard);

		// Empty / error / canceled overlay inside workspace
		_stateOverlay = new ContentControl();
		Border stateCard = UiKit.MakeSectionCard(_stateOverlay, new Thickness(0));
		stateCard.Visibility = Visibility.Visible;
		_stateOverlay.Tag = stateCard;
		SetRow(stateCard, 0);
		SetRowSpan(stateCard, 3);
		_workspaceHost.Children.Add(stateCard);

		SetColumn(_workspaceHost, 0);
		body.Children.Add(_workspaceHost);

		// Right-side DetailsDrawer
		_drawerHost = new ContentControl();
		_drawerHost.Width = 340;
		_drawerHost.Margin = new Thickness(16, 0, 0, 0);
		_drawerHost.Visibility = Visibility.Collapsed;
		SetColumn(_drawerHost, 1);
		body.Children.Add(_drawerHost);

		SetRow(body, 4);
		Children.Add(body);

		Loaded += OnLoaded;
		Unloaded += OnUnloaded;

		RenderBreadcrumbs(string.Empty);
		ShowEmptyState(
			"folder-open",
			"Choose a folder or drive to explore",
			"Select a local drive above or click Choose folder to inspect logical vs. allocated space, file types, largest files, and developer artifacts. Exploration is strictly read-only.",
			"Choose folder...",
			OnBrowseClicked);
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (!_themeSubscribed)
		{
			_themeSubscribed = true;
			DesignTokens.ThemeChanged += OnThemeChanged;
		}
	}

	private void OnUnloaded(object sender, RoutedEventArgs e)
	{
		if (_themeSubscribed)
		{
			_themeSubscribed = false;
			DesignTokens.ThemeChanged -= OnThemeChanged;
		}
	}

	private void OnThemeChanged(object sender, EventArgs e)
	{
		if (_analysis != null)
		{
			ApplyFilterAndRender();
			if (_selectedRow != null)
				ShowDetailsDrawer(_selectedRow);
		}
		RenderBreadcrumbs(_currentPath);
	}

	internal FrameworkElement GetSpotlightTarget(string key)
	{
		if (key == "explorer.workspace")
			return _workspaceHost;
		return null;
	}

	private bool IsSampleActive()
	{
		return _isDemoMode || AppExecutionContext.IsSampleMode;
	}

	private bool GuardSampleMode(string operationName)
	{
		if (!IsSampleActive())
			return true;

		string reason;
		if (AppExecutionContext.IsSampleMode)
		{
			AppExecutionContext.GuardProductionOperation(operationName, out reason);
		}
		else
		{
			reason = "Blocked in sample data mode: " + (operationName ?? "this action") + " cannot access real drives or files.";
		}
		RaiseToast(reason, "info");
		return false;
	}

	private void RaiseToast(string message, string tone)
	{
		Action<string, string> h = ToastRequested;
		if (h != null)
			h(message, tone);
	}

	internal void SetDemoMode(bool isDemo)
	{
		if (_isDemoMode == isDemo)
			return;

		_isDemoMode = isDemo;
		CancelScan();
		_isScanning = false;
		SetScanningUi(false, string.Empty);
		PopulateDriveCombo();
	}

	internal void ClearState()
	{
		CancelScan();
		_isScanning = false;
		SetScanningUi(false, string.Empty);
		_analysis = null;
		_currentPath = string.Empty;
		_historyBack.Clear();
		_historyForward.Clear();
		_currentRows.Clear();
		_selectedRow = null;
		_listView.ItemsSource = null;
		_treemap.SetItems(null, false);
		_exportCsvBtn.IsEnabled = false;
		_rescanBtn.IsEnabled = false;
		_drawerHost.Visibility = Visibility.Collapsed;
		_summaryStrip.Children.Clear();
		_searchBox.Text = string.Empty;
		UpdateNavButtons();
		RenderBreadcrumbs(string.Empty);
		ShowEmptyState(
			"folder-open",
			"Choose a folder or drive to explore",
			"Select a local drive above or click Choose folder to inspect logical vs. allocated space, file types, largest files, and developer artifacts. Exploration is strictly read-only.",
			"Choose folder...",
			OnBrowseClicked);
	}

	internal void UpdateSettings(Settings settings, IList<DriveMetric> drives)
	{
		_settings = settings;
		_drives = drives;

		if (_settings != null && _analysis == null && !_isScanning)
			_fastScanToggle.IsChecked = _settings.FastScanDefault;

		PopulateDriveCombo();
	}

	internal void FocusSearch()
	{
		_searchBox.Focus();
		_searchBox.SelectAll();
	}

	internal void CancelScan()
	{
		CancellationTokenSource cts = _scanCts;
		_scanCts = null;
		if (cts != null)
		{
			try { cts.Cancel(); } catch { }
		}
	}

	internal void AnalyzePath(string path)
	{
		if (!GuardSampleMode("analyze folder"))
			return;
		if (string.IsNullOrEmpty(path))
			return;
		string trimmed = path.Trim();
		if (trimmed.Length == 2 && trimmed[1] == ':')
			trimmed = trimmed + "\\";
		if (trimmed.Length == 0)
			return;

		if (!_navigatingHistory && !string.IsNullOrEmpty(_currentPath) &&
			!string.Equals(_currentPath.TrimEnd('\\'), trimmed.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
		{
			_historyBack.Add(_currentPath);
			_historyForward.Clear();
		}

		_currentPath = trimmed;
		UpdateNavButtons();
		SyncDriveComboSelection(trimmed);
		RenderBreadcrumbs(trimmed);

		CancelScan();
		bool fastMode = _fastScanToggle.IsChecked == true;
		int maxLargest = _settings != null ? _settings.MaxLargestFiles : 100;
		Settings settingsSnapshot = _settings;

		CancellationTokenSource cts = new CancellationTokenSource();
		_scanCts = cts;
		CancellationToken token = cts.Token;
		int startGeneration = AppExecutionContext.Generation;

		_isScanning = true;
		_lastProgressTick = Environment.TickCount;
		SetScanningUi(true, trimmed);

		Thread worker = new Thread(delegate()
		{
			Analysis result = null;
			Exception error = null;
			bool canceled = false;

			try
			{
				result = Analysis.Run(trimmed, token, delegate(long count)
				{
					int now = Environment.TickCount;
					if (count == 1 || unchecked(now - _lastProgressTick) >= 120)
					{
						_lastProgressTick = now;
						Dispatcher.BeginInvoke(new Action(delegate
						{
							if (AppExecutionContext.Generation == startGeneration && _scanCts == cts && _isScanning)
								_progressCountText.Text = count.ToString("N0", CultureInfo.InvariantCulture) + " files scanned";
						}));
					}
				}, fastMode, maxLargest, settingsSnapshot);
			}
			catch (OperationCanceledException)
			{
				canceled = true;
			}
			catch (Exception ex)
			{
				error = ex;
			}

			Dispatcher.BeginInvoke(new Action(delegate
			{
				if (AppExecutionContext.Generation != startGeneration || _scanCts != cts)
					return;

				_scanCts = null;
				_isScanning = false;
				SetScanningUi(false, string.Empty);

				if (canceled)
				{
					if (_analysis == null)
					{
						ShowEmptyState(
							"x-circle",
							"Scan canceled",
							"The analysis was stopped before finishing. Choose a folder or click Rescan to try again.",
							"Rescan",
							OnRescanClicked);
					}
					return;
				}

				if (error != null)
				{
					_analysis = null;
					_currentRows.Clear();
					_listView.ItemsSource = null;
					_treemap.SetItems(null, fastMode);
					_exportCsvBtn.IsEnabled = false;
					_drawerHost.Visibility = Visibility.Collapsed;
					_summaryStrip.Children.Clear();
					ShowErrorState("Could not analyze folder", error.Message);
					return;
				}

				ApplyAnalysisResult(result, fastMode);
			}));
		});
		worker.IsBackground = true;
		worker.Name = "ExplorerAnalysisWorker";
		worker.Start();
	}

	internal void LoadSyntheticAnalysis(Analysis analysis, bool fastMode)
	{
		CancelScan();
		_scanCts = null;
		_isScanning = false;
		SetScanningUi(false, string.Empty);

		if (analysis == null)
		{
			_analysis = null;
			_currentPath = string.Empty;
			_currentRows.Clear();
			_listView.ItemsSource = null;
			_treemap.SetItems(null, fastMode);
			_exportCsvBtn.IsEnabled = false;
			_rescanBtn.IsEnabled = false;
			_drawerHost.Visibility = Visibility.Collapsed;
			_summaryStrip.Children.Clear();
			RenderBreadcrumbs(string.Empty);
			ShowEmptyState(
				"folder-open",
				"Choose a folder or drive to explore",
				"Select a local drive or folder to inspect space usage.",
				"Choose folder...",
				OnBrowseClicked);
			return;
		}

		_currentPath = analysis.Root ?? string.Empty;
		if (_currentPath.Length == 2 && _currentPath[1] == ':')
			_currentPath = _currentPath + "\\";
		_fastScanToggle.IsChecked = fastMode;
		UpdateNavButtons();
		SyncDriveComboSelection(_currentPath);
		RenderBreadcrumbs(_currentPath);
		ApplyAnalysisResult(analysis, fastMode);
	}

	private void ApplyAnalysisResult(Analysis analysis, bool fastMode)
	{
		_analysis = analysis;
		if (_analysis != null)
			_analysis.FastMode = fastMode;
		_selectedRow = null;
		_drawerHost.Visibility = Visibility.Collapsed;
		_rescanBtn.IsEnabled = !string.IsNullOrEmpty(_currentPath);
		_exportCsvBtn.IsEnabled = _analysis != null;

		HideStateOverlay();
		UpdateSummaryStrip();
		ApplyFilterAndRender();
	}

	private void PopulateDriveCombo()
	{
		_suppressDriveEvent = true;
		try
		{
			string prev = _driveCombo.SelectedItem as string;
			_driveCombo.Items.Clear();

			HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			if (_drives != null)
			{
				for (int i = 0; i < _drives.Count; i++)
				{
					DriveMetric d = _drives[i];
					if (d != null && d.Ready && !string.IsNullOrEmpty(d.Root) && added.Add(d.Root))
						_driveCombo.Items.Add(d.Root);
				}
			}

			if (!IsSampleActive())
			{
				try
				{
					foreach (string r in Policy.Drives())
					{
						if (added.Add(r))
							_driveCombo.Items.Add(r);
					}
				}
				catch { }
			}

			if (!string.IsNullOrEmpty(prev))
			{
				for (int i = 0; i < _driveCombo.Items.Count; i++)
				{
					if (string.Equals(_driveCombo.Items[i] as string, prev, StringComparison.OrdinalIgnoreCase))
					{
						_driveCombo.SelectedIndex = i;
						break;
					}
				}
			}
			else if (!string.IsNullOrEmpty(_currentPath))
			{
				SyncDriveComboSelection(_currentPath);
			}
			else if (_driveCombo.Items.Count > 0)
			{
				_driveCombo.SelectedIndex = 0;
			}
		}
		finally
		{
			_suppressDriveEvent = false;
		}
	}

	private void SyncDriveComboSelection(string path)
	{
		if (string.IsNullOrEmpty(path) || path.Length < 2 || path[1] != ':')
			return;
		string drive = path.Substring(0, 2);
		_suppressDriveEvent = true;
		try
		{
			for (int i = 0; i < _driveCombo.Items.Count; i++)
			{
				if (string.Equals(_driveCombo.Items[i] as string, drive, StringComparison.OrdinalIgnoreCase))
				{
					_driveCombo.SelectedIndex = i;
					return;
				}
			}
		}
		finally
		{
			_suppressDriveEvent = false;
		}
	}

	private void OnDriveSelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_suppressDriveEvent || IsSampleActive())
			return;
		string drive = _driveCombo.SelectedItem as string;
		if (!string.IsNullOrEmpty(drive))
			AnalyzePath(drive + "\\");
	}

	private void OnBrowseClicked(object sender, RoutedEventArgs e)
	{
		if (!GuardSampleMode("browse folders"))
			return;
		using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
		{
			dlg.Description = "Choose a local folder to analyze (read-only)";
			dlg.ShowNewFolderButton = false;
			if (!string.IsNullOrEmpty(_currentPath) && Directory.Exists(_currentPath))
				dlg.SelectedPath = _currentPath;
			if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
				AnalyzePath(dlg.SelectedPath);
		}
	}

	private void OnRescanClicked(object sender, RoutedEventArgs e)
	{
		if (!GuardSampleMode("rescan folder"))
			return;
		if (!string.IsNullOrEmpty(_currentPath))
			AnalyzePath(_currentPath);
	}

	private void OnBackClicked(object sender, RoutedEventArgs e)
	{
		if (_historyBack.Count == 0)
			return;
		string target = _historyBack[_historyBack.Count - 1];
		_historyBack.RemoveAt(_historyBack.Count - 1);
		if (!string.IsNullOrEmpty(_currentPath))
			_historyForward.Add(_currentPath);
		_navigatingHistory = true;
		try { AnalyzePath(target); }
		finally { _navigatingHistory = false; }
	}

	private void OnForwardClicked(object sender, RoutedEventArgs e)
	{
		if (_historyForward.Count == 0)
			return;
		string target = _historyForward[_historyForward.Count - 1];
		_historyForward.RemoveAt(_historyForward.Count - 1);
		if (!string.IsNullOrEmpty(_currentPath))
			_historyBack.Add(_currentPath);
		_navigatingHistory = true;
		try { AnalyzePath(target); }
		finally { _navigatingHistory = false; }
	}

	private void OnUpClicked(object sender, RoutedEventArgs e)
	{
		string parent = GetParentPath(_currentPath);
		if (!string.IsNullOrEmpty(parent))
			AnalyzePath(parent);
	}

	private void UpdateNavButtons()
	{
		_backBtn.IsEnabled = _historyBack.Count > 0;
		_forwardBtn.IsEnabled = _historyForward.Count > 0;
		_upBtn.IsEnabled = !string.IsNullOrEmpty(GetParentPath(_currentPath));
		_rescanBtn.IsEnabled = !string.IsNullOrEmpty(_currentPath) && !_isScanning;
	}

	private static string GetParentPath(string path)
	{
		if (string.IsNullOrEmpty(path))
			return string.Empty;
		string clean = path.TrimEnd('\\');
		if (clean.Length <= 2)
			return string.Empty;
		int idx = clean.LastIndexOf('\\');
		if (idx < 0)
			return string.Empty;
		string parent = clean.Substring(0, idx);
		if (parent.Length == 2 && parent[1] == ':')
			return parent + "\\";
		return parent;
	}

	private void RenderBreadcrumbs(string path)
	{
		_breadcrumbPanel.Children.Clear();
		if (string.IsNullOrEmpty(path))
		{
			TextBlock ph = UiKit.MakeText("No folder selected", 12.5, FontWeights.Regular, "TextMutedBrush", false);
			ph.Margin = new Thickness(6, 0, 6, 0);
			ph.VerticalAlignment = VerticalAlignment.Center;
			_breadcrumbPanel.Children.Add(ph);
			return;
		}

		string normalized = path.Replace('/', '\\').TrimEnd('\\');
		string[] parts = normalized.Split('\\');
		string accum = string.Empty;

		for (int i = 0; i < parts.Length; i++)
		{
			string part = parts[i];
			if (part.Length == 0)
				continue;
			accum = i == 0 ? (part + "\\") : (accum.TrimEnd('\\') + "\\" + part);
			string target = accum;
			bool isLast = (i == parts.Length - 1);

			if (_breadcrumbPanel.Children.Count > 0)
			{
				FrameworkElement sep = IconLibrary.CreateIconElement("chevron-right", 13, "TextMutedBrush", 1.8);
				sep.VerticalAlignment = VerticalAlignment.Center;
				sep.Margin = new Thickness(2, 0, 2, 0);
				_breadcrumbPanel.Children.Add(sep);
			}

			Button seg = UiKit.MakeGhostButton(part, null, delegate { AnalyzePath(target); });
			seg.Height = 26;
			seg.Padding = new Thickness(8, 0, 8, 0);
			seg.FontSize = 12.5;
			seg.FontWeight = isLast ? FontWeights.SemiBold : FontWeights.Normal;
			seg.SetResourceReference(Button.ForegroundProperty, isLast ? "TextPrimaryBrush" : "TextSecondaryBrush");
			seg.ToolTip = target;
			_breadcrumbPanel.Children.Add(seg);
		}
	}

	private void SetScanningUi(bool scanning, string targetPath)
	{
		_progressBanner.Visibility = scanning ? Visibility.Visible : Visibility.Collapsed;
		_cancelBtn.Visibility = scanning ? Visibility.Visible : Visibility.Collapsed;
		_browseBtn.IsEnabled = !scanning;
		_rescanBtn.IsEnabled = !scanning && !string.IsNullOrEmpty(_currentPath);
		_fastScanToggle.IsEnabled = !scanning;
		_driveCombo.IsEnabled = !scanning;
		if (scanning)
		{
			_progressText.Text = "Analyzing " + targetPath + "...";
			_progressCountText.Text = "0 files scanned";
		}
		UpdateNavButtons();
	}

	private void OnModeSelectionChanged(object sender, EventArgs e)
	{
		_currentMode = _modeBar.SelectedIndex;
		_selectedRow = null;
		_drawerHost.Visibility = Visibility.Collapsed;
		if (_analysis != null)
		{
			BuildGridViewColumns();
			ApplyFilterAndRender();
		}
	}

	private void OnToggleTreemapClicked(object sender, RoutedEventArgs e)
	{
		_treemapVisible = !_treemapVisible;
		ApplyTreemapLayout();
	}

	private void OnMaximizeTreemapClicked(object sender, RoutedEventArgs e)
	{
		_treemapMaximized = !_treemapMaximized;
		_maximizeTreemapBtn.Content = IconLibrary.CreateIconElement(
			_treemapMaximized ? "minimize-2" : "maximize-2",
			15,
			"TextSecondaryBrush",
			1.8);
		_maximizeTreemapBtn.ToolTip = _treemapMaximized ? "Restore split view" : "Maximize treemap";
		ApplyTreemapLayout();
	}

	private void ApplyTreemapLayout()
	{
		if (!_treemapVisible)
		{
			_treemapCard.Visibility = Visibility.Collapsed;
			_splitter.Visibility = Visibility.Collapsed;
			_listRowDef.Height = new GridLength(1, GridUnitType.Star);
			_listRowDef.MinHeight = 140;
			_splitterRowDef.Height = new GridLength(0);
			_treemapRowDef.Height = new GridLength(0);
			_treemapRowDef.MinHeight = 0;
			_toggleTreemapBtn.Content = BuildButtonLabel("Show Treemap", "layers", "TextPrimaryBrush");
		}
		else if (_treemapMaximized)
		{
			_treemapCard.Visibility = Visibility.Visible;
			_splitter.Visibility = Visibility.Collapsed;
			_listRowDef.Height = new GridLength(0);
			_listRowDef.MinHeight = 0;
			_splitterRowDef.Height = new GridLength(0);
			_treemapRowDef.Height = new GridLength(1, GridUnitType.Star);
			_treemapRowDef.MinHeight = 180;
			_toggleTreemapBtn.Content = BuildButtonLabel("Hide Treemap", "layers", "TextPrimaryBrush");
		}
		else
		{
			_treemapCard.Visibility = Visibility.Visible;
			_splitter.Visibility = Visibility.Visible;
			_listRowDef.Height = new GridLength(1.15, GridUnitType.Star);
			_listRowDef.MinHeight = 140;
			_splitterRowDef.Height = new GridLength(10);
			_treemapRowDef.Height = new GridLength(1.0, GridUnitType.Star);
			_treemapRowDef.MinHeight = 180;
			_toggleTreemapBtn.Content = BuildButtonLabel("Hide Treemap", "layers", "TextPrimaryBrush");
		}
	}

	private static StackPanel BuildButtonLabel(string text, string iconName, string brushKey)
	{
		StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		FrameworkElement ic = IconLibrary.CreateIconElement(iconName, 15, brushKey, 1.8);
		ic.VerticalAlignment = VerticalAlignment.Center;
		sp.Children.Add(ic);
		TextBlock tb = new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
		sp.Children.Add(tb);
		return sp;
	}

	private void UpdateSummaryStrip()
	{
		_summaryStrip.Children.Clear();
		if (_analysis == null)
			return;

		AddSummaryChip("Logical: " + Analysis.Format(_analysis.Total.Logical), "neutral");
		if (_analysis.FastMode)
		{
			AddSummaryChip("Allocated: Fast mode", "info");
		}
		else
		{
			AddSummaryChip("Allocated: " + Analysis.Format(_analysis.Total.Allocated), "blue");
		}
		if (_analysis.SharedAllocatedBytes > 0)
			AddSummaryChip("Shared links: " + Analysis.Format(_analysis.SharedAllocatedBytes), "lavender");
		if (_analysis.CloudSkipped > 0)
			AddSummaryChip("Cloud skipped: " + _analysis.CloudSkipped.ToString("N0", CultureInfo.InvariantCulture), "warning");
		if (_analysis.AccessDenied > 0 || _analysis.ReparseSkipped > 0)
			AddSummaryChip("Skipped: " + (_analysis.AccessDenied + _analysis.ReparseSkipped).ToString("N0", CultureInfo.InvariantCulture), "neutral");
	}

	private void AddSummaryChip(string text, string tone)
	{
		Border b = UiKit.MakeStatusBadge(text, tone);
		b.Margin = new Thickness(6, 2, 0, 2);
		_summaryStrip.Children.Add(b);
	}

	private void BuildGridViewColumns()
	{
		_gridView.Columns.Clear();

		string firstHeader = _currentMode == ModeTypes ? "Extension" : (_currentMode == ModeFolders ? "Name" : "File");
		_gridView.Columns.Add(CreateColumn(firstHeader, "Name", 300, CreateNameCellTemplate()));
		_gridView.Columns.Add(CreateColumn("Allocated", "Allocated", 118, CreateRightMonoTemplate("AllocatedText")));
		_gridView.Columns.Add(CreateColumn("Logical", "Logical", 118, CreateRightMonoTemplate("LogicalText")));
		_gridView.Columns.Add(CreateColumn("Share", "Share", 148, CreateShareCellTemplate()));
		if (_currentMode == ModeFolders || _currentMode == ModeTypes || _currentMode == ModeDevArtifacts)
			_gridView.Columns.Add(CreateColumn("Files", "Files", 92, CreateRightMonoTemplate("FilesText")));
		if (_currentMode == ModeLargest || _currentMode == ModeRecent)
			_gridView.Columns.Add(CreateColumn("Modified", "Modified", 142, CreateRightMonoTemplate("ModifiedText")));
		if (_currentMode == ModeDevArtifacts)
			_gridView.Columns.Add(CreateColumn("Classification", "Classification", 156, CreateBadgeTemplate()));
	}

	private GridViewColumn CreateColumn(string label, string sortKey, double width, DataTemplate template)
	{
		GridViewColumnHeader hdr = new GridViewColumnHeader();
		hdr.Content = label + GetSortIndicator(sortKey);
		hdr.Tag = sortKey;
		hdr.Style = CreateColumnHeaderStyle();
		hdr.HorizontalContentAlignment = (sortKey == "Name" || sortKey == "Classification") ? HorizontalAlignment.Left : HorizontalAlignment.Right;

		GridViewColumn col = new GridViewColumn();
		col.Header = hdr;
		col.Width = width;
		col.CellTemplate = template;
		return col;
	}

	private string GetSortIndicator(string key)
	{
		if (!string.Equals(_sortColumn, key, StringComparison.OrdinalIgnoreCase))
			return string.Empty;
		return _sortDescending ? " ↓" : " ↑";
	}

	private void OnColumnHeaderClick(object sender, RoutedEventArgs e)
	{
		GridViewColumnHeader hdr = e.OriginalSource as GridViewColumnHeader;
		if (hdr == null || hdr.Tag == null)
			return;
		string key = hdr.Tag.ToString();
		if (string.Equals(_sortColumn, key, StringComparison.OrdinalIgnoreCase))
			_sortDescending = !_sortDescending;
		else
		{
			_sortColumn = key;
			_sortDescending = key != "Name" && key != "Classification";
		}

		for (int i = 0; i < _gridView.Columns.Count; i++)
		{
			GridViewColumnHeader h = _gridView.Columns[i].Header as GridViewColumnHeader;
			if (h != null && h.Tag != null)
			{
				string text = h.Content as string;
				if (text != null)
				{
					text = text.Replace(" ↓", string.Empty).Replace(" ↑", string.Empty);
					h.Content = text + GetSortIndicator(h.Tag.ToString());
				}
			}
		}

		ApplyFilterAndRender();
	}

	private void ApplyFilterAndRender()
	{
		if (_analysis == null)
			return;

		string query = (_searchBox.Text ?? string.Empty).Trim();
		List<ExplorerRow> rows = BuildRowsForMode(_currentMode);

		if (query.Length > 0)
		{
			List<ExplorerRow> filtered = new List<ExplorerRow>();
			for (int i = 0; i < rows.Count; i++)
			{
				ExplorerRow r = rows[i];
				if ((r.DisplayName != null && r.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(r.FullPath != null && r.FullPath.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(r.ClassificationLabel != null && r.ClassificationLabel.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
				{
					filtered.Add(r);
				}
			}
			rows = filtered;
		}

		rows.Sort(CompareRows);
		_currentRows = rows;
		_listView.ItemsSource = _currentRows;

		if (rows.Count == 0)
		{
			ShowEmptyState(
				"search",
				query.Length > 0 ? "No items match your filter" : "Nothing to display in this view",
				query.Length > 0 ? "Try clearing or broadening the search filter." : (_currentMode == ModeDevArtifacts ? "No recognized developer artifacts were found directly in this folder." : "This folder contains no files for the selected mode."),
				query.Length > 0 ? "Clear filter" : null,
				delegate { _searchBox.Text = string.Empty; });
		}
		else
		{
			HideStateOverlay();
		}

		UpdateTreemapFromRows(rows);
	}

	private List<ExplorerRow> BuildRowsForMode(int mode)
	{
		List<ExplorerRow> rows = new List<ExplorerRow>();
		if (_analysis == null)
			return rows;

		string[] pastelKeys = DesignTokens.PastelFolderKeys();
		long totalBase = _analysis.FastMode || _analysis.Total.Allocated <= 0 ? _analysis.Total.Logical : _analysis.Total.Allocated;
		if (totalBase <= 0) totalBase = 1;

		if (mode == ModeFolders)
		{
			int idx = 0;
			foreach (Analysis.Bucket b in _analysis.Children.Values)
			{
				bool isDirect = string.Equals(b.Name, Analysis.Direct, StringComparison.Ordinal);
				string name = isDirect ? Analysis.Direct : Path.GetFileName(b.Name.TrimEnd('\\'));
				if (string.IsNullOrEmpty(name)) name = b.Name;
				string brushKey = isDirect ? "SurfaceSecondaryBrush" : pastelKeys[idx % pastelKeys.Length];
				idx++;
				ExplorerRow row = CreateRowFromBucket(name, isDirect ? _analysis.Root : b.Name, b, totalBase, !isDirect, isDirect, false, brushKey);
				rows.Add(row);
			}
		}
		else if (mode == ModeTypes)
		{
			int idx = 0;
			foreach (Analysis.Bucket b in _analysis.Types.Values)
			{
				string brushKey = pastelKeys[idx % pastelKeys.Length];
				idx++;
				ExplorerRow row = CreateRowFromBucket(b.Name, b.Name, b, totalBase, false, false, false, brushKey);
				row.BadgeIcon = "file-text";
				row.BadgeGeometry = IconLibrary.GetGeometry("file-text");
				rows.Add(row);
			}
		}
		else if (mode == ModeLargest)
		{
			foreach (Analysis.Bucket b in _analysis.Largest.Reverse())
			{
				string name = Path.GetFileName(b.Name);
				if (string.IsNullOrEmpty(name)) name = b.Name;
				ExplorerRow row = CreateRowFromBucket(name, b.Name, b, totalBase, false, false, true, "SurfaceSecondaryBrush");
				row.BadgeIcon = "file";
				row.BadgeGeometry = IconLibrary.GetGeometry("file");
				rows.Add(row);
			}
		}
		else if (mode == ModeRecent)
		{
			foreach (Analysis.Bucket b in _analysis.Recent.Reverse())
			{
				string name = Path.GetFileName(b.Name);
				if (string.IsNullOrEmpty(name)) name = b.Name;
				ExplorerRow row = CreateRowFromBucket(name, b.Name, b, totalBase, false, false, true, "SurfaceSecondaryBrush");
				row.BadgeIcon = "clock";
				row.BadgeGeometry = IconLibrary.GetGeometry("clock");
				rows.Add(row);
			}
		}
		else if (mode == ModeDevArtifacts)
		{
			int idx = 0;
			foreach (Analysis.Bucket b in _analysis.Children.Values)
			{
				if (string.Equals(b.Name, Analysis.Direct, StringComparison.Ordinal))
					continue;
				string name = Path.GetFileName(b.Name.TrimEnd('\\'));
				if (string.IsNullOrEmpty(name)) name = b.Name;
				ArtifactInfo info = DevIntel.Classify(b.Name, name, AppServices.SafeParent(b.Name));
				if (info == null || info.Classification == ArtifactClass.Unknown)
					continue;
				string brushKey = pastelKeys[idx % pastelKeys.Length];
				idx++;
				ExplorerRow row = CreateRowFromBucket(name, b.Name, b, totalBase, true, false, false, brushKey);
				row.Artifact = info;
				row.ClassificationLabel = DevIntel.FormatClass(info.Classification);
				row.ClassificationTone = GetArtifactTone(info.Classification);
				ApplyClassificationBrushes(row, row.ClassificationTone);
				rows.Add(row);
			}
		}

		return rows;
	}

	private ExplorerRow CreateRowFromBucket(
		string displayName,
		string fullPath,
		Analysis.Bucket b,
		long totalBase,
		bool isDirectory,
		bool isDirect,
		bool isFile,
		string brushKey)
	{
		bool fast = _analysis != null && _analysis.FastMode;
		long weight = fast || b.Allocated <= 0 ? b.Logical : b.Allocated;
		double share = totalBase > 0 ? Math.Max(0.0, Math.Min(1.0, (double)weight / (double)totalBase)) : 0.0;

		ExplorerRow row = new ExplorerRow();
		row.DisplayName = displayName;
		row.FullPath = fullPath;
		row.BadgeBrushKey = brushKey;
		row.BadgeBrush = DesignTokens.GetBrush(brushKey);
		bool isNeutralBadge = string.Equals(brushKey, "SurfaceSecondaryBrush", StringComparison.Ordinal);
		row.BadgeInkBrush = DesignTokens.GetBrush(isNeutralBadge ? "TextSecondaryBrush" : "BrandCardInkBrush");
		row.BadgeIcon = isDirectory ? "folder" : (isDirect ? "layers" : "file");
		row.BadgeGeometry = IconLibrary.GetGeometry(row.BadgeIcon);
		row.Files = b.Files;
		row.FilesText = b.Files.ToString("N0", CultureInfo.InvariantCulture);
		row.Logical = b.Logical;
		row.LogicalText = Analysis.Format(b.Logical);
		row.Allocated = b.Allocated;
		row.AllocatedText = fast ? "—" : Analysis.Format(b.Allocated) + (b.Unknown > 0 ? "*" : string.Empty);
		row.Shared = b.Shared;
		row.Unknown = b.Unknown;
		row.CloudPlaceholders = b.CloudPlaceholders;
		row.CompressedFiles = b.CompressedFiles;
		row.SparseFiles = b.SparseFiles;
		row.LastWriteTicks = b.LastWriteTicks;
		row.ModifiedText = Inspector.FormatTimestamp(b.LastWriteTicks);
		row.Share = share;
		row.ShareText = (share * 100.0).ToString("F1", CultureInfo.InvariantCulture) + "%";
		row.ShareBarWidth = Math.Max(share > 0 ? 3.0 : 0.0, Math.Round(share * 68.0));
		row.IsDirectory = isDirectory;
		row.IsDirect = isDirect;
		row.IsFile = isFile;
		return row;
	}

	private void UpdateTreemapFromRows(IList<ExplorerRow> rows)
	{
		if (_analysis == null || rows == null || rows.Count == 0)
		{
			_treemap.SetItems(null, _analysis != null && _analysis.FastMode);
			return;
		}

		List<TreemapItem> tmItems = new List<TreemapItem>();
		int limit = Math.Min(rows.Count, 80);
		for (int i = 0; i < limit; i++)
		{
			ExplorerRow r = rows[i];
			TreemapItem item = new TreemapItem();
			item.Name = r.DisplayName;
			item.FullPath = r.FullPath;
			item.Logical = r.Logical;
			item.Allocated = r.Allocated;
			item.Unknown = r.Unknown;
			item.IsDirectory = r.IsDirectory;
			item.IsDirect = r.IsDirect;
			tmItems.Add(item);
		}

		bool fast = _analysis.FastMode;
		_treemap.SetItems(tmItems, fast);
		_treemapCaption.Text = fast
			? "Treemap (sized by logical bytes · Fast scan) · double-click a folder to drill down"
			: "Treemap (sized by allocated bytes) · double-click a folder to drill down";
	}

	private int CompareRows(ExplorerRow a, ExplorerRow b)
	{
		int cmp;
		if (_sortColumn == "Name")
			cmp = StringComparer.OrdinalIgnoreCase.Compare(a.DisplayName ?? string.Empty, b.DisplayName ?? string.Empty);
		else if (_sortColumn == "Logical")
			cmp = a.Logical.CompareTo(b.Logical);
		else if (_sortColumn == "Share")
			cmp = a.Share.CompareTo(b.Share);
		else if (_sortColumn == "Files")
			cmp = a.Files.CompareTo(b.Files);
		else if (_sortColumn == "Modified")
			cmp = a.LastWriteTicks.CompareTo(b.LastWriteTicks);
		else if (_sortColumn == "Classification")
			cmp = StringComparer.OrdinalIgnoreCase.Compare(a.ClassificationLabel ?? string.Empty, b.ClassificationLabel ?? string.Empty);
		else
			cmp = a.Allocated.CompareTo(b.Allocated);

		if (cmp == 0)
			cmp = a.Logical.CompareTo(b.Logical);
		if (cmp == 0)
			cmp = StringComparer.OrdinalIgnoreCase.Compare(a.DisplayName ?? string.Empty, b.DisplayName ?? string.Empty);

		return _sortDescending ? -cmp : cmp;
	}

	private void OnListSelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		ExplorerRow row = _listView.SelectedItem as ExplorerRow;
		_selectedRow = row;
		if (row == null)
		{
			_treemap.SelectedPath = null;
			return;
		}
		_treemap.SelectedPath = row.FullPath;
		ShowDetailsDrawer(row);
	}

	private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
	{
		ExplorerRow row = _listView.SelectedItem as ExplorerRow;
		if (row != null && row.IsDirectory && !row.IsDirect && !string.IsNullOrEmpty(row.FullPath))
			AnalyzePath(row.FullPath);
	}

	private void OnListKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Enter)
		{
			ExplorerRow row = _listView.SelectedItem as ExplorerRow;
			if (row != null && row.IsDirectory && !row.IsDirect && !string.IsNullOrEmpty(row.FullPath))
			{
				AnalyzePath(row.FullPath);
				e.Handled = true;
			}
		}
	}

	private void OnTreemapItemSelected(TreemapItem item)
	{
		if (item == null)
			return;
		for (int i = 0; i < _currentRows.Count; i++)
		{
			if (string.Equals(_currentRows[i].FullPath, item.FullPath, StringComparison.OrdinalIgnoreCase))
			{
				_listView.SelectedIndex = i;
				_listView.ScrollIntoView(_currentRows[i]);
				break;
			}
		}
	}

	private void OnTreemapItemActivated(TreemapItem item)
	{
		if (item != null && item.IsDirectory && !item.IsDirect && !string.IsNullOrEmpty(item.FullPath))
			AnalyzePath(item.FullPath);
	}

	private void ShowDetailsDrawer(ExplorerRow row)
	{
		if (row == null)
		{
			_drawerHost.Visibility = Visibility.Collapsed;
			return;
		}

		StackPanel body = new StackPanel();

		// Title block with icon badge
		StackPanel head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
		Border badge = CreateSmallBadge(row.BadgeIcon, row.BadgeBrushKey, 36);
		badge.Margin = new Thickness(0, 0, 12, 0);
		head.Children.Add(badge);

		StackPanel headText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		TextBlock nameTb = UiKit.MakeText(row.DisplayName ?? string.Empty, 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		nameTb.TextWrapping = TextWrapping.Wrap;
		headText.Children.Add(nameTb);
		string kindText = row.IsDirect ? "Direct files" : (row.IsDirectory ? "Folder" : (row.IsFile ? "File" : "Extension group"));
		headText.Children.Add(UiKit.MakeText(kindText, 12, FontWeights.Normal, "TextMutedBrush", false));
		head.Children.Add(headText);
		body.Children.Add(head);

		// Full path box
		Border pathBox = new Border();
		pathBox.CornerRadius = DesignTokens.RadiusTooltip;
		pathBox.Padding = new Thickness(10, 8, 10, 8);
		pathBox.Margin = new Thickness(0, 0, 0, 14);
		pathBox.BorderThickness = new Thickness(1);
		pathBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		pathBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		TextBlock pathTb = UiKit.MakeText(row.FullPath ?? string.Empty, 11.5, FontWeights.Normal, "TextPrimaryBrush", true);
		pathTb.TextWrapping = TextWrapping.Wrap;
		pathBox.Child = pathTb;
		body.Children.Add(pathBox);

		// Metrics rows
		AddDetailRow(body, "Logical size", row.LogicalText, true);
		AddDetailRow(body, "Allocated size", _analysis != null && _analysis.FastMode ? "Skipped (Fast scan)" : Analysis.Format(row.Allocated), true);
		AddDetailRow(body, "Share of total", row.ShareText, true);
		AddDetailRow(body, "Files counted", row.FilesText, true);
		if (row.Shared > 0)
			AddDetailRow(body, "Hard-link shared files", row.Shared.ToString("N0", CultureInfo.InvariantCulture), true);
		if (row.Unknown > 0)
			AddDetailRow(body, "Unknown allocation count", row.Unknown.ToString("N0", CultureInfo.InvariantCulture), true);
		if (row.CompressedFiles > 0)
			AddDetailRow(body, "Compressed files", row.CompressedFiles.ToString("N0", CultureInfo.InvariantCulture), true);
		if (row.SparseFiles > 0)
			AddDetailRow(body, "Sparse files", row.SparseFiles.ToString("N0", CultureInfo.InvariantCulture), true);
		if (row.LastWriteTicks > 0)
			AddDetailRow(body, "Last modified", row.ModifiedText, true);

		if (row.CloudPlaceholders > 0)
		{
			Border cloudNote = new Border();
			cloudNote.CornerRadius = DesignTokens.RadiusTooltip;
			cloudNote.Padding = new Thickness(10, 8, 10, 8);
			cloudNote.Margin = new Thickness(0, 8, 0, 8);
			cloudNote.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
			TextBlock ct = UiKit.MakeText(
				row.CloudPlaceholders.ToString("N0", CultureInfo.InvariantCulture) + " cloud placeholder file(s) detected. Storage Watch never opens them, so nothing is hydrated or downloaded.",
				11.5,
				FontWeights.Normal,
				"WarningFgBrush",
				false);
			ct.TextWrapping = TextWrapping.Wrap;
			cloudNote.Child = ct;
			body.Children.Add(cloudNote);
		}

		// DevIntel classification
		ArtifactInfo info = row.Artifact;
		if (info == null && (row.IsDirectory || row.IsFile) && !string.IsNullOrEmpty(row.FullPath))
		{
			info = DevIntel.Classify(row.FullPath, row.DisplayName, AppServices.SafeParent(row.FullPath));
		}
		if (info != null && info.Classification != ArtifactClass.Unknown)
		{
			Border sep = new Border { Height = 1, Margin = new Thickness(0, 12, 0, 12) };
			sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
			body.Children.Add(sep);

			TextBlock devHdr = UiKit.MakeText("Developer Intelligence", 12.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
			devHdr.Margin = new Thickness(0, 0, 0, 6);
			body.Children.Add(devHdr);

			Border clsBadge = UiKit.MakeStatusBadge(DevIntel.FormatClass(info.Classification), GetArtifactTone(info.Classification));
			clsBadge.Margin = new Thickness(0, 0, 0, 8);
			body.Children.Add(clsBadge);

			AddDetailRow(body, "Ecosystem", info.Ecosystem, false);
			AddDetailRow(body, "Created by", info.GeneratedBy, false);

			TextBlock why = UiKit.MakeText(info.WhyExists ?? string.Empty, 12, FontWeights.Normal, "TextSecondaryBrush", false);
			why.TextWrapping = TextWrapping.Wrap;
			why.Margin = new Thickness(0, 6, 0, 8);
			body.Children.Add(why);

			if (!string.IsNullOrEmpty(info.RemovalImpact))
			{
				TextBlock imp = UiKit.MakeText("Impact: " + info.RemovalImpact, 11.5, FontWeights.Normal, "TextMutedBrush", false);
				imp.TextWrapping = TextWrapping.Wrap;
				imp.Margin = new Thickness(0, 0, 0, 8);
				body.Children.Add(imp);
			}
		}

		// Actions (strictly read-only)
		StackPanel actions = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };

		bool canOpenPath = (row.IsDirectory || row.IsFile || row.IsDirect) && !string.IsNullOrEmpty(row.FullPath);
		if (canOpenPath)
		{
			Button copyBtn = UiKit.MakeSecondaryButton("Copy path", "copy", delegate { AppServices.CopyToClipboard(row.FullPath); });
			copyBtn.Margin = new Thickness(0, 0, 0, 8);
			copyBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
			actions.Children.Add(copyBtn);

			Button revealBtn = UiKit.MakeSecondaryButton("Reveal in Explorer", "external-link", delegate
			{
				if (!GuardSampleMode("open File Explorer"))
					return;
				AppServices.RevealInExplorer(row.FullPath);
			});
			revealBtn.Margin = new Thickness(0, 0, 0, 8);
			revealBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
			actions.Children.Add(revealBtn);
		}

		if (row.IsDirectory && !row.IsDirect && !string.IsNullOrEmpty(row.FullPath))
		{
			Button analyzeBtn = UiKit.MakePrimaryButton("Analyze folder", "folder-open", delegate { AnalyzePath(row.FullPath); });
			analyzeBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
			actions.Children.Add(analyzeBtn);
		}

		body.Children.Add(actions);

		_drawerHost.Content = UiKit.MakeDetailsDrawer("Item details", body, delegate
		{
			_drawerHost.Visibility = Visibility.Collapsed;
			_selectedRow = null;
			_listView.SelectedIndex = -1;
			_treemap.SelectedPath = null;
		});
		_drawerHost.Visibility = Visibility.Visible;
	}

	private static void AddDetailRow(StackPanel parent, string label, string value, bool mono)
	{
		if (string.IsNullOrEmpty(value))
			return;
		Grid g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock l = UiKit.MakeText(label, 12, FontWeights.Normal, "TextMutedBrush", false);
		SetColumn(l, 0);
		g.Children.Add(l);

		TextBlock v = UiKit.MakeText(value, 12, FontWeights.Medium, "TextPrimaryBrush", mono);
		v.Margin = new Thickness(12, 0, 0, 0);
		v.HorizontalAlignment = HorizontalAlignment.Right;
		SetColumn(v, 1);
		g.Children.Add(v);

		parent.Children.Add(g);
	}

	private void OnExportCsvClicked(object sender, RoutedEventArgs e)
	{
		if (_analysis == null || _currentRows == null || _currentRows.Count == 0)
			return;

		bool isSample = IsSampleActive();
		string[] headers = isSample
			? new string[]
			{
				"DataSource (SAMPLE DATA)",
				"Mode",
				"Name",
				"FullPath",
				"Files",
				"LogicalBytes",
				"AllocatedBytes",
				"SharePercent",
				"SharedHardLinks",
				"UnknownAllocation",
				"CloudPlaceholders",
				"LastModified"
			}
			: new string[]
			{
				"Mode",
				"Name",
				"FullPath",
				"Files",
				"LogicalBytes",
				"AllocatedBytes",
				"SharePercent",
				"SharedHardLinks",
				"UnknownAllocation",
				"CloudPlaceholders",
				"LastModified"
			};

		string modeName = _modeBar.SelectedOption;
		List<string[]> csvRows = new List<string[]>();
		for (int i = 0; i < _currentRows.Count; i++)
		{
			ExplorerRow r = _currentRows[i];
			if (isSample)
			{
				csvRows.Add(new string[]
				{
					"SAMPLE DATA",
					modeName,
					r.DisplayName ?? string.Empty,
					r.FullPath ?? string.Empty,
					r.Files.ToString(CultureInfo.InvariantCulture),
					r.Logical.ToString(CultureInfo.InvariantCulture),
					_analysis.FastMode ? string.Empty : r.Allocated.ToString(CultureInfo.InvariantCulture),
					(r.Share * 100.0).ToString("F2", CultureInfo.InvariantCulture),
					r.Shared.ToString(CultureInfo.InvariantCulture),
					r.Unknown.ToString(CultureInfo.InvariantCulture),
					r.CloudPlaceholders.ToString(CultureInfo.InvariantCulture),
					r.ModifiedText ?? string.Empty
				});
			}
			else
			{
				csvRows.Add(new string[]
				{
					modeName,
					r.DisplayName ?? string.Empty,
					r.FullPath ?? string.Empty,
					r.Files.ToString(CultureInfo.InvariantCulture),
					r.Logical.ToString(CultureInfo.InvariantCulture),
					_analysis.FastMode ? string.Empty : r.Allocated.ToString(CultureInfo.InvariantCulture),
					(r.Share * 100.0).ToString("F2", CultureInfo.InvariantCulture),
					r.Shared.ToString(CultureInfo.InvariantCulture),
					r.Unknown.ToString(CultureInfo.InvariantCulture),
					r.CloudPlaceholders.ToString(CultureInfo.InvariantCulture),
					r.ModifiedText ?? string.Empty
				});
			}
		}

		Window owner = Window.GetWindow(this);
		AppServices.SaveCsvWithDialog(owner, isSample ? "storage-explorer-sample-data.csv" : "storage-explorer.csv", headers, csvRows);
	}

	private void ShowEmptyState(string icon, string title, string description, string actionLabel, RoutedEventHandler onAction)
	{
		_stateOverlay.Content = UiKit.MakeEmptyState(icon, title, description, actionLabel, onAction);
		Border card = _stateOverlay.Tag as Border;
		if (card != null)
			card.Visibility = Visibility.Visible;
	}

	private void ShowErrorState(string title, string description)
	{
		_stateOverlay.Content = UiKit.MakeErrorState(title, description, "Retry", OnRescanClicked);
		Border card = _stateOverlay.Tag as Border;
		if (card != null)
			card.Visibility = Visibility.Visible;
	}

	private void HideStateOverlay()
	{
		Border card = _stateOverlay.Tag as Border;
		if (card != null)
			card.Visibility = Visibility.Collapsed;
	}

	private static Border CreateSmallBadge(string iconName, string brushKey, double size)
	{
		Border badge = new Border();
		badge.Width = size;
		badge.Height = size;
		badge.CornerRadius = new CornerRadius(Math.Round(size * 0.28));
		badge.SetResourceReference(Border.BackgroundProperty, string.IsNullOrEmpty(brushKey) ? "FolderBlueBrush" : brushKey);
		bool isNeutral = string.Equals(brushKey, "SurfaceSecondaryBrush", StringComparison.Ordinal);
		string fgKey = isNeutral ? "TextSecondaryBrush" : "BrandCardInkBrush";
		FrameworkElement ic = IconLibrary.CreateIconElement(string.IsNullOrEmpty(iconName) ? "folder" : iconName, Math.Round(size * 0.52), fgKey, 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		badge.Child = ic;
		return badge;
	}

	private static void ApplyClassificationBrushes(ExplorerRow row, string tone)
	{
		if (tone == "sage")
		{
			row.ClassificationBgBrush = DesignTokens.GetBrush("BrandSoftSageBrush");
			row.ClassificationFgBrush = DesignTokens.GetBrush("BrandCardInkBrush");
		}
		else if (tone == "yellow")
		{
			row.ClassificationBgBrush = DesignTokens.GetBrush("BrandButterYellowBrush");
			row.ClassificationFgBrush = DesignTokens.GetBrush("BrandCardInkBrush");
		}
		else if (tone == "blue")
		{
			row.ClassificationBgBrush = DesignTokens.GetBrush("BrandPowderBlueBrush");
			row.ClassificationFgBrush = DesignTokens.GetBrush("BrandCardInkBrush");
		}
		else if (tone == "lavender")
		{
			row.ClassificationBgBrush = DesignTokens.GetBrush("BrandMistLavenderBrush");
			row.ClassificationFgBrush = DesignTokens.GetBrush("BrandCardInkBrush");
		}
		else if (tone == "warning")
		{
			row.ClassificationBgBrush = DesignTokens.GetBrush("WarningBgBrush");
			row.ClassificationFgBrush = DesignTokens.GetBrush("WarningFgBrush");
		}
		else if (tone == "critical")
		{
			row.ClassificationBgBrush = DesignTokens.GetBrush("CriticalBgBrush");
			row.ClassificationFgBrush = DesignTokens.GetBrush("CriticalFgBrush");
		}
		else
		{
			row.ClassificationBgBrush = DesignTokens.GetBrush("SurfaceSecondaryBrush");
			row.ClassificationFgBrush = DesignTokens.GetBrush("TextSecondaryBrush");
		}
	}

	private static string GetArtifactTone(ArtifactClass c)
	{
		switch (c)
		{
			case ArtifactClass.Regenerable: return "sage";
			case ArtifactClass.PossiblyRegenerable: return "yellow";
			case ArtifactClass.SharedCache: return "blue";
			case ArtifactClass.ApplicationManaged: return "lavender";
			case ArtifactClass.ReviewRequired: return "warning";
			case ArtifactClass.Protected: return "critical";
			default: return "neutral";
		}
	}

	private static Style CreateListViewItemStyle()
	{
		const string xaml =
			@"<Style TargetType=""ListViewItem"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Height"" Value=""44""/>
				<Setter Property=""MinHeight"" Value=""44""/>
				<Setter Property=""Padding"" Value=""8,0""/>
				<Setter Property=""Background"" Value=""Transparent""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextPrimaryBrush}""/>
				<Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
				<Setter Property=""VerticalContentAlignment"" Value=""Center""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""ListViewItem"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{DynamicResource BorderSubtleBrush}"" BorderThickness=""0,0,0,1"" Padding=""{TemplateBinding Padding}"">
								<GridViewRowPresenter VerticalAlignment=""Center"" SnapsToDevicePixels=""{TemplateBinding SnapsToDevicePixels}""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
								</Trigger>
								<Trigger Property=""IsSelected"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource SelectedBrush}""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>";
		return (Style)XamlReader.Parse(xaml);
	}

	private static Style CreateColumnHeaderStyle()
	{
		const string xaml =
			@"<Style TargetType=""GridViewColumnHeader"" xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Setter Property=""Background"" Value=""{DynamicResource SurfaceSecondaryBrush}""/>
				<Setter Property=""Foreground"" Value=""{DynamicResource TextSecondaryBrush}""/>
				<Setter Property=""FontFamily"" Value=""{StaticResource UiFont}""/>
				<Setter Property=""FontSize"" Value=""12""/>
				<Setter Property=""FontWeight"" Value=""SemiBold""/>
				<Setter Property=""Height"" Value=""36""/>
				<Setter Property=""Padding"" Value=""12,0""/>
				<Setter Property=""Cursor"" Value=""Hand""/>
				<Setter Property=""Template"">
					<Setter.Value>
						<ControlTemplate TargetType=""GridViewColumnHeader"">
							<Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{DynamicResource BorderSubtleBrush}"" BorderThickness=""0,0,0,1"" Padding=""{TemplateBinding Padding}"">
								<ContentPresenter VerticalAlignment=""Center"" HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""/>
							</Border>
							<ControlTemplate.Triggers>
								<Trigger Property=""IsMouseOver"" Value=""True"">
									<Setter TargetName=""bd"" Property=""Background"" Value=""{DynamicResource HoverBrush}""/>
								</Trigger>
							</ControlTemplate.Triggers>
						</ControlTemplate>
					</Setter.Value>
				</Setter>
			</Style>";
		return (Style)XamlReader.Parse(xaml);
	}

	private static DataTemplate CreateNameCellTemplate()
	{
		const string xaml =
			@"<DataTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"" Margin=""4,0"">
					<Border Width=""26"" Height=""26"" CornerRadius=""7"" Background=""{Binding BadgeBrush}"" Margin=""0,0,10,0"" VerticalAlignment=""Center"">
						<Viewbox Width=""14"" Height=""14"" Stretch=""Uniform"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"">
							<Canvas Width=""24"" Height=""24"">
								<Path Data=""{Binding BadgeGeometry}"" Stroke=""{Binding BadgeInkBrush}"" StrokeThickness=""1.9"" StrokeStartLineCap=""Round"" StrokeEndLineCap=""Round"" StrokeLineJoin=""Round"" Fill=""Transparent""/>
							</Canvas>
						</Viewbox>
					</Border>
					<TextBlock Text=""{Binding DisplayName}"" FontFamily=""{StaticResource UiFont}"" FontSize=""13"" FontWeight=""Medium"" Foreground=""{DynamicResource TextPrimaryBrush}"" TextTrimming=""CharacterEllipsis"" VerticalAlignment=""Center""/>
				</StackPanel>
			</DataTemplate>";
		return (DataTemplate)XamlReader.Parse(xaml);
	}

	private static DataTemplate CreateRightMonoTemplate(string propertyName)
	{
		string xaml =
			@"<DataTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<TextBlock Text=""{Binding " + propertyName + @"}"" FontFamily=""{StaticResource MonoFont}"" FontSize=""12"" Foreground=""{DynamicResource TextSecondaryBrush}"" HorizontalAlignment=""Right"" TextAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,4,0"" Typography.NumeralAlignment=""Tabular""/>
			</DataTemplate>";
		return (DataTemplate)XamlReader.Parse(xaml);
	}

	private static DataTemplate CreateShareCellTemplate()
	{
		const string xaml =
			@"<DataTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<StackPanel Orientation=""Horizontal"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,4,0"">
					<Border Width=""68"" Height=""6"" CornerRadius=""3"" Background=""{DynamicResource BarTrackBrush}"" VerticalAlignment=""Center"" Margin=""0,0,8,0"" ClipToBounds=""True"">
						<Border Width=""{Binding ShareBarWidth}"" Height=""6"" CornerRadius=""3"" Background=""{DynamicResource BrandPowderBlueBrush}"" HorizontalAlignment=""Left""/>
					</Border>
					<TextBlock Text=""{Binding ShareText}"" Width=""46"" FontFamily=""{StaticResource MonoFont}"" FontSize=""11.5"" Foreground=""{DynamicResource TextSecondaryBrush}"" TextAlignment=""Right"" VerticalAlignment=""Center"" Typography.NumeralAlignment=""Tabular""/>
				</StackPanel>
			</DataTemplate>";
		return (DataTemplate)XamlReader.Parse(xaml);
	}

	private static DataTemplate CreateBadgeTemplate()
	{
		const string xaml =
			@"<DataTemplate xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
				<Border CornerRadius=""6"" Padding=""8,3"" Background=""{Binding ClassificationBgBrush}"" VerticalAlignment=""Center"" HorizontalAlignment=""Left"">
					<TextBlock Text=""{Binding ClassificationLabel}"" FontFamily=""{StaticResource UiFont}"" FontSize=""11"" FontWeight=""Medium"" Foreground=""{Binding ClassificationFgBrush}""/>
				</Border>
			</DataTemplate>";
		return (DataTemplate)XamlReader.Parse(xaml);
	}
}
