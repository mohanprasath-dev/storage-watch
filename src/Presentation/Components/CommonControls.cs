using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

// Reusable Swiss minimalist UI factory helpers and controls bound to DesignTokens.
// Zero hard-coded theme colors; fixed pastel card fills always pair with Carbon-black ink.
internal static class UiKit
{
	internal static Style FindStyle(string key)
	{
		Application app = Application.Current;
		if (app != null && app.Resources.Contains(key))
			return app.Resources[key] as Style;
		return null;
	}

	internal static TextBlock MakeText(string text, double size, FontWeight weight, string brushKey, bool mono = false)
	{
		TextBlock tb = new TextBlock();
		tb.Text = text ?? string.Empty;
		tb.FontFamily = mono ? BrandFonts.Mono : BrandFonts.Ui;
		tb.FontSize = size;
		tb.FontWeight = weight;
		if (mono)
			Typography.SetNumeralAlignment(tb, FontNumeralAlignment.Tabular);
		if (!string.IsNullOrEmpty(brushKey))
			tb.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
		return tb;
	}

	internal static Button MakePrimaryButton(string label, string iconName, RoutedEventHandler onClick)
	{
		return MakeStyledButton("SwPrimaryButton", label, iconName, "PrimaryBtnFgBrush", 15, DesignTokens.PrimaryButtonHeight, onClick);
	}

	internal static Button MakeSecondaryButton(string label, string iconName, RoutedEventHandler onClick)
	{
		return MakeStyledButton("SwSecondaryButton", label, iconName, "TextPrimaryBrush", 15, DesignTokens.PrimaryButtonHeight, onClick);
	}

	internal static Button MakeGhostButton(string label, string iconName, RoutedEventHandler onClick)
	{
		return MakeStyledButton("SwGhostButton", label, iconName, "TextSecondaryBrush", 14, 34, onClick);
	}

	internal static Button MakeDangerButton(string label, string iconName, RoutedEventHandler onClick)
	{
		return MakeStyledButton("SwDangerButton", label, iconName, "CriticalFgBrush", 15, DesignTokens.PrimaryButtonHeight, onClick);
	}

	private static Button MakeStyledButton(string styleKey, string label, string iconName, string iconBrushKey, double iconSize, double height, RoutedEventHandler onClick)
	{
		Button b = new Button();
		Style st = FindStyle(styleKey);
		if (st != null)
			b.Style = st;
		b.Height = height;

		string text = label ?? string.Empty;
		if (!string.IsNullOrEmpty(iconName))
		{
			StackPanel sp = new StackPanel();
			sp.Orientation = Orientation.Horizontal;
			sp.VerticalAlignment = VerticalAlignment.Center;
			sp.HorizontalAlignment = HorizontalAlignment.Center;

			FrameworkElement ic = IconLibrary.CreateIconElement(iconName, iconSize, iconBrushKey, 1.8);
			ic.VerticalAlignment = VerticalAlignment.Center;
			sp.Children.Add(ic);

			if (text.Length > 0)
			{
				TextBlock tb = new TextBlock();
				tb.Text = text;
				tb.VerticalAlignment = VerticalAlignment.Center;
				tb.Margin = new Thickness(8, 0, 0, 0);
				sp.Children.Add(tb);
			}
			b.Content = sp;
		}
		else
		{
			b.Content = text;
		}

		if (text.Length > 0)
			AutomationProperties.SetName(b, text);

		if (onClick != null)
			b.Click += onClick;
		return b;
	}

	internal static Button MakeIconButton(string iconName, string tooltip, RoutedEventHandler onClick)
	{
		Button b = new Button();
		Style st = FindStyle("SwIconButton");
		if (st != null)
			b.Style = st;
		b.Width = 36;
		b.Height = 36;
		if (!string.IsNullOrEmpty(tooltip))
		{
			b.ToolTip = tooltip;
			AutomationProperties.SetName(b, tooltip);
		}
		if (!string.IsNullOrEmpty(iconName))
			b.Content = IconLibrary.CreateIconElement(iconName, 17, "TextSecondaryBrush", 1.8);
		if (onClick != null)
			b.Click += onClick;
		return b;
	}

