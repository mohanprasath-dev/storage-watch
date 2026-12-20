using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Structured request DTO for CleanupConfirmationDialog.
internal sealed class CleanupDialogRequest
{
	public string FullPath { get; set; }
	public string MeasuredSizeText { get; set; }
	public string MeasuredTimestampText { get; set; }
	public string ItemCountText { get; set; }
	public string Classification { get; set; }
	public string Ecosystem { get; set; }
	public string Impact { get; set; }
	public string Restoration { get; set; }
	public bool RequiresInternet { get; set; }
	public string WarningNote { get; set; }
	public bool IsSimulatedTutorialExample { get; set; }
}

// Accessible, borderless rounded confirmation dialog matching the Carbon/Porcelain design system.
// Cancel always receives initial keyboard focus; Send to Recycle Bin requires explicit activation.
internal sealed class CleanupConfirmationDialog : Window
{
	private bool _confirmed;
	private bool _simulatedClicked;
	private readonly Button _cancelBtn;

	internal static bool ShowConfirmation(Window owner, CleanupDialogRequest request)
	{
		if (request == null)
			return false;
		CleanupConfirmationDialog dlg = new CleanupConfirmationDialog(owner, request);
		bool? res = dlg.ShowDialog();
		return res.HasValue && res.Value && dlg._confirmed;
	}

	internal static bool ShowSimulatedConfirmation(Window owner, CleanupDialogRequest request)
	{
		if (request == null)
			return false;
		request.IsSimulatedTutorialExample = true;
		CleanupConfirmationDialog dlg = new CleanupConfirmationDialog(owner, request);
		dlg.ShowDialog();
		// Real confirmation is never set on a simulated preview dialog.
		return dlg._simulatedClicked;
	}

