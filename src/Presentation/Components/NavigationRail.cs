using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Minimal collapsible NavigationRail (80px collapsed / 224px expanded).
// Circular high-contrast active indicator: white circle + dark icon on Carbon, black circle + white icon on Porcelain.
internal sealed class NavigationRail : Border
{
	internal sealed class NavItemDef
	{
		internal string Key;
		internal string Label;
		internal string Icon;
		internal bool BottomGroup;
	}

	private readonly StackPanel _topStack = new StackPanel();
	private readonly StackPanel _bottomStack = new StackPanel();
	private readonly Dictionary<string, NavRow> _rows = new Dictionary<string, NavRow>(StringComparer.OrdinalIgnoreCase);
	private readonly Button _toggleBtn;
	private bool _expanded;
	private string _activeKey = "Overview";

	internal event Action<string> PageSelected;
	internal event Action<bool> ExpandedChanged;

	internal bool IsExpanded { get { return _expanded; } }

	internal FrameworkElement GetNavElement(string key)
	{
		NavRow r;
		return _rows.TryGetValue(key, out r) ? r.Button : null;
	}

	private sealed class NavRow
	{
		internal NavItemDef Def;
		internal Button Button;
		internal Border Circle;
		internal ContentControl IconHost;
		internal TextBlock Label;
	}

	internal static readonly NavItemDef[] DefaultItems = new NavItemDef[]
	{
		new NavItemDef { Key = "Overview", Label = "Overview", Icon = "layout-grid" },
		new NavItemDef { Key = "Explorer", Label = "Storage Explorer", Icon = "folder" },
		new NavItemDef { Key = "Analytics", Label = "Analytics", Icon = "line-chart" },
		new NavItemDef { Key = "Duplicates", Label = "Duplicate Finder", Icon = "copy" },
		new NavItemDef { Key = "Developer", Label = "Developer Storage", Icon = "code-2" },
		new NavItemDef { Key = "Cleanup", Label = "Cleanup Center", Icon = "sparkles" },
		new NavItemDef { Key = "History", Label = "History", Icon = "history" },
		new NavItemDef { Key = "Settings", Label = "Settings", Icon = "settings", BottomGroup = true },
		new NavItemDef { Key = "Help", Label = "Help & Tutorials", Icon = "help-circle", BottomGroup = true }
	};

	internal NavigationRail(bool initialExpanded)
	{
		_expanded = initialExpanded;
		Width = _expanded ? DesignTokens.SidebarExpandedWidth : DesignTokens.SidebarCollapsedWidth;
		SetResourceReference(BackgroundProperty, "SidebarBrush");
		BorderThickness = new Thickness(0, 0, 1, 0);
		SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");

		Grid root = new Grid();
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		_topStack.Margin = new Thickness(0, 16, 0, 8);
		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		sv.Content = _topStack;
		Grid.SetRow(sv, 0);
		root.Children.Add(sv);

		_bottomStack.Margin = new Thickness(0, 8, 0, 14);
		Border sep = new Border();
		sep.Height = 1;
		sep.Margin = new Thickness(16, 0, 16, 10);
		sep.SetResourceReference(BackgroundProperty, "BorderSubtleBrush");
		_bottomStack.Children.Add(sep);

		for (int i = 0; i < DefaultItems.Length; i++)
		{
			NavRow row = BuildNavRow(DefaultItems[i]);
			_rows[row.Def.Key] = row;
			if (row.Def.BottomGroup)
				_bottomStack.Children.Add(row.Button);
			else
				_topStack.Children.Add(row.Button);
		}

		_toggleBtn = new Button();
		_toggleBtn.Style = (Style)Application.Current.Resources["SwGhostButton"];
		_toggleBtn.Height = 36;
		_toggleBtn.Margin = new Thickness(16, 6, 16, 0);
		_toggleBtn.HorizontalContentAlignment = HorizontalAlignment.Center;
		_toggleBtn.Click += delegate { SetExpanded(!_expanded); };
		AutomationProperties.SetName(_toggleBtn, "Toggle navigation sidebar");
		_bottomStack.Children.Add(_toggleBtn);

		Grid.SetRow(_bottomStack, 1);
		root.Children.Add(_bottomStack);

		Child = root;
		ApplyLayout();
		UpdateActiveVisuals();

		DesignTokens.ThemeChanged += delegate { UpdateActiveVisuals(); };
	}

