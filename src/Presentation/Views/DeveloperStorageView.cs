using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Dedicated Developer Storage view organized by expandable ecosystem groups.
// Built from real ReportDataset rows classified with DevIntel.Classify.
// Strictly read-only: never deletes files and never claims everything is safe to remove.
internal sealed class DeveloperStorageView : Grid
{
	private static readonly string[] CanonicalGroups = new string[]
	{
		"JavaScript / TypeScript",
		"Python",
		"Rust",
		"Java / Android",
		".NET",
		"Docker / Virtualization",
		"Other"
	};

	private readonly TextBox _searchBox;
	private readonly WrapPanel _summaryRow;
	private readonly StackPanel _groupsHost;
	private readonly ContentControl _drawerHost;

	private Settings _settings;
	private ReportDataset _report;
	private List<ReportFolderRow> _devRows = new List<ReportFolderRow>();
	private ReportFolderRow _selectedRow;
	private bool _isDemoMode;
	private readonly Dictionary<string, bool> _expandedState = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

	internal event Action<string> AnalyzeFolderRequested;
	internal event Action<string> NavigateRequested;
	internal event Action<string, string> ToastRequested;

	internal DeveloperStorageView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Header
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Summary chips
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2: Groups + Drawer

		// Header right actions: Search box + Analyze folder
		StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

		Grid searchWrap = new Grid { Width = 240, Margin = new Thickness(0, 0, 10, 0) };
		_searchBox = new TextBox();
		_searchBox.Style = UiKit.FindStyle("SwTextBox");
		_searchBox.Height = 38;
		_searchBox.Padding = new Thickness(32, 0, 10, 0);
		_searchBox.ToolTip = "Filter developer artifacts by folder, project, ecosystem, or path";
		AutomationProperties.SetName(_searchBox, "Filter developer storage");
		_searchBox.TextChanged += delegate { RenderGroups(); };
		searchWrap.Children.Add(_searchBox);

		FrameworkElement searchIcon = IconLibrary.CreateIconElement("search", 15, "TextMutedBrush", 1.8);
		searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
		searchIcon.VerticalAlignment = VerticalAlignment.Center;
		searchIcon.Margin = new Thickness(10, 0, 0, 0);
		searchIcon.IsHitTestVisible = false;
		searchWrap.Children.Add(searchIcon);
		actions.Children.Add(searchWrap);

		Button analyzeBtn = UiKit.MakePrimaryButton("Analyze folder", "folder-open", OnAnalyzeFolderClicked);
		actions.Children.Add(analyzeBtn);

		UIElement header = UiKit.MakePageHeader(
			"Developer Storage",
			"Generated build outputs, dependencies, and package caches grouped by ecosystem. Inspect recovery requirements before removing anything.",
			actions);
		SetRow(header, 0);
		Children.Add(header);

		// Summary chips row
		_summaryRow = new WrapPanel();
		_summaryRow.Margin = new Thickness(0, 0, 0, 16);
		SetRow(_summaryRow, 1);
		Children.Add(_summaryRow);

		// Body: expandable groups + right-side DetailsDrawer
		Grid body = new Grid();
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_groupsHost = new StackPanel();
		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		sv.Padding = new Thickness(0, 0, 6, 0);
		sv.Content = _groupsHost;
		SetColumn(sv, 0);
		body.Children.Add(sv);

		_drawerHost = new ContentControl();
		_drawerHost.Width = 360;
		_drawerHost.Margin = new Thickness(16, 0, 0, 0);
		_drawerHost.Visibility = Visibility.Collapsed;
		SetColumn(_drawerHost, 1);
		body.Children.Add(_drawerHost);

		SetRow(body, 2);
		Children.Add(body);

