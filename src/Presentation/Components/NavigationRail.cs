using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Grouped NavigationRail defaulting to expanded (224px) for first-time discoverability,
// collapsible to 80px icon-only rail with tooltips. Uses plain-language labels grouped by task.
internal sealed class NavigationRail : Border
{
	internal sealed class NavItemDef
	{
		internal string Key;
		internal string Label;
		internal string Icon;
		internal string Group;
		internal bool BottomGroup;
		internal string TooltipHint;
	}

	private readonly StackPanel _topStack = new StackPanel();
	private readonly StackPanel _bottomStack = new StackPanel();
	private readonly Dictionary<string, NavRow> _rows = new Dictionary<string, NavRow>(StringComparer.OrdinalIgnoreCase);
	private readonly List<TextBlock> _groupHeaders = new List<TextBlock>();
	private readonly Button _toggleBtn;
	private readonly TextBlock _toggleLabel;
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
		new NavItemDef { Key = "Overview", Label = "Dashboard", Icon = "layout-grid", Group = "OVERVIEW", TooltipHint = "Storage health summary and next steps" },
		new NavItemDef { Key = "Explorer", Label = "Explore storage", Icon = "folder", Group = "ANALYZE", TooltipHint = "Inspect folders, file types, and treemap" },
		new NavItemDef { Key = "Duplicates", Label = "Find duplicates", Icon = "copy", Group = "ANALYZE", TooltipHint = "Opt-in exact duplicate file finder" },
		new NavItemDef { Key = "Developer", Label = "Developer files", Icon = "code-2", Group = "ANALYZE", TooltipHint = "Build outputs, dependencies, and caches" },
		new NavItemDef { Key = "Analytics", Label = "Storage trends", Icon = "line-chart", Group = "ANALYZE", TooltipHint = "Growth charts and space forecasts" },
		new NavItemDef { Key = "Cleanup", Label = "Review cleanup", Icon = "sparkles", Group = "MANAGE", TooltipHint = "Safe Recycle Bin review and allowlist" },
		new NavItemDef { Key = "History", Label = "Storage history", Icon = "history", Group = "MANAGE", TooltipHint = "Compare past snapshots over time" },
		new NavItemDef { Key = "Settings", Label = "Settings", Icon = "settings", Group = "PREFERENCES", BottomGroup = true, TooltipHint = "Theme, monitoring, alerts, and safety" },
		new NavItemDef { Key = "Help", Label = "Help & tutorials", Icon = "help-circle", Group = "PREFERENCES", BottomGroup = true, TooltipHint = "Offline guides, glossary, and tours (F1)" }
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

		_topStack.Margin = new Thickness(0, 12, 0, 8);
		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		sv.Content = _topStack;
		Grid.SetRow(sv, 0);
		root.Children.Add(sv);

		_bottomStack.Margin = new Thickness(0, 6, 0, 12);
		Border sep = new Border();
		sep.Height = 1;
		sep.Margin = new Thickness(16, 0, 16, 8);
		sep.SetResourceReference(BackgroundProperty, "BorderSubtleBrush");
		_bottomStack.Children.Add(sep);

		string lastTopGroup = null;
		string lastBottomGroup = null;
		for (int i = 0; i < DefaultItems.Length; i++)
		{
			NavItemDef def = DefaultItems[i];
			if (def.BottomGroup)
			{
				if (def.Group != lastBottomGroup)
				{
					TextBlock gh = MakeGroupHeader(def.Group, false);
					_groupHeaders.Add(gh);
					_bottomStack.Children.Add(gh);
					lastBottomGroup = def.Group;
				}
				NavRow row = BuildNavRow(def);
				_rows[row.Def.Key] = row;
				_bottomStack.Children.Add(row.Button);
			}
			else
			{
				if (def.Group != lastTopGroup)
				{
					TextBlock gh = MakeGroupHeader(def.Group, lastTopGroup != null);
					_groupHeaders.Add(gh);
					_topStack.Children.Add(gh);
					lastTopGroup = def.Group;
				}
				NavRow row = BuildNavRow(def);
				_rows[row.Def.Key] = row;
				_topStack.Children.Add(row.Button);
			}
		}