	internal static Border MakeStatusBadge(string text, string tone)
	{
		string bgKey = "SurfaceSecondaryBrush";
		string fgKey = "TextSecondaryBrush";
		string borderKey = "BorderSubtleBrush";
		bool showBorder = true;

		string key = (tone ?? "neutral").Trim().ToLowerInvariant();
		if (key == "success")
		{
			bgKey = "SuccessBgBrush";
			fgKey = "SuccessFgBrush";
			borderKey = "SuccessBgBrush";
			showBorder = false;
		}
		else if (key == "warning")
		{
			bgKey = "WarningBgBrush";
			fgKey = "WarningFgBrush";
			borderKey = "WarningBgBrush";
			showBorder = false;
		}
		else if (key == "critical")
		{
			bgKey = "CriticalBgBrush";
			fgKey = "CriticalFgBrush";
			borderKey = "CriticalBgBrush";
			showBorder = false;
		}
		else if (key == "info")
		{
			bgKey = "InfoBgBrush";
			fgKey = "InfoFgBrush";
			borderKey = "InfoBgBrush";
			showBorder = false;
		}
		else if (key == "blue")
		{
			bgKey = "BrandPowderBlueBrush";
			fgKey = "BrandCardInkBrush";
			showBorder = false;
		}
		else if (key == "sage")
		{
			bgKey = "BrandSoftSageBrush";
			fgKey = "BrandCardInkBrush";
			showBorder = false;
		}
		else if (key == "yellow")
		{
			bgKey = "BrandButterYellowBrush";
			fgKey = "BrandCardInkBrush";
			showBorder = false;
		}
		else if (key == "lavender")
		{
			bgKey = "BrandMistLavenderBrush";
			fgKey = "BrandCardInkBrush";
			showBorder = false;
		}

		Border badge = new Border();
		badge.CornerRadius = DesignTokens.RadiusBadge;
		badge.Padding = new Thickness(8, 3, 8, 3);
		badge.VerticalAlignment = VerticalAlignment.Center;
		badge.HorizontalAlignment = HorizontalAlignment.Left;
		badge.SnapsToDevicePixels = true;
		badge.SetResourceReference(Border.BackgroundProperty, bgKey);
		if (showBorder)
		{
			badge.BorderThickness = new Thickness(1);
			badge.SetResourceReference(Border.BorderBrushProperty, borderKey);
		}
		else
		{
			badge.BorderThickness = new Thickness(0);
		}

		TextBlock tb = MakeText(text ?? string.Empty, 11.5, FontWeights.Medium, fgKey, false);
		tb.VerticalAlignment = VerticalAlignment.Center;
		badge.Child = tb;
		return badge;
	}

	internal static Border MakeSectionCard(UIElement child, Thickness padding)
	{
		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusPanel;
		card.Padding = padding;
		card.BorderThickness = new Thickness(1);
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfacePrimaryBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		card.Child = child;
		return card;
	}

	internal static Grid MakePageHeader(string title, string subtitle, UIElement rightAction)
	{
		Grid header = new Grid();
		header.Margin = new Thickness(0, 0, 0, 20);
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel left = new StackPanel();
		left.VerticalAlignment = VerticalAlignment.Center;

		TextBlock titleBlock = MakeText(title ?? string.Empty, 28, FontWeights.SemiBold, "TextPrimaryBrush", false);
		titleBlock.TextWrapping = TextWrapping.Wrap;
		left.Children.Add(titleBlock);

		if (!string.IsNullOrEmpty(subtitle))
		{
			TextBlock subBlock = MakeText(subtitle, 13, FontWeights.Normal, "TextMutedBrush", false);
			subBlock.TextWrapping = TextWrapping.Wrap;
			subBlock.Margin = new Thickness(0, 4, 0, 0);
			left.Children.Add(subBlock);
		}

		Grid.SetColumn(left, 0);
		header.Children.Add(left);

		if (rightAction != null)
		{
			FrameworkElement actionEl = rightAction as FrameworkElement;
			if (actionEl != null)
			{
				actionEl.VerticalAlignment = VerticalAlignment.Center;
				actionEl.Margin = new Thickness(16, 0, 0, 0);
			}
			Grid.SetColumn(rightAction, 1);
			header.Children.Add(rightAction);
		}

		return header;
	}

