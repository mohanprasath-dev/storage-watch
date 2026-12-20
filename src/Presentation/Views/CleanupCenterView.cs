using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

// Review cleanup view prioritizing user trust, explicit eligibility explanations,
// safe in-app allowed project folder management, and per-folder Recycle Bin confirmation.
internal sealed class CleanupCenterView : Grid
{
	private readonly ComboBox _filterCombo;
	private readonly TextBox _searchBox;
	private readonly StackPanel _listHost;
	private readonly ContentControl _drawerHost;
	private readonly WrapPanel _summaryRow;
	private readonly Border _allowlistPanel;
	private readonly StackPanel _allowlistHost;
	private readonly TextBlock _allowlistError;

	private Settings _settings;
	private ReportDataset _report;
	private List<ReportFolderRow> _allCandidates = new List<ReportFolderRow>();
	private ReportFolderRow _selected;
	private Window _owner;
	private bool _isDemoMode;
	private bool _showAllowlist;

	internal event Action<string> AnalyzeFolderRequested;
	internal event Action ScanRequested;
	internal event Action<string, string> ToastRequested;
	internal event Action CleanupCompleted;
	internal event Action StartRecoveryRequested;
	internal event Action OpenHelpRequested;

	internal CleanupCenterView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Header
		StackPanel headerActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

		Button allowBtn = UiKit.MakeSecondaryButton("Allowed project folders", "folder-open", delegate
		{
			_showAllowlist = !_showAllowlist;
			_allowlistPanel.Visibility = _showAllowlist ? Visibility.Visible : Visibility.Collapsed;
			if (_showAllowlist) RenderAllowlist();
		});
		allowBtn.Margin = new Thickness(0, 0, 8, 0);
		allowBtn.ToolTip = "Manage which project folders are approved for safe Recycle Bin review";
		headerActions.Children.Add(allowBtn);

		Button wizardBtn = UiKit.MakeSecondaryButton("Help me free up space", "sparkles", delegate
		{
			Action h = StartRecoveryRequested;
			if (h != null) h();
		});
		wizardBtn.Margin = new Thickness(0, 0, 8, 0);
		headerActions.Children.Add(wizardBtn);

		Button simBtn = UiKit.MakeGhostButton("Preview dialog", "shield-check", delegate { ShowSimulatedTutorialExample(); });
		simBtn.ToolTip = "Safely preview the Recycle Bin confirmation dialog using an isolated example";
		headerActions.Children.Add(simBtn);

		Button helpBtn = UiKit.MakeIconButton("help-circle", "Help for Review cleanup (F1)", delegate
		{
			Action h = OpenHelpRequested;
			if (h != null) h();
		});
		helpBtn.Margin = new Thickness(4, 0, 0, 0);
		headerActions.Children.Add(helpBtn);

		UIElement header = UiKit.MakePageHeader(
			"Review cleanup",
			"Inspect potential cleanup items safely. Nothing is ever deleted automatically.",
			headerActions);
		SetRow(header, 0);
		Children.Add(header);

		// Safety guarantee notice strip
		Border safetyBanner = new Border();
		safetyBanner.CornerRadius = DesignTokens.RadiusInput;
		safetyBanner.Padding = new Thickness(14, 10, 14, 10);
		safetyBanner.Margin = new Thickness(0, 14, 0, 10);
		safetyBanner.BorderThickness = new Thickness(1);
		safetyBanner.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		safetyBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid sg = new Grid();
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		FrameworkElement shield = IconLibrary.CreateIconElement("shield-check", 16, "SuccessFgBrush", 1.8);
		shield.VerticalAlignment = VerticalAlignment.Center;
		shield.Margin = new Thickness(0, 0, 10, 0);
		SetColumn(shield, 0);
		sg.Children.Add(shield);

