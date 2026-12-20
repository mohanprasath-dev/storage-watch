using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

// Cleanup Center prioritizing user trust, clear classifications, and explicit per-folder Recycle Bin confirmation.
// Zero automatic deletion, zero scheduled cleanup, zero preselected rows.
internal sealed class CleanupCenterView : Grid
{
	private readonly TextBlock _subtitle;
	private readonly ComboBox _filterCombo;
	private readonly TextBox _searchBox;
	private readonly StackPanel _listHost;
	private readonly ContentControl _drawerHost;
	private readonly WrapPanel _summaryRow;

	private Settings _settings;
	private ReportDataset _report;
	private List<ReportFolderRow> _allCandidates = new List<ReportFolderRow>();
	private ReportFolderRow _selected;
	private Window _owner;

	internal event Action<string> AnalyzeFolderRequested;
	internal event Action ScanRequested;
	internal event Action<string, string> ToastRequested;
	internal event Action CleanupCompleted;

	internal CleanupCenterView()
	{
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Header
		StackPanel headerActions = new StackPanel { Orientation = Orientation.Horizontal };
		Button simBtn = UiKit.MakeSecondaryButton("Preview confirmation", "shield-check", delegate { ShowSimulatedTutorialExample(); });
		simBtn.ToolTip = "Safely preview the Recycle Bin confirmation dialog using an isolated example.";
		headerActions.Children.Add(simBtn);

		UIElement header = UiKit.MakePageHeader(
			"Cleanup Center",
			"Review potential cleanup items. Storage Watch never removes files automatically.",
			headerActions);
		_subtitle = FindFirstSubtitle(header);
		SetRow(header, 0);
		Children.Add(header);

		// Safety guarantee notice strip
		Border safetyBanner = new Border();
		safetyBanner.CornerRadius = DesignTokens.RadiusInput;
		safetyBanner.Padding = new Thickness(14, 10, 14, 10);
		safetyBanner.Margin = new Thickness(0, 16, 0, 12);
		safetyBanner.BorderThickness = new Thickness(1);
		safetyBanner.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		safetyBanner.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid sg = new Grid();
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement shield = IconLibrary.CreateIconElement("shield-check", 16, "SuccessFgBrush", 1.8);
		shield.VerticalAlignment = VerticalAlignment.Center;
		shield.Margin = new Thickness(0, 0, 10, 0);
		SetColumn(shield, 0);
		sg.Children.Add(shield);

		TextBlock st = UiKit.MakeText(
			"Every cleanup action requires your explicit approval, revalidates eligibility immediately beforehand, and sends only to the Recycle Bin.",
			12.5, FontWeights.Regular, "TextSecondaryBrush");
		st.TextWrapping = TextWrapping.Wrap;
		st.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(st, 1);
		sg.Children.Add(st);

		Button openRoots = UiKit.MakeGhostButton("Open reports folder", "folder-open", delegate { AppServices.OpenDataFolder(); });
		SetColumn(openRoots, 2);
		sg.Children.Add(openRoots);
		safetyBanner.Child = sg;
		SetRow(safetyBanner, 1);
		Children.Add(safetyBanner);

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

		SetRow(toolbar, 2);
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

		SetRow(body, 3);
		Children.Add(body);
	}

	internal void SetOwnerWindow(Window owner)
	{
		_owner = owner;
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

		if (report != null && report.Rows != null)
		{
			for (int i = 0; i < report.Rows.Count; i++)
			{
				ReportFolderRow row = report.Rows[i];
				if (row.Removed) continue;
				if (row.Artifact == null) continue;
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
				"Run a scan to discover regenerable developer folders, caches, and protected locations.",
				"Scan now",
				delegate
				{
					Action h = ScanRequested;
					if (h != null) h();
				}));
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

		for (int i = 0; i < items.Count; i++)
		{
			ReportFolderRow row = items[i];
			_listHost.Children.Add(BuildCandidateRow(row, i == items.Count - 1));
		}
	}

	private UIElement BuildCandidateRow(ReportFolderRow row, bool isLast)
	{
		Border container = new Border();
		container.Padding = new Thickness(18, 13, 18, 13);
		container.BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1);
		container.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		container.Cursor = Cursors.Hand;
		if (_selected == row)
			container.SetResourceReference(Border.BackgroundProperty, "SelectedBrush");
		else
			container.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");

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
			: UiKit.MakeGhostButton("Inspect", null, delegate { OpenDetails(row); });
		reviewBtn.Height = 32;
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
		Button revealBtn = UiKit.MakeSecondaryButton("Reveal in Explorer", "folder-open", delegate { AppServices.RevealInExplorer(row.Path); });
		revealBtn.Margin = new Thickness(0, 0, 0, 8);
		actions.Children.Add(revealBtn);

		Button analyzeBtn = UiKit.MakeSecondaryButton("Analyze folder", "search", delegate
		{
			Action<string> h = AnalyzeFolderRequested;
			if (h != null) h(row.Path);
		});
		analyzeBtn.Margin = new Thickness(0, 0, 0, 8);
		actions.Children.Add(analyzeBtn);

		if (row.IsCleanupEligible)
		{
			Button recycleBtn = UiKit.MakeDangerButton("Review & Send to Recycle Bin...", "trash-2", delegate { ExecuteRecycleFlow(row); });
			actions.Children.Add(recycleBtn);
		}
		else
		{
			TextBlock note = UiKit.MakeText(
				"This folder is not in your allowed cleanup roots (cleanup-roots.txt) or is protected by safety policy.",
				12, FontWeights.Regular, "TextMutedBrush");
			note.TextWrapping = TextWrapping.Wrap;
			note.Margin = new Thickness(0, 6, 0, 0);
			actions.Children.Add(note);
		}

		body.Children.Add(actions);

		FrameworkElement drawer = UiKit.MakeDetailsDrawer(row.Name, body, delegate
		{
			_drawerHost.Visibility = Visibility.Collapsed;
			_selected = null;
			RenderList();
		});
		drawer.Width = 340;
		_drawerHost.Content = drawer;
		_drawerHost.Visibility = Visibility.Visible;
	}

	private void ExecuteRecycleFlow(ReportFolderRow row)
	{
		bool deleted = false;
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
				req.ItemCountText = "Verified at confirmation time";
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
				try
				{
					AppServices.RecycleDirectory(row.Path);
					deleted = !Directory.Exists(row.Path);
				}
				catch (OperationCanceledException)
				{
					deleted = false;
				}
				catch (Exception ex)
				{
					blockedReason = "Could not send folder to Recycle Bin: " + ex.Message;
				}
			});

		if (deleted)
		{
			_allCandidates.Remove(row);
			_drawerHost.Visibility = Visibility.Collapsed;
			_selected = null;
			RenderSummary();
			RenderList();
			RaiseToast("Sent to Recycle Bin. Rescan to update drive totals.", "success");
			Action done = CleanupCompleted;
			if (done != null) done();
		}
		else if (!string.IsNullOrEmpty(blockedReason))
		{
			RaiseToast(blockedReason, "warning");
		}
	}

	internal void ShowSimulatedTutorialExample()
	{
		CleanupDialogRequest req = new CleanupDialogRequest();
		req.FullPath = @"C:\Projects\example-web-app\node_modules";
		req.MeasuredSizeText = "612 MiB (example)";
		req.MeasuredTimestampText = "Tutorial simulation";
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

	private static TextBlock FindFirstSubtitle(UIElement header)
	{
		return null;
	}
}
