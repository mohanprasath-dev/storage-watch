using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

// Custom native Windows title bar with WindowChrome support:
// drag, double-click maximize, resize, snap, accessible window menu, approved logo, search trigger, alerts, and native Windows min/max/close.
internal sealed class AppTitleBar : Border
{
	private readonly Button _maxBtn;
	private readonly TextBlock _bellDot;
	private readonly Button _searchBtn;
	private readonly Window _window;

	internal event Action SearchRequested;
	internal event Action NotificationsRequested;

	internal FrameworkElement SearchTrigger { get { return _searchBtn; } }

	internal AppTitleBar(Window window)
	{
		_window = window;
		Height = DesignTokens.TitleBarHeight;
		SetResourceReference(BackgroundProperty, "BgBrush");
		BorderThickness = new Thickness(0, 0, 0, 1);
		SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");

		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		// Left: Logo + Product Name
		StackPanel brand = new StackPanel();
		brand.Orientation = Orientation.Horizontal;
		brand.VerticalAlignment = VerticalAlignment.Center;
		brand.Margin = new Thickness(20, 0, 16, 0);
		brand.Children.Add(BrandAssets.CreateLogo(22, BrandAssets.LogoVariant.ThemeAdaptive));

		TextBlock title = new TextBlock();
		title.Text = "Storage Watch";
		title.FontFamily = BrandFonts.Ui;
		title.FontSize = 14;
		title.FontWeight = FontWeights.SemiBold;
		title.VerticalAlignment = VerticalAlignment.Center;
		title.Margin = new Thickness(10, 0, 0, 0);
		title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
		brand.Children.Add(title);
		Grid.SetColumn(brand, 0);
		grid.Children.Add(brand);

		// Center: Global Search Trigger (Ctrl+K) — real keyboard-focusable Button for full accessibility!
		_searchBtn = new Button();
		_searchBtn.Height = 34;
		_searchBtn.Width = 340;
		_searchBtn.HorizontalAlignment = HorizontalAlignment.Center;
		_searchBtn.VerticalAlignment = VerticalAlignment.Center;
		_searchBtn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		_searchBtn.BorderThickness = new Thickness(1);
		_searchBtn.Cursor = Cursors.Hand;
		_searchBtn.SetResourceReference(BackgroundProperty, "SurfaceSecondaryBrush");
		_searchBtn.SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");
		_searchBtn.FocusVisualStyle = (Style)Application.Current.Resources["SwFocusVisual"];
		WindowChrome.SetIsHitTestVisibleInChrome(_searchBtn, true);
		AutomationProperties.SetName(_searchBtn, "Search folders, settings, and help (Ctrl+K)");
		_searchBtn.ToolTip = "Search folders, settings, and help (Ctrl+K)";

		ControlTemplate searchTmpl = new ControlTemplate(typeof(Button));
		FrameworkElementFactory sbd = new FrameworkElementFactory(typeof(Border));
		sbd.Name = "sbd";
		sbd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
		sbd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
		sbd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
		sbd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
		FrameworkElementFactory scp = new FrameworkElementFactory(typeof(ContentPresenter));
		scp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		scp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
		sbd.AppendChild(scp);
		searchTmpl.VisualTree = sbd;
		Trigger sHover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
		sHover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("HoverBrush"), "sbd"));
		searchTmpl.Triggers.Add(sHover);
		_searchBtn.Template = searchTmpl;

		Grid sg = new Grid();
		sg.Margin = new Thickness(12, 0, 10, 0);
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		FrameworkElement sIcon = IconLibrary.CreateIconElement("search", 15, "TextMutedBrush", 1.8);
		sIcon.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(sIcon, 0);
		sg.Children.Add(sIcon);

		TextBlock sText = new TextBlock();
		sText.Text = "Search folders, settings, help...";
		sText.FontFamily = BrandFonts.Ui;
		sText.FontSize = 13;
		sText.VerticalAlignment = VerticalAlignment.Center;
		sText.Margin = new Thickness(8, 0, 8, 0);
		sText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		Grid.SetColumn(sText, 1);
		sg.Children.Add(sText);

		Border kbd = new Border();
		kbd.CornerRadius = new CornerRadius(5);
		kbd.Padding = new Thickness(6, 2, 6, 2);
		kbd.BorderThickness = new Thickness(1);
		kbd.VerticalAlignment = VerticalAlignment.Center;
		kbd.SetResourceReference(BackgroundProperty, "SurfacePrimaryBrush");
		kbd.SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");
		TextBlock kbdText = new TextBlock();
		kbdText.Text = "Ctrl+K";
		kbdText.FontFamily = BrandFonts.Mono;
		kbdText.FontSize = 11;
		kbdText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
		kbd.Child = kbdText;
		Grid.SetColumn(kbd, 2);
		sg.Children.Add(kbd);

		_searchBtn.Content = sg;
		_searchBtn.Click += delegate
		{
			Action h = SearchRequested;
			if (h != null) h();
		};
		Grid.SetColumn(_searchBtn, 1);
		grid.Children.Add(_searchBtn);

		// Right actions: Notification bell
		Grid bellWrap = new Grid();
		bellWrap.Margin = new Thickness(0, 0, 8, 0);
		bellWrap.VerticalAlignment = VerticalAlignment.Center;
		Button bellBtn = new Button();
		bellBtn.Style = (Style)Application.Current.Resources["SwIconButton"];
		bellBtn.Width = 36;
		bellBtn.Height = 36;
		bellBtn.ToolTip = "Alerts & status";
		AutomationProperties.SetName(bellBtn, "Alerts and status");
		bellBtn.Content = IconLibrary.CreateIconElement("bell", 18, "TextSecondaryBrush", 1.8);
		WindowChrome.SetIsHitTestVisibleInChrome(bellBtn, true);
		bellBtn.Click += delegate
		{
			Action h = NotificationsRequested;
			if (h != null) h();
		};
		bellWrap.Children.Add(bellBtn);

		_bellDot = new TextBlock();
		_bellDot.Text = "●";
		_bellDot.FontSize = 9;
		_bellDot.HorizontalAlignment = HorizontalAlignment.Right;
		_bellDot.VerticalAlignment = VerticalAlignment.Top;
		_bellDot.Margin = new Thickness(0, 5, 6, 0);
		_bellDot.IsHitTestVisible = false;
		_bellDot.Visibility = Visibility.Collapsed;
		_bellDot.SetResourceReference(TextBlock.ForegroundProperty, "WarningFgBrush");
		bellWrap.Children.Add(_bellDot);

		Grid.SetColumn(bellWrap, 2);
		grid.Children.Add(bellWrap);

		// Native Windows caption controls (Min / Max / Close — never macOS traffic lights!)
		StackPanel chromeBtns = new StackPanel();
		chromeBtns.Orientation = Orientation.Horizontal;
		chromeBtns.VerticalAlignment = VerticalAlignment.Stretch;

		Button minBtn = MakeCaptionButton("minus", "Minimize", false);
		minBtn.Click += delegate { _window.WindowState = WindowState.Minimized; };
		chromeBtns.Children.Add(minBtn);

		_maxBtn = MakeCaptionButton("maximize-2", "Maximize", false);
		_maxBtn.Click += delegate
		{
			_window.WindowState = _window.WindowState == WindowState.Maximized
				? WindowState.Normal
				: WindowState.Maximized;
		};
		chromeBtns.Children.Add(_maxBtn);

		Button closeBtn = MakeCaptionButton("x", "Close", true);
		closeBtn.Click += delegate { _window.Close(); };
		chromeBtns.Children.Add(closeBtn);

		Grid.SetColumn(chromeBtns, 3);
		grid.Children.Add(chromeBtns);

		Child = grid;

		_window.StateChanged += delegate { UpdateMaximizeGlyph(); };
	}

	internal void SetAlertIndicator(bool hasAlert)
	{
		_bellDot.Visibility = hasAlert ? Visibility.Visible : Visibility.Collapsed;
	}

	internal void UpdateMaximizeGlyph()
	{
		bool max = _window.WindowState == WindowState.Maximized;
		_maxBtn.Content = IconLibrary.CreateIconElement(max ? "minimize-2" : "maximize-2", 14, "TextSecondaryBrush", 1.7);
		_maxBtn.ToolTip = max ? "Restore" : "Maximize";
		AutomationProperties.SetName(_maxBtn, max ? "Restore window" : "Maximize window");
	}

	private static Button MakeCaptionButton(string icon, string tooltip, bool isClose)
	{
		Button b = new Button();
		b.Width = 46;
		b.Height = DesignTokens.TitleBarHeight;
		b.Background = Brushes.Transparent;
		b.BorderThickness = new Thickness(0);
		b.Cursor = Cursors.Hand;
		b.ToolTip = tooltip;
		b.Focusable = false;
		AutomationProperties.SetName(b, tooltip);
		b.Content = IconLibrary.CreateIconElement(icon, 14, "TextSecondaryBrush", 1.7);
		WindowChrome.SetIsHitTestVisibleInChrome(b, true);

		ControlTemplate tmpl = new ControlTemplate(typeof(Button));
		FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
		bd.Name = "bd";
		bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
		FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
		cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
		cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
		bd.AppendChild(cp);
		tmpl.VisualTree = bd;

		Trigger hover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
		if (isClose)
		{
			hover.Setters.Add(new Setter(Border.BackgroundProperty, DesignTokens.BrushFromHex("#C42B1C"), "bd"));
		}
		else
		{
			hover.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("HoverBrush"), "bd"));
		}
		tmpl.Triggers.Add(hover);

		b.Template = tmpl;
		if (isClose)
		{
			b.MouseEnter += delegate { b.Content = IconLibrary.CreateIconElement(icon, 14, Brushes.White, 1.8); };
			b.MouseLeave += delegate { b.Content = IconLibrary.CreateIconElement(icon, 14, "TextSecondaryBrush", 1.7); };
		}
		return b;
	}
}