		TextBlock st = UiKit.MakeText(
			"Every cleanup action requires your explicit approval, revalidates eligibility immediately beforehand, and sends only to the Windows Recycle Bin. Recycled files continue using space until you empty the Recycle Bin.",
			12.5, FontWeights.Regular, "TextSecondaryBrush");
		st.TextWrapping = TextWrapping.Wrap;
		st.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(st, 1);
		sg.Children.Add(st);
		safetyBanner.Child = sg;
		SetRow(safetyBanner, 1);
		Children.Add(safetyBanner);

		// Expandable in-app Allowed Project Folders manager (replaces manual cleanup-roots.txt editing!)
		_allowlistPanel = new Border();
		_allowlistPanel.CornerRadius = DesignTokens.RadiusPanel;
		_allowlistPanel.Padding = new Thickness(16, 14, 16, 14);
		_allowlistPanel.Margin = new Thickness(0, 0, 0, 12);
		_allowlistPanel.BorderThickness = new Thickness(1);
		_allowlistPanel.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		_allowlistPanel.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
		_allowlistPanel.Visibility = Visibility.Collapsed;

		StackPanel alWrap = new StackPanel();
		Grid alTop = new Grid();
		alTop.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		alTop.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		StackPanel alTitle = new StackPanel();
		alTitle.Children.Add(UiKit.MakeText("Allowed project folders", 14, FontWeights.SemiBold, "TextPrimaryBrush"));
		alTitle.Children.Add(UiKit.MakeText(
			"Only verified regenerable folders (node_modules, target, .next) inside these directories can be reviewed for Recycle Bin cleanup. Whole drives, your user profile, and OS folders are blocked.",
			12, FontWeights.Regular, "TextSecondaryBrush"));
		alTop.Children.Add(alTitle);

		StackPanel alBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		Button addRootBtn = UiKit.MakePrimaryButton("Add project folder...", "plus", delegate { AddAllowedFolder(); });
		addRootBtn.Height = 34;
		addRootBtn.Margin = new Thickness(12, 0, 6, 0);
		alBtns.Children.Add(addRootBtn);
		Button closeAl = UiKit.MakeIconButton("x", "Close panel", delegate
		{
			_showAllowlist = false;
			_allowlistPanel.Visibility = Visibility.Collapsed;
		});
		closeAl.Width = 30; closeAl.Height = 30;
		alBtns.Children.Add(closeAl);
		SetColumn(alBtns, 1);
		alTop.Children.Add(alBtns);
		alWrap.Children.Add(alTop);

		_allowlistError = UiKit.MakeText(string.Empty, 12, FontWeights.Medium, "CriticalFgBrush");
		_allowlistError.Margin = new Thickness(0, 8, 0, 0);
		_allowlistError.Visibility = Visibility.Collapsed;
		alWrap.Children.Add(_allowlistError);

		_allowlistHost = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
		alWrap.Children.Add(_allowlistHost);
		_allowlistPanel.Child = alWrap;
		SetRow(_allowlistPanel, 2);
		Children.Add(_allowlistPanel);