		RenderGroups();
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
		Action<string, string> h = ToastRequested;
		if (h != null)
			h(reason, "info");
		return false;
	}

	internal void SetDemoMode(bool isDemo)
	{
		_isDemoMode = isDemo;
	}

	internal void FocusSearch()
	{
		_searchBox.Focus();
		_searchBox.SelectAll();
	}

	internal void UpdateData(Settings settings, ReportDataset report)
	{
		_settings = settings;
		_report = report;
		_devRows.Clear();
		_selectedRow = null;
		_drawerHost.Visibility = Visibility.Collapsed;

		if (_report != null && _report.Rows != null)
		{
			for (int i = 0; i < _report.Rows.Count; i++)
			{
				ReportFolderRow row = _report.Rows[i];
				if (row == null || row.Removed || string.IsNullOrEmpty(row.Path))
					continue;
				if (row.Artifact == null)
					row.Artifact = DevIntel.Classify(row.Path, row.Name, AppServices.SafeParent(row.Path));
				if (row.Artifact != null && row.Artifact.Classification != ArtifactClass.Unknown)
					_devRows.Add(row);
			}
		}

		// Touch _settings cleanly to respect exclusion context if needed
		if (_settings != null && _settings.ExcludedPaths != null && _settings.ExcludedPaths.Count > 0)
		{
			List<ReportFolderRow> kept = new List<ReportFolderRow>();
			for (int i = 0; i < _devRows.Count; i++)
			{
				if (!_settings.IsExcluded(_devRows[i].Path))
					kept.Add(_devRows[i]);
			}
			_devRows = kept;
		}

		RenderGroups();
	}

	private void OnAnalyzeFolderClicked(object sender, RoutedEventArgs e)
	{
		if (!GuardSampleMode("browse folders"))
			return;
		using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
		{
			dlg.Description = "Choose a developer folder to analyze in Storage Explorer";
			dlg.ShowNewFolderButton = false;
			if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
			{
				Action<string> h = AnalyzeFolderRequested;
				if (h != null)
					h(dlg.SelectedPath);
			}
		}
	}

	private void RenderGroups()
	{
		_summaryRow.Children.Clear();
		_groupsHost.Children.Clear();

		if (_devRows.Count == 0)
		{
			AddSummaryChip("0 ecosystems", "neutral");
			AddSummaryChip("0 B measured", "neutral");
			string desc = _report == null || !_report.LastScanUtc.HasValue
				? "Run a drive scan from Overview or analyze a project folder to surface build outputs, dependencies, and shared package caches."
				: "No recognized developer artifacts, package caches, or virtualization disks were found in the latest scan.";
			_groupsHost.Children.Add(UiKit.MakeEmptyState(
				"code-2",
				"No developer storage found",
				desc,
				"Analyze folder",
				OnAnalyzeFolderClicked));
			return;
		}

		string query = (_searchBox.Text ?? string.Empty).Trim();
		Dictionary<string, List<ReportFolderRow>> grouped = new Dictionary<string, List<ReportFolderRow>>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < CanonicalGroups.Length; i++)
			grouped[CanonicalGroups[i]] = new List<ReportFolderRow>();

		long totalBytes = 0;
		int regenerableCount = 0;
		int protectedOrManagedCount = 0;
		int filteredCount = 0;

		for (int i = 0; i < _devRows.Count; i++)
		{
			ReportFolderRow row = _devRows[i];
			string groupName = MapEcosystemGroup(row.Artifact.Ecosystem);
			string projectName = GetProjectName(row.Path);

			if (query.Length > 0)
			{
				bool matches =
					(row.Name != null && row.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(row.Path != null && row.Path.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(projectName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(groupName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(DevIntel.FormatClass(row.Artifact.Classification).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
				if (!matches)
					continue;
			}

			filteredCount++;
			totalBytes += row.SizeBytes;
			if (row.Artifact.Classification == ArtifactClass.Regenerable ||
				row.Artifact.Classification == ArtifactClass.PossiblyRegenerable)
			{
				regenerableCount++;
			}
			else if (row.Artifact.Classification == ArtifactClass.Protected ||
				row.Artifact.Classification == ArtifactClass.ApplicationManaged)
			{
				protectedOrManagedCount++;
			}

			grouped[groupName].Add(row);
		}

		int activeEcosystems = 0;
		for (int i = 0; i < CanonicalGroups.Length; i++)
		{
			if (grouped[CanonicalGroups[i]].Count > 0)
				activeEcosystems++;
		}

		AddSummaryChip(activeEcosystems.ToString(CultureInfo.InvariantCulture) + (activeEcosystems == 1 ? " ecosystem" : " ecosystems"), "neutral");
		AddSummaryChip(Analysis.Format(totalBytes) + " measured", "blue");
		AddSummaryChip(regenerableCount.ToString(CultureInfo.InvariantCulture) + " regenerable", "sage");
		AddSummaryChip(protectedOrManagedCount.ToString(CultureInfo.InvariantCulture) + " protected / app-managed", protectedOrManagedCount > 0 ? "warning" : "neutral");

		if (filteredCount == 0)
		{
			_groupsHost.Children.Add(UiKit.MakeEmptyState(
				"search",
				"No artifacts match your filter",
				"Try searching for a different ecosystem, project name, or classification.",
				"Clear filter",
				delegate { _searchBox.Text = string.Empty; }));
			return;
		}

		for (int i = 0; i < CanonicalGroups.Length; i++)
		{
			string groupName = CanonicalGroups[i];
			List<ReportFolderRow> items = grouped[groupName];
			if (items.Count == 0)
				continue;

			items.Sort(CompareRowsBySizeDesc);
			_groupsHost.Children.Add(BuildEcosystemCard(groupName, items));
		}
	}

	private Border BuildEcosystemCard(string groupName, List<ReportFolderRow> items)
	{
		long groupBytes = 0;
		for (int i = 0; i < items.Count; i++)
			groupBytes += items[i].SizeBytes;

		bool isExpanded;
		if (!_expandedState.TryGetValue(groupName, out isExpanded))
		{
			isExpanded = true;
			_expandedState[groupName] = true;
		}

		StackPanel outer = new StackPanel();

		// Header row (clickable toggle)
		Border headerBd = new Border();
		headerBd.Padding = new Thickness(18, 14, 18, 14);
		headerBd.Cursor = Cursors.Hand;
		headerBd.Background = Brushes.Transparent;
		headerBd.MouseEnter += delegate { headerBd.SetResourceReference(Border.BackgroundProperty, "HoverBrush"); };
		headerBd.MouseLeave += delegate { headerBd.Background = Brushes.Transparent; };

		Grid hg = new Grid();
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Chevron
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Icon badge
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Name + count
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Total size

		FrameworkElement chevron = IconLibrary.CreateIconElement(isExpanded ? "chevron-down" : "chevron-right", 16, "TextSecondaryBrush", 1.8);
		chevron.VerticalAlignment = VerticalAlignment.Center;
		chevron.Margin = new Thickness(0, 0, 10, 0);
		SetColumn(chevron, 0);
		hg.Children.Add(chevron);

		Border ecoBadge = new Border();
		ecoBadge.Width = 30;
		ecoBadge.Height = 30;
		ecoBadge.CornerRadius = new CornerRadius(8);
		ecoBadge.Margin = new Thickness(0, 0, 12, 0);
		ecoBadge.SetResourceReference(Border.BackgroundProperty, GetEcosystemBrushKey(groupName));
		FrameworkElement ecoIcon = IconLibrary.CreateIconElement(GetEcosystemIcon(groupName), 15, "BrandCardInkBrush", 1.8);
		ecoIcon.HorizontalAlignment = HorizontalAlignment.Center;
		ecoIcon.VerticalAlignment = VerticalAlignment.Center;
		ecoBadge.Child = ecoIcon;
		SetColumn(ecoBadge, 1);
		hg.Children.Add(ecoBadge);

		StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		titleStack.Children.Add(UiKit.MakeText(groupName, 14.5, FontWeights.SemiBold, "TextPrimaryBrush", false));
		string itemLabel = items.Count.ToString(CultureInfo.InvariantCulture) + (items.Count == 1 ? " folder" : " folders");
		titleStack.Children.Add(UiKit.MakeText(itemLabel, 12, FontWeights.Normal, "TextMutedBrush", false));
		SetColumn(titleStack, 2);
		hg.Children.Add(titleStack);

		TextBlock totalTb = UiKit.MakeText(Analysis.Format(groupBytes), 14, FontWeights.SemiBold, "TextPrimaryBrush", true);
		totalTb.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(totalTb, 3);
		hg.Children.Add(totalTb);

		headerBd.Child = hg;

		StackPanel itemsPanel = new StackPanel();
		itemsPanel.Visibility = isExpanded ? Visibility.Visible : Visibility.Collapsed;

		for (int i = 0; i < items.Count; i++)
		{
			Border sep = new Border { Height = 1 };
			sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
			itemsPanel.Children.Add(sep);
			itemsPanel.Children.Add(BuildArtifactRow(items[i]));
		}

		string capturedGroup = groupName;
		headerBd.MouseLeftButtonUp += delegate
		{
			bool next = !_expandedState[capturedGroup];
			_expandedState[capturedGroup] = next;
			itemsPanel.Visibility = next ? Visibility.Visible : Visibility.Collapsed;
			hg.Children.Remove(chevron);
			chevron = IconLibrary.CreateIconElement(next ? "chevron-down" : "chevron-right", 16, "TextSecondaryBrush", 1.8);
			chevron.VerticalAlignment = VerticalAlignment.Center;
			chevron.Margin = new Thickness(0, 0, 10, 0);
			SetColumn(chevron, 0);
			hg.Children.Add(chevron);
		};

		outer.Children.Add(headerBd);
		outer.Children.Add(itemsPanel);

		Border card = UiKit.MakeSectionCard(outer, new Thickness(0));
		card.Margin = new Thickness(0, 0, 0, 12);
		card.ClipToBounds = true;
		return card;
	}

	private Border BuildArtifactRow(ReportFolderRow row)
	{
		bool isSelected = _selectedRow != null && string.Equals(_selectedRow.Path, row.Path, StringComparison.OrdinalIgnoreCase);

		Border bd = new Border();
		bd.Padding = new Thickness(18, 12, 18, 12);
		bd.Cursor = Cursors.Hand;
		if (isSelected)
			bd.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
		else
			bd.Background = Brushes.Transparent;

		bd.MouseEnter += delegate
		{
			if (_selectedRow == null || !string.Equals(_selectedRow.Path, row.Path, StringComparison.OrdinalIgnoreCase))
				bd.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
		};
		bd.MouseLeave += delegate
		{
			if (_selectedRow == null || !string.Equals(_selectedRow.Path, row.Path, StringComparison.OrdinalIgnoreCase))
				bd.Background = Brushes.Transparent;
		};
		bd.MouseLeftButtonUp += delegate
		{
			_selectedRow = row;
			ShowDetailsDrawer(row);
			RenderGroups();
		};

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Folder + project
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Classification badge
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Recovery icon
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(148) }); // Modified
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) }); // Size

		// Folder + project
		StackPanel nameStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
		TextBlock nameTb = UiKit.MakeText(row.Name ?? string.Empty, 13.5, FontWeights.Medium, "TextPrimaryBrush", false);
		nameTb.TextTrimming = TextTrimming.CharacterEllipsis;
		nameStack.Children.Add(nameTb);

		string projectName = GetProjectName(row.Path);
		TextBlock projTb = UiKit.MakeText(projectName, 11.5, FontWeights.Normal, "TextMutedBrush", false);
		projTb.TextTrimming = TextTrimming.CharacterEllipsis;
		projTb.ToolTip = row.Path;
		nameStack.Children.Add(projTb);

		SetColumn(nameStack, 0);
		g.Children.Add(nameStack);

		// Classification badge
		Border badge = UiKit.MakeStatusBadge(
			DevIntel.FormatClass(row.Artifact.Classification),
			GetArtifactTone(row.Artifact.Classification));
		badge.Margin = new Thickness(0, 0, 12, 0);
		SetColumn(badge, 1);
		g.Children.Add(badge);

		// Recovery indicator (internet vs local rebuild)
		StackPanel recPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), Width = 128 };
		bool needsNet = row.Artifact.RequiresInternetToRestore;
		FrameworkElement recIcon = IconLibrary.CreateIconElement(needsNet ? "download" : "refresh-cw", 13, "TextMutedBrush", 1.8);
		recIcon.VerticalAlignment = VerticalAlignment.Center;
		recIcon.Margin = new Thickness(0, 0, 6, 0);
		recPanel.Children.Add(recIcon);
		TextBlock recTb = UiKit.MakeText(needsNet ? "Requires internet" : "Local rebuild", 11.5, FontWeights.Normal, "TextSecondaryBrush", false);
		recTb.VerticalAlignment = VerticalAlignment.Center;
		recPanel.Children.Add(recTb);
		recPanel.ToolTip = needsNet
			? "Restoring this folder after removal requires downloading packages from the internet."
			: "This folder can be regenerated locally by rebuilding the project.";
		SetColumn(recPanel, 2);
		g.Children.Add(recPanel);

		// Modified timestamp
		TextBlock modTb = UiKit.MakeText(Inspector.FormatTimestamp(row.ModifiedFileTimeUtc), 11.5, FontWeights.Normal, "TextMutedBrush", true);
		modTb.VerticalAlignment = VerticalAlignment.Center;
		modTb.HorizontalAlignment = HorizontalAlignment.Right;
		modTb.Margin = new Thickness(0, 0, 12, 0);
		SetColumn(modTb, 3);
		g.Children.Add(modTb);

		// Size
		TextBlock sizeTb = UiKit.MakeText(Analysis.Format(row.SizeBytes), 13, FontWeights.SemiBold, "TextPrimaryBrush", true);
		sizeTb.VerticalAlignment = VerticalAlignment.Center;
		sizeTb.HorizontalAlignment = HorizontalAlignment.Right;
		SetColumn(sizeTb, 4);
		g.Children.Add(sizeTb);

		bd.Child = g;
		return bd;
	}

	private void ShowDetailsDrawer(ReportFolderRow row)
	{
		if (row == null || row.Artifact == null)
		{
			_drawerHost.Visibility = Visibility.Collapsed;
			return;
		}

		ArtifactInfo info = row.Artifact;
		StackPanel body = new StackPanel();

		// Title + badge
		TextBlock titleTb = UiKit.MakeText(row.Name ?? string.Empty, 16, FontWeights.SemiBold, "TextPrimaryBrush", false);
		titleTb.TextWrapping = TextWrapping.Wrap;
		body.Children.Add(titleTb);

		TextBlock projTb = UiKit.MakeText(GetProjectName(row.Path) + " · " + Analysis.Format(row.SizeBytes), 12.5, FontWeights.Medium, "TextSecondaryBrush", false);
		projTb.Margin = new Thickness(0, 2, 0, 10);
		body.Children.Add(projTb);

		Border clsBadge = UiKit.MakeStatusBadge(DevIntel.FormatClass(info.Classification), GetArtifactTone(info.Classification));
		clsBadge.Margin = new Thickness(0, 0, 0, 14);
		body.Children.Add(clsBadge);

		// Full path box
		Border pathBox = new Border();
		pathBox.CornerRadius = DesignTokens.RadiusTooltip;
		pathBox.Padding = new Thickness(10, 8, 10, 8);
		pathBox.Margin = new Thickness(0, 0, 0, 14);
		pathBox.BorderThickness = new Thickness(1);
		pathBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		pathBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		TextBlock pathTb = UiKit.MakeText(row.Path ?? string.Empty, 11.5, FontWeights.Normal, "TextPrimaryBrush", true);
		pathTb.TextWrapping = TextWrapping.Wrap;
		pathBox.Child = pathTb;
		body.Children.Add(pathBox);

		AddSectionText(body, "Why this folder exists", info.WhyExists);
		AddSectionText(body, "Created by", info.GeneratedBy);

		// Key properties
		AddKvRow(body, "Ecosystem", info.Ecosystem ?? "Other");
		AddKvRow(body, "Internet to restore", info.RequiresInternetToRestore ? "Yes (downloads required)" : "No (local rebuild)");
		AddKvRow(body, "Shared across projects", info.SharedAcrossProjects ? "Yes (shared store / cache)" : "No (project-local)");
		AddKvRow(body, "Last modified", Inspector.FormatTimestamp(row.ModifiedFileTimeUtc));

		// Impact
		Border impactBox = new Border();
		impactBox.CornerRadius = DesignTokens.RadiusTooltip;
		impactBox.Padding = new Thickness(10, 8, 10, 8);
		impactBox.Margin = new Thickness(0, 8, 0, 12);
		impactBox.SetResourceReference(Border.BackgroundProperty, info.Classification == ArtifactClass.Protected ? "CriticalBgBrush" : "WarningBgBrush");
		TextBlock impTb = UiKit.MakeText(
			"Removal impact: " + (info.RemovalImpact ?? "Verify project state before removing."),
			12,
			FontWeights.Normal,
			info.Classification == ArtifactClass.Protected ? "CriticalFgBrush" : "WarningFgBrush",
			false);
		impTb.TextWrapping = TextWrapping.Wrap;
		impactBox.Child = impTb;
		body.Children.Add(impactBox);

		// Read-only official command
		if (!string.IsNullOrEmpty(info.OfficialCleanupCommand))
		{
			TextBlock cmdHdr = UiKit.MakeText("Official command (read-only reference)", 11.5, FontWeights.SemiBold, "TextMutedBrush", false);
			cmdHdr.Margin = new Thickness(0, 4, 0, 4);
			body.Children.Add(cmdHdr);

			Border cmdBox = new Border();
			cmdBox.CornerRadius = DesignTokens.RadiusTooltip;
			cmdBox.Padding = new Thickness(10, 8, 10, 8);
			cmdBox.Margin = new Thickness(0, 0, 0, 14);
			cmdBox.BorderThickness = new Thickness(1);
			cmdBox.SetResourceReference(Border.BackgroundProperty, "InputBgBrush");
			cmdBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
			TextBlock cmdTb = UiKit.MakeText(info.OfficialCleanupCommand, 11.5, FontWeights.Normal, "TextPrimaryBrush", true);
			cmdTb.TextWrapping = TextWrapping.Wrap;
			cmdBox.Child = cmdTb;
			body.Children.Add(cmdBox);
		}

		// Actions (strictly read-only here; Cleanup Center handles explicit Recycle Bin approval)
		StackPanel actions = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };

		Button copyBtn = UiKit.MakeSecondaryButton("Copy path", "copy", delegate { AppServices.CopyToClipboard(row.Path); });
		copyBtn.Margin = new Thickness(0, 0, 0, 8);
		copyBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
		actions.Children.Add(copyBtn);

		Button revealBtn = UiKit.MakeSecondaryButton("Reveal in Explorer", "external-link", delegate
		{
			if (!GuardSampleMode("open File Explorer"))
				return;
			AppServices.RevealInExplorer(row.Path);
		});
		revealBtn.Margin = new Thickness(0, 0, 0, 8);
		revealBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
		actions.Children.Add(revealBtn);

		Button analyzeBtn = UiKit.MakeSecondaryButton("Analyze in Explorer", "folder-open", delegate
		{
			Action<string> h = AnalyzeFolderRequested;
			if (h != null)
				h(row.Path);
		});
		analyzeBtn.Margin = new Thickness(0, 0, 0, 8);
		analyzeBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
		actions.Children.Add(analyzeBtn);

		if (row.IsCleanupEligible)
		{
			Button cleanupBtn = UiKit.MakePrimaryButton("Review in Cleanup Center", "shield-check", delegate
			{
				Action<string> nav = NavigateRequested;
				if (nav != null)
					nav("Cleanup");
			});
			cleanupBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
			actions.Children.Add(cleanupBtn);
		}

		body.Children.Add(actions);

		_drawerHost.Content = UiKit.MakeDetailsDrawer("Artifact details", body, delegate
		{
			_selectedRow = null;
			_drawerHost.Visibility = Visibility.Collapsed;
			RenderGroups();
		});
		_drawerHost.Visibility = Visibility.Visible;
	}

	private void AddSummaryChip(string text, string tone)
	{
		Border chip = UiKit.MakeStatusBadge(text, tone);
		chip.Padding = new Thickness(12, 6, 12, 6);
		chip.Margin = new Thickness(0, 0, 8, 6);
		_summaryRow.Children.Add(chip);
	}

	private static void AddSectionText(StackPanel parent, string label, string content)
	{
		if (string.IsNullOrEmpty(content))
			return;
		TextBlock l = UiKit.MakeText(label, 11.5, FontWeights.SemiBold, "TextMutedBrush", false);
		l.Margin = new Thickness(0, 0, 0, 2);
		parent.Children.Add(l);

		TextBlock c = UiKit.MakeText(content, 12.5, FontWeights.Normal, "TextPrimaryBrush", false);
		c.TextWrapping = TextWrapping.Wrap;
		c.Margin = new Thickness(0, 0, 0, 12);
		parent.Children.Add(c);
	}

	private static void AddKvRow(StackPanel parent, string label, string value)
	{
		Grid g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock l = UiKit.MakeText(label, 12, FontWeights.Normal, "TextMutedBrush", false);
		SetColumn(l, 0);
		g.Children.Add(l);

		TextBlock v = UiKit.MakeText(value ?? string.Empty, 12, FontWeights.Medium, "TextPrimaryBrush", false);
		v.Margin = new Thickness(10, 0, 0, 0);
		SetColumn(v, 1);
		g.Children.Add(v);

		parent.Children.Add(g);
	}

	private static string MapEcosystemGroup(string ecosystem)
	{
		if (string.IsNullOrEmpty(ecosystem))
			return "Other";
		if (string.Equals(ecosystem, "JavaScript / TypeScript", StringComparison.OrdinalIgnoreCase))
			return "JavaScript / TypeScript";
		if (string.Equals(ecosystem, "Python", StringComparison.OrdinalIgnoreCase))
			return "Python";
		if (string.Equals(ecosystem, "Rust", StringComparison.OrdinalIgnoreCase))
			return "Rust";
		if (string.Equals(ecosystem, "Java / Android", StringComparison.OrdinalIgnoreCase))
			return "Java / Android";
		if (string.Equals(ecosystem, ".NET", StringComparison.OrdinalIgnoreCase))
			return ".NET";
		if (ecosystem.IndexOf("Docker", StringComparison.OrdinalIgnoreCase) >= 0 ||
			ecosystem.IndexOf("WSL", StringComparison.OrdinalIgnoreCase) >= 0 ||
			ecosystem.IndexOf("Container", StringComparison.OrdinalIgnoreCase) >= 0 ||
			ecosystem.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0)
			return "Docker / Virtualization";
		return "Other";
	}

	private static string GetEcosystemBrushKey(string group)
	{
		if (group == "JavaScript / TypeScript") return "BrandButterYellowBrush";
		if (group == "Python") return "BrandPowderBlueBrush";
		if (group == "Rust") return "BrandSoftSageBrush";
		if (group == "Java / Android") return "BrandSoftSageBrush";
		if (group == ".NET") return "BrandMistLavenderBrush";
		if (group == "Docker / Virtualization") return "BrandPowderBlueBrush";
		return "BrandMistLavenderBrush";
	}

	private static string GetEcosystemIcon(string group)
	{
		if (group == "Docker / Virtualization") return "layers";
		if (group == "Other") return "database";
		return "code-2";
	}

	private static string GetProjectName(string path)
	{
		string parent = AppServices.SafeParent(path);
		if (string.IsNullOrEmpty(parent))
			return string.Empty;
		string name = Path.GetFileName(parent.TrimEnd('\\'));
		return string.IsNullOrEmpty(name) ? parent : name;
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

	private static int CompareRowsBySizeDesc(ReportFolderRow a, ReportFolderRow b)
	{
		int cmp = b.SizeBytes.CompareTo(a.SizeBytes);
		if (cmp != 0) return cmp;
		return StringComparer.OrdinalIgnoreCase.Compare(a.Path ?? string.Empty, b.Path ?? string.Empty);
	}
}