	internal static Border MakeMetricCard(
		string pastelBrushKey,
		string iconName,
		string valueText,
		string labelText,
		string subText,
		out TextBlock valueBlock,
		out TextBlock labelBlock,
		out TextBlock subBlock)
	{
		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusMetricCard;
		card.Padding = new Thickness(DesignTokens.CardPadding);
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, string.IsNullOrEmpty(pastelBrushKey) ? "BrandPowderBlueBrush" : pastelBrushKey);

		StackPanel sp = new StackPanel();

		if (!string.IsNullOrEmpty(iconName))
		{
			FrameworkElement icon = IconLibrary.CreateIconElement(iconName, 24, "BrandCardInkBrush", 1.8);
			icon.HorizontalAlignment = HorizontalAlignment.Left;
			icon.Margin = new Thickness(0, 0, 0, 14);
			sp.Children.Add(icon);
		}

		valueBlock = MakeText(valueText ?? string.Empty, 36, FontWeights.Medium, "BrandCardInkBrush", false);
		Typography.SetNumeralAlignment(valueBlock, FontNumeralAlignment.Tabular);
		valueBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		sp.Children.Add(valueBlock);

		labelBlock = MakeText(labelText ?? string.Empty, 13.5, FontWeights.Medium, "BrandCardInkBrush", false);
		labelBlock.Margin = new Thickness(0, 6, 0, 0);
		labelBlock.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(labelBlock);

		subBlock = MakeText(subText ?? string.Empty, 12, FontWeights.Normal, "BrandCardInkBrush", false);
		subBlock.Opacity = 0.72;
		subBlock.Margin = new Thickness(0, 2, 0, 0);
		subBlock.TextWrapping = TextWrapping.Wrap;
		subBlock.Visibility = string.IsNullOrEmpty(subText) ? Visibility.Collapsed : Visibility.Visible;
		sp.Children.Add(subBlock);