	internal CleanupConfirmationDialog(Window owner, CleanupDialogRequest request)
	{
		Title = request.IsSimulatedTutorialExample
			? "Tutorial: Confirm Recycle Bin Action"
			: "Confirm Recycle Bin Action";
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		SizeToContent = SizeToContent.Height;
		Width = 560;
		MaxWidth = 600;
		FontFamily = BrandFonts.Ui;

		if (owner != null && owner.IsVisible)
		{
			Owner = owner;
			WindowStartupLocation = WindowStartupLocation.CenterOwner;
		}
		else
		{
			WindowStartupLocation = WindowStartupLocation.CenterScreen;
		}

		// Soft scrim/elevation outer frame
		Border outerShadowPad = new Border();
		outerShadowPad.Padding = new Thickness(12);
		outerShadowPad.Background = Brushes.Transparent;

		Border card = new Border();
		card.CornerRadius = DesignTokens.RadiusDialog;
		card.BorderThickness = new Thickness(1);
		card.SnapsToDevicePixels = true;
		card.SetResourceReference(Border.BackgroundProperty, "SurfaceElevatedBrush");
		card.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

		Grid root = new Grid();
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		// Header
		Grid header = new Grid();
		header.Margin = new Thickness(24, 22, 16, 12);
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Border iconBadge = new Border();
		iconBadge.Width = 40;
		iconBadge.Height = 40;
		iconBadge.CornerRadius = new CornerRadius(12);
		iconBadge.Margin = new Thickness(0, 0, 14, 0);
		iconBadge.VerticalAlignment = VerticalAlignment.Top;
		iconBadge.SetResourceReference(Border.BackgroundProperty, request.IsSimulatedTutorialExample ? "BrandButterYellowBrush" : "CriticalBgBrush");
		FrameworkElement hdrIcon = IconLibrary.CreateIconElement(
			request.IsSimulatedTutorialExample ? "book-open" : "trash-2",
			19,
			request.IsSimulatedTutorialExample ? "BrandCardInkBrush" : "CriticalFgBrush",
			1.8);
		hdrIcon.HorizontalAlignment = HorizontalAlignment.Center;
		hdrIcon.VerticalAlignment = VerticalAlignment.Center;
		iconBadge.Child = hdrIcon;
		Grid.SetColumn(iconBadge, 0);
		header.Children.Add(iconBadge);

		StackPanel headText = new StackPanel();
		headText.VerticalAlignment = VerticalAlignment.Center;
		TextBlock titleBlock = UiKit.MakeText(
			"Send this folder to the Recycle Bin?",
			18,
			FontWeights.SemiBold,
			"TextPrimaryBrush",
			false);
		titleBlock.TextWrapping = TextWrapping.Wrap;
		headText.Children.Add(titleBlock);

		TextBlock subBlock = UiKit.MakeText(
			"Review the exact path, measured size, and restoration details before continuing.",
			12.5,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		subBlock.TextWrapping = TextWrapping.Wrap;
		subBlock.Margin = new Thickness(0, 3, 0, 0);
		headText.Children.Add(subBlock);
		Grid.SetColumn(headText, 1);
		header.Children.Add(headText);

		Button closeBtn = UiKit.MakeIconButton("x", "Cancel and close", delegate
		{
			_confirmed = false;
			DialogResult = false;
		});
		closeBtn.Width = 32;
		closeBtn.Height = 32;
		closeBtn.VerticalAlignment = VerticalAlignment.Top;
		closeBtn.Focusable = false;
		Grid.SetColumn(closeBtn, 2);
		header.Children.Add(closeBtn);

		header.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
		{
			if (e.ButtonState == MouseButtonState.Pressed)
			{
				try { DragMove(); }
				catch { }
			}
		};

		Grid.SetRow(header, 0);
		root.Children.Add(header);

		// Body
		ScrollViewer bodyScroll = new ScrollViewer();
		bodyScroll.MaxHeight = 520;
		bodyScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		bodyScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
		bodyScroll.Padding = new Thickness(24, 4, 24, 18);

		StackPanel body = new StackPanel();

		// Tutorial example banner
		if (request.IsSimulatedTutorialExample)
		{
			Border tutBanner = new Border();
			tutBanner.CornerRadius = new CornerRadius(12);
			tutBanner.Padding = new Thickness(14, 11, 14, 11);
			tutBanner.Margin = new Thickness(0, 0, 0, 14);
			tutBanner.SetResourceReference(Border.BackgroundProperty, "BrandButterYellowBrush");

			StackPanel tutRow = new StackPanel();
			tutRow.Orientation = Orientation.Horizontal;
			FrameworkElement infoIc = IconLibrary.CreateIconElement("info", 16, "BrandCardInkBrush", 1.9);
			infoIc.VerticalAlignment = VerticalAlignment.Center;
			infoIc.Margin = new Thickness(0, 0, 10, 0);
			tutRow.Children.Add(infoIc);

			TextBlock tutText = UiKit.MakeText(
				"Tutorial example — nothing will be sent to the Recycle Bin.",
				13,
				FontWeights.Medium,
				"BrandCardInkBrush",
				false);
			tutText.TextWrapping = TextWrapping.Wrap;
			tutText.VerticalAlignment = VerticalAlignment.Center;
			tutRow.Children.Add(tutText);

			tutBanner.Child = tutRow;
			body.Children.Add(tutBanner);
		}

		// Classification & Ecosystem badges row
		if (!string.IsNullOrEmpty(request.Classification) || !string.IsNullOrEmpty(request.Ecosystem))
		{
			StackPanel badgeRow = new StackPanel();
			badgeRow.Orientation = Orientation.Horizontal;
			badgeRow.Margin = new Thickness(0, 0, 0, 10);

			if (!string.IsNullOrEmpty(request.Classification))
			{
				Border clsBadge = UiKit.MakeStatusBadge(request.Classification, MapClassificationTone(request.Classification));
				clsBadge.Margin = new Thickness(0, 0, 8, 0);
				badgeRow.Children.Add(clsBadge);
			}
			if (!string.IsNullOrEmpty(request.Ecosystem))
			{
				Border ecoBadge = UiKit.MakeStatusBadge(request.Ecosystem, "neutral");
				ecoBadge.Margin = new Thickness(0, 0, 8, 0);
				badgeRow.Children.Add(ecoBadge);
			}
			body.Children.Add(badgeRow);
		}

		// Exact full path box in monospace
		Border pathBox = new Border();
		pathBox.CornerRadius = new CornerRadius(10);
		pathBox.BorderThickness = new Thickness(1);
		pathBox.Padding = new Thickness(12, 10, 12, 10);
		pathBox.Margin = new Thickness(0, 0, 0, 14);
		pathBox.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		pathBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel pathStack = new StackPanel();
		TextBlock pathCaption = UiKit.MakeText("TARGET PATH", 10.5, FontWeights.SemiBold, "TextMutedBrush", false);
		pathCaption.Margin = new Thickness(0, 0, 0, 4);
		pathStack.Children.Add(pathCaption);

		TextBlock pathText = UiKit.MakeText(request.FullPath ?? string.Empty, 12.5, FontWeights.Normal, "TextPrimaryBrush", true);
		pathText.TextWrapping = TextWrapping.Wrap;
		AutomationProperties.SetName(pathText, "Target path: " + (request.FullPath ?? string.Empty));
		pathStack.Children.Add(pathText);

		pathBox.Child = pathStack;
		body.Children.Add(pathBox);

		// Metadata summary grid (Size, Measured, Items)
		Grid metrics = new Grid();
		metrics.Margin = new Thickness(0, 0, 0, 14);
		metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		metrics.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		Border mSize = MakeMetaCell("Measured size", ValueOrDash(request.MeasuredSizeText), true);
		mSize.Margin = new Thickness(0, 0, 6, 0);
		Grid.SetColumn(mSize, 0);
		metrics.Children.Add(mSize);

		Border mTime = MakeMetaCell("Measurement time", ValueOrDash(request.MeasuredTimestampText), false);
		mTime.Margin = new Thickness(3, 0, 3, 0);
		Grid.SetColumn(mTime, 1);
		metrics.Children.Add(mTime);

		Border mCount = MakeMetaCell("Items", ValueOrDash(request.ItemCountText), true);
		mCount.Margin = new Thickness(6, 0, 0, 0);
		Grid.SetColumn(mCount, 2);
		metrics.Children.Add(mCount);

		body.Children.Add(metrics);

		// Detailed impact / restoration / internet rows
		Border detailCard = new Border();
		detailCard.CornerRadius = new CornerRadius(12);
		detailCard.BorderThickness = new Thickness(1);
		detailCard.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		detailCard.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel detailList = new StackPanel();
		AddDetailRow(detailList, "Impact", ValueOrDash(request.Impact), false);
		AddDetailRow(detailList, "Restoration", ValueOrDash(request.Restoration), true);
		AddDetailRow(
			detailList,
			"Internet required",
			request.RequiresInternet ? "Yes — re-downloading may be needed to restore." : "No — can be restored locally or rebuilt offline.",
			true);
		detailCard.Child = detailList;
		body.Children.Add(detailCard);

		// Warning note
		if (!string.IsNullOrEmpty(request.WarningNote))
		{
			Border warn = new Border();
			warn.CornerRadius = new CornerRadius(10);
			warn.Padding = new Thickness(12, 10, 12, 10);
			warn.Margin = new Thickness(0, 12, 0, 0);
			warn.SetResourceReference(Border.BackgroundProperty, "WarningBgBrush");

			StackPanel wr = new StackPanel();
			wr.Orientation = Orientation.Horizontal;
			FrameworkElement wi = IconLibrary.CreateIconElement("alert-triangle", 15, "WarningFgBrush", 1.8);
			wi.VerticalAlignment = VerticalAlignment.Top;
			wi.Margin = new Thickness(0, 1, 9, 0);
			wr.Children.Add(wi);

			TextBlock wt = UiKit.MakeText(request.WarningNote, 12.5, FontWeights.Normal, "WarningFgBrush", false);
			wt.TextWrapping = TextWrapping.Wrap;
			wt.MaxWidth = 450;
			wr.Children.Add(wt);

			warn.Child = wr;
			body.Children.Add(warn);
		}

		bodyScroll.Content = body;
		Grid.SetRow(bodyScroll, 1);
		root.Children.Add(bodyScroll);

		// Footer buttons (Cancel is safe primary default with initial focus!)
		Border footer = new Border();
		footer.Padding = new Thickness(24, 14, 24, 20);
		footer.BorderThickness = new Thickness(0, 1, 0, 0);
		footer.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		Grid fg = new Grid();
		fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock safeNote = UiKit.MakeText(
			request.IsSimulatedTutorialExample
				? "Simulated preview — nothing is moved or deleted."
				: "Moved to the Windows Recycle Bin when supported.",
			11.5,
			FontWeights.Normal,
			"TextMutedBrush",
			false);
		safeNote.VerticalAlignment = VerticalAlignment.Center;
		safeNote.TextWrapping = TextWrapping.Wrap;
		safeNote.Margin = new Thickness(0, 0, 12, 0);
		Grid.SetColumn(safeNote, 0);
		fg.Children.Add(safeNote);

		_cancelBtn = UiKit.MakePrimaryButton("Cancel", null, delegate
		{
			_confirmed = false;
			DialogResult = false;
		});
		_cancelBtn.IsDefault = true;
		_cancelBtn.IsCancel = true;
		_cancelBtn.MinWidth = 96;
		_cancelBtn.Margin = new Thickness(0, 0, 10, 0);
		Grid.SetColumn(_cancelBtn, 1);
		fg.Children.Add(_cancelBtn);

		bool submitted = false;
		Button confirmBtn = request.IsSimulatedTutorialExample
			? UiKit.MakeSecondaryButton("Simulate action", "shield-check", delegate
			{
				if (submitted) return;
				submitted = true;
				_confirmed = false;
				_simulatedClicked = true;
				DialogResult = false;
			})
			: UiKit.MakeDangerButton("Send to Recycle Bin", "trash-2", delegate
			{
				if (submitted) return;
				submitted = true;
				_confirmed = true;
				DialogResult = true;
			});
		confirmBtn.IsDefault = false;
		confirmBtn.TabIndex = 1;
		Grid.SetColumn(confirmBtn, 2);
		fg.Children.Add(confirmBtn);

		footer.Child = fg;
		Grid.SetRow(footer, 2);
		root.Children.Add(footer);

		card.Child = root;
		outerShadowPad.Child = card;
		Content = new ZoomHost(this, outerShadowPad);

		Loaded += delegate
		{
			_cancelBtn.Focus();
			Keyboard.Focus(_cancelBtn);
		};
		PreviewKeyDown += delegate(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				_confirmed = false;
				DialogResult = false;
				e.Handled = true;
			}
		};
		Closing += delegate
		{
			if (!_confirmed)
				_confirmed = false;
		};
	}

