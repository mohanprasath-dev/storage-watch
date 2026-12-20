using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

// Offline Help Center, Glossary & Interactive Tours hub for Storage Watch v3.0.
// Serves all bundled articles with everyday search synonyms, 10-step main tour + 8 contextual
// task-based tours, 13-term storage glossary, keyboard shortcuts, privacy commitments, and notices.
internal sealed class HelpView : Grid
{
	private const string RepoUrl = "https://github.com/mohanprasath-dev/storage-watch";

	private readonly TextBox _searchBox;
	private readonly TextBlock _searchPlaceholder;
	private readonly Button _clearSearchBtn;
	private readonly SegmentedControl _tabs;
	private readonly ContentControl _tabHost;

	private readonly List<HelpArticle> _allArticles;
	private readonly List<GlossaryTerm> _allGlossary;
	private readonly HashSet<string> _expandedArticles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _expandedTechNotes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, Border> _articleCards = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);

	private Settings _settings = new Settings();
	private string _selectedCategory = "All";
	private int _activeTab;
	private bool _themeHooked;
	private ContentControl _aboutLogoHost;

	internal event Action<string> StartTourRequested;
	internal event Action StartDemoRequested;
	internal event Action<string> NavigateRequested;

	internal HelpView()
	{
		_allArticles = HelpContent.GetArticles();
		_allGlossary = HelpContent.GetGlossary();
		Margin = new Thickness(DesignTokens.ContentPadding);

		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Top calm intro card with prominent heading, everyday search box, and sample data CTA
		Border introCard = new Border();
		introCard.CornerRadius = DesignTokens.RadiusMetricCard;
		introCard.BorderThickness = new Thickness(1);
		introCard.Padding = new Thickness(24, 20, 24, 20);
		introCard.Margin = new Thickness(0, 0, 0, 18);
		introCard.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		introCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid introGrid = new Grid();
		introGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		introGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel introLeft = new StackPanel();
		introLeft.Margin = new Thickness(0, 0, 20, 0);

		TextBlock heading = UiKit.MakeText("What would you like help with?", 24, FontWeights.SemiBold, "TextPrimaryBrush", false);
		heading.TextWrapping = TextWrapping.Wrap;
		introLeft.Children.Add(heading);

		TextBlock subHeading = UiKit.MakeText(
			"Search offline guides using everyday terms, explore plain-language definitions, or take a quick spotlight tour.",
			13, FontWeights.Normal, "TextSecondaryBrush", false);
		subHeading.TextWrapping = TextWrapping.Wrap;
		subHeading.Margin = new Thickness(0, 4, 0, 14);
		introLeft.Children.Add(subHeading);

		// Prominent live search input with placeholder overlay
		Border searchWrap = new Border();
		searchWrap.MaxWidth = 540;
		searchWrap.HorizontalAlignment = HorizontalAlignment.Stretch;
		searchWrap.Height = 42;
		searchWrap.CornerRadius = DesignTokens.RadiusInput;
		searchWrap.BorderThickness = new Thickness(1);
		searchWrap.SetResourceReference(Border.BackgroundProperty, "InputBgBrush");
		searchWrap.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

		Grid sg = new Grid();
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement searchIcon = IconLibrary.CreateIconElement("search", 16, "TextMutedBrush", 1.8);
		searchIcon.VerticalAlignment = VerticalAlignment.Center;
		searchIcon.Margin = new Thickness(13, 0, 8, 0);
		SetColumn(searchIcon, 0);
		sg.Children.Add(searchIcon);

		Grid inputHost = new Grid();
		SetColumn(inputHost, 1);

		_searchPlaceholder = UiKit.MakeText("Try 'disk full', 'remove junk', 'duplicates', 'slow scan'...", 13, FontWeights.Normal, "TextMutedBrush", false);
		_searchPlaceholder.VerticalAlignment = VerticalAlignment.Center;
		_searchPlaceholder.IsHitTestVisible = false;
		_searchPlaceholder.Margin = new Thickness(4, 0, 4, 0);
		inputHost.Children.Add(_searchPlaceholder);

		_searchBox = new TextBox();
		_searchBox.BorderThickness = new Thickness(0);
		_searchBox.Background = System.Windows.Media.Brushes.Transparent;
		_searchBox.FontFamily = BrandFonts.Ui;
		_searchBox.FontSize = 13.5;
		_searchBox.VerticalContentAlignment = VerticalAlignment.Center;
		_searchBox.Padding = new Thickness(2, 0, 4, 0);
		_searchBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimaryBrush");
		_searchBox.SetResourceReference(TextBox.CaretBrushProperty, "TextPrimaryBrush");
		AutomationProperties.SetName(_searchBox, "Search help articles, glossary terms, and shortcuts");
		_searchBox.ToolTip = "Search help articles, glossary terms, tours, and shortcuts (Ctrl+F)";
		_searchBox.TextChanged += OnSearchChanged;
		inputHost.Children.Add(_searchBox);

		sg.Children.Add(inputHost);

		_clearSearchBtn = UiKit.MakeIconButton("x", "Clear search", delegate
		{
			_searchBox.Text = string.Empty;
			_searchBox.Focus();
		});
		_clearSearchBtn.Width = 28;
		_clearSearchBtn.Height = 28;
		_clearSearchBtn.Margin = new Thickness(0, 0, 6, 0);
		_clearSearchBtn.Visibility = Visibility.Collapsed;
		SetColumn(_clearSearchBtn, 2);
		sg.Children.Add(_clearSearchBtn);

		searchWrap.Child = sg;
		introLeft.Children.Add(searchWrap);

		SetColumn(introLeft, 0);
		introGrid.Children.Add(introLeft);

		// Right-hand "Try with sample data" card
		Border demoCard = new Border();
		demoCard.Width = 248;
		demoCard.CornerRadius = DesignTokens.RadiusPanel;
		demoCard.BorderThickness = new Thickness(1);
		demoCard.Padding = new Thickness(16, 14, 16, 14);
		demoCard.VerticalAlignment = VerticalAlignment.Center;
		demoCard.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		demoCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel demoStack = new StackPanel();
		StackPanel demoHead = new StackPanel();
		demoHead.Orientation = Orientation.Horizontal;
		FrameworkElement sparkIcon = IconLibrary.CreateIconElement("sparkles", 15, "TextPrimaryBrush", 1.8);
		sparkIcon.VerticalAlignment = VerticalAlignment.Center;
		sparkIcon.Margin = new Thickness(0, 0, 7, 0);
		demoHead.Children.Add(sparkIcon);
		demoHead.Children.Add(UiKit.MakeText("New to Storage Watch?", 13, FontWeights.SemiBold, "TextPrimaryBrush", false));
		demoStack.Children.Add(demoHead);

		TextBlock demoCopy = UiKit.MakeText(
			"Explore realistic drives, growth charts, and safe cleanup without scanning your PC.",
			12, FontWeights.Normal, "TextSecondaryBrush", false);
		demoCopy.TextWrapping = TextWrapping.Wrap;
		demoCopy.LineHeight = 17;
		demoCopy.Margin = new Thickness(0, 6, 0, 12);
		demoStack.Children.Add(demoCopy);

		Button demoBtn = UiKit.MakeSecondaryButton("Try with sample data", "play", delegate
		{
			RaiseStartDemo();
		});
		demoBtn.Height = 34;
		demoBtn.HorizontalAlignment = HorizontalAlignment.Left;
		demoBtn.Padding = new Thickness(12, 0, 12, 0);
		demoStack.Children.Add(demoBtn);

		demoCard.Child = demoStack;
		SetColumn(demoCard, 1);
		introGrid.Children.Add(demoCard);

		introCard.Child = introGrid;
		SetRow(introCard, 0);
		Children.Add(introCard);

		// Segmented tabs (now includes Glossary)
		_tabs = new SegmentedControl("Articles", "Interactive tours", "Glossary", "Shortcuts", "Privacy & About");
		_tabs.Margin = new Thickness(0, 0, 0, 16);
		_tabs.SelectionChanged += delegate
		{
			_activeTab = _tabs.SelectedIndex;
			RenderActiveTab();
		};
		SetRow(_tabs, 1);
		Children.Add(_tabs);

		// Active tab content host
		_tabHost = new ContentControl();
		_tabHost.Focusable = false;
		SetRow(_tabHost, 3);
		Children.Add(_tabHost);

		Loaded += delegate { HookTheme(); };
		Unloaded += delegate { UnhookTheme(); };
		HookTheme();

		RenderActiveTab();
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
		if (_aboutLogoHost != null)
		{
			BrandAssets.LogoVariant variant = DesignTokens.IsDark
				? BrandAssets.LogoVariant.PastelOnCarbon
				: BrandAssets.LogoVariant.CarbonOnPorcelain;
			_aboutLogoHost.Content = BrandAssets.CreateLogo(52, variant);
		}
	}

	internal void UpdateSettings(Settings settings)
	{
		_settings = settings ?? new Settings();
		if (_activeTab == 1)
			RenderActiveTab();
	}

	internal void OpenArticleById(string id)
	{
		if (string.IsNullOrEmpty(id))
			return;
		_selectedCategory = "All";
		if (_searchBox.Text.Length > 0)
			_searchBox.Text = string.Empty;
		_expandedArticles.Add(id);
		_expandedTechNotes.Add(id);
		_activeTab = 0;
		_tabs.SelectedIndex = 0;
		RenderActiveTab();

		Border card;
		if (_articleCards.TryGetValue(id, out card) && card != null)
		{
			Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(delegate
			{
				card.BringIntoView();
			}));
		}
	}

	internal void OpenTab(int index)
	{
		int clamped = index < 0 ? 0 : (index > 4 ? 4 : index);
		_activeTab = clamped;
		_tabs.SelectedIndex = clamped;
		RenderActiveTab();
	}

	internal void FocusSearch()
	{
		_searchBox.Focus();
		_searchBox.SelectAll();
	}

	private void OnSearchChanged(object sender, TextChangedEventArgs e)
	{
		bool hasText = !string.IsNullOrEmpty(_searchBox.Text) && _searchBox.Text.Trim().Length > 0;
		_clearSearchBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
		_searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;

		if (hasText && _activeTab == 4)
		{
			_activeTab = 0;
			_tabs.SelectedIndex = 0;
		}
		RenderActiveTab();
	}

	private void RenderActiveTab()
	{
		_aboutLogoHost = null;

		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		sv.Padding = new Thickness(0, 0, 6, 16);

		if (_activeTab == 0)
			sv.Content = BuildArticlesTab();
		else if (_activeTab == 1)
			sv.Content = BuildToursTab();
		else if (_activeTab == 2)
			sv.Content = BuildGlossaryTab();
		else if (_activeTab == 3)
			sv.Content = BuildShortcutsTab();
		else
			sv.Content = BuildPrivacyAndAboutTab();

		_tabHost.Content = sv;
	}

	private UIElement BuildArticlesTab()
	{
		StackPanel root = new StackPanel();
		_articleCards.Clear();

		// Category filter chips in task-based order
		List<string> categories = new List<string>();
		categories.Add("All");
		categories.AddRange(HelpContent.GetCategories());

		WrapPanel chips = new WrapPanel();
		chips.Margin = new Thickness(0, 0, 0, 14);
		for (int i = 0; i < categories.Count; i++)
		{
			string cat = categories[i];
			bool active = string.Equals(_selectedCategory, cat, StringComparison.OrdinalIgnoreCase);

			Border chip = new Border();
			chip.CornerRadius = new CornerRadius(14);
			chip.Padding = new Thickness(12, 6, 12, 6);
			chip.Margin = new Thickness(0, 0, 8, 8);
			chip.BorderThickness = new Thickness(1);
			chip.Cursor = Cursors.Hand;
			chip.Focusable = true;
			chip.SetResourceReference(Border.BackgroundProperty, active ? "NavActiveBgBrush" : "SurfacePrimaryBrush");
			chip.SetResourceReference(Border.BorderBrushProperty, active ? "NavActiveBgBrush" : "BorderSubtleBrush");

			TextBlock lbl = UiKit.MakeText(cat, 12, FontWeights.Medium, active ? "NavActiveFgBrush" : "TextSecondaryBrush", false);
			chip.Child = lbl;
			AutomationProperties.SetName(chip, "Filter category " + cat);

			chip.MouseLeftButtonUp += delegate
			{
				_selectedCategory = cat;
				RenderActiveTab();
			};
			chip.KeyDown += delegate(object s, KeyEventArgs e)
			{
				if (e.Key == Key.Enter || e.Key == Key.Space)
				{
					_selectedCategory = cat;
					RenderActiveTab();
					e.Handled = true;
				}
			};
			chips.Children.Add(chip);
		}
		root.Children.Add(chips);

		// Filter articles by live search + category
		string query = _searchBox.Text ?? string.Empty;
		List<HelpArticle> matches = HelpContent.Search(query);
		List<HelpArticle> filtered = new List<HelpArticle>();
		for (int i = 0; i < matches.Count; i++)
		{
			HelpArticle a = matches[i];
			if (_selectedCategory == "All" || string.Equals(a.Category, _selectedCategory, StringComparison.OrdinalIgnoreCase))
				filtered.Add(a);
		}

		TextBlock countNote = UiKit.MakeText(
			"Showing " + filtered.Count.ToString() + " of " + _allArticles.Count.ToString() + " offline articles",
			12, FontWeights.Normal, "TextMutedBrush", true);
		countNote.Margin = new Thickness(0, 0, 0, 12);
		root.Children.Add(countNote);

		if (filtered.Count == 0)
		{
			root.Children.Add(UiKit.MakeEmptyState(
				"search",
				"No matching articles",
				"Try everyday words like 'disk full', 'remove junk', 'duplicates', or switch the category back to All.",
				"Clear filters",
				delegate
				{
					_selectedCategory = "All";
					_searchBox.Text = string.Empty;
					RenderActiveTab();
				}));
			return root;
		}

		for (int i = 0; i < filtered.Count; i++)
		{
			Border card = BuildArticleCard(filtered[i]);
			card.Margin = new Thickness(0, 0, 0, 10);
			_articleCards[filtered[i].Id] = card;
			root.Children.Add(card);
		}

		return root;
	}

	private Border BuildArticleCard(HelpArticle article)
	{
		bool isExpanded = _expandedArticles.Contains(article.Id);
		bool techOpen = _expandedTechNotes.Contains(article.Id);

		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusPanel;
		card.BorderThickness = new Thickness(1);
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, isExpanded ? "BorderStrongBrush" : "BorderSubtleBrush");

		StackPanel sp = new StackPanel();

		// Clickable header
		Border header = new Border();
		header.Padding = new Thickness(18, 14, 18, 14);
		header.Cursor = Cursors.Hand;
		header.Background = System.Windows.Media.Brushes.Transparent;
		header.Focusable = true;
		AutomationProperties.SetName(header, article.Title);

		Grid hg = new Grid();
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel hLeft = new StackPanel();

		Border catBadge = UiKit.MakeStatusBadge(article.Category ?? "Guide", "neutral");
		catBadge.Margin = new Thickness(0, 0, 0, 6);
		hLeft.Children.Add(catBadge);

		TextBlock title = UiKit.MakeText(article.Title ?? string.Empty, 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextWrapping = TextWrapping.Wrap;
		hLeft.Children.Add(title);

		TextBlock summary = UiKit.MakeText(article.Summary ?? string.Empty, 12.5, FontWeights.Normal, "TextMutedBrush", false);
		summary.TextWrapping = TextWrapping.Wrap;
		summary.Margin = new Thickness(0, 3, 0, 0);
		hLeft.Children.Add(summary);

		SetColumn(hLeft, 0);
		hg.Children.Add(hLeft);

		FrameworkElement chevron = IconLibrary.CreateIconElement(isExpanded ? "chevron-up" : "chevron-down", 18, "TextMutedBrush", 1.8);
		chevron.VerticalAlignment = VerticalAlignment.Center;
		chevron.Margin = new Thickness(14, 0, 0, 0);
		SetColumn(chevron, 1);
		hg.Children.Add(chevron);

		header.Child = hg;
		header.MouseLeftButtonUp += delegate
		{
			ToggleArticle(article.Id);
		};
		header.KeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.Key == Key.Enter || e.Key == Key.Space)
			{
				ToggleArticle(article.Id);
				e.Handled = true;
			}
		};
		sp.Children.Add(header);

		if (isExpanded)
		{
			Border sep = new Border();
			sep.Height = 1;
			sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
			sp.Children.Add(sep);

			StackPanel bodyPanel = new StackPanel();
			bodyPanel.Margin = new Thickness(18, 14, 18, 16);

			TextBlock body = UiKit.MakeText(article.Body ?? string.Empty, 13.5, FontWeights.Normal, "TextSecondaryBrush", false);
			body.TextWrapping = TextWrapping.Wrap;
			body.LineHeight = 21;
			bodyPanel.Children.Add(body);

			// Expandable Technical details
			if (!string.IsNullOrEmpty(article.AdvancedNote))
			{
				Border techWrap = new Border();
				techWrap.CornerRadius = DesignTokens.RadiusInput;
				techWrap.BorderThickness = new Thickness(1);
				techWrap.Margin = new Thickness(0, 14, 0, 0);
				techWrap.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
				techWrap.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

				StackPanel techStack = new StackPanel();

				Border techHeader = new Border();
				techHeader.Padding = new Thickness(12, 9, 12, 9);
				techHeader.Cursor = Cursors.Hand;
				techHeader.Background = System.Windows.Media.Brushes.Transparent;
				Grid thg = new Grid();
				thg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
				thg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
				thg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

				FrameworkElement infoIc = IconLibrary.CreateIconElement("info", 14, "TextMutedBrush", 1.8);
				infoIc.VerticalAlignment = VerticalAlignment.Center;
				infoIc.Margin = new Thickness(0, 0, 8, 0);
				SetColumn(infoIc, 0);
				thg.Children.Add(infoIc);

				TextBlock techTitle = UiKit.MakeText("Technical details", 12.5, FontWeights.Medium, "TextPrimaryBrush", false);
				techTitle.VerticalAlignment = VerticalAlignment.Center;
				SetColumn(techTitle, 1);
				thg.Children.Add(techTitle);

				FrameworkElement techChev = IconLibrary.CreateIconElement(techOpen ? "chevron-up" : "chevron-down", 14, "TextMutedBrush", 1.8);
				techChev.VerticalAlignment = VerticalAlignment.Center;
				SetColumn(techChev, 2);
				thg.Children.Add(techChev);

				techHeader.Child = thg;
				techHeader.MouseLeftButtonUp += delegate
				{
					if (_expandedTechNotes.Contains(article.Id))
						_expandedTechNotes.Remove(article.Id);
					else
						_expandedTechNotes.Add(article.Id);
					RenderActiveTab();
				};
				techStack.Children.Add(techHeader);

				if (techOpen)
				{
					TextBlock techBody = UiKit.MakeText(article.AdvancedNote, 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
					techBody.TextWrapping = TextWrapping.Wrap;
					techBody.LineHeight = 19;
					techBody.Margin = new Thickness(12, 0, 12, 11);
					techStack.Children.Add(techBody);
				}

				techWrap.Child = techStack;
				bodyPanel.Children.Add(techWrap);
			}

			// Direct action button(s): navigate to target page and/or launch related tour
			bool hasPageAction = !string.IsNullOrEmpty(article.ActionPage);
			bool hasTourAction = !string.IsNullOrEmpty(article.RelatedTourId);
			if (hasPageAction || hasTourAction)
			{
				WrapPanel actionRow = new WrapPanel();
				actionRow.Margin = new Thickness(0, 14, 0, 0);

				if (hasPageAction)
				{
					string targetPage = article.ActionPage;
					string actionLabel = !string.IsNullOrEmpty(article.ActionLabel) ? article.ActionLabel : ("Open " + targetPage);
					Button navBtn = UiKit.MakePrimaryButton(actionLabel, "arrow-right", delegate
					{
						RaiseNavigate(targetPage);
					});
					navBtn.Height = 34;
					navBtn.Padding = new Thickness(14, 0, 14, 0);
					navBtn.Margin = new Thickness(0, 0, 10, 6);
					actionRow.Children.Add(navBtn);
				}

				if (hasTourAction)
				{
					string tourId = article.RelatedTourId;
					string tourLabel = (!hasPageAction && !string.IsNullOrEmpty(article.ActionLabel)) ? article.ActionLabel : "Start related tour";
					Button tourBtn = hasPageAction
						? UiKit.MakeSecondaryButton(tourLabel, "compass", delegate { RaiseStartTour(tourId); })
						: UiKit.MakePrimaryButton(tourLabel, "compass", delegate { RaiseStartTour(tourId); });
					tourBtn.Height = 34;
					tourBtn.Padding = new Thickness(12, 0, 12, 0);
					tourBtn.Margin = new Thickness(0, 0, 10, 6);
					actionRow.Children.Add(tourBtn);
				}

				bodyPanel.Children.Add(actionRow);
			}

			sp.Children.Add(bodyPanel);
		}

		card.Child = sp;
		return card;
	}

	private void ToggleArticle(string id)
	{
		if (_expandedArticles.Contains(id))
			_expandedArticles.Remove(id);
		else
			_expandedArticles.Add(id);
		RenderActiveTab();
	}

	private UIElement BuildToursTab()
	{
		StackPanel root = new StackPanel();
		string query = (_searchBox.Text ?? string.Empty).Trim();

		// Featured 10-step Main Guided Tour
		TutorialDefinition mainTour = TutorialCatalog.GetMainTour();
		bool mainDone = _settings.TourCompleted || _settings.HasCompletedTutorial(mainTour.Id);

		Border hero = new Border();
		hero.CornerRadius = DesignTokens.RadiusMetricCard;
		hero.Padding = new Thickness(24, 22, 24, 22);
		hero.Margin = new Thickness(0, 0, 0, 22);
		hero.BorderThickness = new Thickness(1);
		hero.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");
		hero.Background = DesignTokens.OnboardingGradientBrush(DesignTokens.IsDark);

		Grid hg = new Grid();
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border iconBadge = new Border();
		iconBadge.Width = 52;
		iconBadge.Height = 52;
		iconBadge.CornerRadius = new CornerRadius(14);
		iconBadge.Margin = new Thickness(0, 0, 18, 0);
		iconBadge.VerticalAlignment = VerticalAlignment.Center;
		iconBadge.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		iconBadge.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		iconBadge.BorderThickness = new Thickness(1);
		FrameworkElement heroIcon = IconLibrary.CreateIconElement(mainTour.IconName ?? "compass", 24, "TextPrimaryBrush", 1.8);
		heroIcon.HorizontalAlignment = HorizontalAlignment.Center;
		heroIcon.VerticalAlignment = VerticalAlignment.Center;
		iconBadge.Child = heroIcon;
		SetColumn(iconBadge, 0);
		hg.Children.Add(iconBadge);

		StackPanel hMid = new StackPanel();
		hMid.VerticalAlignment = VerticalAlignment.Center;
		hMid.Margin = new Thickness(0, 0, 16, 0);

		StackPanel badgeRow = new StackPanel();
		badgeRow.Orientation = Orientation.Horizontal;
		badgeRow.Margin = new Thickness(0, 0, 0, 6);
		badgeRow.Children.Add(UiKit.MakeStatusBadge(mainTour.Steps.Count.ToString() + "-step tour", "blue"));

		Border timeBadge = UiKit.MakeStatusBadge(mainTour.EstimatedTime, "neutral");
		timeBadge.Margin = new Thickness(6, 0, 0, 0);
		badgeRow.Children.Add(timeBadge);

		if (mainDone)
		{
			Border doneBadge = UiKit.MakeStatusBadge("Completed", "success");
			doneBadge.Margin = new Thickness(6, 0, 0, 0);
			badgeRow.Children.Add(doneBadge);
		}
		hMid.Children.Add(badgeRow);

		TextBlock hTitle = UiKit.MakeText("Main Guided Tour", 20, FontWeights.SemiBold, "TextPrimaryBrush", false);
		hMid.Children.Add(hTitle);

		TextBlock hDesc = UiKit.MakeText(mainTour.Description, 13, FontWeights.Normal, "TextSecondaryBrush", false);
		hDesc.TextWrapping = TextWrapping.Wrap;
		hDesc.Margin = new Thickness(0, 4, 0, 0);
		hMid.Children.Add(hDesc);

		SetColumn(hMid, 1);
		hg.Children.Add(hMid);

		Button mainBtn = UiKit.MakePrimaryButton(mainDone ? "Replay tour" : "Start tour", "play", delegate
		{
			RaiseStartTour(mainTour.Id);
		});
		mainBtn.VerticalAlignment = VerticalAlignment.Center;
		mainBtn.Padding = new Thickness(18, 0, 18, 0);
		SetColumn(mainBtn, 2);
		hg.Children.Add(mainBtn);

		hero.Child = hg;
		root.Children.Add(hero);

		TextBlock subHeading = UiKit.MakeText("Task-based mini-tours", 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		subHeading.Margin = new Thickness(0, 0, 0, 12);
		root.Children.Add(subHeading);

		List<TutorialDefinition> contextual = TutorialCatalog.GetContextualTours();
		List<TutorialDefinition> filteredTours = new List<TutorialDefinition>();
		for (int i = 0; i < contextual.Count; i++)
		{
			TutorialDefinition t = contextual[i];
			if (query.Length == 0
				|| (t.Title != null && t.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
				|| (t.Description != null && t.Description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
			{
				filteredTours.Add(t);
			}
		}

		if (filteredTours.Count == 0)
		{
			root.Children.Add(UiKit.MakeEmptyState(
				"compass",
				"No matching tours",
				"Clear your search query to browse all 8 task-based mini-tours.",
				"Clear search",
				delegate { _searchBox.Text = string.Empty; }));
			return root;
		}

		UniformGrid grid = new UniformGrid();
		grid.Columns = 2;
		for (int i = 0; i < filteredTours.Count; i++)
		{
			TutorialDefinition tour = filteredTours[i];
			Border card = BuildMiniTourCard(tour);
			bool isLeft = (i % 2 == 0);
			card.Margin = new Thickness(isLeft ? 0 : 7, 0, isLeft ? 7 : 0, 14);
			grid.Children.Add(card);
		}
		root.Children.Add(grid);

		return root;
	}

	private Border BuildMiniTourCard(TutorialDefinition tour)
	{
		bool completed = _settings.HasCompletedTutorial(tour.Id);

		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusPanel;
		card.Padding = new Thickness(18, 16, 18, 16);
		card.BorderThickness = new Thickness(1);
		card.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid layout = new Grid();
		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		// Top row: icon + badges
		Grid top = new Grid();
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border iconWrap = new Border();
		iconWrap.Width = 34;
		iconWrap.Height = 34;
		iconWrap.CornerRadius = new CornerRadius(9);
		iconWrap.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		iconWrap.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		iconWrap.BorderThickness = new Thickness(1);
		string icName = IconLibrary.HasIcon(tour.IconName) ? tour.IconName : "compass";
		FrameworkElement ic = IconLibrary.CreateIconElement(icName, 17, "TextPrimaryBrush", 1.7);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		iconWrap.Child = ic;
		SetColumn(iconWrap, 0);
		top.Children.Add(iconWrap);

		StackPanel rightBadges = new StackPanel();
		rightBadges.Orientation = Orientation.Horizontal;
		rightBadges.VerticalAlignment = VerticalAlignment.Center;
		if (completed)
		{
			Border doneBadge = UiKit.MakeStatusBadge("Completed", "success");
			doneBadge.Margin = new Thickness(0, 0, 6, 0);
			rightBadges.Children.Add(doneBadge);
		}
		rightBadges.Children.Add(UiKit.MakeStatusBadge(tour.EstimatedTime, "neutral"));
		SetColumn(rightBadges, 2);
		top.Children.Add(rightBadges);

		SetRow(top, 0);
		layout.Children.Add(top);

		// Middle: title + description
		StackPanel mid = new StackPanel();
		mid.Margin = new Thickness(0, 12, 0, 14);

		TextBlock t = UiKit.MakeText(tour.Title, 14.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		t.TextWrapping = TextWrapping.Wrap;
		mid.Children.Add(t);

		TextBlock d = UiKit.MakeText(tour.Description, 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
		d.TextWrapping = TextWrapping.Wrap;
		d.LineHeight = 18;
		d.Margin = new Thickness(0, 4, 0, 0);
		mid.Children.Add(d);

		SetRow(mid, 1);
		layout.Children.Add(mid);

		// Bottom: step count + action
		Grid bottom = new Grid();
		bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock stepMeta = UiKit.MakeText(
			tour.Steps.Count.ToString() + (tour.Steps.Count == 1 ? " step" : " steps"),
			11.5, FontWeights.Normal, "TextMutedBrush", true);
		stepMeta.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(stepMeta, 0);
		bottom.Children.Add(stepMeta);

		string id = tour.Id;
		Button btn = UiKit.MakeSecondaryButton(completed ? "Replay" : "Start tour", "play", delegate
		{
			RaiseStartTour(id);
		});
		btn.Height = 32;
		btn.Padding = new Thickness(12, 0, 12, 0);
		SetColumn(btn, 1);
		bottom.Children.Add(btn);

		SetRow(bottom, 2);
		layout.Children.Add(bottom);

		card.Child = layout;
		return card;
	}

	private UIElement BuildGlossaryTab()
	{
		StackPanel root = new StackPanel();
		string query = (_searchBox.Text ?? string.Empty).Trim();

		TextBlock intro = UiKit.MakeText(
			"Plain-language explanations for storage measurements and concepts used across Storage Watch.",
			13, FontWeights.Normal, "TextSecondaryBrush", false);
		intro.TextWrapping = TextWrapping.Wrap;
		intro.Margin = new Thickness(0, 0, 0, 14);
		root.Children.Add(intro);

		List<GlossaryTerm> filtered = new List<GlossaryTerm>();
		for (int i = 0; i < _allGlossary.Count; i++)
		{
			GlossaryTerm g = _allGlossary[i];
			if (query.Length == 0
				|| (g.Term != null && g.Term.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
				|| (g.ShortDefinition != null && g.ShortDefinition.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
				|| (g.Details != null && g.Details.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
			{
				filtered.Add(g);
			}
		}

		if (filtered.Count == 0)
		{
			root.Children.Add(UiKit.MakeEmptyState(
				"book-open",
				"No matching glossary terms",
				"Clear your search to see all " + _allGlossary.Count.ToString() + " storage terms.",
				"Clear search",
				delegate { _searchBox.Text = string.Empty; }));
			return root;
		}

		TextBlock countNote = UiKit.MakeText(
			"Showing " + filtered.Count.ToString() + " of " + _allGlossary.Count.ToString() + " terms",
			12, FontWeights.Normal, "TextMutedBrush", true);
		countNote.Margin = new Thickness(0, 0, 0, 12);
		root.Children.Add(countNote);

		UniformGrid grid = new UniformGrid();
		grid.Columns = 2;
		for (int i = 0; i < filtered.Count; i++)
		{
			GlossaryTerm term = filtered[i];
			Border card = BuildGlossaryCard(term);
			bool isLeft = (i % 2 == 0);
			card.Margin = new Thickness(isLeft ? 0 : 7, 0, isLeft ? 7 : 0, 12);
			grid.Children.Add(card);
		}
		root.Children.Add(grid);

		return root;
	}

	private static Border BuildGlossaryCard(GlossaryTerm term)
	{
		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusPanel;
		card.Padding = new Thickness(18, 15, 18, 15);
		card.BorderThickness = new Thickness(1);
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel sp = new StackPanel();

		StackPanel head = new StackPanel();
		head.Orientation = Orientation.Horizontal;
		head.Margin = new Thickness(0, 0, 0, 6);

		FrameworkElement bookIcon = IconLibrary.CreateIconElement("book-open", 14, "TextMutedBrush", 1.8);
		bookIcon.VerticalAlignment = VerticalAlignment.Center;
		bookIcon.Margin = new Thickness(0, 0, 7, 0);
		head.Children.Add(bookIcon);

		TextBlock title = UiKit.MakeText(term.Term ?? string.Empty, 14.5, FontWeights.SemiBold, "TextPrimaryBrush", false);
		title.TextWrapping = TextWrapping.Wrap;
		head.Children.Add(title);

		sp.Children.Add(head);

		TextBlock shortDef = UiKit.MakeText(term.ShortDefinition ?? string.Empty, 13, FontWeights.Medium, "TextPrimaryBrush", false);
		shortDef.TextWrapping = TextWrapping.Wrap;
		shortDef.LineHeight = 19;
		sp.Children.Add(shortDef);

		if (!string.IsNullOrEmpty(term.Details))
		{
			TextBlock details = UiKit.MakeText(term.Details, 12.2, FontWeights.Normal, "TextSecondaryBrush", false);
			details.TextWrapping = TextWrapping.Wrap;
			details.LineHeight = 18;
			details.Margin = new Thickness(0, 6, 0, 0);
			sp.Children.Add(details);
		}

		card.Child = sp;
		return card;
	}

	private UIElement BuildShortcutsTab()
	{
		StackPanel root = new StackPanel();
		string query = (_searchBox.Text ?? string.Empty).Trim();
		List<ShortcutEntry> all = HelpContent.GetShortcuts();
		List<ShortcutEntry> matches = new List<ShortcutEntry>();

		for (int i = 0; i < all.Count; i++)
		{
			ShortcutEntry s = all[i];
			if (query.Length == 0
				|| (s.Keys != null && s.Keys.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
				|| (s.Action != null && s.Action.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
				|| (s.Category != null && s.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
			{
				matches.Add(s);
			}
		}

		if (matches.Count == 0)
		{
			root.Children.Add(UiKit.MakeEmptyState(
				"keyboard",
				"No matching shortcuts",
				"Clear your search to see all keyboard shortcuts.",
				"Clear search",
				delegate { _searchBox.Text = string.Empty; }));
			return root;
		}

		StackPanel rows = new StackPanel();

		// Header row
		Grid headerRow = new Grid();
		headerRow.Margin = new Thickness(20, 14, 20, 10);
		headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
		headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });

		TextBlock h1 = UiKit.MakeText("SHORTCUT", 11, FontWeights.SemiBold, "TextMutedBrush", true);
		SetColumn(h1, 0);
		headerRow.Children.Add(h1);

		TextBlock h2 = UiKit.MakeText("ACTION", 11, FontWeights.SemiBold, "TextMutedBrush", true);
		SetColumn(h2, 1);
		headerRow.Children.Add(h2);

		TextBlock h3 = UiKit.MakeText("CATEGORY", 11, FontWeights.SemiBold, "TextMutedBrush", true);
		h3.HorizontalAlignment = HorizontalAlignment.Right;
		SetColumn(h3, 2);
		headerRow.Children.Add(h3);

		rows.Children.Add(headerRow);

		for (int i = 0; i < matches.Count; i++)
		{
			ShortcutEntry entry = matches[i];
			Border sep = new Border();
			sep.Height = 1;
			sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
			rows.Children.Add(sep);

			Grid r = new Grid();
			r.Margin = new Thickness(20, 12, 20, 12);
			r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
			r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });

			Border keycap = BuildKeycaps(entry.Keys);
			keycap.VerticalAlignment = VerticalAlignment.Center;
			SetColumn(keycap, 0);
			r.Children.Add(keycap);

			TextBlock action = UiKit.MakeText(entry.Action, 13.5, FontWeights.Normal, "TextPrimaryBrush", false);
			action.TextWrapping = TextWrapping.Wrap;
			action.VerticalAlignment = VerticalAlignment.Center;
			SetColumn(action, 1);
			r.Children.Add(action);

			Border cat = UiKit.MakeStatusBadge(entry.Category ?? "General", "neutral");
			cat.HorizontalAlignment = HorizontalAlignment.Right;
			SetColumn(cat, 2);
			r.Children.Add(cat);

			rows.Children.Add(r);
		}

		root.Children.Add(UiKit.MakeSectionCard(rows, new Thickness(0)));
		return root;
	}

	private static Border BuildKeycaps(string keysText)
	{
		Border wrap = new Border();
		StackPanel sp = new StackPanel();
		sp.Orientation = Orientation.Horizontal;

		string[] parts = (keysText ?? string.Empty).Split('+');
		for (int i = 0; i < parts.Length; i++)
		{
			string part = parts[i].Trim();
			if (part.Length == 0 && (keysText ?? string.Empty).EndsWith("+"))
				part = "+";
			if (i > 0)
			{
				TextBlock plus = UiKit.MakeText("+", 11, FontWeights.Normal, "TextMutedBrush", true);
				plus.VerticalAlignment = VerticalAlignment.Center;
				plus.Margin = new Thickness(4, 0, 4, 0);
				sp.Children.Add(plus);
			}

			Border cap = new Border();
			cap.CornerRadius = new CornerRadius(6);
			cap.Padding = new Thickness(8, 3, 8, 4);
			cap.BorderThickness = new Thickness(1, 1, 1, 2);
			cap.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
			cap.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

			TextBlock lbl = UiKit.MakeText(part, 12, FontWeights.Medium, "TextPrimaryBrush", true);
			cap.Child = lbl;
			sp.Children.Add(cap);
		}

		wrap.Child = sp;
		return wrap;
	}

	private UIElement BuildPrivacyAndAboutTab()
	{
		StackPanel root = new StackPanel();

		// 1. Privacy commitments
		List<string> privacy = HelpContent.GetPrivacyPoints();
		string[] privacyIcons = new string[] { "lock", "eye-off", "shield-check", "settings" };
		UIElement[] privacyRows = new UIElement[privacy.Count];
		for (int i = 0; i < privacy.Count; i++)
		{
			Grid row = new Grid();
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

			FrameworkElement ic = IconLibrary.CreateIconElement(i < privacyIcons.Length ? privacyIcons[i] : "shield-check", 17, "SuccessFgBrush", 1.8);
			ic.VerticalAlignment = VerticalAlignment.Top;
			ic.Margin = new Thickness(0, 2, 12, 0);
			SetColumn(ic, 0);
			row.Children.Add(ic);

			TextBlock txt = UiKit.MakeText(privacy[i], 13, FontWeights.Normal, "TextSecondaryBrush", false);
			txt.TextWrapping = TextWrapping.Wrap;
			txt.LineHeight = 19;
			SetColumn(txt, 1);
			row.Children.Add(txt);

			privacyRows[i] = row;
		}
		Border privacyCard = UiKit.MakeSettingsSection("Privacy commitments", "Storage Watch operates strictly locally on your PC.", privacyRows);
		privacyCard.Margin = new Thickness(0, 0, 0, 16);
		root.Children.Add(privacyCard);

		// 2. About Storage Watch
		Grid aboutGrid = new Grid();
		aboutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		aboutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		aboutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_aboutLogoHost = new ContentControl();
		_aboutLogoHost.Focusable = false;
		_aboutLogoHost.VerticalAlignment = VerticalAlignment.Center;
		_aboutLogoHost.Margin = new Thickness(0, 0, 16, 0);
		BrandAssets.LogoVariant variant = DesignTokens.IsDark
			? BrandAssets.LogoVariant.PastelOnCarbon
			: BrandAssets.LogoVariant.CarbonOnPorcelain;
		_aboutLogoHost.Content = BrandAssets.CreateLogo(52, variant);
		SetColumn(_aboutLogoHost, 0);
		aboutGrid.Children.Add(_aboutLogoHost);

		StackPanel aboutMeta = new StackPanel();
		aboutMeta.VerticalAlignment = VerticalAlignment.Center;
		StackPanel nameRow = new StackPanel();
		nameRow.Orientation = Orientation.Horizontal;
		nameRow.Children.Add(UiKit.MakeText("Storage Watch", 18, FontWeights.SemiBold, "TextPrimaryBrush", false));
		Border vBadge = UiKit.MakeStatusBadge("v" + HelpContent.GetDisplayVersion(), "blue");
		vBadge.Margin = new Thickness(10, 0, 0, 0);
		nameRow.Children.Add(vBadge);
		Border mitBadge = UiKit.MakeStatusBadge("MIT License", "neutral");
		mitBadge.Margin = new Thickness(6, 0, 0, 0);
		nameRow.Children.Add(mitBadge);
		aboutMeta.Children.Add(nameRow);

		TextBlock tagline = UiKit.MakeText("Know where your space goes.", 13.5, FontWeights.Normal, "TextSecondaryBrush", false);
		tagline.Margin = new Thickness(0, 3, 0, 0);
		aboutMeta.Children.Add(tagline);

		TextBlock offlineNote = UiKit.MakeText("External links open only when you click them.", 12, FontWeights.Normal, "TextMutedBrush", false);
		offlineNote.Margin = new Thickness(0, 4, 0, 0);
		aboutMeta.Children.Add(offlineNote);
		SetColumn(aboutMeta, 1);
		aboutGrid.Children.Add(aboutMeta);

		Button repoBtn = UiKit.MakeSecondaryButton("GitHub repository", "external-link", delegate
		{
			AppServices.OpenUrl(RepoUrl);
		});
		repoBtn.VerticalAlignment = VerticalAlignment.Center;
		SetColumn(repoBtn, 2);
		aboutGrid.Children.Add(repoBtn);

		Border aboutCard = UiKit.MakeSectionCard(aboutGrid, new Thickness(20));
		aboutCard.Margin = new Thickness(0, 0, 0, 16);
		root.Children.Add(aboutCard);

		// 3. Release notes
		List<string> notes = HelpContent.GetReleaseNotes();
		UIElement[] noteRows = new UIElement[notes.Count];
		for (int i = 0; i < notes.Count; i++)
		{
			TextBlock nt = UiKit.MakeText(notes[i], 13, FontWeights.Normal, "TextSecondaryBrush", false);
			nt.TextWrapping = TextWrapping.Wrap;
			nt.LineHeight = 19;
			noteRows[i] = nt;
		}
		Border releaseCard = UiKit.MakeSettingsSection("Release notes", "Summary of major Storage Watch versions.", noteRows);
		releaseCard.Margin = new Thickness(0, 0, 0, 16);
		root.Children.Add(releaseCard);

		// 4. Third-party notices
		List<ThirdPartyNotice> notices = HelpContent.GetThirdPartyNotices();
		UIElement[] noticeRows = new UIElement[notices.Count];
		for (int i = 0; i < notices.Count; i++)
		{
			ThirdPartyNotice n = notices[i];
			Grid nr = new Grid();
			nr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			nr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			StackPanel left = new StackPanel();
			left.Margin = new Thickness(0, 0, 16, 0);
			StackPanel head = new StackPanel();
			head.Orientation = Orientation.Horizontal;
			head.Children.Add(UiKit.MakeText(n.Name, 13.5, FontWeights.SemiBold, "TextPrimaryBrush", false));
			Border lic = UiKit.MakeStatusBadge(n.License, "neutral");
			lic.Margin = new Thickness(8, 0, 0, 0);
			head.Children.Add(lic);
			left.Children.Add(head);

			TextBlock sum = UiKit.MakeText(n.Summary, 12.5, FontWeights.Normal, "TextSecondaryBrush", false);
			sum.TextWrapping = TextWrapping.Wrap;
			sum.LineHeight = 18;
			sum.Margin = new Thickness(0, 4, 0, 0);
			left.Children.Add(sum);
			SetColumn(left, 0);
			nr.Children.Add(left);

			if (!string.IsNullOrEmpty(n.Url))
			{
				string url = n.Url;
				Button link = UiKit.MakeGhostButton("Website", "external-link", delegate
				{
					AppServices.OpenUrl(url);
				});
				link.VerticalAlignment = VerticalAlignment.Center;
				SetColumn(link, 1);
				nr.Children.Add(link);
			}

			noticeRows[i] = nr;
		}
		Border thirdPartyCard = UiKit.MakeSettingsSection("Third-party notices", "Bundled fonts, vector icons, and runtime components.", noticeRows);
		root.Children.Add(thirdPartyCard);

		return root;
	}

	private void RaiseStartTour(string tourId)
	{
		if (string.IsNullOrEmpty(tourId))
			return;
		Action<string> h = StartTourRequested;
		if (h != null)
			h(tourId);
	}

	private void RaiseStartDemo()
	{
		Action h = StartDemoRequested;
		if (h != null)
			h();
	}

	private void RaiseNavigate(string pageKey)
	{
		if (string.IsNullOrEmpty(pageKey))
			return;
		Action<string> h = NavigateRequested;
		if (h != null)
			h(pageKey);
	}
}
