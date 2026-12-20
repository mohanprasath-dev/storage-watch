using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Ctrl+K Global Search palette across known report folders, app pages, settings, help articles, and safe actions.
// Never scans the filesystem on keystrokes.
internal sealed class GlobalSearchOverlay : Grid
{
	internal sealed class SearchResultItem
	{
		internal string Category;
		internal string Title;
		internal string Subtitle;
		internal string Icon;
		internal Action Execute;
	}

	private readonly TextBox _input;
	private readonly StackPanel _resultsHost;
	private readonly List<SearchResultItem> _allItems = new List<SearchResultItem>();
	private List<SearchResultItem> _visible = new List<SearchResultItem>();
	private int _selectedIndex;
	private Func<List<SearchResultItem>> _provider;

	internal bool IsOpen { get { return Visibility == Visibility.Visible; } }

	internal GlobalSearchOverlay(Func<List<SearchResultItem>> provider)
	{
		_provider = provider;
		Visibility = Visibility.Collapsed;
		SetResourceReference(BackgroundProperty, "ScrimBrush");

		MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (e.OriginalSource == this)
				Close();
		};

		Border card = new Border();
		card.Width = 580;
		card.MaxHeight = 460;
		card.VerticalAlignment = VerticalAlignment.Top;
		card.Margin = new Thickness(0, 88, 0, 0);
		card.CornerRadius = DesignTokens.RadiusDialog;
		card.BorderThickness = new Thickness(1);
		card.SetResourceReference(Border.BackgroundProperty, "SurfaceElevatedBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

		Grid layout = new Grid();
		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Input bar
		Grid inputRow = new Grid();
		inputRow.Margin = new Thickness(16, 14, 16, 12);
		inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement sIcon = IconLibrary.CreateIconElement("search", 18, "TextMutedBrush", 1.8);
		sIcon.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(sIcon, 0);
		inputRow.Children.Add(sIcon);

		_input = new TextBox();
		_input.Background = Brushes.Transparent;
		_input.BorderThickness = new Thickness(0);
		_input.FontFamily = BrandFonts.Ui;
		_input.FontSize = 15;
		_input.Margin = new Thickness(12, 0, 8, 0);
		_input.VerticalAlignment = VerticalAlignment.Center;
		_input.SetResourceReference(TextBox.ForegroundProperty, "TextPrimaryBrush");
		_input.SetResourceReference(TextBox.CaretBrushProperty, "TextPrimaryBrush");
		AutomationProperties.SetName(_input, "Search Storage Watch");
		_input.TextChanged += delegate { RefreshList(); };
		_input.PreviewKeyDown += OnInputKeyDown;
		Grid.SetColumn(_input, 1);
		inputRow.Children.Add(_input);

		TextBlock escHint = new TextBlock();
		escHint.Text = "Esc";
		escHint.FontFamily = BrandFonts.Mono;
		escHint.FontSize = 11;
		escHint.VerticalAlignment = VerticalAlignment.Center;
		escHint.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		Grid.SetColumn(escHint, 2);
		inputRow.Children.Add(escHint);

		Grid.SetRow(inputRow, 0);
		layout.Children.Add(inputRow);

		Border divider = new Border();
		divider.Height = 1;
		divider.SetResourceReference(BackgroundProperty, "BorderSubtleBrush");
		Grid.SetRow(divider, 1);
		layout.Children.Add(divider);

		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.Padding = new Thickness(8);
		_resultsHost = new StackPanel();
		sv.Content = _resultsHost;
		Grid.SetRow(sv, 2);
		layout.Children.Add(sv);

		card.Child = layout;
		Children.Add(card);
	}

	internal void Open()
	{
		_allItems.Clear();
		if (_provider != null)
		{
			List<SearchResultItem> supplied = _provider();
			if (supplied != null)
				_allItems.AddRange(supplied);
		}
		_input.Text = string.Empty;
		_selectedIndex = 0;
		Visibility = Visibility.Visible;
		RefreshList();
		Dispatcher.BeginInvoke(new Action(delegate { _input.Focus(); }));
	}

	internal void Close()
	{
		Visibility = Visibility.Collapsed;
	}