	private static Border MakeMetaCell(string label, string value, bool mono)
	{
		Border b = new Border();
		b.CornerRadius = new CornerRadius(10);
		b.Padding = new Thickness(11, 9, 11, 9);
		b.BorderThickness = new Thickness(1);
		b.SetResourceReference(Border.BackgroundProperty, "SurfaceSecondaryBrush");
		b.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

		StackPanel sp = new StackPanel();
		sp.Children.Add(UiKit.MakeText(label, 11, FontWeights.Normal, "TextMutedBrush", false));
		TextBlock v = UiKit.MakeText(value, 13, FontWeights.Medium, "TextPrimaryBrush", mono);
		v.Margin = new Thickness(0, 2, 0, 0);
		v.TextWrapping = TextWrapping.Wrap;
		sp.Children.Add(v);
		b.Child = sp;
		return b;
	}

	private static void AddDetailRow(StackPanel container, string label, string value, bool withTopDivider)
	{
		if (withTopDivider)
		{
			Border sep = new Border();
			sep.Height = 1;
			sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
			container.Children.Add(sep);
		}

		Grid row = new Grid();
		row.Margin = new Thickness(14, 10, 14, 10);
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

		TextBlock lbl = UiKit.MakeText(label, 12, FontWeights.Medium, "TextMutedBrush", false);
		lbl.VerticalAlignment = VerticalAlignment.Top;
		Grid.SetColumn(lbl, 0);
		row.Children.Add(lbl);

		TextBlock val = UiKit.MakeText(value, 12.5, FontWeights.Normal, "TextPrimaryBrush", false);
		val.TextWrapping = TextWrapping.Wrap;
		val.VerticalAlignment = VerticalAlignment.Top;
		Grid.SetColumn(val, 1);
		row.Children.Add(val);

		container.Children.Add(row);
	}

	private static string MapClassificationTone(string classification)
	{
		string c = (classification ?? string.Empty).ToLowerInvariant();
		if (c.IndexOf("safe", StringComparison.Ordinal) >= 0 || c.IndexOf("cache", StringComparison.Ordinal) >= 0 || c.IndexOf("rebuilt", StringComparison.Ordinal) >= 0)
			return "sage";
		if (c.IndexOf("caution", StringComparison.Ordinal) >= 0 || c.IndexOf("review", StringComparison.Ordinal) >= 0 || c.IndexOf("download", StringComparison.Ordinal) >= 0)
			return "yellow";
		if (c.IndexOf("danger", StringComparison.Ordinal) >= 0 || c.IndexOf("critical", StringComparison.Ordinal) >= 0 || c.IndexOf("system", StringComparison.Ordinal) >= 0)
			return "critical";
		return "blue";
	}

	private static string ValueOrDash(string s)
	{
		return string.IsNullOrEmpty(s) ? "—" : s;
	}
}