		card.Child = sp;
		return card;
	}

	internal static Border MakeEmptyState(string iconName, string title, string description, string actionLabel, RoutedEventHandler onAction)
	{
		return BuildStateCard(iconName, "SurfaceSecondaryBrush", "TextMutedBrush", title, description, actionLabel, onAction, false);
	}

	internal static Border MakeErrorState(string title, string description, string actionLabel, RoutedEventHandler onAction)
	{
		return BuildStateCard("alert-circle", "CriticalBgBrush", "CriticalFgBrush", title, description, actionLabel, onAction, true);
	}

	private static Border BuildStateCard(
		string iconName,
		string iconBgKey,
		string iconFgKey,
		string title,
		string description,
		string actionLabel,
		RoutedEventHandler onAction,
		bool isError)
	{
		Border wrap = new Border();
		wrap.Padding = new Thickness(28, 36, 28, 36);
		wrap.HorizontalAlignment = HorizontalAlignment.Stretch;
		wrap.VerticalAlignment = VerticalAlignment.Center;

		StackPanel sp = new StackPanel();
		sp.HorizontalAlignment = HorizontalAlignment.Center;
		sp.MaxWidth = 420;

		Border iconCircle = new Border();
		iconCircle.Width = 72;
		iconCircle.Height = 72;
		iconCircle.CornerRadius = new CornerRadius(36);
		iconCircle.HorizontalAlignment = HorizontalAlignment.Center;
		iconCircle.Margin = new Thickness(0, 0, 0, 16);
		iconCircle.SetResourceReference(Border.BackgroundProperty, iconBgKey);
		if (!isError)
		{
			iconCircle.BorderThickness = new Thickness(1);
			iconCircle.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
		}
		FrameworkElement ic = IconLibrary.CreateIconElement(string.IsNullOrEmpty(iconName) ? "folder" : iconName, 44, iconFgKey, 1.5);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		iconCircle.Child = ic;
		sp.Children.Add(iconCircle);

		TextBlock t = MakeText(title ?? string.Empty, 16, FontWeights.SemiBold, "TextPrimaryBrush", false);
		t.TextAlignment = TextAlignment.Center;
		t.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(t);

		if (!string.IsNullOrEmpty(description))
		{
			TextBlock d = MakeText(description, 13, FontWeights.Normal, "TextMutedBrush", false);
			d.TextAlignment = TextAlignment.Center;
			d.TextWrapping = TextWrapping.Wrap;
			d.Margin = new Thickness(0, 6, 0, 0);
			d.LineHeight = 19;
			sp.Children.Add(d);
		}

		if (!string.IsNullOrEmpty(actionLabel) && onAction != null)
		{
			Button btn = isError
				? MakeSecondaryButton(actionLabel, "refresh-cw", onAction)
				: MakePrimaryButton(actionLabel, null, onAction);
			btn.HorizontalAlignment = HorizontalAlignment.Center;
			btn.Margin = new Thickness(0, 18, 0, 0);
			sp.Children.Add(btn);
		}

		wrap.Child = sp;
		return wrap;
	}

	internal static Border MakeUsageBar(double usedFraction, string fillBrushKey, double height)
	{
		double h = height > 0 ? height : 6;
		double r = h * 0.5;
		double clamped = usedFraction;
		if (double.IsNaN(clamped) || double.IsInfinity(clamped) || clamped < 0.0)
			clamped = 0.0;
		else if (clamped > 1.0)
			clamped = 1.0;

		Border track = new Border();
		track.Height = h;
		track.CornerRadius = new CornerRadius(r);
		track.ClipToBounds = true;
		track.SnapsToDevicePixels = true;
		track.SetResourceReference(Border.BackgroundProperty, "BarTrackBrush");

		Border fill = new Border();
		fill.Height = h;
		fill.CornerRadius = new CornerRadius(r);
		fill.HorizontalAlignment = HorizontalAlignment.Left;
		fill.Width = 0;
		fill.SetResourceReference(Border.BackgroundProperty, string.IsNullOrEmpty(fillBrushKey) ? "BrandPowderBlueBrush" : fillBrushKey);

		track.Child = fill;
		track.SizeChanged += delegate
		{
			double tw = track.ActualWidth;
			if (tw > 0)
				fill.Width = Math.Max(clamped > 0 ? Math.Min(tw, r * 2) : 0, tw * clamped);
		};
		track.Loaded += delegate
		{
			double tw = track.ActualWidth;
			if (tw > 0)
				fill.Width = Math.Max(clamped > 0 ? Math.Min(tw, r * 2) : 0, tw * clamped);
		};

		return track;
	}

	internal static Border MakeFolderIconBadge(string brushKey, double size)
	{
		double s = size > 0 ? size : 36;
		Border badge = new Border();
		badge.Width = s;
		badge.Height = s;
		badge.CornerRadius = new CornerRadius(Math.Round(s * 0.28));
		badge.VerticalAlignment = VerticalAlignment.Center;
		badge.HorizontalAlignment = HorizontalAlignment.Center;
		badge.SnapsToDevicePixels = true;
		badge.SetResourceReference(Border.BackgroundProperty, string.IsNullOrEmpty(brushKey) ? "FolderBlueBrush" : brushKey);

		double iconSize = Math.Max(12, Math.Round(s * 0.52));
		FrameworkElement ic = IconLibrary.CreateIconElement("folder", iconSize, "BrandCardInkBrush", 1.8);
		ic.HorizontalAlignment = HorizontalAlignment.Center;
		ic.VerticalAlignment = VerticalAlignment.Center;
		badge.Child = ic;
		return badge;
	}

	internal static Border MakeDetailsDrawer(string title, UIElement body, RoutedEventHandler onClose)
	{
		Border panel = new Border();
		panel.CornerRadius = DesignTokens.RadiusPanel;
		panel.BorderThickness = new Thickness(1);
		panel.SnapsToDevicePixels = true;
		panel.SetResourceReference(Border.BackgroundProperty, "SurfaceElevatedBrush");
		panel.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid root = new Grid();
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Header with title and close button
		Border header = new Border();
		header.Padding = new Thickness(20, 14, 12, 14);
		header.BorderThickness = new Thickness(0, 0, 0, 1);
		header.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid hg = new Grid();
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		hg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock titleBlock = MakeText(title ?? "Details", 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
		titleBlock.VerticalAlignment = VerticalAlignment.Center;
		titleBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		Grid.SetColumn(titleBlock, 0);
		hg.Children.Add(titleBlock);

		Button closeBtn = MakeIconButton("x", "Close details", onClose);
		closeBtn.Width = 32;
		closeBtn.Height = 32;
		Grid.SetColumn(closeBtn, 1);
		hg.Children.Add(closeBtn);

		header.Child = hg;
		Grid.SetRow(header, 0);
		root.Children.Add(header);

		// Scrollable body
		ScrollViewer sv = new ScrollViewer();
		sv.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		sv.Padding = new Thickness(20, 16, 20, 20);
		sv.Content = body;
		Grid.SetRow(sv, 1);
		root.Children.Add(sv);

		panel.Child = root;
		return panel;
	}

	internal static Border MakeSettingsSection(string title, string subtitle, params UIElement[] rows)
	{
		StackPanel content = new StackPanel();

		if (!string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(subtitle))
		{
			StackPanel head = new StackPanel();
			head.Margin = new Thickness(20, 18, 20, 14);
			if (!string.IsNullOrEmpty(title))
			{
				TextBlock tb = MakeText(title, 15, FontWeights.SemiBold, "TextPrimaryBrush", false);
				head.Children.Add(tb);
			}
			if (!string.IsNullOrEmpty(subtitle))
			{
				TextBlock sb = MakeText(subtitle, 12.5, FontWeights.Normal, "TextMutedBrush", false);
				sb.TextWrapping = TextWrapping.Wrap;
				sb.Margin = new Thickness(0, 3, 0, 0);
				head.Children.Add(sb);
			}
			content.Children.Add(head);
		}

		if (rows != null)
		{
			for (int i = 0; i < rows.Length; i++)
			{
				UIElement row = rows[i];
				if (row == null)
					continue;
				if (i > 0 || !string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(subtitle))
				{
					Border sep = new Border();
					sep.Height = 1;
					sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
					content.Children.Add(sep);
				}
				Border rowWrap = new Border();
				rowWrap.Padding = new Thickness(20, 14, 20, 14);
				rowWrap.Child = row;
				content.Children.Add(rowWrap);
			}
		}

		return MakeSectionCard(content, new Thickness(0));
	}

	internal static Grid MakeSettingRow(string title, string description, UIElement control)
	{
		Grid row = new Grid();
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		StackPanel left = new StackPanel();
		left.VerticalAlignment = VerticalAlignment.Center;
		left.Margin = new Thickness(0, 0, 20, 0);

		TextBlock titleBlock = MakeText(title ?? string.Empty, 13.5, FontWeights.Medium, "TextPrimaryBrush", false);
		titleBlock.TextWrapping = TextWrapping.Wrap;
		left.Children.Add(titleBlock);

		if (!string.IsNullOrEmpty(description))
		{
			TextBlock descBlock = MakeText(description, 12, FontWeights.Normal, "TextMutedBrush", false);
			descBlock.TextWrapping = TextWrapping.Wrap;
			descBlock.Margin = new Thickness(0, 2, 0, 0);
			left.Children.Add(descBlock);
		}

		Grid.SetColumn(left, 0);
		row.Children.Add(left);

		if (control != null)
		{
			FrameworkElement ctrl = control as FrameworkElement;
			if (ctrl != null)
				ctrl.VerticalAlignment = VerticalAlignment.Center;
			Grid.SetColumn(control, 1);
			row.Children.Add(control);
		}

		return row;
	}
}