	private void OnInputKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Escape)
		{
			Close();
			e.Handled = true;
		}
		else if (e.Key == Key.Down && _visible.Count > 0)
		{
			_selectedIndex = Math.Min(_visible.Count - 1, _selectedIndex + 1);
			RenderRows();
			e.Handled = true;
		}
		else if (e.Key == Key.Up && _visible.Count > 0)
		{
			_selectedIndex = Math.Max(0, _selectedIndex - 1);
			RenderRows();
			e.Handled = true;
		}
		else if (e.Key == Key.Enter && _visible.Count > 0 && _selectedIndex >= 0 && _selectedIndex < _visible.Count)
		{
			SearchResultItem item = _visible[_selectedIndex];
			Close();
			if (item.Execute != null)
				item.Execute();
			e.Handled = true;
		}
	}

	private void RefreshList()
	{
		string q = (_input.Text ?? string.Empty).Trim();
		if (q.Length == 0)
		{
			_visible = _allItems.Take(14).ToList();
		}
		else
		{
			_visible = _allItems
				.Where(i =>
					(i.Title != null && i.Title.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(i.Subtitle != null && i.Subtitle.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
					(i.Category != null && i.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0))
				.Take(20)
				.ToList();
		}
		_selectedIndex = 0;
		RenderRows();
	}

	private void RenderRows()
	{
		_resultsHost.Children.Clear();
		if (_visible.Count == 0)
		{
			TextBlock empty = new TextBlock();
			empty.Text = "No matching pages, folders, settings, or help articles.";
			empty.FontFamily = BrandFonts.Ui;
			empty.FontSize = 13;
			empty.Margin = new Thickness(12, 20, 12, 20);
			empty.HorizontalAlignment = HorizontalAlignment.Center;
			empty.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
			_resultsHost.Children.Add(empty);
			return;
		}

		for (int i = 0; i < _visible.Count; i++)
		{
			int idx = i;
			SearchResultItem item = _visible[i];
			Border row = new Border();
			row.CornerRadius = new CornerRadius(10);
			row.Padding = new Thickness(12, 9, 12, 9);
			row.Margin = new Thickness(0, 1, 0, 1);
			row.Cursor = Cursors.Hand;
			if (idx == _selectedIndex)
				row.SetResourceReference(BackgroundProperty, "SelectedBrush");
			else
				row.Background = Brushes.Transparent;

			Grid g = new Grid();
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
			g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			FrameworkElement ico = IconLibrary.CreateIconElement(item.Icon ?? "search", 16, "TextSecondaryBrush", 1.8);
			ico.VerticalAlignment = VerticalAlignment.Center;
			ico.Margin = new Thickness(0, 0, 10, 0);
			Grid.SetColumn(ico, 0);
			g.Children.Add(ico);

			StackPanel sp = new StackPanel();
			sp.VerticalAlignment = VerticalAlignment.Center;
			TextBlock t = new TextBlock();
			t.Text = item.Title;
			t.FontFamily = BrandFonts.Ui;
			t.FontSize = 13;
			t.FontWeight = FontWeights.Medium;
			t.TextTrimming = TextTrimming.CharacterEllipsis;
			t.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
			sp.Children.Add(t);
			if (!string.IsNullOrEmpty(item.Subtitle))
			{
				TextBlock sub = new TextBlock();
				sub.Text = item.Subtitle;
				sub.FontFamily = item.Category == "Folder" ? BrandFonts.Mono : BrandFonts.Ui;
				sub.FontSize = 11.5;
				sub.TextTrimming = TextTrimming.CharacterEllipsis;
				sub.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
				sp.Children.Add(sub);
			}
			Grid.SetColumn(sp, 1);
			g.Children.Add(sp);

			TextBlock cat = new TextBlock();
			cat.Text = item.Category;
			cat.FontFamily = BrandFonts.Ui;
			cat.FontSize = 11;
			cat.VerticalAlignment = VerticalAlignment.Center;
			cat.Margin = new Thickness(8, 0, 0, 0);
			cat.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
			Grid.SetColumn(cat, 2);
			g.Children.Add(cat);

			row.Child = g;
			AutomationProperties.SetName(row, (item.Category ?? "") + ": " + (item.Title ?? "") + (string.IsNullOrEmpty(item.Subtitle) ? "" : ". " + item.Subtitle));
			row.MouseEnter += delegate { if (_selectedIndex != idx) row.SetResourceReference(BackgroundProperty, "HoverBrush"); };
			row.MouseLeave += delegate { if (_selectedIndex != idx) row.Background = Brushes.Transparent; };
			row.MouseLeftButtonUp += delegate
			{
				Close();
				if (item.Execute != null) item.Execute();
			};
			_resultsHost.Children.Add(row);
			if (idx == _selectedIndex)
				row.BringIntoView();
		}
	}
}
