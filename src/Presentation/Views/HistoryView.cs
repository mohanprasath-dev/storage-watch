using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Snapshot timeline and folder-change comparison view comparing previous.tsv / archived snapshots
// against the current folders.tsv report. Never claims "Removed from report" means deleted.
internal sealed class HistoryView : Grid
{
	private const int MaxVisibleChanges = 250;

	private readonly Button _exportBtn;
	private readonly TextBlock _snapshotCountText;
	private readonly StackPanel _snapshotListHost;
	private readonly ContentControl _snapshotEmptyHost;

	private readonly TextBlock _comparisonTitle;
	private readonly TextBlock _comparisonSubtitle;
	private readonly SegmentedControl _statusFilter;
	private readonly TextBox _searchBox;
	private readonly TextBlock _searchPlaceholder;
	private readonly Grid _diffHeaderRow;
	private readonly Border _diffHeaderRule;
	private readonly StackPanel _diffRowsHost;
	private readonly ContentControl _diffEmptyHost;
	private readonly TextBlock _diffFooterNote;
	private readonly TextBlock _retentionInfoText;

	private Settings _settings;
	private ReportDataset _currentReport;
	private List<SnapshotEntryView> _snapshots = new List<SnapshotEntryView>();
	private List<History.FolderChange> _allChanges = new List<History.FolderChange>();
	private List<History.FolderChange> _filteredChanges = new List<History.FolderChange>();
	private string _selectedSnapshotPath = string.Empty;
	private bool _syntheticMode;

	internal event Action<string> AnalyzeFolderRequested;
	internal event Action<string, string> ToastRequested;

	private sealed class SnapshotEntryView
	{
		internal History.SnapshotInfo Info;
		internal string Label;
		internal int SkippedCount;
		internal bool IsPreviousBaseline;
	}

	internal HistoryView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		// Header
		StackPanel headerActions = new StackPanel();
		headerActions.Orientation = Orientation.Horizontal;
		headerActions.VerticalAlignment = VerticalAlignment.Center;

		_exportBtn = UiKit.MakeSecondaryButton("Export CSV", "download", OnExportCsvClicked);
		_exportBtn.Margin = new Thickness(0, 0, 10, 0);
		headerActions.Children.Add(_exportBtn);

		Button openFolderBtn = UiKit.MakeSecondaryButton("Open reports folder", "folder-open", delegate
		{
			if (_syntheticMode || AppExecutionContext.IsSampleMode)
			{
				string reason;
				if (AppExecutionContext.IsSampleMode)
					AppExecutionContext.GuardProductionOperation("open reports folder", out reason);
				else
					reason = "Reports folder is disabled while viewing synthetic preview data.";
				Action<string, string> th = ToastRequested;
				if (th != null)
					th(reason, "info");
				return;
			}
			AppServices.OpenDataFolder();
		});
		headerActions.Children.Add(openFolderBtn);

		Grid header = UiKit.MakePageHeader(
			"History",
			"Recorded snapshots and storage changes over time",
			headerActions);
		SetRow(header, 0);
		Children.Add(header);

		// Two-column workspace panel
		Border workspace = new Border();
		workspace.CornerRadius = DesignTokens.RadiusPanel;
		workspace.BorderThickness = new Thickness(1);
		workspace.SnapsToDevicePixels = true;
		workspace.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		workspace.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid split = new Grid();
		split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
		split.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		// Left column: Snapshot timeline
		Grid leftCol = new Grid();
		leftCol.Margin = new Thickness(16, 18, 16, 16);
		leftCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		leftCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		Grid leftHeader = new Grid();
		leftHeader.Margin = new Thickness(4, 0, 4, 12);
		leftHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		leftHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock snapTitle = UiKit.MakeText("Snapshots", 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		SetColumn(snapTitle, 0);
		leftHeader.Children.Add(snapTitle);

		_snapshotCountText = UiKit.MakeText("0 saved", 12, FontWeights.Normal, "TextMutedBrush", false);
		_snapshotCountText.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_snapshotCountText, 1);
		leftHeader.Children.Add(_snapshotCountText);

		SetRow(leftHeader, 0);
		leftCol.Children.Add(leftHeader);

