using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// Action-oriented Overview Dashboard designed around the core user journey:
// Is storage low? Which drive needs attention? What is consuming space? What should I do next?
internal sealed class DashboardView : Grid
{
	private readonly TextBlock _subtitle;
	private readonly Button _scanBtn;
	private readonly Button _scanMenuBtn;
	private readonly TextBlock _scanProgressText;
	private readonly Border _scanSummaryBanner;
	private readonly TextBlock _scanSummaryTitle;
	private readonly TextBlock _scanSummaryDetail;
	private readonly Border _attentionCard;
	private readonly StackPanel _attentionHost;
	private readonly UniformGrid _metricsGrid;
	private readonly TextBlock _capVal;
	private readonly TextBlock _capSub;
	private readonly TextBlock _availVal;
	private readonly TextBlock _availSub;
	private readonly TextBlock _usedVal;
	private readonly TextBlock _usedSub;
	private readonly TextBlock _growthVal;
	private readonly TextBlock _growthSub;
	private readonly StackPanel _drivesHost;
	private readonly TextBlock _drivesCountText;
	private readonly Border _lowDriveAlert;
	private readonly TextBlock _lowDriveAlertText;
	private readonly ComboBox _driveFilterCombo;
	private readonly TextBox _folderSearchBox;
	private readonly SegmentedControl _sortControl;
	private readonly StackPanel _foldersHost;
	private readonly Border _folderInspectBar;
	private readonly TextBlock _folderInspectTitle;
	private readonly TextBlock _folderInspectDetail;
	private readonly TextBlock _skippedNote;

	private Settings _settings;
	private List<DriveMetric> _drives = new List<DriveMetric>();
	private ReportDataset _report;
	private string _selectedDriveRoot = string.Empty;
	private string _selectedFolderPath = string.Empty;
	private bool _suppressDriveEvents;
	private bool _isScanning;
	private bool _isDemoMode;
	private string _lastScanModeLabel = "Detailed scan";

	internal event Action ScanRequested;
	internal event Action<string> ScanDriveRequested;
	internal event Action CancelScanRequested;
	internal event Action<string> AnalyzeFolderRequested;
	internal event Action<string> NavigateRequested;
	internal event Action StartRecoveryRequested;
	internal event Action OpenHelpRequested;