// Accessible keyboard-navigable segmented pill selector.
internal sealed class SegmentedControl : Border
{
	private readonly StackPanel _panel = new StackPanel();
	private readonly List<Border> _pills = new List<Border>();
	private readonly List<TextBlock> _labels = new List<TextBlock>();
	private readonly List<string> _options = new List<string>();
	private int _selectedIndex = -1;

	internal event EventHandler SelectionChanged;

	internal int SelectedIndex
	{
		get { return _selectedIndex; }
		set
		{
			if (_options.Count == 0)
			{
				_selectedIndex = -1;
				return;
			}
			int next = value;
			if (next < 0) next = 0;
			if (next >= _options.Count) next = _options.Count - 1;
			if (next == _selectedIndex)
				return;
			_selectedIndex = next;
			UpdateVisuals();
			EventHandler h = SelectionChanged;
			if (h != null)
				h(this, EventArgs.Empty);
		}
	}

	internal string SelectedOption
	{
		get
		{
			if (_selectedIndex >= 0 && _selectedIndex < _options.Count)
				return _options[_selectedIndex];
			return string.Empty;
		}
	}

	internal SegmentedControl(params string[] options)
		: this((IList<string>)options)
	{
	}

	internal SegmentedControl(IList<string> options)
	{
		CornerRadius = new CornerRadius(10);
		Padding = new Thickness(3);
		BorderThickness = new Thickness(1);
		HorizontalAlignment = HorizontalAlignment.Left;
		VerticalAlignment = VerticalAlignment.Center;
		Focusable = true;
		FocusVisualStyle = null;
		SnapsToDevicePixels = true;
		SetResourceReference(BackgroundProperty, "SurfaceSecondaryBrush");
		SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");

		_panel.Orientation = Orientation.Horizontal;
		Child = _panel;

		if (options != null)
		{
			for (int i = 0; i < options.Count; i++)
			{
				string text = options[i] ?? string.Empty;
				_options.Add(text);
				int idx = i;

				Border pill = new Border();
				pill.CornerRadius = new CornerRadius(7);
				pill.Padding = new Thickness(12, 6, 12, 6);
				pill.Margin = i > 0 ? new Thickness(2, 0, 0, 0) : new Thickness(0);
				pill.Cursor = Cursors.Hand;
				pill.SnapsToDevicePixels = true;
				AutomationProperties.SetName(pill, text);

				TextBlock lbl = UiKit.MakeText(text, 12.5, FontWeights.Medium, "TextSecondaryBrush", false);
				lbl.VerticalAlignment = VerticalAlignment.Center;
				lbl.HorizontalAlignment = HorizontalAlignment.Center;
				pill.Child = lbl;

				pill.MouseLeftButtonUp += delegate
				{
					Focus();
					SelectedIndex = idx;
				};
				pill.MouseEnter += delegate
				{
					if (_selectedIndex != idx)
						pill.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
				};
				pill.MouseLeave += delegate
				{
					if (_selectedIndex != idx)
						pill.Background = Brushes.Transparent;
				};

				_pills.Add(pill);
				_labels.Add(lbl);
				_panel.Children.Add(pill);
			}
		}

		if (_options.Count > 0)
			_selectedIndex = 0;
		UpdateVisuals();

		GotKeyboardFocus += delegate
		{
			BorderThickness = new Thickness(1.5);
			SetResourceReference(BorderBrushProperty, "FocusRingBrush");
		};
		LostKeyboardFocus += delegate
		{
			BorderThickness = new Thickness(1);
			SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");
		};
		KeyDown += OnKeyDown;
	}