		_toggleBtn = new Button();
		_toggleBtn.Style = (Style)Application.Current.Resources["SwGhostButton"];
		_toggleBtn.Height = 36;
		_toggleBtn.Margin = new Thickness(14, 8, 14, 0);
		_toggleBtn.HorizontalContentAlignment = HorizontalAlignment.Center;
		_toggleBtn.Click += delegate { SetExpanded(!_expanded); };
		AutomationProperties.SetName(_toggleBtn, "Toggle navigation sidebar");

		_toggleLabel = new TextBlock();
		_toggleLabel.Text = "Collapse menu";
		_toggleLabel.FontFamily = BrandFonts.Ui;
		_toggleLabel.FontSize = 12.5;
		_toggleLabel.VerticalAlignment = VerticalAlignment.Center;
		_toggleLabel.Margin = new Thickness(8, 0, 0, 0);
		_toggleLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");

		_bottomStack.Children.Add(_toggleBtn);

		Grid.SetRow(_bottomStack, 1);
		root.Children.Add(_bottomStack);

		Child = root;
		ApplyLayout();
		UpdateActiveVisuals();

		DesignTokens.ThemeChanged += delegate { UpdateActiveVisuals(); };
	}

	private static TextBlock MakeGroupHeader(string text, bool extraTopMargin)
	{
		TextBlock tb = new TextBlock();
		tb.Text = text;
		tb.FontFamily = BrandFonts.Ui;
		tb.FontSize = 10.5;
		tb.FontWeight = FontWeights.SemiBold;
		tb.Margin = new Thickness(24, extraTopMargin ? 14 : 4, 16, 4);
		tb.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		return tb;
	}

	private NavRow BuildNavRow(NavItemDef def)
	{
		NavRow row = new NavRow();
		row.Def = def;

		Button b = new Button();
		b.Height = 42;
		b.Margin = new Thickness(12, 1, 12, 1);
		b.Background = Brushes.Transparent;
		b.BorderThickness = new Thickness(0);
		b.Cursor = Cursors.Hand;
		b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		b.FocusVisualStyle = (Style)Application.Current.Resources["SwFocusVisual"];
		AutomationProperties.SetName(b, def.Label + " — " + def.TooltipHint);

		Grid inner = new Grid();
		inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
		inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border circle = new Border();
		circle.Width = 36;
		circle.Height = 36;
		circle.CornerRadius = new CornerRadius(18);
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
		lbl.FontSize = 13.5;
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
		host.SetValue(Border.CornerRadiusProperty, new CornerRadius(20));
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
		for (int i = 0; i < _groupHeaders.Count; i++)
			_groupHeaders[i].Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;

		foreach (NavRow row in _rows.Values)
		{
			row.Label.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;
			row.Button.ToolTip = _expanded ? row.Def.TooltipHint : (row.Def.Label + " — " + row.Def.TooltipHint);
			row.Button.Margin = _expanded ? new Thickness(12, 1, 12, 1) : new Thickness(16, 3, 16, 3);
		}

		StackPanel tp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
		tp.Children.Add(IconLibrary.CreateIconElement(_expanded ? "panel-left-close" : "panel-left-open", 16, "TextMutedBrush", 1.8));
		if (_expanded)
			tp.Children.Add(_toggleLabel);
		_toggleBtn.Content = tp;
		_toggleBtn.ToolTip = _expanded ? "Collapse sidebar (Ctrl+B)" : "Expand sidebar (Ctrl+B)";
		_toggleBtn.HorizontalContentAlignment = _expanded ? HorizontalAlignment.Left : HorizontalAlignment.Center;
		_toggleBtn.Padding = _expanded ? new Thickness(12, 0, 12, 0) : new Thickness(0);
	}

	private void UpdateActiveVisuals()
	{
		foreach (NavRow row in _rows.Values)
		{
			bool active = string.Equals(row.Def.Key, _activeKey, StringComparison.OrdinalIgnoreCase);
			if (active)
			{
				row.Circle.SetResourceReference(BackgroundProperty, "NavActiveBgBrush");
				row.IconHost.Content = IconLibrary.CreateIconElement(row.Def.Icon, 18, "NavActiveFgBrush", 1.9);
				row.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
				row.Label.FontWeight = FontWeights.SemiBold;
			}
			else
			{
				row.Circle.Background = Brushes.Transparent;
				row.IconHost.Content = IconLibrary.CreateIconElement(row.Def.Icon, 18, "TextSecondaryBrush", 1.75);
				row.Label.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
				row.Label.FontWeight = FontWeights.Medium;
			}
		}
	}
}