		Grid snapBody = new Grid();
		ScrollViewer snapScroll = new ScrollViewer();
		snapScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		snapScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		_snapshotListHost = new StackPanel();
		snapScroll.Content = _snapshotListHost;
		snapBody.Children.Add(snapScroll);

		_snapshotEmptyHost = new ContentControl();
		_snapshotEmptyHost.Visibility = Visibility.Collapsed;
		snapBody.Children.Add(_snapshotEmptyHost);

		SetRow(snapBody, 1);
		leftCol.Children.Add(snapBody);

		SetColumn(leftCol, 0);
		split.Children.Add(leftCol);

		// Vertical divider
		Border divider = new Border();
		divider.Width = 1;
		divider.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		SetColumn(divider, 1);
		split.Children.Add(divider);

		// Right column: Comparison table
		Grid rightCol = new Grid();
		rightCol.Margin = new Thickness(20, 18, 20, 14);
		rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		rightCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		// Comparison header
		StackPanel compHead = new StackPanel();
		compHead.Margin = new Thickness(0, 0, 0, 12);
		_comparisonTitle = UiKit.MakeText("Snapshot comparison", 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		compHead.Children.Add(_comparisonTitle);
		_comparisonSubtitle = UiKit.MakeText("Select a snapshot on the left to compare against your current scan.", 12, FontWeights.Normal, "TextMutedBrush", false);
		_comparisonSubtitle.Margin = new Thickness(0, 2, 0, 0);
		compHead.Children.Add(_comparisonSubtitle);
		SetRow(compHead, 0);
		rightCol.Children.Add(compHead);

		// Filter pills + search box (wraps cleanly on narrower viewports)
		WrapPanel filterBar = new WrapPanel();
		filterBar.Margin = new Thickness(0, 0, 0, 12);
		filterBar.VerticalAlignment = VerticalAlignment.Center;

		_statusFilter = new SegmentedControl("All", "Grown", "Shrunk", "New", "Removed");
		_statusFilter.Margin = new Thickness(0, 0, 12, 8);
		_statusFilter.SelectionChanged += delegate { ApplyFiltersAndRender(); };
		AutomationProperties.SetName(_statusFilter, "Filter folder changes by status");
		filterBar.Children.Add(_statusFilter);

		Grid searchHost = new Grid();
		searchHost.Width = 220;
		searchHost.Margin = new Thickness(0, 0, 0, 8);
		searchHost.VerticalAlignment = VerticalAlignment.Center;
		_searchBox = new TextBox();
		Style tbStyle = UiKit.FindStyle("SwTextBox");
		if (tbStyle != null) _searchBox.Style = tbStyle;
		_searchBox.Height = 36;
		_searchBox.Padding = new Thickness(32, 6, 10, 6);
		AutomationProperties.SetName(_searchBox, "Search snapshot comparison paths");
		_searchBox.TextChanged += OnSearchTextChanged;
		searchHost.Children.Add(_searchBox);

		FrameworkElement searchIcon = IconLibrary.CreateIconElement("search", 15, "TextMutedBrush", 1.8);
		searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
		searchIcon.VerticalAlignment = VerticalAlignment.Center;
		searchIcon.Margin = new Thickness(11, 0, 0, 0);
		searchIcon.IsHitTestVisible = false;
		searchHost.Children.Add(searchIcon);

		_searchPlaceholder = UiKit.MakeText("Filter paths...", 13, FontWeights.Normal, "TextMutedBrush", false);
		_searchPlaceholder.HorizontalAlignment = HorizontalAlignment.Left;
		_searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
		_searchPlaceholder.Margin = new Thickness(34, 0, 0, 0);
		_searchPlaceholder.IsHitTestVisible = false;
		searchHost.Children.Add(_searchPlaceholder);

		filterBar.Children.Add(searchHost);

		SetRow(filterBar, 1);
		rightCol.Children.Add(filterBar);

		// Explicit informational note distinguishing "Removed from report" from confirmed deletion
		Border noteBanner = new Border();
		noteBanner.CornerRadius = new CornerRadius(10);
		noteBanner.Padding = new Thickness(12, 8, 12, 8);
		noteBanner.Margin = new Thickness(0, 0, 0, 12);
		noteBanner.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		noteBanner.BorderThickness = new Thickness(1);
		noteBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid noteGrid = new Grid();
		noteGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		noteGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		FrameworkElement infoIc = IconLibrary.CreateIconElement("info", 14, "TextMutedBrush", 1.8);
		infoIc.VerticalAlignment = VerticalAlignment.Center;
		infoIc.Margin = new Thickness(0, 0, 8, 0);
		SetColumn(infoIc, 0);
		noteGrid.Children.Add(infoIc);

		TextBlock noteText = UiKit.MakeText(
			"\"Removed from report\" means a path was absent from the newer scan report. It does not confirm deletion — the folder may have been moved, excluded, or skipped due to permissions.",
			11.5, FontWeights.Normal, "TextSecondaryBrush", false);
		noteText.TextWrapping = TextWrapping.Wrap;
		SetColumn(noteText, 1);
		noteGrid.Children.Add(noteText);
		noteBanner.Child = noteGrid;

		SetRow(noteBanner, 2);
		rightCol.Children.Add(noteBanner);

		// Table column header
		_diffHeaderRow = BuildDiffHeaderRow();
		SetRow(_diffHeaderRow, 3);
		rightCol.Children.Add(_diffHeaderRow);

		_diffHeaderRule = new Border();
		_diffHeaderRule.Height = 1;
		_diffHeaderRule.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		SetRow(_diffHeaderRule, 4);
		rightCol.Children.Add(_diffHeaderRule);

		// Diff rows body
		Grid diffBody = new Grid();
		ScrollViewer diffScroll = new ScrollViewer();
		diffScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		diffScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		_diffRowsHost = new StackPanel();
		diffScroll.Content = _diffRowsHost;
		diffBody.Children.Add(diffScroll);

		_diffEmptyHost = new ContentControl();
		_diffEmptyHost.Visibility = Visibility.Collapsed;
		diffBody.Children.Add(_diffEmptyHost);

		SetRow(diffBody, 5);
		rightCol.Children.Add(diffBody);

		_diffFooterNote = UiKit.MakeText(string.Empty, 11.5, FontWeights.Normal, "TextMutedBrush", false);
		_diffFooterNote.Margin = new Thickness(4, 10, 4, 0);
		_diffFooterNote.Visibility = Visibility.Collapsed;
		SetRow(_diffFooterNote, 6);
		rightCol.Children.Add(_diffFooterNote);

		SetColumn(rightCol, 2);
		split.Children.Add(rightCol);

		workspace.Child = split;
		SetRow(workspace, 1);
		Children.Add(workspace);

		// Bottom retention info bar
		Border retentionBar = new Border();
		retentionBar.CornerRadius = new CornerRadius(12);
		retentionBar.Padding = new Thickness(16, 10, 16, 10);
		retentionBar.Margin = new Thickness(0, 14, 0, 0);
		retentionBar.BorderThickness = new Thickness(1);
		retentionBar.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		retentionBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid retGrid = new Grid();
		retGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		retGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		FrameworkElement clockIc = IconLibrary.CreateIconElement("clock", 15, "TextMutedBrush", 1.8);
		clockIc.VerticalAlignment = VerticalAlignment.Center;
		clockIc.Margin = new Thickness(0, 0, 8, 0);
		SetColumn(clockIc, 0);
		retGrid.Children.Add(clockIc);

		_retentionInfoText = UiKit.MakeText(string.Empty, 12, FontWeights.Normal, "TextSecondaryBrush", false);
		_retentionInfoText.TextWrapping = TextWrapping.Wrap;
		_retentionInfoText.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_retentionInfoText, 1);
		retGrid.Children.Add(_retentionInfoText);
		retentionBar.Child = retGrid;