	private NavRow BuildNavRow(NavItemDef def)
	{
		NavRow row = new NavRow();
		row.Def = def;

		Button b = new Button();
		b.Height = 46;
		b.Margin = new Thickness(12, 2, 12, 2);
		b.Background = Brushes.Transparent;
		b.BorderThickness = new Thickness(0);
		b.Cursor = Cursors.Hand;
		b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		b.FocusVisualStyle = (Style)Application.Current.Resources["SwFocusVisual"];
		AutomationProperties.SetName(b, def.Label);

		Grid inner = new Grid();
		inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
		inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border circle = new Border();
		circle.Width = 42;
		circle.Height = 42;
		circle.CornerRadius = new CornerRadius(21);
		circle.HorizontalAlignment = HorizontalAlignment.Center;
		circle.VerticalAlignment = VerticalAlignment.Center;
		ContentControl iconHost = new ContentControl();
		iconHost.HorizontalAlignment = HorizontalAlignment.Center;
		iconHost.VerticalAlignment = VerticalAlignment.Center;
		iconHost.IsHitTestVisible = false;
		circle.Child = iconHost;
		Grid.SetColumn(circle, 0);
		inner.Children.Add(circle);

		TextBlock lbl = new TextBlock();
		lbl.Text = def.Label;
		lbl.FontFamily = BrandFonts.Ui;
		lbl.FontSize = 14;
		lbl.FontWeight = FontWeights.Medium;
		lbl.VerticalAlignment = VerticalAlignment.Center;
		lbl.Margin = new Thickness(10, 0, 8, 0);
		lbl.TextTrimming = TextTrimming.CharacterEllipsis;
		Grid.SetColumn(lbl, 1);
		inner.Children.Add(lbl);

		ControlTemplate tmpl = new ControlTemplate(typeof(Button));
		FrameworkElementFactory host = new FrameworkElementFactory(typeof(Border));
		host.Name = "rowBd";
		host.SetValue(Border.BackgroundProperty, Brushes.Transparent);
		host.SetValue(Border.CornerRadiusProperty, new CornerRadius(23));
		host.SetValue(Border.PaddingProperty, new Thickness(4, 0, 4, 0));
		FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
		cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		host.AppendChild(cp);
		tmpl.VisualTree = host;

		Trigger hover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
		hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("HoverBrush"), "rowBd"));
		tmpl.Triggers.Add(hover);

		b.Template = tmpl;
		b.Content = inner;
		string key = def.Key;
		b.Click += delegate
		{
			SetActive(key);
			Action<string> h = PageSelected;
			if (h != null) h(key);
		};

		row.Button = b;
		row.Circle = circle;
		row.IconHost = iconHost;
		row.Label = lbl;
		return row;
	}

	internal void SetActive(string key)
	{
		if (string.IsNullOrEmpty(key) || !_rows.ContainsKey(key))
			return;
		_activeKey = key;
		UpdateActiveVisuals();
	}

	internal void SetExpanded(bool expanded)
	{
		_expanded = expanded;
		Width = _expanded ? DesignTokens.SidebarExpandedWidth : DesignTokens.SidebarCollapsedWidth;
		ApplyLayout();
		UpdateActiveVisuals();
		Action<bool> h = ExpandedChanged;
		if (h != null) h(_expanded);
	}

	private void ApplyLayout()
	{
		foreach (NavRow row in _rows.Values)
		{
			row.Label.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;
			row.Button.ToolTip = _expanded ? null : row.Def.Label;
			row.Button.Margin = _expanded ? new Thickness(12, 2, 12, 2) : new Thickness(14, 3, 14, 3);
		}
		_toggleBtn.ToolTip = _expanded ? "Collapse sidebar (Ctrl+B)" : "Expand sidebar (Ctrl+B)";
		_toggleBtn.Content = IconLibrary.CreateIconElement(_expanded ? "panel-left-close" : "panel-left-open", 18, "TextMutedBrush", 1.8);
	}

	private void UpdateActiveVisuals()
	{
		foreach (NavRow row in _rows.Values)
		{
			bool active = string.Equals(row.Def.Key, _activeKey, StringComparison.OrdinalIgnoreCase);
			if (active)
			{
				row.Circle.SetResourceReference(BackgroundProperty, "NavActiveBgBrush");
				row.IconHost.Content = IconLibrary.CreateIconElement(row.Def.Icon, 20, "NavActiveFgBrush", 1.9);
				row.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
				row.Label.FontWeight = FontWeights.SemiBold;
			}
			else
			{
				row.Circle.Background = Brushes.Transparent;
				row.IconHost.Content = IconLibrary.CreateIconElement(row.Def.Icon, 20, "TextSecondaryBrush", 1.75);
				row.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
				row.Label.FontWeight = FontWeights.Medium;
			}
		}
	}
}