		// Summary & filters
		Grid toolbar = new Grid();
		toolbar.Margin = new Thickness(0, 0, 0, 12);
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		toolbar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });

		_summaryRow = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
		SetColumn(_summaryRow, 0);
		toolbar.Children.Add(_summaryRow);

		_filterCombo = new ComboBox();
		_filterCombo.Style = UiKit.FindStyle("SwComboBox");
		_filterCombo.Width = 190;
		_filterCombo.Margin = new Thickness(0, 0, 10, 0);
		_filterCombo.Items.Add("All categories");
		_filterCombo.Items.Add("Regenerable");
		_filterCombo.Items.Add("Eligible for review");
		_filterCombo.Items.Add("Review required");
		_filterCombo.Items.Add("Application-managed");
		_filterCombo.Items.Add("Shared storage");
		_filterCombo.Items.Add("Protected");
		_filterCombo.SelectedIndex = 0;
		_filterCombo.SelectionChanged += delegate { RenderList(); };
		SetColumn(_filterCombo, 1);
		toolbar.Children.Add(_filterCombo);

		_searchBox = new TextBox();
		_searchBox.Style = UiKit.FindStyle("SwTextBox");
		_searchBox.Height = 36;
		_searchBox.ToolTip = "Filter cleanup candidates by folder name or path";
		_searchBox.TextChanged += delegate { RenderList(); };
		SetColumn(_searchBox, 2);
		toolbar.Children.Add(_searchBox);

		SetRow(toolbar, 3);
		Children.Add(toolbar);

		// Body: list + contextual details drawer
		Grid body = new Grid();
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_listHost = new StackPanel();
		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.Content = _listHost;
		Border listCard = UiKit.MakeSectionCard(sv, new Thickness(0));
		SetColumn(listCard, 0);
		body.Children.Add(listCard);

		_drawerHost = new ContentControl();
		_drawerHost.Margin = new Thickness(16, 0, 0, 0);
		_drawerHost.Visibility = Visibility.Collapsed;
		SetColumn(_drawerHost, 1);
		body.Children.Add(_drawerHost);

		SetRow(body, 4);
		Children.Add(body);
	}

	internal void SetOwnerWindow(Window owner)
	{
		_owner = owner;
	}

	internal void SetDemoMode(bool isDemo)
	{
		if (_isDemoMode != isDemo)
		{
			_isDemoMode = isDemo;
			_selected = null;
			_drawerHost.Visibility = Visibility.Collapsed;
			_drawerHost.Content = null;
		}
	}

	internal FrameworkElement GetSpotlightTarget(string key)
	{
		if (key == "cleanup.list") return _listHost.Parent as FrameworkElement;
		return null;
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
		_allCandidates.Clear();
		_selected = null;
		_drawerHost.Visibility = Visibility.Collapsed;
		_drawerHost.Content = null;

		bool isSample = _isDemoMode || AppExecutionContext.IsSampleMode;
		string[] roots = isSample ? new string[0] : AppServices.ReadCleanupRoots();
		if (report != null && report.Rows != null)
		{
			for (int i = 0; i < report.Rows.Count; i++)
			{
				ReportFolderRow row = report.Rows[i];
				if (row.Removed || row.Artifact == null) continue;
				if (!isSample)
					row.IsCleanupEligible = roots.Length > 0 && Policy.Eligible(row.Path, row.Kind, roots);
				if (row.Artifact.Classification != ArtifactClass.Unknown || row.IsCleanupEligible)
					_allCandidates.Add(row);
			}
		}

		_allCandidates = _allCandidates
			.OrderByDescending(r => r.IsCleanupEligible)
			.ThenByDescending(r => r.SizeBytes)
			.ToList();

		RenderSummary();
		RenderList();
		if (_showAllowlist) RenderAllowlist();
	}

	private void RenderAllowlist()
	{
		_allowlistHost.Children.Clear();
		_allowlistError.Visibility = Visibility.Collapsed;

		if (_isDemoMode || AppExecutionContext.IsSampleMode)
		{
			_allowlistHost.Children.Add(UiKit.MakeText(
				"Sample data mode: allowed project folders cannot be modified here.",
				12.5, FontWeights.Regular, "TextMutedBrush"));
			return;
		}

		string[] roots = AppServices.ReadCleanupRoots();
		if (roots.Length == 0)
		{
			_allowlistHost.Children.Add(UiKit.MakeText(
				"No project folders approved yet. Add a folder such as a coding projects directory to enable safe Recycle Bin review for verified build outputs.",
				12.5, FontWeights.Regular, "TextMutedBrush"));
			return;
		}

		for (int i = 0; i < roots.Length; i++)
		{
			string root = roots[i];
			Border row = new Border();
			row.CornerRadius = new CornerRadius(8);
			row.Padding = new Thickness(12, 8, 8, 8);
			row.Margin = new Thickness(0, 0, 0, 6);
			row.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");

			Grid g = new Grid();
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			FrameworkElement fIco = IconLibrary.CreateIconElement("folder", 15, "TextSecondaryBrush", 1.8);
			fIco.VerticalAlignment = VerticalAlignment.Center;
			fIco.Margin = new Thickness(0, 0, 10, 0);
			SetColumn(fIco, 0);
			g.Children.Add(fIco);

			TextBlock pt = UiKit.MakeText(root, 12.5, FontWeights.Medium, "TextPrimaryBrush", true);
			pt.VerticalAlignment = VerticalAlignment.Center;
			pt.TextTrimming = TextTrimming.CharacterEllipsis;
			SetColumn(pt, 1);
			g.Children.Add(pt);

			Button rm = UiKit.MakeGhostButton("Remove", "x", delegate
			{
				if (_isDemoMode || AppExecutionContext.IsSampleMode)
				{
					RaiseToast("Exit sample data mode to configure real allowed project folders.", "warning");
					return;
				}
				List<string> next = AppServices.ReadCleanupRoots()
					.Where(r => !string.Equals(r, root, StringComparison.OrdinalIgnoreCase))
					.ToList();
				try
				{
					AppServices.SaveCleanupRoots(next);
					UpdateData(_settings, _report);
					RaiseToast("Removed from allowed project folders.", "info");
				}
				catch (Exception ex)
				{
					_allowlistError.Text = ex.Message;
					_allowlistError.Visibility = Visibility.Visible;
				}
			});
			rm.Height = 28;
			SetColumn(rm, 2);
			g.Children.Add(rm);
			row.Child = g;
			_allowlistHost.Children.Add(row);
		}
	}

	private void AddAllowedFolder()
	{
		if (_isDemoMode || AppExecutionContext.IsSampleMode)
		{
			RaiseToast("Exit sample data mode to configure real allowed project folders.", "warning");
			return;
		}
		using (System.Windows.Forms.FolderBrowserDialog dlg = new System.Windows.Forms.FolderBrowserDialog())
		{
			dlg.Description = "Choose a specific project directory to allow for Recycle Bin review";
			dlg.ShowNewFolderButton = false;
			if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrEmpty(dlg.SelectedPath))
				return;

			string err;
			if (!AppServices.ValidateAllowedProjectRoot(dlg.SelectedPath, out err))
			{
				_allowlistError.Text = err;
				_allowlistError.Visibility = Visibility.Visible;
				return;
			}

			List<string> next = AppServices.ReadCleanupRoots().ToList();
			if (!next.Contains(dlg.SelectedPath, StringComparer.OrdinalIgnoreCase))
				next.Add(dlg.SelectedPath);

			try
			{
				AppServices.SaveCleanupRoots(next);
				_allowlistError.Visibility = Visibility.Collapsed;
				UpdateData(_settings, _report);
				RaiseToast("Added to allowed project folders.", "success");
			}
			catch (Exception ex)
			{
				_allowlistError.Text = ex.Message;
				_allowlistError.Visibility = Visibility.Visible;
			}
		}
	}

	private void RenderSummary()
	{
		_summaryRow.Children.Clear();
		int regen = _allCandidates.Count(r => r.Artifact.Classification == ArtifactClass.Regenerable || r.Artifact.Classification == ArtifactClass.PossiblyRegenerable);
		int eligible = _allCandidates.Count(r => r.IsCleanupEligible);
		int protectedCount = _allCandidates.Count(r => r.Artifact.Classification == ArtifactClass.Protected || r.Artifact.Classification == ArtifactClass.ApplicationManaged);

		AddChip(_allCandidates.Count + " items", "neutral");
		AddChip(regen + " regenerable", "sage");
		AddChip(eligible + " eligible for Recycle Bin", eligible > 0 ? "yellow" : "neutral");
		AddChip(protectedCount + " protected / managed", "blue");
	}

	private void AddChip(string text, string tone)
	{
		Border b = UiKit.MakeStatusBadge(text, tone);
		b.Margin = new Thickness(0, 0, 8, 4);
		_summaryRow.Children.Add(b);
	}

	private void RenderList()
	{
		_listHost.Children.Clear();
		if (_report == null || _report.Rows.Count == 0)
		{
			_listHost.Children.Add(UiKit.MakeEmptyState(
				"sparkles",
				"No cleanup candidates yet",
				"Run a scan first to discover regenerable developer folders, caches, and protected locations.",
				"Scan now",
				delegate { Action h = ScanRequested; if (h != null) h(); }));
			return;
		}

		string q = (_searchBox.Text ?? string.Empty).Trim();
		int filter = _filterCombo.SelectedIndex;
		IEnumerable<ReportFolderRow> query = _allCandidates;

		if (filter == 1) query = query.Where(r => r.Artifact.Classification == ArtifactClass.Regenerable || r.Artifact.Classification == ArtifactClass.PossiblyRegenerable);
		else if (filter == 2) query = query.Where(r => r.IsCleanupEligible);
		else if (filter == 3) query = query.Where(r => r.Artifact.Classification == ArtifactClass.ReviewRequired);
		else if (filter == 4) query = query.Where(r => r.Artifact.Classification == ArtifactClass.ApplicationManaged);
		else if (filter == 5) query = query.Where(r => r.Artifact.Classification == ArtifactClass.SharedCache);
		else if (filter == 6) query = query.Where(r => r.Artifact.Classification == ArtifactClass.Protected);

		if (q.Length > 0)
		{
			query = query.Where(r =>
				(r.Name != null && r.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
				(r.Path != null && r.Path.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
				(r.Artifact.Ecosystem != null && r.Artifact.Ecosystem.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
		}

		List<ReportFolderRow> items = query.ToList();
		if (items.Count == 0)
		{
			_listHost.Children.Add(UiKit.MakeEmptyState(
				"check-circle-2",
				"No matching items",
				"Nothing in the current scan matches this category or search filter.",
				null, null));
			return;
		}

		string[] roots = (_isDemoMode || AppExecutionContext.IsSampleMode) ? new string[0] : AppServices.ReadCleanupRoots();
		for (int i = 0; i < items.Count; i++)
		{
			_listHost.Children.Add(BuildCandidateRow(items[i], roots, i == items.Count - 1));
		}
	}

	private UIElement BuildCandidateRow(ReportFolderRow row, string[] roots, bool isLast)
	{
		Border container = new Border();
		container.Padding = new Thickness(18, 12, 18, 12);
		container.BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1);
		container.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		container.Cursor = Cursors.Hand;
		container.SetResourceReference(Border.BackgroundProperty, _selected == row ? "SelectedBrush" : "SurfacePrimaryBrush");

		Grid g = new Grid();
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		string badgeTone = MapClassTone(row.Artifact.Classification);
		string iconBg = row.Artifact.Classification == ArtifactClass.Regenerable ? "FolderSageBrush"
			: row.Artifact.Classification == ArtifactClass.Protected ? "FolderLavenderBrush"
			: "FolderYellowBrush";

		FrameworkElement ico = UiKit.MakeFolderIconBadge(iconBg, 34);
		ico.Margin = new Thickness(0, 0, 12, 0);
		ico.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(ico, 0);
		g.Children.Add(ico);

		StackPanel info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
		info.Children.Add(UiKit.MakeText(row.Name, 14, FontWeights.Medium, "TextPrimaryBrush"));
		TextBlock pathText = UiKit.MakeText(row.Path, 12, FontWeights.Regular, "TextMutedBrush", true);
		pathText.TextTrimming = TextTrimming.CharacterEllipsis;
		info.Children.Add(pathText);
		if (!row.IsCleanupEligible)
		{
			string reason = _isDemoMode
				? "Sample item — click Inspect to preview safe review details."
				: AppServices.ExplainCleanupIneligibility(row, roots);
			TextBlock rText = UiKit.MakeText(reason, 11.5, FontWeights.Regular, "TextSecondaryBrush");
			rText.TextTrimming = TextTrimming.CharacterEllipsis;
			rText.Margin = new Thickness(0, 2, 0, 0);
			info.Children.Add(rText);
		}
		SetColumn(info, 1);
		g.Children.Add(info);

		StackPanel badges = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
		badges.Children.Add(UiKit.MakeStatusBadge(DevIntel.FormatClass(row.Artifact.Classification), badgeTone));
		if (row.IsCleanupEligible)
		{
			Border el = UiKit.MakeStatusBadge("Allowed root", "yellow");
			el.Margin = new Thickness(6, 0, 0, 0);
			badges.Children.Add(el);
		}
		SetColumn(badges, 2);
		g.Children.Add(badges);

		TextBlock sizeText = UiKit.MakeText(Analysis.Format(row.SizeBytes), 14, FontWeights.Medium, "TextPrimaryBrush", true);
		sizeText.HorizontalAlignment = HorizontalAlignment.Right;
		sizeText.VerticalAlignment = VerticalAlignment.Center;
		sizeText.Margin = new Thickness(0, 0, 14, 0);
		SetColumn(sizeText, 3);
		g.Children.Add(sizeText);

		Button reviewBtn = row.IsCleanupEligible
			? UiKit.MakeSecondaryButton("Review", null, delegate { OpenDetails(row); })
			: UiKit.MakeGhostButton("Why?", null, delegate { OpenDetails(row); });
		reviewBtn.Height = 32;
		reviewBtn.ToolTip = row.IsCleanupEligible
			? "Review details and optionally send to Recycle Bin"
			: "See why direct cleanup is unavailable and available safe options";
		SetColumn(reviewBtn, 4);
		g.Children.Add(reviewBtn);

		container.Child = g;
		container.MouseEnter += delegate { if (_selected != row) container.SetResourceReference(Border.BackgroundProperty, "HoverBrush"); };
		container.MouseLeave += delegate { if (_selected != row) container.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush"); };
		container.MouseLeftButtonUp += delegate { OpenDetails(row); };
		return container;
	}

	private void OpenDetails(ReportFolderRow row)
	{
		_selected = row;
		RenderList();

		StackPanel body = new StackPanel();
		body.Children.Add(UiKit.MakeStatusBadge(DevIntel.FormatClass(row.Artifact.Classification), MapClassTone(row.Artifact.Classification)));

		TextBlock pLabel = UiKit.MakeText("Full path", 12, FontWeights.Medium, "TextMutedBrush");
		pLabel.Margin = new Thickness(0, 14, 0, 4);
		body.Children.Add(pLabel);

		Border pathBox = new Border();
		pathBox.CornerRadius = new CornerRadius(8);
		pathBox.Padding = new Thickness(10, 8, 10, 8);
		pathBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		TextBlock pVal = UiKit.MakeText(row.Path, 12, FontWeights.Regular, "TextPrimaryBrush", true);
		pVal.TextWrapping = TextWrapping.Wrap;
		pathBox.Child = pVal;
		body.Children.Add(pathBox);

		AddMeta(body, "Measured size", Analysis.Format(row.SizeBytes));
		AddMeta(body, "Ecosystem", string.IsNullOrEmpty(row.Artifact.Ecosystem) ? row.Kind : row.Artifact.Ecosystem);
		AddMeta(body, "Last modified", Inspector.FormatTimestamp(row.ModifiedFileTimeUtc));
		AddMeta(body, "Internet to restore", row.Artifact.RequiresInternetToRestore ? "Yes" : "No (local rebuild)");
		AddMeta(body, "Why it exists", row.Artifact.WhyExists);
		AddMeta(body, "Impact of removal", row.Artifact.RemovalImpact);

		if (!string.IsNullOrEmpty(row.Artifact.OfficialCleanupCommand))
			AddMeta(body, "Official command (read-only)", row.Artifact.OfficialCleanupCommand);

		StackPanel actions = new StackPanel { Margin = new Thickness(0, 18, 0, 0) };

		if (!_isDemoMode)
		{
			Button revealBtn = UiKit.MakeSecondaryButton("Open in File Explorer", "folder-open", delegate { AppServices.RevealInExplorer(row.Path); });
			revealBtn.Margin = new Thickness(0, 0, 0, 8);
			actions.Children.Add(revealBtn);

			Button analyzeBtn = UiKit.MakeSecondaryButton("Analyze folder", "search", delegate
			{
				Action<string> h = AnalyzeFolderRequested;
				if (h != null) h(row.Path);
			});
			analyzeBtn.Margin = new Thickness(0, 0, 0, 8);
			actions.Children.Add(analyzeBtn);
		}

		if (row.IsCleanupEligible && !_isDemoMode)
		{
			Button recycleBtn = UiKit.MakeDangerButton("Review & Send to Recycle Bin...", "trash-2", delegate { ExecuteRecycleFlow(row); });
			actions.Children.Add(recycleBtn);
		}
		else if (_isDemoMode && row.IsCleanupEligible)
		{
			Button simBtn = UiKit.MakeSecondaryButton("Simulate confirmation dialog", "shield-check", delegate { ShowSimulatedTutorialExample(); });
			actions.Children.Add(simBtn);
		}
		else
		{
			string reason = (_isDemoMode || AppExecutionContext.IsSampleMode)
				? "Sample data mode: real allowed project folders and Recycle Bin actions are disabled."
				: AppServices.ExplainCleanupIneligibility(row, AppServices.ReadCleanupRoots());
			Border whyCard = new Border();
			whyCard.CornerRadius = DesignTokens.RadiusInput;
			whyCard.Padding = new Thickness(12, 10, 12, 10);
			whyCard.Margin = new Thickness(0, 4, 0, 8);
			whyCard.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			StackPanel ws = new StackPanel();
			ws.Children.Add(UiKit.MakeText("Why direct cleanup is unavailable", 12, FontWeights.SemiBold, "TextPrimaryBrush"));
			TextBlock wMsg = UiKit.MakeText(reason, 12, FontWeights.Regular, "TextSecondaryBrush");
			wMsg.TextWrapping = TextWrapping.Wrap;
			wMsg.Margin = new Thickness(0, 4, 0, 0);
			ws.Children.Add(wMsg);
			whyCard.Child = ws;
			actions.Children.Add(whyCard);

			if (!_isDemoMode && row.Artifact.Classification == ArtifactClass.Regenerable)
			{
				Button openAllow = UiKit.MakeGhostButton("Review allowed project folders", "folder-open", delegate
				{
					_showAllowlist = true;
					_allowlistPanel.Visibility = Visibility.Visible;
					RenderAllowlist();
				});
				actions.Children.Add(openAllow);
			}
		}

		body.Children.Add(actions);

		FrameworkElement drawer = UiKit.MakeDetailsDrawer(row.Name, body, delegate
		{
			_drawerHost.Visibility = Visibility.Collapsed;
			_selected = null;
			RenderList();
		});
		drawer.Width = 350;
		_drawerHost.Content = drawer;
		_drawerHost.Visibility = Visibility.Visible;
	}

	private void ExecuteRecycleFlow(ReportFolderRow row)
	{
		if (_isDemoMode)
		{
			ShowSimulatedTutorialExample();
			return;
		}
		bool deleted = false;
		bool recycleAttempted = false;
		string blockedReason = null;

		Policy.Request(
			delegate
			{
				bool ok = AppServices.CheckCleanupEligibility(row.Path, row.Kind);
				if (!ok) blockedReason = "Eligibility check failed. The folder is no longer approved or changed on disk.";
				return ok;
			},
			delegate
			{
				CleanupDialogRequest req = new CleanupDialogRequest();
				req.FullPath = row.Path;
				req.MeasuredSizeText = Analysis.Format(row.SizeBytes) + " (last scan)";
				req.MeasuredTimestampText = _report != null ? AppServices.FormatRelativeTime(_report.LastScanUtc) : "Unknown";
				req.ItemCountText = "Eligibility rechecked right before recycling";
				req.Classification = DevIntel.FormatClass(row.Artifact.Classification);
				req.Ecosystem = string.IsNullOrEmpty(row.Artifact.Ecosystem) ? row.Kind : row.Artifact.Ecosystem;
				req.Impact = row.Artifact.RemovalImpact;
				req.Restoration = row.Artifact.RequiresInternetToRestore
					? "Regenerate with package manager (requires internet access)."
					: "Regenerate locally using project build tools.";
				req.RequiresInternet = row.Artifact.RequiresInternetToRestore;
				req.WarningNote = "If Windows offers permanent deletion instead of Recycle Bin, choose Cancel to keep your files.";
				req.IsSimulatedTutorialExample = false;
				return CleanupConfirmationDialog.ShowConfirmation(_owner, req);
			},
			delegate
			{
				recycleAttempted = true;
				try
				{
					AppServices.RecycleDirectory(row.Path);
					deleted = !Directory.Exists(row.Path);
				}
				catch (OperationCanceledException) { deleted = false; }
				catch (Exception ex) { blockedReason = "Could not send folder to Recycle Bin: " + ex.Message; }
			});

		if (deleted)
		{
			_allCandidates.Remove(row);
			_drawerHost.Visibility = Visibility.Collapsed;
			_selected = null;
			RenderSummary();
			RenderList();
			RaiseToast("Sent to Recycle Bin. Rescan to measure updated free space.", "success");
			Action done = CleanupCompleted;
			if (done != null) done();
		}
		else if (!string.IsNullOrEmpty(blockedReason))
		{
			RaiseToast(blockedReason, "warning");
		}
		else if (recycleAttempted)
		{
			RaiseToast("The folder is still on disk. Sending to Recycle Bin was canceled or blocked.", "warning");
		}
	}

	internal void ShowSimulatedTutorialExample()
	{
		CleanupDialogRequest req = new CleanupDialogRequest();
		req.FullPath = @"C:\Sample\Projects\example-web-app\node_modules";
		req.MeasuredSizeText = "612 MiB (example)";
		req.MeasuredTimestampText = "Simulated preview";
		req.ItemCountText = "18,420 items (simulated)";
		req.Classification = "Regenerable";
		req.Ecosystem = "JavaScript / TypeScript";
		req.Impact = "Removes downloaded npm packages for this example project. Source code is unaffected.";
		req.Restoration = "Run npm install inside the project folder to restore dependencies.";
		req.RequiresInternet = true;
		req.WarningNote = "This is a safe preview. Clicking either button will not touch any files on your computer.";
		req.IsSimulatedTutorialExample = true;
		CleanupConfirmationDialog.ShowConfirmation(_owner, req);
	}

	private void AddMeta(StackPanel host, string label, string value)
	{
		if (string.IsNullOrEmpty(value)) return;
		TextBlock l = UiKit.MakeText(label, 11.5, FontWeights.Medium, "TextMutedBrush");
		l.Margin = new Thickness(0, 12, 0, 2);
		host.Children.Add(l);
		TextBlock v = UiKit.MakeText(value, 13, FontWeights.Regular, "TextPrimaryBrush");
		v.TextWrapping = TextWrapping.Wrap;
		host.Children.Add(v);
	}

	private static string MapClassTone(ArtifactClass cls)
	{
		switch (cls)
		{
			case ArtifactClass.Regenerable: return "sage";
			case ArtifactClass.PossiblyRegenerable: return "blue";
			case ArtifactClass.SharedCache: return "lavender";
			case ArtifactClass.ApplicationManaged: return "warning";
			case ArtifactClass.Protected: return "critical";
			case ArtifactClass.ReviewRequired: return "yellow";
			default: return "neutral";
		}
	}

	private void RaiseToast(string message, string tone)
	{
		Action<string, string> h = ToastRequested;
		if (h != null) h(message, tone);
	}
}