		SetRow(retentionBar, 2);
		Children.Add(retentionBar);

		UpdateRetentionText();
	}

	internal void UpdateData(Settings settings, ReportDataset currentReport)
	{
		_syntheticMode = false;
		_settings = settings;
		_currentReport = currentReport;
		UpdateRetentionText();

		RebuildSnapshotList();
		RenderSnapshotTimeline();

		if (_snapshots.Count > 0)
		{
			bool stillValid = !string.IsNullOrEmpty(_selectedSnapshotPath) &&
				_snapshots.Any(s => string.Equals(s.Info.Path, _selectedSnapshotPath, StringComparison.OrdinalIgnoreCase));
			if (!stillValid)
				_selectedSnapshotPath = _snapshots[0].Info.Path;
			LoadSelectedSnapshotComparison();
		}
		else
		{
			_selectedSnapshotPath = string.Empty;
			_allChanges = new List<History.FolderChange>();
			_comparisonTitle.Text = "Snapshot comparison";
			_comparisonSubtitle.Text = "Run at least 2 scans to compare folder changes over time.";
			ApplyFiltersAndRender();
		}
	}

	internal void FocusSearch()
	{
		_searchBox.Focus();
		_searchBox.SelectAll();
	}

	// Allows privacy-safe visual QA rendering without reading or writing real user data.
	internal void LoadSyntheticData(IList<History.SnapshotInfo> snapshots, IList<History.FolderChange> changes, Settings settings)
	{
		_syntheticMode = true;
		_settings = settings;
		UpdateRetentionText();

		_snapshots = new List<SnapshotEntryView>();
		if (snapshots != null)
		{
			for (int i = 0; i < snapshots.Count; i++)
			{
				History.SnapshotInfo info = snapshots[i];
				if (info == null) continue;
				_snapshots.Add(new SnapshotEntryView
				{
					Info = info,
					Label = i == 0 ? "Previous scan baseline" : "Snapshot " + (snapshots.Count - i).ToString(CultureInfo.InvariantCulture),
					SkippedCount = 0,
					IsPreviousBaseline = (i == 0)
				});
			}
		}

		_selectedSnapshotPath = _snapshots.Count > 0 ? _snapshots[0].Info.Path : string.Empty;
		_allChanges = changes != null ? new List<History.FolderChange>(changes) : new List<History.FolderChange>();
		_comparisonTitle.Text = _snapshots.Count > 0
			? "Comparing against " + _snapshots[0].Label + " (preview)"
			: "Snapshot comparison";
		_comparisonSubtitle.Text = _snapshots.Count > 0
			? _snapshots[0].Info.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture) + " · Synthetic QA preview data"
			: "No preview snapshots loaded.";

		RenderSnapshotTimeline();
		ApplyFiltersAndRender();
	}

	private void RebuildSnapshotList()
	{
		_snapshots = new List<SnapshotEntryView>();

		if (File.Exists(AppServices.PreviousTsvPath))
		{
			int entries;
			int skipped;
			long totalBytes;
			InspectSnapshotFile(AppServices.PreviousTsvPath, out totalBytes, out entries, out skipped);

			DateTime ts;
			try { ts = File.GetLastWriteTime(AppServices.PreviousTsvPath); }
			catch { ts = DateTime.MinValue; }

			_snapshots.Add(new SnapshotEntryView
			{
				Info = new History.SnapshotInfo
				{
					Path = AppServices.PreviousTsvPath,
					Timestamp = ts,
					TotalBytes = totalBytes,
					EntryCount = entries
				},
				Label = "Previous scan baseline",
				SkippedCount = skipped,
				IsPreviousBaseline = true
			});
		}

		List<History.SnapshotInfo> archived = History.ListSnapshots();
		for (int i = 0; i < archived.Count; i++)
		{
			History.SnapshotInfo info = archived[i];
			int ignoredEntries;
			int skipped;
			long ignoredBytes;
			InspectSnapshotFile(info.Path, out ignoredBytes, out ignoredEntries, out skipped);

			_snapshots.Add(new SnapshotEntryView
			{
				Info = info,
				Label = "Archived snapshot",
				SkippedCount = skipped,
				IsPreviousBaseline = false
			});
		}
	}

	private void RenderSnapshotTimeline()
	{
		_snapshotListHost.Children.Clear();
		_snapshotCountText.Text = _snapshots.Count == 1
			? "1 saved"
			: _snapshots.Count.ToString(CultureInfo.InvariantCulture) + " saved";

		if (_snapshots.Count == 0)
		{
			_snapshotEmptyHost.Visibility = Visibility.Visible;
			_snapshotEmptyHost.Content = UiKit.MakeEmptyState(
				"history",
				"No snapshots yet",
				"Archived snapshots appear here after you complete scans.",
				null,
				null);
			return;
		}

		_snapshotEmptyHost.Visibility = Visibility.Collapsed;

		for (int i = 0; i < _snapshots.Count; i++)
		{
			SnapshotEntryView entry = _snapshots[i];
			bool isSelected = string.Equals(entry.Info.Path, _selectedSnapshotPath, StringComparison.OrdinalIgnoreCase);

			Border card = new Border();
			card.CornerRadius = new CornerRadius(12);
			card.Padding = new Thickness(12, 11, 12, 11);
			card.Margin = new Thickness(0, 0, 0, 8);
			card.BorderThickness = new Thickness(1);
			card.Cursor = Cursors.Hand;
			card.SnapsToDevicePixels = true;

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

			string capturedPath = entry.Info.Path;
			card.MouseEnter += delegate
			{
				if (!string.Equals(capturedPath, _selectedSnapshotPath, StringComparison.OrdinalIgnoreCase))
					card.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
			};
			card.MouseLeave += delegate
			{
				if (!string.Equals(capturedPath, _selectedSnapshotPath, StringComparison.OrdinalIgnoreCase))
					card.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			};
			card.MouseLeftButtonUp += delegate
			{
				if (!string.Equals(capturedPath, _selectedSnapshotPath, StringComparison.OrdinalIgnoreCase))
				{
					_selectedSnapshotPath = capturedPath;
					RenderSnapshotTimeline();
					if (!_syntheticMode)
						LoadSelectedSnapshotComparison();
				}
			};

			StackPanel sp = new StackPanel();
			Grid top = new Grid();
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			string tsText = entry.Info.Timestamp > DateTime.MinValue
				? entry.Info.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture)
				: "Unknown time";
			TextBlock tsBlock = UiKit.MakeText(tsText, 12.5, FontWeights.SemiBold, "TextPrimaryBrush", true);
			SetColumn(tsBlock, 0);
			top.Children.Add(tsBlock);

			if (entry.IsPreviousBaseline)
			{
				Border baseBadge = UiKit.MakeStatusBadge("Baseline", "info");
				SetColumn(baseBadge, 1);
				top.Children.Add(baseBadge);
			}
			sp.Children.Add(top);

			TextBlock lblBlock = UiKit.MakeText(entry.Label, 11.5, FontWeights.Normal, "TextMutedBrush", false);
			lblBlock.Margin = new Thickness(0, 2, 0, 8);
			sp.Children.Add(lblBlock);

			Grid meta = new Grid();
			meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			meta.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			TextBlock bytesText = UiKit.MakeText(Analysis.Format(entry.Info.TotalBytes), 12, FontWeights.Medium, "TextPrimaryBrush", true);
			SetColumn(bytesText, 0);
			meta.Children.Add(bytesText);

			TextBlock countText = UiKit.MakeText(entry.Info.EntryCount.ToString("N0", CultureInfo.CurrentCulture) + " folders", 11.5, FontWeights.Normal, "TextMutedBrush", true);
			SetColumn(countText, 1);
			meta.Children.Add(countText);
			sp.Children.Add(meta);

			if (entry.SkippedCount > 0)
			{
				Border skipBadge = UiKit.MakeStatusBadge(
					string.Format(CultureInfo.CurrentCulture, "Incomplete · {0:N0} skipped", entry.SkippedCount),
					"warning");
				skipBadge.Margin = new Thickness(0, 8, 0, 0);
				sp.Children.Add(skipBadge);
			}

			card.Child = sp;
			_snapshotListHost.Children.Add(card);
		}
	}

	private void LoadSelectedSnapshotComparison()
	{
		SnapshotEntryView selected = _snapshots.FirstOrDefault(s => string.Equals(s.Info.Path, _selectedSnapshotPath, StringComparison.OrdinalIgnoreCase));
		string currentPath = _currentReport != null && !string.IsNullOrEmpty(_currentReport.SourcePath)
			? _currentReport.SourcePath
			: Scan.file;

		if (selected == null || !File.Exists(currentPath))
		{
			_allChanges = new List<History.FolderChange>();
			_comparisonTitle.Text = "Snapshot comparison";
			_comparisonSubtitle.Text = !File.Exists(currentPath)
				? "No current folders.tsv report found yet. Run a scan to compare."
				: "Select a snapshot on the left to compare.";
			ApplyFiltersAndRender();
			return;
		}

		_allChanges = History.CompareSnapshots(currentPath, selected.Info.Path);
		string tsText = selected.Info.Timestamp > DateTime.MinValue
			? selected.Info.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture)
			: Path.GetFileName(selected.Info.Path);
		_comparisonTitle.Text = "Changes since " + tsText;
		_comparisonSubtitle.Text = string.Format(
			CultureInfo.CurrentCulture,
			"Comparing current report against {0} ({1:N0} folders tracked)",
			selected.Label.ToLowerInvariant(),
			_allChanges.Count);
		ApplyFiltersAndRender();
	}

	private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
	{
		_searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
		ApplyFiltersAndRender();
	}

	private void ApplyFiltersAndRender()
	{
		_diffRowsHost.Children.Clear();
		_diffFooterNote.Visibility = Visibility.Collapsed;

		string statusOpt = _statusFilter.SelectedOption;
		string search = _searchBox.Text != null ? _searchBox.Text.Trim() : string.Empty;

		IEnumerable<History.FolderChange> query = _allChanges;
		if (!string.IsNullOrEmpty(statusOpt) && !string.Equals(statusOpt, "All", StringComparison.OrdinalIgnoreCase))
		{
			query = query.Where(c => string.Equals(c.Status, statusOpt, StringComparison.OrdinalIgnoreCase));
		}
		if (search.Length > 0)
		{
			query = query.Where(c => !string.IsNullOrEmpty(c.Path) && c.Path.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		_filteredChanges = query.ToList();
		_exportBtn.IsEnabled = _filteredChanges.Count > 0;

		if (_filteredChanges.Count == 0)
		{
			_diffHeaderRow.Visibility = Visibility.Collapsed;
			_diffHeaderRule.Visibility = Visibility.Collapsed;
			_diffRowsHost.Visibility = Visibility.Collapsed;
			_diffEmptyHost.Visibility = Visibility.Visible;
			_diffEmptyHost.Content = UiKit.MakeEmptyState(
				"history",
				_snapshots.Count == 0 ? "No comparison available yet" : "No matching folder changes",
				_snapshots.Count == 0
					? "Once you have a previous scan or archived snapshot, folder differences will appear here."
					: "Try switching status filters or clearing the path search box.",
				null,
				null);
			return;
		}

		_diffHeaderRow.Visibility = Visibility.Visible;
		_diffHeaderRule.Visibility = Visibility.Visible;
		_diffRowsHost.Visibility = Visibility.Visible;
		_diffEmptyHost.Visibility = Visibility.Collapsed;

		int limit = Math.Min(_filteredChanges.Count, MaxVisibleChanges);
		for (int i = 0; i < limit; i++)
		{
			_diffRowsHost.Children.Add(BuildDiffRow(_filteredChanges[i], i == limit - 1));
		}

		if (_filteredChanges.Count > MaxVisibleChanges)
		{
			_diffFooterNote.Text = string.Format(
				CultureInfo.CurrentCulture,
				"Showing top {0:N0} of {1:N0} matching entries sorted by largest change. Export CSV to view the full list.",
				MaxVisibleChanges,
				_filteredChanges.Count);
			_diffFooterNote.Visibility = Visibility.Visible;
		}
	}

	private Grid BuildDiffHeaderRow()
	{
		Grid h = new Grid();
		h.Margin = new Thickness(8, 0, 8, 6);
		AddDiffColumns(h);

		TextBlock cStatus = UiKit.MakeText("STATUS", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		SetColumn(cStatus, 0);
		h.Children.Add(cStatus);

		TextBlock cPath = UiKit.MakeText("PATH", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		SetColumn(cPath, 1);
		h.Children.Add(cPath);

		TextBlock cCurr = UiKit.MakeText("CURRENT", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		cCurr.TextAlignment = TextAlignment.Right;
		SetColumn(cCurr, 2);
		h.Children.Add(cCurr);

		TextBlock cPrev = UiKit.MakeText("PREVIOUS", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		cPrev.TextAlignment = TextAlignment.Right;
		SetColumn(cPrev, 3);
		h.Children.Add(cPrev);

		TextBlock cDelta = UiKit.MakeText("CHANGE", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		cDelta.TextAlignment = TextAlignment.Right;
		SetColumn(cDelta, 4);
		h.Children.Add(cDelta);

		return h;
	}

	private static void AddDiffColumns(Grid g)
	{
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(148) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(102) });
	}

	private FrameworkElement BuildDiffRow(History.FolderChange change, bool isLast)
	{
		bool isRemoved = string.Equals(change.Status, "Removed", StringComparison.OrdinalIgnoreCase);
		bool isNew = string.Equals(change.Status, "New", StringComparison.OrdinalIgnoreCase);

		Border row = new Border();
		row.MinHeight = 46;
		row.Padding = new Thickness(8, 6, 8, 6);
		row.Background = Brushes.Transparent;
		row.BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1);
		row.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		if (!isRemoved && !string.IsNullOrEmpty(change.Path))
		{
			row.Cursor = Cursors.Hand;
			string capturedPath = change.Path;
			row.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
			{
				if (e.ClickCount == 2)
				{
					Action<string> h = AnalyzeFolderRequested;
					if (h != null) h(capturedPath);
					e.Handled = true;
				}
			};
		}
		row.MouseEnter += delegate { row.SetResourceReference(Border.BackgroundProperty, "HoverBrush"); };
		row.MouseLeave += delegate { row.Background = Brushes.Transparent; };

		Grid g = new Grid();
		AddDiffColumns(g);

		string badgeText = isRemoved ? "Removed from report" : change.Status;
		string badgeTone = "neutral";
		if (string.Equals(change.Status, "New", StringComparison.OrdinalIgnoreCase)) badgeTone = "info";
		else if (string.Equals(change.Status, "Grown", StringComparison.OrdinalIgnoreCase)) badgeTone = "warning";
		else if (string.Equals(change.Status, "Shrunk", StringComparison.OrdinalIgnoreCase)) badgeTone = "success";
		else if (isRemoved) badgeTone = "critical";

		Border badge = UiKit.MakeStatusBadge(badgeText, badgeTone);
		if (isRemoved)
			badge.ToolTip = "Absent from the newer report. Does not confirm deletion (may be moved, excluded, or inaccessible).";
		SetColumn(badge, 0);
		g.Children.Add(badge);

		StackPanel pathStack = new StackPanel();
		pathStack.VerticalAlignment = VerticalAlignment.Center;
		pathStack.Margin = new Thickness(0, 0, 12, 0);
		string name = string.Empty;
		try { name = Path.GetFileName(change.Path.TrimEnd('\\')); }
		catch { name = change.Path; }
		if (string.IsNullOrEmpty(name)) name = change.Path;

		TextBlock nameBlock = UiKit.MakeText(name, 13, FontWeights.Medium, "TextPrimaryBrush", false);
		nameBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		pathStack.Children.Add(nameBlock);

		TextBlock fullBlock = UiKit.MakeText(change.Path, 11, FontWeights.Normal, "TextMutedBrush", false);
		fullBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		pathStack.Children.Add(fullBlock);
		SetColumn(pathStack, 1);
		g.Children.Add(pathStack);

		TextBlock curBlock = UiKit.MakeText(isRemoved ? "—" : Analysis.Format(change.CurrentBytes), 12.5, FontWeights.Medium, "TextPrimaryBrush", true);
		curBlock.VerticalAlignment = VerticalAlignment.Center;
		curBlock.TextAlignment = TextAlignment.Right;
		SetColumn(curBlock, 2);
		g.Children.Add(curBlock);

		TextBlock prevBlock = UiKit.MakeText(isNew ? "—" : Analysis.Format(change.PreviousBytes), 12.5, FontWeights.Normal, "TextMutedBrush", true);
		prevBlock.VerticalAlignment = VerticalAlignment.Center;
		prevBlock.TextAlignment = TextAlignment.Right;
		SetColumn(prevBlock, 3);
		g.Children.Add(prevBlock);

		string deltaColor = "TextMutedBrush";
		if (change.DeltaBytes < 0) deltaColor = "SuccessFgBrush";
		else if (change.DeltaBytes > 0) deltaColor = "WarningFgBrush";

		TextBlock deltaBlock = UiKit.MakeText(AppServices.FormatSignedBytes(change.DeltaBytes), 12.5, FontWeights.Medium, deltaColor, true);
		deltaBlock.VerticalAlignment = VerticalAlignment.Center;
		deltaBlock.TextAlignment = TextAlignment.Right;
		SetColumn(deltaBlock, 4);
		g.Children.Add(deltaBlock);

		row.Child = g;
		return row;
	}

	private void OnExportCsvClicked(object sender, RoutedEventArgs e)
	{
		if (_filteredChanges.Count == 0)
			return;

		bool isSample = _syntheticMode || AppExecutionContext.IsSampleMode;
		string[] headers = isSample
			? new string[] { "DataSource (SAMPLE DATA)", "Status", "Path", "CurrentBytes", "PreviousBytes", "DeltaBytes" }
			: new string[] { "Status", "Path", "CurrentBytes", "PreviousBytes", "DeltaBytes" };
		List<string[]> rows = new List<string[]>();
		for (int i = 0; i < _filteredChanges.Count; i++)
		{
			History.FolderChange c = _filteredChanges[i];
			string statusLabel = string.Equals(c.Status, "Removed", StringComparison.OrdinalIgnoreCase)
				? "Removed from report"
				: c.Status;
			if (isSample)
			{
				rows.Add(new string[]
				{
					"SAMPLE DATA",
					statusLabel,
					c.Path ?? string.Empty,
					c.CurrentBytes.ToString(CultureInfo.InvariantCulture),
					c.PreviousBytes.ToString(CultureInfo.InvariantCulture),
					c.DeltaBytes.ToString(CultureInfo.InvariantCulture)
				});
			}
			else
			{
				rows.Add(new string[]
				{
					statusLabel,
					c.Path ?? string.Empty,
					c.CurrentBytes.ToString(CultureInfo.InvariantCulture),
					c.PreviousBytes.ToString(CultureInfo.InvariantCulture),
					c.DeltaBytes.ToString(CultureInfo.InvariantCulture)
				});
			}
		}

		AppServices.SaveCsvWithDialog(Window.GetWindow(this), isSample ? "storage-history-diff-sample-data.csv" : "storage-history-diff.csv", headers, rows);
	}

	private void UpdateRetentionText()
	{
		int snapKeep = _settings != null ? _settings.SnapshotRetention : 12;
		int logDays = _settings != null ? _settings.FreeSpaceLogDays : 365;
		_retentionInfoText.Text = string.Format(
			CultureInfo.CurrentCulture,
			"Retention policy: keeps up to {0} archived folder snapshots and {1} days of free-space readings locally. Adjust in Settings.",
			snapKeep,
			logDays);
	}

	private static void InspectSnapshotFile(string path, out long totalBytes, out int entryCount, out int skippedCount)
	{
		totalBytes = 0;
		entryCount = 0;
		skippedCount = 0;
		try
		{
			if (!File.Exists(path)) return;
			string[] lines = File.ReadAllLines(path, Encoding.UTF8);
			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i];
				if (string.IsNullOrEmpty(line)) continue;
				string[] p = line.Split('\t');
				if (p.Length < 2) continue;
				if (string.Equals(p[0], "Skipped", StringComparison.OrdinalIgnoreCase))
				{
					int sc;
					if (int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out sc))
						skippedCount = sc;
					continue;
				}
				if (string.Equals(p[0], "Drive", StringComparison.OrdinalIgnoreCase))
					continue;
				if (p.Length < 4) continue;
				long bytes;
				if (long.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out bytes) && bytes >= 0)
				{
					entryCount++;
					totalBytes += bytes;
				}
			}
		}
		catch
		{
			// Ignore transient file read errors on archived snapshots
		}
	}
}
