using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Focused, strictly read-only, opt-in duplicate file review experience using SHA-256 verification.
// Never runs automatically, never preselects files for deletion, and never exposes a delete button.
internal sealed class DuplicateFinderView : Grid
{
	private readonly TextBox _folderBox;
	private readonly Button _browseBtn;
	private readonly ComboBox _minSizeCombo;
	private readonly Button _startBtn;
	private readonly Button _cancelBtn;

	private readonly Border _progressBanner;
	private readonly TextBlock _progressText;
	private readonly WrapPanel _summaryRow;

	private readonly Grid _bodyGrid;
	private readonly StackPanel _groupsHost;
	private readonly ContentControl _detailsHost;
	private readonly Border _emptyHost;

	private Settings _settings;
	private DuplicateReport _report;
	private DuplicateGroup _selectedGroup;
	private bool _isScanning;
	private bool _isDemoMode;
	private CancellationTokenSource _scanCts;

	internal event Action<string, string> ToastRequested;

	private static readonly long[] MinSizeValues = new long[]
	{
		1024L,
		100L * 1024L,
		1024L * 1024L,
		10L * 1024L * 1024L,
		100L * 1024L * 1024L
	};

	private static readonly string[] MinSizeLabels = new string[]
	{
		"1 KiB",
		"100 KiB",
		"1 MiB",
		"10 MiB",
		"100 MiB"
	};

	internal bool IsScanning
	{
		get { return _isScanning; }
	}

	internal DuplicateFinderView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Header
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Controls card
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Progress banner
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: Summary strip
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 4: Groups + Details / Empty

		// Header
		UIElement header = UiKit.MakePageHeader(
			"Duplicate Finder",
			"Find exact duplicate files with SHA-256 verification (opt-in, strictly read-only).",
			UiKit.MakeStatusBadge("Read-only review", "info"));
		SetRow(header, 0);
		Children.Add(header);

		// Controls card
		Grid controls = new Grid();
		controls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Folder path
		controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Browse
		controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Min size
		controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Start / Cancel

		StackPanel pathStack = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
		pathStack.Children.Add(UiKit.MakeText("Folder to inspect", 11.5, FontWeights.Medium, "TextMutedBrush", false));
		_folderBox = new TextBox();
		_folderBox.Style = UiKit.FindStyle("SwTextBox");
		_folderBox.Height = 38;
		_folderBox.Margin = new Thickness(0, 4, 0, 0);
		_folderBox.ToolTip = "Enter or browse to a local folder to check for exact duplicate files";
		AutomationProperties.SetName(_folderBox, "Folder path for duplicate search");
		pathStack.Children.Add(_folderBox);
		SetColumn(pathStack, 0);
		controls.Children.Add(pathStack);

		_browseBtn = UiKit.MakeSecondaryButton("Browse...", "folder-open", OnBrowseClicked);
		_browseBtn.Height = 38;
		_browseBtn.Margin = new Thickness(0, 20, 14, 0);
		_browseBtn.VerticalAlignment = VerticalAlignment.Top;
		SetColumn(_browseBtn, 1);
		controls.Children.Add(_browseBtn);

		StackPanel sizeStack = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
		sizeStack.Children.Add(UiKit.MakeText("Minimum file size", 11.5, FontWeights.Medium, "TextMutedBrush", false));
		_minSizeCombo = new ComboBox();
		_minSizeCombo.Style = UiKit.FindStyle("SwComboBox");
		_minSizeCombo.Width = 128;
		_minSizeCombo.Height = 38;
		_minSizeCombo.Margin = new Thickness(0, 4, 0, 0);
		for (int i = 0; i < MinSizeLabels.Length; i++)
			_minSizeCombo.Items.Add(MinSizeLabels[i]);
		_minSizeCombo.SelectedIndex = 2; // Default: 1 MiB
		sizeStack.Children.Add(_minSizeCombo);
		SetColumn(sizeStack, 2);
		controls.Children.Add(sizeStack);