	internal DashboardView()
	{
		ScrollViewer outerScroll = new ScrollViewer();
		outerScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		outerScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;

		StackPanel root = new StackPanel();
		root.Margin = new Thickness(DesignTokens.ContentPadding);

		// Header: Overview + subtitle + Help me free up space + Scan now split button + Help
		StackPanel headerActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

		_scanProgressText = UiKit.MakeText(string.Empty, 12.5, FontWeights.Medium, "TextMutedBrush", true);
		_scanProgressText.VerticalAlignment = VerticalAlignment.Center;
		_scanProgressText.Margin = new Thickness(0, 0, 12, 0);
		_scanProgressText.Visibility = Visibility.Collapsed;
		headerActions.Children.Add(_scanProgressText);

		Button helpFreeBtn = UiKit.MakeSecondaryButton("Help me free up space", "sparkles", delegate
		{
			Action h = StartRecoveryRequested;
			if (h != null) h();
		});
		helpFreeBtn.ToolTip = "Step-by-step guided workflow to find and safely review large or unused storage";
		helpFreeBtn.Margin = new Thickness(0, 0, 10, 0);
		headerActions.Children.Add(helpFreeBtn);

		// Split Scan button (Primary Scan now + compact options chevron menu)
		StackPanel scanGroup = new StackPanel { Orientation = Orientation.Horizontal };
		_scanBtn = UiKit.MakePrimaryButton("Scan now", "refresh-cw", delegate
		{
			if (_isScanning)
			{
				Action c = CancelScanRequested;
				if (c != null) c();
			}
			else
			{
				Action s = ScanRequested;
				if (s != null) s();
			}
		});
		_scanBtn.ToolTip = "Run a read-only scan on your monitored fixed drives";
		scanGroup.Children.Add(_scanBtn);

		_scanMenuBtn = UiKit.MakeSecondaryButton(null, "chevron-down", delegate { OpenScanOptionsMenu(); });
		_scanMenuBtn.Width = 36;
		_scanMenuBtn.Padding = new Thickness(0);
		_scanMenuBtn.Margin = new Thickness(4, 0, 0, 0);
		_scanMenuBtn.ToolTip = "More scan options (selected drive, folder analysis, scan mode)";
		AutomationProperties.SetName(_scanMenuBtn, "Scan options");
		scanGroup.Children.Add(_scanMenuBtn);
		headerActions.Children.Add(scanGroup);

		Button helpBtn = UiKit.MakeIconButton("help-circle", "Help for Overview (F1)", delegate
		{
			Action h = OpenHelpRequested;
			if (h != null) h();
		});
		helpBtn.Margin = new Thickness(6, 0, 0, 0);
		headerActions.Children.Add(helpBtn);

		Grid header = UiKit.MakePageHeader(
			"Overview",
			"See what's using your storage and what has changed.",
			headerActions);
		_subtitle = FindSubtitle(header);
		root.Children.Add(header);

		// Post-scan completion summary banner (hidden until a scan finishes)
		_scanSummaryBanner = new Border();
		_scanSummaryBanner.CornerRadius = DesignTokens.RadiusInput;
		_scanSummaryBanner.Padding = new Thickness(16, 12, 16, 12);
		_scanSummaryBanner.Margin = new Thickness(0, 0, 0, 14);
		_scanSummaryBanner.BorderThickness = new Thickness(1);
		_scanSummaryBanner.SetResourceReference(Border.BackgroundProperty, "SuccessBgBrush");
		_scanSummaryBanner.SetResourceReference(Border.BorderBrushProperty, "SuccessFgBrush");
		_scanSummaryBanner.Visibility = Visibility.Collapsed;

		Grid sumGrid = new Grid();
		sumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		sumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		sumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement okIco = IconLibrary.CreateIconElement("check-circle-2", 18, "SuccessFgBrush", 2.0);
		okIco.VerticalAlignment = VerticalAlignment.Center;
		okIco.Margin = new Thickness(0, 0, 12, 0);
		SetColumn(okIco, 0);
		sumGrid.Children.Add(okIco);

		StackPanel sumText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		_scanSummaryTitle = UiKit.MakeText("Scan complete", 13.5, FontWeights.SemiBold, "TextPrimaryBrush");
		_scanSummaryDetail = UiKit.MakeText(string.Empty, 12.5, FontWeights.Regular, "TextSecondaryBrush");
		sumText.Children.Add(_scanSummaryTitle);
		sumText.Children.Add(_scanSummaryDetail);
		SetColumn(sumText, 1);
		sumGrid.Children.Add(sumText);

		StackPanel sumBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		Button cmpBtn = UiKit.MakeGhostButton("Compare with previous", "history", delegate { RaiseNavigate("History"); });
		cmpBtn.Margin = new Thickness(0, 0, 4, 0);
		sumBtns.Children.Add(cmpBtn);
		Button recBtn = UiKit.MakeGhostButton("Review recommendations", "sparkles", delegate { RaiseNavigate("Cleanup"); });
		recBtn.Margin = new Thickness(0, 0, 4, 0);
		sumBtns.Children.Add(recBtn);
		Button closeSum = UiKit.MakeIconButton("x", "Dismiss summary", delegate { _scanSummaryBanner.Visibility = Visibility.Collapsed; });
		closeSum.Width = 28;
		closeSum.Height = 28;
		sumBtns.Children.Add(closeSum);
		SetColumn(sumBtns, 2);
		sumGrid.Children.Add(sumBtns);

		_scanSummaryBanner.Child = sumGrid;
		root.Children.Add(_scanSummaryBanner);

		// 4 Signature Pastel Metric Cards — ALL interactively actionable with clear hover/tooltip feedback!
		_metricsGrid = new UniformGrid();
		_metricsGrid.Columns = 4;
		_metricsGrid.Margin = new Thickness(-8, 0, -8, 16);

		TextBlock lblCap, lblAvail, lblUsed, lblGrowth;
		FrameworkElement capCard = MakeClickableMetricCard(
			"BrandPowderBlueBrush", "hard-drive", "—", "Total capacity", "Loading drives...",
			"Click to inspect monitored drives",
			out _capVal, out lblCap, out _capSub,
			delegate { _drivesHost.BringIntoView(); });
		FrameworkElement availCard = MakeClickableMetricCard(
			"BrandSoftSageBrush", "database", "—", "Available space", "—",
			"Click to see which drives have free space or need attention",
			out _availVal, out lblAvail, out _availSub,
			delegate { _drivesHost.BringIntoView(); });
		FrameworkElement usedCard = MakeClickableMetricCard(
			"BrandButterYellowBrush", "layers", "—", "Used space", "—",
			"Click to explore what's using your space",
			out _usedVal, out lblUsed, out _usedSub,
			delegate { RaiseNavigate("Explorer"); });
		FrameworkElement growthCard = MakeClickableMetricCard(
			"BrandMistLavenderBrush", "trending-up", "Unavailable", "Growth this week", "Needs 2+ scans",
			"Click to open storage trends and forecasts",
			out _growthVal, out lblGrowth, out _growthSub,
			delegate { RaiseNavigate("Analytics"); });

		_metricsGrid.Children.Add(capCard);
		_metricsGrid.Children.Add(availCard);
		_metricsGrid.Children.Add(usedCard);
		_metricsGrid.Children.Add(growthCard);
		root.Children.Add(_metricsGrid);

		// Quick Actions compact bar for 1-click task discovery
		Border quickBar = new Border();
		quickBar.CornerRadius = DesignTokens.RadiusInput;
		quickBar.Padding = new Thickness(12, 8, 12, 8);
		quickBar.Margin = new Thickness(0, 0, 0, 16);
		quickBar.BorderThickness = new Thickness(1);
		quickBar.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		quickBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		WrapPanel qp = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
		TextBlock ql = UiKit.MakeText("Quick actions", 12, FontWeights.SemiBold, "TextMutedBrush");
		ql.VerticalAlignment = VerticalAlignment.Center;
		ql.Margin = new Thickness(4, 0, 12, 0);
		qp.Children.Add(ql);

		qp.Children.Add(MakeQuickChip("Analyze a folder", "folder-open", delegate { PromptAndAnalyzeFolder(); }));
		qp.Children.Add(MakeQuickChip("Find large files", "layers", delegate { RaiseNavigate("Explorer"); }));
		qp.Children.Add(MakeQuickChip("Find duplicates", "copy", delegate { RaiseNavigate("Duplicates"); }));
		qp.Children.Add(MakeQuickChip("Developer files", "code-2", delegate { RaiseNavigate("Developer"); }));
		qp.Children.Add(MakeQuickChip("Review cleanup", "shield-check", delegate { RaiseNavigate("Cleanup"); }));
		quickBar.Child = qp;
		root.Children.Add(quickBar);

		// "What needs attention" evidence-backed recommendations card
		_attentionCard = new Border();
		_attentionCard.CornerRadius = DesignTokens.RadiusPanel;
		_attentionCard.Padding = new Thickness(18, 14, 18, 14);
		_attentionCard.Margin = new Thickness(0, 0, 0, 16);
		_attentionCard.BorderThickness = new Thickness(1);
		_attentionCard.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		_attentionCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		_attentionCard.Visibility = Visibility.Collapsed;

		StackPanel attWrap = new StackPanel();
		attWrap.Children.Add(UiKit.MakeText("What needs attention", 14.5, FontWeights.SemiBold, "TextPrimaryBrush"));
		_attentionHost = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
		attWrap.Children.Add(_attentionHost);
		_attentionCard.Child = attWrap;
		root.Children.Add(_attentionCard);

		// Main Two-Column Surface (Drives 35% | Largest folders 65%)
		Border mainPanel = new Border();
		mainPanel.CornerRadius = DesignTokens.RadiusPanel;
		mainPanel.BorderThickness = new Thickness(1);
		mainPanel.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		mainPanel.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid split = new Grid();
		split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(35, GridUnitType.Star), MinWidth = 260 });
		split.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(65, GridUnitType.Star), MinWidth = 360 });

		// Left: Drives
		StackPanel leftPane = new StackPanel { Margin = new Thickness(20) };
		Grid drivesHdr = new Grid { Margin = new Thickness(0, 0, 0, 14) };
		drivesHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		drivesHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		drivesHdr.Children.Add(UiKit.MakeText("Drives", 16, FontWeights.SemiBold, "TextPrimaryBrush"));
		_drivesCountText = UiKit.MakeText("", 12, FontWeights.Regular, "TextMutedBrush");
		_drivesCountText.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(_drivesCountText, 1);
		drivesHdr.Children.Add(_drivesCountText);
		leftPane.Children.Add(drivesHdr);

		_drivesHost = new StackPanel();
		leftPane.Children.Add(_drivesHost);

		_lowDriveAlert = new Border();
		_lowDriveAlert.CornerRadius = DesignTokens.RadiusInput;
		_lowDriveAlert.Padding = new Thickness(14, 12, 14, 12);
		_lowDriveAlert.Margin = new Thickness(0, 14, 0, 0);
		_lowDriveAlert.BorderThickness = new Thickness(1);
		_lowDriveAlert.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");
		_lowDriveAlert.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		_lowDriveAlert.Visibility = Visibility.Collapsed;

		StackPanel alertStack = new StackPanel();
		Grid alertTop = new Grid();
		alertTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		alertTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		FrameworkElement warnIco = IconLibrary.CreateIconElement("alert-triangle", 15, "WarningFgBrush", 1.9);
		warnIco.VerticalAlignment = VerticalAlignment.Center;
		warnIco.Margin = new Thickness(0, 0, 8, 0);
		SetColumn(warnIco, 0);
		alertTop.Children.Add(warnIco);
		_lowDriveAlertText = UiKit.MakeText(string.Empty, 12.5, FontWeights.Medium, "WarningFgBrush");
		_lowDriveAlertText.TextWrapping = TextWrapping.Wrap;
		SetColumn(_lowDriveAlertText, 1);
		alertTop.Children.Add(_lowDriveAlertText);
		alertStack.Children.Add(alertTop);

		Button reviewStorageBtn = UiKit.MakeGhostButton("Help me free up space", "arrow-right", delegate
		{
			Action h = StartRecoveryRequested;
			if (h != null) h();
			else RaiseNavigate("Cleanup");
		});
		reviewStorageBtn.HorizontalAlignment = HorizontalAlignment.Left;
		reviewStorageBtn.Margin = new Thickness(0, 6, 0, 0);
		alertStack.Children.Add(reviewStorageBtn);
		_lowDriveAlert.Child = alertStack;
		leftPane.Children.Add(_lowDriveAlert);

		SetColumn(leftPane, 0);
		split.Children.Add(leftPane);

		// Divider
		Border vDiv = new Border();
		vDiv.Width = 1;
		vDiv.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		SetColumn(vDiv, 1);
		split.Children.Add(vDiv);

		// Right: Largest folders
		StackPanel rightPane = new StackPanel { Margin = new Thickness(20) };
		Grid foldersHdr = new Grid { Margin = new Thickness(0, 0, 0, 12) };
		foldersHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		foldersHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		StackPanel fhLeft = new StackPanel();
		fhLeft.Children.Add(UiKit.MakeText("Largest folders", 16, FontWeights.SemiBold, "TextPrimaryBrush"));
		fhLeft.Children.Add(UiKit.MakeText("Click a folder to inspect or double-click to explore inside it.", 11.5, FontWeights.Regular, "TextMutedBrush"));
		foldersHdr.Children.Add(fhLeft);

		Button viewAllBtn = UiKit.MakeGhostButton("Explore all folders", "arrow-right", delegate { RaiseNavigate("Explorer"); });
		viewAllBtn.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(viewAllBtn, 1);
		foldersHdr.Children.Add(viewAllBtn);
		rightPane.Children.Add(foldersHdr);

		Grid filterRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
		filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_driveFilterCombo = new ComboBox();
		_driveFilterCombo.Style = UiKit.FindStyle("SwComboBox");
		_driveFilterCombo.Width = 132;
		_driveFilterCombo.Margin = new Thickness(0, 0, 10, 0);
		_driveFilterCombo.SelectionChanged += OnDriveComboChanged;
		SetColumn(_driveFilterCombo, 0);
		filterRow.Children.Add(_driveFilterCombo);

		Grid folderSearchHost = new Grid { Margin = new Thickness(0, 0, 10, 0) };
		_folderSearchBox = new TextBox();
		_folderSearchBox.Style = UiKit.FindStyle("SwTextBox");
		_folderSearchBox.Height = 36;
		_folderSearchBox.ToolTip = "Filter largest folders by name or path (Ctrl+F)";
		System.Windows.Automation.AutomationProperties.SetName(_folderSearchBox, "Filter largest folders by name or path");

		TextBlock folderPlaceholder = UiKit.MakeText("Filter folders...", 12.5, FontWeights.Regular, "TextMutedBrush");
		folderPlaceholder.Margin = new Thickness(12, 0, 12, 0);
		folderPlaceholder.VerticalAlignment = VerticalAlignment.Center;
		folderPlaceholder.IsHitTestVisible = false;

		_folderSearchBox.TextChanged += delegate
		{
			folderPlaceholder.Visibility = string.IsNullOrEmpty(_folderSearchBox.Text) && !_folderSearchBox.IsKeyboardFocused
				? Visibility.Visible
				: Visibility.Collapsed;
			RenderFolders();
		};
		_folderSearchBox.GotKeyboardFocus += delegate { folderPlaceholder.Visibility = Visibility.Collapsed; };
		_folderSearchBox.LostKeyboardFocus += delegate
		{
			folderPlaceholder.Visibility = string.IsNullOrEmpty(_folderSearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
		};

		folderSearchHost.Children.Add(_folderSearchBox);
		folderSearchHost.Children.Add(folderPlaceholder);
		SetColumn(folderSearchHost, 1);
		filterRow.Children.Add(folderSearchHost);

		_sortControl = new SegmentedControl(new string[] { "Size", "Growth" });
		_sortControl.SelectedIndex = 0;
		_sortControl.SelectionChanged += delegate { RenderFolders(); };
		SetColumn(_sortControl, 2);
		filterRow.Children.Add(_sortControl);
		rightPane.Children.Add(filterRow);

		// Table header
		Grid colHdr = new Grid { Margin = new Thickness(8, 0, 8, 6) };
		colHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		colHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
		colHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
		colHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });

		TextBlock hFolder = UiKit.MakeText("FOLDER", 10.5, FontWeights.SemiBold, "TextMutedBrush");
		SetColumn(hFolder, 0);
		colHdr.Children.Add(hFolder);

		TextBlock hSize = UiKit.MakeText("SIZE", 10.5, FontWeights.SemiBold, "TextMutedBrush");
		hSize.HorizontalAlignment = HorizontalAlignment.Right;
		SetColumn(hSize, 1);
		colHdr.Children.Add(hSize);

		TextBlock hChg = UiKit.MakeText("CHANGE", 10.5, FontWeights.SemiBold, "TextMutedBrush");
		hChg.HorizontalAlignment = HorizontalAlignment.Right;
		SetColumn(hChg, 2);
		colHdr.Children.Add(hChg);

		TextBlock hAct = UiKit.MakeText("OPEN", 10.5, FontWeights.SemiBold, "TextMutedBrush");
		hAct.HorizontalAlignment = HorizontalAlignment.Right;
		SetColumn(hAct, 3);
		colHdr.Children.Add(hAct);
		rightPane.Children.Add(colHdr);

		Border tblTopLine = new Border { Height = 1 };
		tblTopLine.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
		rightPane.Children.Add(tblTopLine);

		_foldersHost = new StackPanel();
		rightPane.Children.Add(_foldersHost);

		_folderInspectBar = new Border();
		_folderInspectBar.CornerRadius = DesignTokens.RadiusInput;
		_folderInspectBar.Padding = new Thickness(12, 9, 12, 9);
		_folderInspectBar.Margin = new Thickness(0, 10, 0, 0);
		_folderInspectBar.BorderThickness = new Thickness(1);
		_folderInspectBar.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		_folderInspectBar.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		_folderInspectBar.Visibility = Visibility.Collapsed;

		Grid insGrid = new Grid();
		insGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		insGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel insText = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
		_folderInspectTitle = UiKit.MakeText(string.Empty, 12.5, FontWeights.SemiBold, "TextPrimaryBrush");
		_folderInspectTitle.TextTrimming = TextTrimming.CharacterEllipsis;
		_folderInspectDetail = UiKit.MakeText(string.Empty, 11.5, FontWeights.Regular, "TextMutedBrush", true);
		_folderInspectDetail.TextTrimming = TextTrimming.CharacterEllipsis;
		insText.Children.Add(_folderInspectTitle);
		insText.Children.Add(_folderInspectDetail);
		SetColumn(insText, 0);
		insGrid.Children.Add(insText);

		StackPanel insBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		Button exploreSelBtn = UiKit.MakeGhostButton("Explore inside", "search", delegate
		{
			if (!string.IsNullOrEmpty(_selectedFolderPath))
			{
				Action<string> h = AnalyzeFolderRequested;
				if (h != null) h(_selectedFolderPath);
			}
		});
		exploreSelBtn.Height = 28;
		insBtns.Children.Add(exploreSelBtn);
		Button closeInsBtn = UiKit.MakeIconButton("x", "Clear folder selection", delegate
		{
			_selectedFolderPath = string.Empty;
			_folderInspectBar.Visibility = Visibility.Collapsed;
			RenderFolders();
		});
		closeInsBtn.Width = 26;
		closeInsBtn.Height = 26;
		closeInsBtn.Margin = new Thickness(4, 0, 0, 0);
		insBtns.Children.Add(closeInsBtn);
		SetColumn(insBtns, 1);
		insGrid.Children.Add(insBtns);
		_folderInspectBar.Child = insGrid;
		rightPane.Children.Add(_folderInspectBar);

		_skippedNote = UiKit.MakeText(string.Empty, 11.5, FontWeights.Regular, "TextMutedBrush");
		_skippedNote.Margin = new Thickness(0, 10, 0, 0);
		_skippedNote.Visibility = Visibility.Collapsed;
		rightPane.Children.Add(_skippedNote);

		SetColumn(rightPane, 2);
		split.Children.Add(rightPane);

		mainPanel.Child = split;
		root.Children.Add(mainPanel);

		outerScroll.Content = root;
		Children.Add(outerScroll);

		SizeChanged += delegate
		{
			bool twoCol = ActualWidth < 1100;
			_metricsGrid.Columns = twoCol ? 2 : 4;
			for (int i = 0; i < _metricsGrid.Children.Count; i++)
			{
				FrameworkElement child = _metricsGrid.Children[i] as FrameworkElement;
				if (child != null)
					child.Margin = twoCol ? new Thickness(8, 0, 8, 12) : new Thickness(8, 0, 8, 0);
			}
		};
	}

	private FrameworkElement MakeClickableMetricCard(string pastelKey, string iconName, string valText, string labelText, string subText,
		string tooltip, out TextBlock valBlock, out TextBlock lblBlock, out TextBlock subBlock, Action onClick)
	{
		FrameworkElement card = UiKit.MakeMetricCard(pastelKey, iconName, valText, labelText, subText, out valBlock, out lblBlock, out subBlock);
		card.Margin = new Thickness(8, 0, 8, 0);
		card.Cursor = Cursors.Hand;
		card.ToolTip = tooltip;
		AutomationProperties.SetName(card, labelText + ". " + tooltip);
		card.MouseEnter += delegate { card.Opacity = 0.93; };
		card.MouseLeave += delegate { card.Opacity = 1.0; };
		card.MouseLeftButtonUp += delegate { if (onClick != null) onClick(); };
		return card;
	}

	private static Button MakeQuickChip(string label, string icon, RoutedEventHandler onClick)
	{
		Button b = UiKit.MakeGhostButton(label, icon, onClick);
		b.Height = 30;
		b.Margin = new Thickness(0, 2, 6, 2);
		b.Padding = new Thickness(10, 0, 10, 0);
		return b;
	}

	private void OpenScanOptionsMenu()
	{
		ContextMenu menu = new ContextMenu();
		MenuItem scanAll = new MenuItem { Header = "Scan all monitored drives" };
		scanAll.Click += delegate { Action h = ScanRequested; if (h != null) h(); };
		menu.Items.Add(scanAll);

		if (_drives != null)
		{
			for (int i = 0; i < _drives.Count; i++)
			{
				DriveMetric d = _drives[i];
				if (!d.Ready) continue;
				string root = d.Root;
				MenuItem mi = new MenuItem { Header = "Scan " + root + " (" + d.Label + ")" };
				mi.Click += delegate
				{
					Action<string> h = ScanDriveRequested;
					if (h != null) h(root);
					else { Action s = ScanRequested; if (s != null) s(); }
				};
				menu.Items.Add(mi);
			}
		}

		menu.Items.Add(new Separator());
		MenuItem analyzeFolder = new MenuItem { Header = "Analyze a specific folder..." };
		analyzeFolder.Click += delegate { PromptAndAnalyzeFolder(); };
		menu.Items.Add(analyzeFolder);

		MenuItem modeInfo = new MenuItem { Header = "Scan mode: " + _lastScanModeLabel, IsEnabled = false };
		menu.Items.Add(modeInfo);

		menu.PlacementTarget = _scanMenuBtn;
		menu.Placement = PlacementMode.Bottom;
		menu.IsOpen = true;
	}

	private void PromptAndAnalyzeFolder()
	{
		if (_isDemoMode)
		{
			RaiseNavigate("Explorer");
			return;
		}
		using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
		{
			dlg.Description = "Choose a local folder to analyze (read-only)";
			dlg.ShowNewFolderButton = false;
			if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
			{
				Action<string> h = AnalyzeFolderRequested;
				if (h != null) h(dlg.SelectedPath);
			}
		}
	}

	internal void SetDemoMode(bool isDemo)
	{
		_isDemoMode = isDemo;
	}

	internal void ClearScanSummary()
	{
		_scanSummaryDetail.Text = string.Empty;
		_scanSummaryBanner.Visibility = Visibility.Collapsed;
	}

	internal void ShowScanSummary(int foldersAnalyzed, int skippedCount, long filesExamined)
	{
		_scanSummaryTitle.Text = "Scan complete";
		List<string> parts = new List<string>();
		if (filesExamined > 0) parts.Add(filesExamined.ToString("N0", CultureInfo.InvariantCulture) + " files examined");
		parts.Add(foldersAnalyzed.ToString("N0", CultureInfo.InvariantCulture) + " folders recorded");
		if (skippedCount > 0) parts.Add(skippedCount.ToString("N0", CultureInfo.InvariantCulture) + " inaccessible locations skipped");
		_scanSummaryDetail.Text = string.Join(" · ", parts.ToArray());
		_scanSummaryBanner.Visibility = Visibility.Visible;
	}

	internal void UpdateData(Settings settings, IList<DriveMetric> drives, ReportDataset report)
	{
		_settings = settings;
		_drives = drives != null ? drives.ToList() : new List<DriveMetric>();
		_report = report;
		_lastScanModeLabel = settings != null && settings.FastScanDefault ? "Fast scan (default)" : "Detailed scan";
		_selectedFolderPath = string.Empty;
		_folderInspectBar.Visibility = Visibility.Collapsed;

		if (_subtitle != null)
		{
			string scanText = report != null ? AppServices.FormatRelativeTime(report.LastScanUtc) : "Not scanned yet";
			_subtitle.Text = "See what's using your storage and what has changed.  ·  " + scanText;
		}

		UpdateMetrics();
		PopulateDriveCombo();
		RenderDrives();
		RenderRecommendations();
		RenderFolders();
	}

	private void UpdateMetrics()
	{
		int threshold = _settings != null ? _settings.LowSpacePercent : Policy.LowPercent;
		AggregateStorageSummary agg = AppServices.ComputeAggregateSummary(_drives, threshold);

		if (agg.ReadyDriveCount == 0)
		{
			_capVal.Text = "—";
			_capSub.Text = "No ready drives";
			_availVal.Text = "—";
			_availSub.Text = "Check drive connections";
			_usedVal.Text = "—";
			_usedSub.Text = "—";
			_growthVal.Text = "Unavailable";
			_growthSub.Text = "Needs 2+ scans";
			return;
		}

		_capVal.Text = AppServices.FormatGiB(agg.TotalBytes);
		_capSub.Text = agg.ReadyDriveCount == 1
			? "1 monitored drive"
			: agg.ReadyDriveCount + " monitored drives";

		_availVal.Text = AppServices.FormatGiB(agg.FreeBytes);
		_availSub.Text = agg.AvailabilitySubtitle; // Fixed: NEVER claims aggregate is low when only 1 drive is low!

		_usedVal.Text = AppServices.FormatGiB(agg.UsedBytes);
		_usedSub.Text = string.Format(CultureInfo.InvariantCulture, "{0:F1}% used overall", agg.UsedPercent);

		if (agg.HasGrowthData)
		{
			_growthVal.Text = AppServices.FormatSignedBytes((long)agg.GrowthWeekBytes);
			_growthSub.Text = agg.LowDriveCount > 0
				? (agg.LowDriveCount == 1 ? "Past 7 days · 1 drive low" : "Past 7 days · " + agg.LowDriveCount + " drives low")
				: "Past 7 days";
		}
		else
		{
			_growthVal.Text = "Unavailable";
			_growthSub.Text = "Needs 2+ scans";
		}
	}

	private void PopulateDriveCombo()
	{
		_suppressDriveEvents = true;
		_driveFilterCombo.Items.Clear();
		_driveFilterCombo.Items.Add("All drives");
		for (int i = 0; i < _drives.Count; i++)
			_driveFilterCombo.Items.Add(_drives[i].Root);

		if (string.IsNullOrEmpty(_selectedDriveRoot))
			_driveFilterCombo.SelectedIndex = 0;
		else
		{
			int idx = _driveFilterCombo.Items.IndexOf(_selectedDriveRoot);
			_driveFilterCombo.SelectedIndex = idx >= 0 ? idx : 0;
			if (idx < 0) _selectedDriveRoot = string.Empty;
		}
		_suppressDriveEvents = false;
	}

	private void RenderDrives()
	{
		_drivesHost.Children.Clear();
		_drivesCountText.Text = _drives.Count == 1 ? "1 monitored" : _drives.Count + " monitored";

		List<DriveMetric> lowDrives = _drives.Where(d => d.LowSpace).ToList();
		if (lowDrives.Count > 0)
		{
			_lowDriveAlertText.Text = lowDrives.Count == 1
				? string.Format(CultureInfo.InvariantCulture, "{0} has {1:F1}% free ({2} remaining).", lowDrives[0].Root, lowDrives[0].FreePercent, AppServices.FormatGiB(lowDrives[0].FreeBytes))
				: lowDrives.Count + " drives need attention: " + string.Join(", ", lowDrives.Select(d => d.Root).ToArray());
			_lowDriveAlert.Visibility = Visibility.Visible;
		}
		else
		{
			_lowDriveAlert.Visibility = Visibility.Collapsed;
		}

		if (_drives.Count == 0)
		{
			_drivesHost.Children.Add(UiKit.MakeEmptyState(
				"hard-drive",
				"No drives to display",
				"Run a scan or check monitored drives in Settings to see drive capacity here.",
				null,
				null));
			return;
		}

		for (int i = 0; i < _drives.Count; i++)
		{
			DriveMetric d = _drives[i];
			bool selected = string.Equals(_selectedDriveRoot, d.Root, StringComparison.OrdinalIgnoreCase);

			Border card = new Border();
			card.CornerRadius = DesignTokens.RadiusInput;
			card.Padding = new Thickness(14, 12, 14, 12);
			card.Margin = new Thickness(0, 0, 0, 10);
			card.BorderThickness = new Thickness(1);
			card.Cursor = Cursors.Hand;
			card.SetResourceReference(Border.BackgroundProperty, selected ? "SelectedBrush" : "SurfaceSecondaryBrush");
			card.SetResourceReference(Border.BorderBrushProperty, selected ? "FocusRingBrush" : "BorderSubtleBrush");

			StackPanel stack = new StackPanel();
			Grid top = new Grid { Margin = new Thickness(0, 0, 0, 10) };
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			Border iconWrap = new Border();
			iconWrap.Width = 32;
			iconWrap.Height = 32;
			iconWrap.CornerRadius = new CornerRadius(8);
			iconWrap.Margin = new Thickness(0, 0, 10, 0);
			iconWrap.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
			iconWrap.Child = IconLibrary.CreateIconElement("hard-drive", 16, "TextSecondaryBrush", 1.8);
			SetColumn(iconWrap, 0);
			top.Children.Add(iconWrap);

			StackPanel nameStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			nameStack.Children.Add(UiKit.MakeText(d.Label, 13.5, FontWeights.SemiBold, "TextPrimaryBrush"));
			nameStack.Children.Add(UiKit.MakeText(d.Root, 11.5, FontWeights.Regular, "TextMutedBrush", true));
			SetColumn(nameStack, 1);
			top.Children.Add(nameStack);

			Border badge = UiKit.MakeStatusBadge(
				!d.Ready ? "Unavailable" : (d.LowSpace ? "Needs attention" : "Healthy"),
				!d.Ready ? "critical" : (d.LowSpace ? "warning" : "success"));
			badge.VerticalAlignment = VerticalAlignment.Center;
			SetColumn(badge, 2);
			top.Children.Add(badge);
			stack.Children.Add(top);

			if (d.Ready)
			{
				string barKey = d.LowSpace ? "WarningFgBrush" : "SuccessFgBrush";
				stack.Children.Add(UiKit.MakeUsageBar(d.UsedPercent / 100.0, barKey, 6));

				Grid foot = new Grid { Margin = new Thickness(0, 8, 0, 0) };
				foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
				foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
				foot.Children.Add(UiKit.MakeText(AppServices.FormatGiB(d.FreeBytes) + " free", 12, FontWeights.Medium, "TextPrimaryBrush", true));
				TextBlock usedTot = UiKit.MakeText(AppServices.FormatGiB(d.UsedBytes) + " / " + AppServices.FormatGiB(d.TotalBytes), 11.5, FontWeights.Regular, "TextMutedBrush", true);
				SetColumn(usedTot, 1);
				foot.Children.Add(usedTot);
				stack.Children.Add(foot);
			}
			else
			{
				stack.Children.Add(UiKit.MakeText(d.StatusMessage ?? "Drive not ready.", 12, FontWeights.Regular, "TextMutedBrush"));
			}

			card.Child = stack;
			string rootKey = d.Root;
			card.MouseLeftButtonUp += delegate
			{
				_selectedDriveRoot = string.Equals(_selectedDriveRoot, rootKey, StringComparison.OrdinalIgnoreCase) ? string.Empty : rootKey;
				PopulateDriveCombo();
				RenderDrives();
				RenderFolders();
			};
			_drivesHost.Children.Add(card);
		}
	}

	private void RenderRecommendations()
	{
		_attentionHost.Children.Clear();
		List<UIElement> recs = new List<UIElement>();

		// 1. Low-space drives (real measurements only)
		for (int i = 0; i < _drives.Count; i++)
		{
			DriveMetric d = _drives[i];
			if (d.Ready && d.LowSpace)
			{
				recs.Add(BuildRecRow(
					"alert-triangle", "WarningFgBrush",
					d.Root + " is running low on space",
					string.Format(CultureInfo.InvariantCulture, "{0} remaining out of {1} ({2:F1}% free).", AppServices.FormatGiB(d.FreeBytes), AppServices.FormatGiB(d.TotalBytes), d.FreePercent),
					"Find what's using space",
					delegate { Action h = StartRecoveryRequested; if (h != null) h(); else RaiseNavigate("Cleanup"); }));
			}
		}

		// 2. Large developer folders (if report has classified dev/review items >= 500 MiB)
		if (_report != null && _report.Rows != null)
		{
			long devTotal = _report.Rows
				.Where(r => !r.Removed && r.Artifact != null &&
					(r.Artifact.Classification == ArtifactClass.Regenerable || r.Artifact.Classification == ArtifactClass.PossiblyRegenerable))
				.Sum(r => r.SizeBytes);
			if (devTotal >= 500L * 1024L * 1024L)
			{
				recs.Add(BuildRecRow(
					"code-2", "InfoFgBrush",
					"Large development folders found",
					Analysis.Format(devTotal) + " in regenerable project outputs or dependencies.",
					"Review developer files",
					delegate { RaiseNavigate("Developer"); }));
			}

			// 3. Significant growth since previous scan (>= 1 GiB)
			ReportFolderRow biggestGrowth = _report.Rows
				.Where(r => !r.Removed && r.HasPrevious && r.DeltaBytes >= 1024L * 1024L * 1024L)
				.OrderByDescending(r => r.DeltaBytes)
				.FirstOrDefault();
			if (biggestGrowth != null)
			{
				recs.Add(BuildRecRow(
					"trending-up", "TextPrimaryBrush",
					biggestGrowth.Name + " grew by " + AppServices.FormatSignedBytes(biggestGrowth.DeltaBytes),
					biggestGrowth.Path + " expanded since the previous snapshot.",
					"See what grew",
					delegate { RaiseNavigate("History"); }));
			}

			// 4. Outdated scan (> 14 days old)
			if (_report.LastScanUtc.HasValue && (DateTime.UtcNow - _report.LastScanUtc.Value).TotalDays > 14)
			{
				recs.Add(BuildRecRow(
					"clock", "TextMutedBrush",
					"Your latest report is over 2 weeks old",
					"Run a fresh read-only scan to update folder sizes and growth comparisons.",
					"Scan now",
					delegate { Action h = ScanRequested; if (h != null) h(); }));
			}
		}

		if (recs.Count == 0)
		{
			_attentionCard.Visibility = Visibility.Collapsed;
			return;
		}

		// Limit to the 3 most useful recommendations
		for (int i = 0; i < Math.Min(3, recs.Count); i++)
			_attentionHost.Children.Add(recs[i]);
		_attentionCard.Visibility = Visibility.Visible;
	}

	private static UIElement BuildRecRow(string icon, string iconBrushKey, string title, string detail, string actionLabel, Action onClick)
	{
		Border b = new Border();
		b.CornerRadius = DesignTokens.RadiusInput;
		b.Padding = new Thickness(12, 10, 12, 10);
		b.Margin = new Thickness(0, 0, 0, 6);
		b.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement ico = IconLibrary.CreateIconElement(icon, 16, iconBrushKey, 1.9);
		ico.VerticalAlignment = VerticalAlignment.Center;
		ico.Margin = new Thickness(0, 0, 12, 0);
		SetColumn(ico, 0);
		g.Children.Add(ico);

		StackPanel sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		sp.Children.Add(UiKit.MakeText(title, 13, FontWeights.SemiBold, "TextPrimaryBrush"));
		TextBlock d = UiKit.MakeText(detail, 12, FontWeights.Regular, "TextSecondaryBrush");
		d.TextTrimming = TextTrimming.CharacterEllipsis;
		sp.Children.Add(d);
		SetColumn(sp, 1);
		g.Children.Add(sp);

		Button btn = UiKit.MakeSecondaryButton(actionLabel, null, delegate { if (onClick != null) onClick(); });
		btn.Height = 32;
		btn.Margin = new Thickness(12, 0, 0, 0);
		SetColumn(btn, 2);
		g.Children.Add(btn);

		b.Child = g;
		return b;
	}

	private void OnDriveComboChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_suppressDriveEvents) return;
		string sel = _driveFilterCombo.SelectedItem as string;
		_selectedDriveRoot = (string.IsNullOrEmpty(sel) || sel == "All drives") ? string.Empty : sel;
		RenderDrives();
		RenderFolders();
	}

	private void RenderFolders()
	{
		_foldersHost.Children.Clear();
		if (_report == null || _report.Rows == null || _report.Rows.Count == 0)
		{
			_foldersHost.Children.Add(UiKit.MakeEmptyState(
				"folder",
				"No folder scan yet",
				"Click Scan now above to inspect your largest folders and track growth over time. Scanning is strictly read-only.",
				"Scan now",
				delegate { Action h = ScanRequested; if (h != null) h(); }));
			_skippedNote.Visibility = Visibility.Collapsed;
			return;
		}

		string q = (_folderSearchBox.Text ?? string.Empty).Trim();
		IEnumerable<ReportFolderRow> query = _report.Rows.Where(r => !r.Removed);
		if (!string.IsNullOrEmpty(_selectedDriveRoot))
			query = query.Where(r => string.Equals(r.DriveRoot, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase));
		if (q.Length > 0)
			query = query.Where(r => (r.Name != null && r.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
									 (r.Path != null && r.Path.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));

		bool byGrowth = _sortControl.SelectedIndex == 1;
		List<ReportFolderRow> items = (byGrowth
			? query.OrderByDescending(r => r.HasPrevious).ThenByDescending(r => r.DeltaBytes).ThenByDescending(r => r.SizeBytes)
			: query.OrderByDescending(r => r.SizeBytes))
			.Take(10)
			.ToList();

		if (items.Count == 0)
		{
			_foldersHost.Children.Add(UiKit.MakeEmptyState(
				"search",
				"No matching folders",
				"Try clearing the search box or switching to All drives.",
				null, null));
			return;
		}

		string[] pastelKeys = DesignTokens.PastelFolderKeys();
		for (int i = 0; i < items.Count; i++)
		{
			ReportFolderRow r = items[i];
			bool isSelected = !string.IsNullOrEmpty(_selectedFolderPath) &&
				string.Equals(_selectedFolderPath, r.Path, StringComparison.OrdinalIgnoreCase);
			Border row = new Border();
			row.Height = 52;
			row.Padding = new Thickness(8, 0, 8, 0);
			row.BorderThickness = new Thickness(0, 0, 0, i == items.Count - 1 ? 0 : 1);
			row.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
			if (isSelected)
				row.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
			else
				row.Background = Brushes.Transparent;
			row.Cursor = Cursors.Hand;

			Grid g = new Grid();
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });

			StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			FrameworkElement badge = UiKit.MakeFolderIconBadge(pastelKeys[i % pastelKeys.Length], 30);
			badge.Margin = new Thickness(0, 0, 12, 0);
			left.Children.Add(badge);

			StackPanel txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
			txt.Children.Add(UiKit.MakeText(r.Name, 13.5, FontWeights.Medium, "TextPrimaryBrush"));
			TextBlock parent = UiKit.MakeText(AppServices.SafeParent(r.Path), 11, FontWeights.Regular, "TextMutedBrush");
			parent.TextTrimming = TextTrimming.CharacterEllipsis;
			txt.Children.Add(parent);
			left.Children.Add(txt);
			SetColumn(left, 0);
			g.Children.Add(left);

			TextBlock sz = UiKit.MakeText(Analysis.Format(r.SizeBytes), 13.5, FontWeights.Medium, "TextPrimaryBrush", true);
			sz.HorizontalAlignment = HorizontalAlignment.Right;
			sz.VerticalAlignment = VerticalAlignment.Center;
			SetColumn(sz, 1);
			g.Children.Add(sz);

			string chgText = r.HasPrevious ? AppServices.FormatSignedBytes(r.DeltaBytes) : "—";
			string chgKey = !r.HasPrevious ? "TextMutedBrush" : (r.DeltaBytes > 0 ? "WarningFgBrush" : (r.DeltaBytes < 0 ? "SuccessFgBrush" : "TextMutedBrush"));
			TextBlock chg = UiKit.MakeText(chgText, 12.5, FontWeights.Regular, chgKey, true);
			chg.HorizontalAlignment = HorizontalAlignment.Right;
			chg.VerticalAlignment = VerticalAlignment.Center;
			SetColumn(chg, 2);
			g.Children.Add(chg);

			StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
			string p = r.Path;
			Button analyzeBtn = UiKit.MakeIconButton("search", "Analyze folder inside Explore storage", delegate
			{
				Action<string> h = AnalyzeFolderRequested;
				if (h != null) h(p);
			});
			analyzeBtn.Width = 30; analyzeBtn.Height = 30;
			acts.Children.Add(analyzeBtn);

			Button openBtn = UiKit.MakeIconButton("external-link", _isDemoMode ? "Disabled in sample data mode" : "Open in File Explorer", delegate
			{
				if (!_isDemoMode) AppServices.RevealInExplorer(p);
			});
			openBtn.Width = 30; openBtn.Height = 30;
			openBtn.IsEnabled = !_isDemoMode;
			acts.Children.Add(openBtn);
			SetColumn(acts, 3);
			g.Children.Add(acts);

			row.Child = g;
			ReportFolderRow capturedRow = r;
			row.MouseEnter += delegate
			{
				if (!string.Equals(_selectedFolderPath, p, StringComparison.OrdinalIgnoreCase))
					row.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
			};
			row.MouseLeave += delegate
			{
				if (string.Equals(_selectedFolderPath, p, StringComparison.OrdinalIgnoreCase))
					row.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
				else
					row.Background = Brushes.Transparent;
			};
			row.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
			{
				if (e.ClickCount == 2)
				{
					Action<string> h = AnalyzeFolderRequested;
					if (h != null) h(p);
				}
				else
				{
					_selectedFolderPath = p;
					string deltaPart = capturedRow.HasPrevious ? (" · Change: " + AppServices.FormatSignedBytes(capturedRow.DeltaBytes)) : string.Empty;
					_folderInspectTitle.Text = capturedRow.Name + " · " + Analysis.Format(capturedRow.SizeBytes) + deltaPart;
					_folderInspectDetail.Text = capturedRow.Path + "  (double-click to explore inside)";
					_folderInspectBar.Visibility = Visibility.Visible;
					RenderFolders();
				}
			};
			_foldersHost.Children.Add(row);
		}

		if (_report.SkippedCount > 0)
		{
			_skippedNote.Text = _report.SkippedCount + " protected or inaccessible locations were skipped safely during this scan.";
			_skippedNote.Visibility = Visibility.Visible;
		}
		else
		{
			_skippedNote.Visibility = Visibility.Collapsed;
		}
	}

	internal void SetScanningState(bool scanning, long filesScanned)
	{
		_isScanning = scanning;
		_scanMenuBtn.IsEnabled = !scanning;
		if (scanning)
		{
			_scanProgressText.Text = filesScanned > 0 ? "Scanning... " + filesScanned.ToString("N0", CultureInfo.InvariantCulture) + " files" : "Starting scan...";
			_scanProgressText.Visibility = Visibility.Visible;
			StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			sp.Children.Add(IconLibrary.CreateIconElement("square", 14, "PrimaryBtnFgBrush", 2.0));
			TextBlock t = new TextBlock { Text = "Cancel scan", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
			sp.Children.Add(t);
			_scanBtn.Content = sp;
		}
		else
		{
			_scanProgressText.Visibility = Visibility.Collapsed;
			StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			sp.Children.Add(IconLibrary.CreateIconElement("refresh-cw", 15, "PrimaryBtnFgBrush", 2.0));
			TextBlock t = new TextBlock { Text = "Scan now", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
			sp.Children.Add(t);
			_scanBtn.Content = sp;
		}
	}

	internal void FocusSearch()
	{
		_folderSearchBox.Focus();
		_folderSearchBox.SelectAll();
	}

	internal FrameworkElement GetSpotlightTarget(string key)
	{
		if (key == "dashboard.metrics") return _metricsGrid;
		if (key == "dashboard.drives") return _drivesHost;
		if (key == "dashboard.scan") return _scanBtn;
		if (key == "dashboard.folders") return _foldersHost;
		return null;
	}

	private void RaiseNavigate(string page)
	{
		Action<string> h = NavigateRequested;
		if (h != null) h(page);
	}

	private static TextBlock FindSubtitle(Grid header)
	{
		if (header == null || header.Children.Count == 0) return null;
		StackPanel sp = header.Children[0] as StackPanel;
		if (sp != null && sp.Children.Count >= 2)
			return sp.Children[1] as TextBlock;
		return null;
	}
}