	private void OnKeyDown(object sender, KeyEventArgs e)
	{
		if (_options.Count == 0)
			return;
		if (e.Key == Key.Left || e.Key == Key.Up)
		{
			SelectedIndex = (_selectedIndex - 1 + _options.Count) % _options.Count;
			e.Handled = true;
		}
		else if (e.Key == Key.Right || e.Key == Key.Down)
		{
			SelectedIndex = (_selectedIndex + 1) % _options.Count;
			e.Handled = true;
		}
		else if (e.Key == Key.Home)
		{
			SelectedIndex = 0;
			e.Handled = true;
		}
		else if (e.Key == Key.End)
		{
			SelectedIndex = _options.Count - 1;
			e.Handled = true;
		}
	}

	private void UpdateVisuals()
	{
		for (int i = 0; i < _pills.Count; i++)
		{
			bool active = (i == _selectedIndex);
			if (active)
			{
				_pills[i].SetResourceReference(Border.BackgroundProperty, "NavActiveBgBrush");
				_labels[i].SetResourceReference(TextBlock.ForegroundProperty, "NavActiveFgBrush");
			}
			else
			{
				_pills[i].Background = Brushes.Transparent;
				_labels[i].SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
			}
		}
		if (_selectedIndex >= 0 && _selectedIndex < _options.Count)
			AutomationProperties.SetName(this, "Selected option: " + _options[_selectedIndex]);
	}
}