		StackPanel runBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 20, 0, 0) };
		_startBtn = UiKit.MakePrimaryButton("Start search", "play", OnStartSearchClicked);
		_startBtn.Height = 38;
		runBtns.Children.Add(_startBtn);

		_cancelBtn = UiKit.MakeSecondaryButton("Cancel", "square", delegate { CancelScan(); });
		_cancelBtn.Height = 38;
		_cancelBtn.Margin = new Thickness(8, 0, 0, 0);
		_cancelBtn.Visibility = Visibility.Collapsed;
		runBtns.Children.Add(_cancelBtn);

		SetColumn(runBtns, 3);
		controls.Children.Add(runBtns);

		Border controlsCard = UiKit.MakeSectionCard(controls, new Thickness(18, 14, 18, 16));
		controlsCard.Margin = new Thickness(0, 0, 0, 14);
		SetRow(controlsCard, 1);
		Children.Add(controlsCard);

		// Progress banner
		_progressBanner = new Border();
		_progressBanner.CornerRadius = DesignTokens.RadiusInput;
		_progressBanner.BorderThickness = new Thickness(1);
		_progressBanner.Padding = new Thickness(16, 10, 16, 10);
		_progressBanner.Margin = new Thickness(0, 0, 0, 14);
		_progressBanner.Visibility = Visibility.Collapsed;
		_progressBanner.SetResourceReference(Border.BackgroundProperty, "InfoBgBrush");
		_progressBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel progStack = new StackPanel();
		_progressText = UiKit.MakeText("Preparing duplicate search...", 12.5, FontWeights.Medium, "InfoFgBrush", false);
		progStack.Children.Add(_progressText);
		ProgressBar pb = new ProgressBar();
		pb.Style = UiKit.FindStyle("SwProgressBar");
		pb.IsIndeterminate = true;
		pb.Height = 5;
		pb.Margin = new Thickness(0, 8, 0, 0);
		progStack.Children.Add(pb);
		_progressBanner.Child = progStack;
		SetRow(_progressBanner, 2);
		Children.Add(_progressBanner);

		// Summary strip
		_summaryRow = new WrapPanel();
		_summaryRow.Margin = new Thickness(0, 0, 0, 14);
		_summaryRow.Visibility = Visibility.Collapsed;
		SetRow(_summaryRow, 3);
		Children.Add(_summaryRow);

		// Results body (groups list + metadata comparison panel)
		_bodyGrid = new Grid();
		_bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		_bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		_bodyGrid.Visibility = Visibility.Collapsed;

		_groupsHost = new StackPanel();
		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		sv.Content = _groupsHost;
		Border groupsCard = UiKit.MakeSectionCard(sv, new Thickness(0));
		groupsCard.ClipToBounds = true;
		SetColumn(groupsCard, 0);
		_bodyGrid.Children.Add(groupsCard);

		_detailsHost = new ContentControl();
		_detailsHost.Width = 400;
		_detailsHost.Margin = new Thickness(16, 0, 0, 0);
		_detailsHost.Visibility = Visibility.Collapsed;
		SetColumn(_detailsHost, 1);
		_bodyGrid.Children.Add(_detailsHost);

		SetRow(_bodyGrid, 4);
		Children.Add(_bodyGrid);

		// Initial empty state (explicit opt-in explanation)
		_emptyHost = UiKit.MakeSectionCard(
			UiKit.MakeEmptyState(
				"shield-check",
				"Nothing runs automatically",
				"Duplicate Finder is strictly opt-in and read-only. Hashing reads file contents with SHA-256 to verify exact matches, skips cloud placeholders so nothing downloads, and detects NTFS hard links so shared files are never overstated as savings. Choose a folder and click Start search when ready.",
				"Browse folder...",
				OnBrowseClicked),
			new Thickness(0));
		SetRow(_emptyHost, 4);
		Children.Add(_emptyHost);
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
		SetScanningUi(false);
	}

	internal void ClearState()
	{
		CancelScan();
		_isScanning = false;
		SetScanningUi(false);
		_report = null;
		_selectedGroup = null;
		_folderBox.Text = string.Empty;
		_summaryRow.Children.Clear();
		_summaryRow.Visibility = Visibility.Collapsed;
		_groupsHost.Children.Clear();
		_detailsHost.Visibility = Visibility.Collapsed;
		_bodyGrid.Visibility = Visibility.Collapsed;
		_emptyHost.Child = UiKit.MakeEmptyState(
			"shield-check",
			"Nothing runs automatically",
			"Duplicate Finder is strictly opt-in and read-only. Hashing reads file contents with SHA-256 to verify exact matches, skips cloud placeholders so nothing downloads, and detects NTFS hard links so shared files are never overstated as savings. Choose a folder and click Start search when ready.",
			"Browse folder...",
			OnBrowseClicked);
		_emptyHost.Visibility = Visibility.Visible;
	}

	internal void UpdateSettings(Settings settings)
	{
		_settings = settings;
	}

	internal void FocusSearch()
	{
		_folderBox.Focus();
		_folderBox.SelectAll();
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

	internal void LoadSyntheticReport(DuplicateReport report)
	{
		CancelScan();
		_scanCts = null;
		_isScanning = false;
		SetScanningUi(false);
		_report = report;
		_selectedGroup = null;

		if (report == null)
		{
			_bodyGrid.Visibility = Visibility.Collapsed;
			_summaryRow.Visibility = Visibility.Collapsed;
			_emptyHost.Visibility = Visibility.Visible;
			return;
		}

		if (!string.IsNullOrEmpty(report.Root))
			_folderBox.Text = report.Root;
		RenderReport(report);
	}

	private void OnBrowseClicked(object sender, RoutedEventArgs e)
	{
		if (!GuardSampleMode("browse folders"))
			return;
		using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
		{
			dlg.Description = "Choose a folder to scan for exact duplicate files (read-only)";
			dlg.ShowNewFolderButton = false;
			if (!string.IsNullOrEmpty(_folderBox.Text) && Directory.Exists(_folderBox.Text))
				dlg.SelectedPath = _folderBox.Text;
			if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
				_folderBox.Text = dlg.SelectedPath;
		}
	}

	private void OnStartSearchClicked(object sender, RoutedEventArgs e)
	{
		if (!GuardSampleMode("start duplicate search"))
			return;
		if (_isScanning)
			return;

		string folder = (_folderBox.Text ?? string.Empty).Trim();
		if (folder.Length == 0 || !Directory.Exists(folder))
		{
			MessageBox.Show(
				Window.GetWindow(this),
				"Please choose an existing local folder before starting a duplicate search.",
				"Duplicate Finder",
				MessageBoxButton.OK,
				MessageBoxImage.Information);
			return;
		}

		int sizeIdx = _minSizeCombo.SelectedIndex;
		if (sizeIdx < 0 || sizeIdx >= MinSizeValues.Length)
			sizeIdx = 2;
		long minBytes = MinSizeValues[sizeIdx];

		// Explicit opt-in confirmation defaulting to No
		string confirmMsg =
			"Run a SHA-256 duplicate search on:\n" + folder + "\n\n" +
			"Minimum file size: " + MinSizeLabels[sizeIdx] + "\n\n" +
			"Note:\n" +
			"• Reading and hashing file contents can be I/O-intensive on large folders.\n" +
			"• Cloud placeholders are skipped and will not be downloaded.\n" +
			"• This search is strictly read-only — no files will be deleted, moved, or modified.\n\n" +
			"Start duplicate search now?";

		MessageBoxResult answer = MessageBox.Show(
			Window.GetWindow(this),
			confirmMsg,
			"Confirm Duplicate Search",
			MessageBoxButton.YesNo,
			MessageBoxImage.Question,
			MessageBoxResult.No);

		if (answer != MessageBoxResult.Yes)
			return;

		CancellationTokenSource cts = new CancellationTokenSource();
		_scanCts = cts;
		CancellationToken token = cts.Token;
		int startGeneration = AppExecutionContext.Generation;
		Settings settingsSnapshot = _settings;

		_isScanning = true;
		SetScanningUi(true);
		_progressText.Text = "Enumerating candidate files in " + folder + "...";

		Thread worker = new Thread(delegate()
		{
			DuplicateReport report = null;
			Exception error = null;
			bool canceled = false;

			try
			{
				report = Duplicates.Find(folder, minBytes, token, delegate(string status)
				{
					Dispatcher.BeginInvoke(new Action(delegate
					{
						if (AppExecutionContext.Generation == startGeneration && _scanCts == cts && _isScanning && !string.IsNullOrEmpty(status))
							_progressText.Text = status;
					}));
				}, settingsSnapshot);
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
				SetScanningUi(false);

				if (canceled)
				{
					if (_report == null)
					{
						_emptyHost.Child = UiKit.MakeEmptyState(
							"x-circle",
							"Duplicate search canceled",
							"The read-only search was canceled before completion. No files were modified.",
							"Start again",
							OnStartSearchClicked);
						_emptyHost.Visibility = Visibility.Visible;
						_bodyGrid.Visibility = Visibility.Collapsed;
						_summaryRow.Visibility = Visibility.Collapsed;
					}
					return;
				}

				if (error != null)
				{
					_emptyHost.Child = UiKit.MakeErrorState(
						"Duplicate search failed",
						error.Message,
						"Try another folder",
						OnBrowseClicked);
					_emptyHost.Visibility = Visibility.Visible;
					_bodyGrid.Visibility = Visibility.Collapsed;
					_summaryRow.Visibility = Visibility.Collapsed;
					return;
				}

				_report = report;
				_selectedGroup = null;
				RenderReport(report);
			}));
		});
		worker.IsBackground = true;
		worker.Name = "DuplicateFinderWorker";
		worker.Start();
	}

	private void SetScanningUi(bool scanning)
	{
		_progressBanner.Visibility = scanning ? Visibility.Visible : Visibility.Collapsed;
		_cancelBtn.Visibility = scanning ? Visibility.Visible : Visibility.Collapsed;
		_startBtn.IsEnabled = !scanning;
		_browseBtn.IsEnabled = !scanning;
		_folderBox.IsEnabled = !scanning;
		_minSizeCombo.IsEnabled = !scanning;
	}

	private void RenderReport(DuplicateReport report)
	{
		_summaryRow.Children.Clear();
		_groupsHost.Children.Clear();
		_detailsHost.Visibility = Visibility.Collapsed;

		if (report == null)
			return;

		_summaryRow.Visibility = Visibility.Visible;
		AddSummaryChip("Files scanned: " + report.FilesScanned.ToString("N0", CultureInfo.InvariantCulture), "neutral");
		AddSummaryChip("Duplicate groups: " + report.Groups.Count.ToString("N0", CultureInfo.InvariantCulture), report.Groups.Count > 0 ? "blue" : "sage");
		AddSummaryChip("Hard-link-only groups: " + report.HardLinkOnlyGroups.ToString("N0", CultureInfo.InvariantCulture) + " (0 B savings)", report.HardLinkOnlyGroups > 0 ? "lavender" : "neutral");
		AddSummaryChip("Potential savings: " + Analysis.Format(report.TotalReclaimableEstimate), report.TotalReclaimableEstimate > 0 ? "yellow" : "neutral");
		if (report.CloudPlaceholdersSkipped > 0)
			AddSummaryChip("Cloud placeholders skipped: " + report.CloudPlaceholdersSkipped.ToString("N0", CultureInfo.InvariantCulture), "warning");
		if (report.FilesSkipped > 0)
			AddSummaryChip("Files skipped: " + report.FilesSkipped.ToString("N0", CultureInfo.InvariantCulture), "neutral");

		if (report.Groups == null || report.Groups.Count == 0)
		{
			_bodyGrid.Visibility = Visibility.Collapsed;
			_emptyHost.Child = UiKit.MakeEmptyState(
				"check-circle-2",
				"No duplicate files found",
				"No exact SHA-256 duplicates matched the minimum file size threshold in this folder.",
				"Search another folder",
				OnBrowseClicked);
			_emptyHost.Visibility = Visibility.Visible;
			return;
		}

		_emptyHost.Visibility = Visibility.Collapsed;
		_bodyGrid.Visibility = Visibility.Visible;

		// Select first group only for side-by-side metadata inspection (never for deletion)
		if (_selectedGroup == null && report.Groups.Count > 0)
			_selectedGroup = report.Groups[0];

		for (int i = 0; i < report.Groups.Count; i++)
		{
			if (i > 0)
			{
				Border sep = new Border { Height = 1 };
				sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
				_groupsHost.Children.Add(sep);
			}
			_groupsHost.Children.Add(BuildGroupRow(report.Groups[i]));
		}

		if (_selectedGroup != null)
			ShowGroupDetails(_selectedGroup);
	}

	private Border BuildGroupRow(DuplicateGroup group)
	{
		bool isSelected = _selectedGroup == group;
		Border bd = new Border();
		bd.Padding = new Thickness(18, 14, 18, 14);
		bd.Cursor = Cursors.Hand;
		if (isSelected)
			bd.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
		else
			bd.Background = Brushes.Transparent;

		bd.MouseEnter += delegate
		{
			if (_selectedGroup != group)
				bd.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
		};
		bd.MouseLeave += delegate
		{
			if (_selectedGroup != group)
				bd.Background = Brushes.Transparent;
		};
		bd.MouseLeftButtonUp += delegate
		{
			_selectedGroup = group;
			RenderReport(_report);
		};

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Name + hash
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Copies / Hard links badge
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) }); // File size
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(122) }); // Savings

		string repName = GetRepresentativeFileName(group);
		bool hardLinkOnly = group.DistinctCopyCount <= 1 && group.HardLinkPathCount > 0;
		string hashPreview = string.IsNullOrEmpty(group.HashHex)
			? "(shared physical identity — hard links only)"
			: ("SHA-256: " + (group.HashHex.Length > 16 ? group.HashHex.Substring(0, 16) : group.HashHex));

		StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
		TextBlock nameTb = UiKit.MakeText(repName, 13.5, FontWeights.Medium, "TextPrimaryBrush", false);
		nameTb.TextTrimming = TextTrimming.CharacterEllipsis;
		left.Children.Add(nameTb);

		TextBlock hashTb = UiKit.MakeText(hashPreview, 11.5, FontWeights.Normal, "TextMutedBrush", true);
		hashTb.Margin = new Thickness(0, 2, 0, 0);
		left.Children.Add(hashTb);

		SetColumn(left, 0);
		g.Children.Add(left);

		string badgeText = group.DistinctCopyCount.ToString(CultureInfo.InvariantCulture) + (group.DistinctCopyCount == 1 ? " copy" : " copies");
		if (group.HardLinkPathCount > 0)
			badgeText = badgeText + " · " + group.HardLinkPathCount.ToString(CultureInfo.InvariantCulture) + (group.HardLinkPathCount == 1 ? " hard link" : " hard links");
		Border countBadge = UiKit.MakeStatusBadge(badgeText, hardLinkOnly ? "lavender" : "blue");
		countBadge.Margin = new Thickness(0, 0, 12, 0);
		SetColumn(countBadge, 1);
		g.Children.Add(countBadge);

		StackPanel sizeCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 12, 0) };
		sizeCol.Children.Add(UiKit.MakeText(Analysis.Format(group.FileSize), 12.5, FontWeights.Medium, "TextPrimaryBrush", true));
		TextBlock sizeLbl = UiKit.MakeText("each", 10.5, FontWeights.Normal, "TextMutedBrush", false);
		sizeLbl.HorizontalAlignment = HorizontalAlignment.Right;
		sizeCol.Children.Add(sizeLbl);
		SetColumn(sizeCol, 2);
		g.Children.Add(sizeCol);

		StackPanel saveCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
		TextBlock saveVal = UiKit.MakeText(
			hardLinkOnly ? "0 B" : Analysis.Format(group.ReclaimableEstimate),
			13,
			FontWeights.SemiBold,
			hardLinkOnly ? "TextMutedBrush" : "TextPrimaryBrush",
			true);
		saveVal.HorizontalAlignment = HorizontalAlignment.Right;
		saveCol.Children.Add(saveVal);
		TextBlock saveLbl = UiKit.MakeText(hardLinkOnly ? "no savings" : "est. reclaimable", 10.5, FontWeights.Normal, "TextMutedBrush", false);
		saveLbl.HorizontalAlignment = HorizontalAlignment.Right;
		saveCol.Children.Add(saveLbl);
		SetColumn(saveCol, 3);
		g.Children.Add(saveCol);

		bd.Child = g;
		return bd;
	}

	private void ShowGroupDetails(DuplicateGroup group)
	{
		if (group == null)
		{
			_detailsHost.Visibility = Visibility.Collapsed;
			return;
		}

		StackPanel body = new StackPanel();
		bool hardLinkOnly = group.DistinctCopyCount <= 1 && group.HardLinkPathCount > 0;

		TextBlock title = UiKit.MakeText(GetRepresentativeFileName(group), 15.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextWrapping = TextWrapping.Wrap;
		body.Children.Add(title);

		TextBlock sub = UiKit.MakeText(
			Analysis.Format(group.FileSize) + " per file · " + (hardLinkOnly ? "Hard-link-only group (0 B savings)" : ("Est. savings: " + Analysis.Format(group.ReclaimableEstimate))),
			12,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		sub.Margin = new Thickness(0, 3, 0, 12);
		body.Children.Add(sub);

		if (!string.IsNullOrEmpty(group.HashHex))
		{
			TextBlock hashLbl = UiKit.MakeText("SHA-256 hash", 11.5, FontWeights.SemiBold, "TextMutedBrush", false);
			body.Children.Add(hashLbl);
			Border hashBox = new Border();
			hashBox.CornerRadius = DesignTokens.RadiusTooltip;
			hashBox.Padding = new Thickness(10, 7, 10, 7);
			hashBox.Margin = new Thickness(0, 4, 0, 12);
			hashBox.BorderThickness = new Thickness(1);
			hashBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			hashBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
			TextBlock hashTb = UiKit.MakeText(group.HashHex, 11, FontWeights.Normal, "TextPrimaryBrush", true);
			hashTb.TextWrapping = TextWrapping.Wrap;
			hashBox.Child = hashTb;
			body.Children.Add(hashBox);
		}

		// Read-only reminder
		Border note = new Border();
		note.CornerRadius = DesignTokens.RadiusTooltip;
		note.Padding = new Thickness(10, 8, 10, 8);
		note.Margin = new Thickness(0, 0, 0, 14);
		note.SetResourceReference(Border.BackgroundProperty, hardLinkOnly ? "InfoBgBrush" : "SurfaceSecondaryBrush");
		TextBlock nt = UiKit.MakeText(
			hardLinkOnly
				? "All paths below point to the same physical file via NTFS hard links. Removing one path frees 0 B until all links are gone."
				: "Read-only comparison. Review paths and timestamps carefully before managing any copy in File Explorer.",
			11.5,
			FontWeights.Normal,
			hardLinkOnly ? "InfoFgBrush" : "TextSecondaryBrush",
			false);
		nt.TextWrapping = TextWrapping.Wrap;
		note.Child = nt;
		body.Children.Add(note);

		TextBlock listHdr = UiKit.MakeText("Matching file paths (" + group.Entries.Count.ToString(CultureInfo.InvariantCulture) + ")", 12.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		listHdr.Margin = new Thickness(0, 0, 0, 8);
		body.Children.Add(listHdr);

		for (int i = 0; i < group.Entries.Count; i++)
		{
			DuplicateEntry entry = group.Entries[i];
			body.Children.Add(BuildEntryCard(entry));
		}

		_detailsHost.Content = UiKit.MakeDetailsDrawer("Comparison details", body, delegate
		{
			_selectedGroup = null;
			_detailsHost.Visibility = Visibility.Collapsed;
			RenderReport(_report);
		});
		_detailsHost.Visibility = Visibility.Visible;
	}

	private Border BuildEntryCard(DuplicateEntry entry)
	{
		StackPanel sp = new StackPanel();

		TextBlock pathTb = UiKit.MakeText(entry.Path ?? string.Empty, 11.5, FontWeights.Normal, "TextPrimaryBrush", true);
		pathTb.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(pathTb);

		WrapPanel meta = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
		string modText = entry.LastWriteUtc == DateTime.MinValue
			? "Modified: —"
			: "Modified: " + entry.LastWriteUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
		Border modBadge = UiKit.MakeStatusBadge(modText, "neutral");
		modBadge.Margin = new Thickness(0, 0, 6, 4);
		meta.Children.Add(modBadge);

		if (entry.AllocatedBytes >= 0)
		{
			Border allocBadge = UiKit.MakeStatusBadge("On disk: " + Analysis.Format(entry.AllocatedBytes), "neutral");
			allocBadge.Margin = new Thickness(0, 0, 6, 4);
			meta.Children.Add(allocBadge);
		}

		if (entry.IsHardLinkShared)
		{
			Border hlBadge = UiKit.MakeStatusBadge("Hard link", "lavender");
			hlBadge.Margin = new Thickness(0, 0, 6, 4);
			meta.Children.Add(hlBadge);
		}
		sp.Children.Add(meta);

		StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal };
		string capturedPath = entry.Path;
		Button revealBtn = UiKit.MakeGhostButton("Reveal in Explorer", "external-link", delegate
		{
			if (!GuardSampleMode("open File Explorer"))
				return;
			AppServices.RevealInExplorer(capturedPath);
		});
		revealBtn.Height = 30;
		btns.Children.Add(revealBtn);

		Button copyBtn = UiKit.MakeGhostButton("Copy path", "copy", delegate { AppServices.CopyToClipboard(capturedPath); });
		copyBtn.Height = 30;
		copyBtn.Margin = new Thickness(6, 0, 0, 0);
		btns.Children.Add(copyBtn);
		sp.Children.Add(btns);

		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusInput;
		card.Padding = new Thickness(12, 10, 12, 10);
		card.Margin = new Thickness(0, 0, 0, 8);
		card.BorderThickness = new Thickness(1);
		card.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		card.Child = sp;
		return card;
	}

	private void AddSummaryChip(string text, string tone)
	{
		Border chip = UiKit.MakeStatusBadge(text, tone);
		chip.Padding = new Thickness(12, 6, 12, 6);
		chip.Margin = new Thickness(0, 0, 8, 6);
		_summaryRow.Children.Add(chip);
	}

	private static string GetRepresentativeFileName(DuplicateGroup group)
	{
		if (group != null && group.Entries != null && group.Entries.Count > 0)
		{
			string p = group.Entries[0].Path;
			if (!string.IsNullOrEmpty(p))
			{
				string name = Path.GetFileName(p);
				if (!string.IsNullOrEmpty(name))
					return name;
				return p;
			}
		}
		return "Duplicate file group";
	}
}