// Compact elevated notification toast with semantic tone icon, message, and dismiss button.
internal sealed class NotificationToast : Border
{
	private readonly ContentControl _iconHost = new ContentControl();
	private readonly TextBlock _messageBlock;

	internal event EventHandler Dismissed;

	internal NotificationToast(string message, string tone)
	{
		CornerRadius = new CornerRadius(12);
		Padding = new Thickness(14, 10, 10, 10);
		BorderThickness = new Thickness(1);
		SnapsToDevicePixels = true;
		SetResourceReference(BackgroundProperty, "SurfaceElevatedBrush");
		SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");

		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_iconHost.VerticalAlignment = VerticalAlignment.Center;
		_iconHost.Margin = new Thickness(0, 0, 10, 0);
		Grid.SetColumn(_iconHost, 0);
		grid.Children.Add(_iconHost);

		_messageBlock = UiKit.MakeText(string.Empty, 13, FontWeights.Normal, "TextPrimaryBrush", false);
		_messageBlock.TextWrapping = TextWrapping.Wrap;
		_messageBlock.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(_messageBlock, 1);
		grid.Children.Add(_messageBlock);

		Button closeBtn = UiKit.MakeIconButton("x", "Dismiss notification", delegate
		{
			EventHandler h = Dismissed;
			if (h != null)
				h(this, EventArgs.Empty);
		});
		closeBtn.Width = 28;
		closeBtn.Height = 28;
		closeBtn.Margin = new Thickness(8, 0, 0, 0);
		Grid.SetColumn(closeBtn, 2);
		grid.Children.Add(closeBtn);

		Child = grid;
		SetMessage(message, tone);
	}

	internal void SetMessage(string message, string tone)
	{
		_messageBlock.Text = message ?? string.Empty;
		string key = (tone ?? "info").Trim().ToLowerInvariant();
		string iconName = "info";
		string brushKey = "InfoFgBrush";
		string borderKey = "BorderSubtleBrush";

		if (key == "success")
		{
			iconName = "check-circle-2";
			brushKey = "SuccessFgBrush";
			borderKey = "SuccessBgBrush";
		}
		else if (key == "warning")
		{
			iconName = "alert-triangle";
			brushKey = "WarningFgBrush";
			borderKey = "WarningBgBrush";
		}
		else if (key == "critical" || key == "error")
		{
			iconName = "alert-circle";
			brushKey = "CriticalFgBrush";
			borderKey = "CriticalBgBrush";
		}

		_iconHost.Content = IconLibrary.CreateIconElement(iconName, 17, brushKey, 1.8);
		SetResourceReference(BorderBrushProperty, borderKey);
	}
}
