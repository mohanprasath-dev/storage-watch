using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// Theme-adaptive WPF time-series chart for free or used disk space with optional linear forecast.
// Renders observed series (solid + soft gradient), dashed forecast extension, crosshair, and hover tooltip.
internal sealed class StorageChart : Border
{
	private readonly List<History.FreeSample> _samples = new List<History.FreeSample>();
	private readonly List<Point> _plotPoints = new List<Point>();
	private readonly Grid _root = new Grid();
	private readonly Grid _headerRow = new Grid();
	private readonly StackPanel _legendPanel = new StackPanel();
	private readonly Border _demoBadge;
	private readonly Canvas _canvas = new Canvas();
	private readonly Border _emptyHost = new Border();

	// Hover overlay elements kept inside _canvas
	private Line _crosshair;
	private Ellipse _hoverRing;
	private Ellipse _hoverDot;
	private Border _tooltipCard;
	private TextBlock _tipPrimary;
	private TextBlock _tipSecondary;

	private History.TrendResult _trend;
	private bool _isDemoData;
	private bool _showUsedSpace;
	private string _seriesLabel;
	private bool _useAccessiblePalette;
	private bool _themeSubscribed;
	private int _hoverIndex = -1;
	private Rect _plotRect;

	internal bool ShowUsedSpace
	{
		get { return _showUsedSpace; }
		set
		{
			if (_showUsedSpace != value)
			{
				_showUsedSpace = value;
				_hoverIndex = -1;
				Render();
			}
		}
	}

	internal string SeriesLabel
	{
		get { return _seriesLabel; }
		set
		{
			if (!string.Equals(_seriesLabel, value, StringComparison.Ordinal))
			{
				_seriesLabel = value;
				Render();
			}
		}
	}

	internal bool UseAccessiblePalette
	{
		get { return _useAccessiblePalette; }
		set
		{
			if (_useAccessiblePalette != value)
			{
				_useAccessiblePalette = value;
				Render();
			}
		}
	}

	internal StorageChart()
	{
		CornerRadius = DesignTokens.RadiusPanel;
		Padding = new Thickness(18, 14, 18, 14);
		BorderThickness = new Thickness(1);
		SnapsToDevicePixels = true;
		MinHeight = 220;
		SetResourceReference(BackgroundProperty, "SurfacePrimaryBrush");
		SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");

		_root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		_root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

		// Header row: legend left, subtle demo badge right
		_headerRow.Margin = new Thickness(0, 0, 0, 6);
		_headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		_headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		_legendPanel.Orientation = Orientation.Horizontal;
		_legendPanel.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(_legendPanel, 0);
		_headerRow.Children.Add(_legendPanel);

		_demoBadge = UiKit.MakeStatusBadge("Demonstration data", "yellow");
		_demoBadge.Visibility = Visibility.Collapsed;
		Grid.SetColumn(_demoBadge, 1);
		_headerRow.Children.Add(_demoBadge);

		Grid.SetRow(_headerRow, 0);
		_root.Children.Add(_headerRow);

		// Main chart host
		Grid bodyHost = new Grid();
		_canvas.Background = Brushes.Transparent;
		_canvas.ClipToBounds = true;
		_canvas.MouseMove += OnCanvasMouseMove;
		_canvas.MouseLeave += OnCanvasMouseLeave;
		bodyHost.Children.Add(_canvas);

		_emptyHost.Visibility = Visibility.Collapsed;
		_emptyHost.Child = UiKit.MakeEmptyState(
			"line-chart",
			"We'll show trends after a few more scans.",
			"Keep Storage Watch running or scan again on another day to build history.",
			null,
			null);
		bodyHost.Children.Add(_emptyHost);

		Grid.SetRow(bodyHost, 1);
		_root.Children.Add(bodyHost);

		Child = _root;

		SizeChanged += delegate { Render(); };
		Loaded += OnLoaded;
		Unloaded += OnUnloaded;
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		if (!_themeSubscribed)
		{
			_themeSubscribed = true;
			DesignTokens.ThemeChanged += OnThemeChanged;
		}
		Render();
	}

	private void OnUnloaded(object sender, RoutedEventArgs e)
	{
		if (_themeSubscribed)
		{
			_themeSubscribed = false;
			DesignTokens.ThemeChanged -= OnThemeChanged;
		}
	}

	private void OnThemeChanged(object sender, EventArgs e)
	{
		Render();
	}

	internal void SetData(IList<History.FreeSample> samples, History.TrendResult trend, bool isDemoData)
	{
		_samples.Clear();
		_hoverIndex = -1;
		_trend = trend;
		_isDemoData = isDemoData;

		if (samples != null)
		{
			for (int i = 0; i < samples.Count; i++)
			{
				History.FreeSample s = samples[i];
				if (s != null && s.FreeBytes >= 0 && s.TotalBytes >= 0)
					_samples.Add(s);
			}
		}
		_samples.Sort(CompareSamplesByTime);
		_demoBadge.Visibility = _isDemoData ? Visibility.Visible : Visibility.Collapsed;
		Render();
	}

	private static int CompareSamplesByTime(History.FreeSample a, History.FreeSample b)
	{
		return a.Timestamp.CompareTo(b.Timestamp);
	}

	private double GetSampleGiB(History.FreeSample s)
	{
		if (_showUsedSpace && s.TotalBytes > 0)
		{
			long used = s.TotalBytes - s.FreeBytes;
			if (used < 0) used = 0;
			return used / History.BytesPerGiB;
		}
		return s.FreeBytes / History.BytesPerGiB;
	}

	private string GetActiveStrokeKey()
	{
		if (_useAccessiblePalette)
			return _showUsedSpace ? "ChartGrowthBrush" : "ChartWarningBrush";
		return _showUsedSpace ? "ChartCapacityBrush" : "ChartAvailableBrush";
	}

	private string GetEffectiveSeriesLabel()
	{
		if (!string.IsNullOrEmpty(_seriesLabel))
			return _seriesLabel;
		return _showUsedSpace ? "Used space" : "Free space";
	}

	private void Render()
	{
		_canvas.Children.Clear();
		_plotPoints.Clear();
		_legendPanel.Children.Clear();
		_crosshair = null;
		_hoverRing = null;
		_hoverDot = null;
		_tooltipCard = null;

		string strokeKey = GetActiveStrokeKey();
		bool hasForecast = _trend != null && _trend.SufficientData && _trend.BytesPerDayChange < 0 && _samples.Count >= 2;
		BuildLegend(strokeKey, hasForecast);

		if (_samples.Count < 2)
		{
			_canvas.Visibility = Visibility.Collapsed;
			_emptyHost.Visibility = Visibility.Visible;
			string sub = _samples.Count == 1
				? "1 scan recorded so far. We'll draw a trend line once at least 2 scans exist."
				: "Keep Storage Watch running or scan again on another day to build history.";
			_emptyHost.Child = UiKit.MakeEmptyState(
				"line-chart",
				"We'll show trends after a few more scans.",
				sub,
				null,
				null);
			return;
		}

		_emptyHost.Visibility = Visibility.Collapsed;
		_canvas.Visibility = Visibility.Visible;

		double width = _canvas.ActualWidth;
		double height = _canvas.ActualHeight;
		if (width < 120 || height < 90)
			return;

		double padLeft = 68;
		double padRight = 18;
		double padTop = 14;
		double padBottom = 30;
		_plotRect = new Rect(
			padLeft,
			padTop,
			Math.Max(20, width - padLeft - padRight),
			Math.Max(20, height - padTop - padBottom));

		// Determine time span (extend slightly if forecast is shown)
		DateTime firstUtc = EnsureUtc(_samples[0].Timestamp);
		DateTime lastUtc = EnsureUtc(_samples[_samples.Count - 1].Timestamp);
		double observedSeconds = (lastUtc - firstUtc).TotalSeconds;
		bool sameTime = observedSeconds < 1.0;

		double forecastDays = 0;
		double forecastEndGiB = 0;
		double lastGiB = GetSampleGiB(_samples[_samples.Count - 1]);
		double lastTotalGiB = _samples[_samples.Count - 1].TotalBytes / History.BytesPerGiB;

		if (hasForecast && !sameTime)
		{
			double observedDays = observedSeconds / 86400.0;
			forecastDays = Math.Max(7.0, Math.Min(30.0, observedDays * 0.4));
			double slopeGiBPerDay = _trend.BytesPerDayChange / History.BytesPerGiB; // negative

			if (_showUsedSpace && lastTotalGiB > 0)
			{
				double usedSlope = -slopeGiBPerDay; // positive
				double candidate = lastGiB + usedSlope * forecastDays;
				if (candidate > lastTotalGiB && usedSlope > 0.0001)
				{
					forecastDays = Math.Max(1.0, (lastTotalGiB - lastGiB) / usedSlope);
					forecastEndGiB = lastTotalGiB;
				}
				else
				{
					forecastEndGiB = candidate;
				}
			}
			else
			{
				double candidate = lastGiB + slopeGiBPerDay * forecastDays;
				if (candidate < 0.0 && slopeGiBPerDay < -0.0001)
				{
					forecastDays = Math.Max(1.0, lastGiB / (-slopeGiBPerDay));
					forecastEndGiB = 0.0;
				}
				else
				{
					forecastEndGiB = Math.Max(0.0, candidate);
				}
			}
		}

		double totalSeconds = sameTime ? 1.0 : observedSeconds + (forecastDays * 86400.0);

		// Compute value range in GiB
		double minGiB = double.MaxValue;
		double maxGiB = double.MinValue;
		for (int i = 0; i < _samples.Count; i++)
		{
			double v = GetSampleGiB(_samples[i]);
			if (v < minGiB) minGiB = v;
			if (v > maxGiB) maxGiB = v;
		}
		if (hasForecast && forecastDays > 0)
		{
			if (forecastEndGiB < minGiB) minGiB = forecastEndGiB;
			if (forecastEndGiB > maxGiB) maxGiB = forecastEndGiB;
		}

		double span = maxGiB - minGiB;
		if (span < 1.0)
		{
			double center = (minGiB + maxGiB) * 0.5;
			minGiB = Math.Max(0.0, center - 1.0);
			maxGiB = center + 1.0;
		}
		else
		{
			minGiB = Math.Max(0.0, minGiB - span * 0.14);
			maxGiB = maxGiB + span * 0.14;
		}
		double rangeGiB = Math.Max(0.001, maxGiB - minGiB);

		// Horizontal gridlines + Y-axis labels
		int gridSteps = 4;
		for (int i = 0; i <= gridSteps; i++)
		{
			double frac = (double)i / gridSteps;
			double y = _plotRect.Bottom - frac * _plotRect.Height;

			Line gl = new Line();
			gl.X1 = _plotRect.Left;
			gl.X2 = _plotRect.Right;
			gl.Y1 = y;
			gl.Y2 = y;
			gl.StrokeThickness = 1;
			gl.SetResourceReference(Shape.StrokeProperty, "BorderSubtleBrush");
			gl.SnapsToDevicePixels = true;
			_canvas.Children.Add(gl);

			double labelVal = minGiB + frac * rangeGiB;
			string yText = labelVal.ToString(labelVal >= 100 ? "0" : "0.0", CultureInfo.CurrentCulture) + " GiB";
			TextBlock yl = UiKit.MakeText(yText, 11, FontWeights.Normal, "TextMutedBrush", true);
			yl.Width = padLeft - 10;
			yl.TextAlignment = TextAlignment.Right;
			Canvas.SetLeft(yl, 0);
			Canvas.SetTop(yl, y - 8);
			_canvas.Children.Add(yl);
		}

		// X-axis adaptive labels
		DateTime endLocal = (sameTime ? firstUtc : lastUtc.AddDays(forecastDays)).ToLocalTime();
		DateTime startLocal = firstUtc.ToLocalTime();
		double totalSpanDays = (endLocal - startLocal).TotalDays;
		string dateFmt = totalSpanDays > 180 ? "yyyy-MM-dd" : (totalSpanDays < 1.2 ? "HH:mm" : "MMM d");
		int maxXLabels = Math.Min(6, Math.Max(2, (int)(_plotRect.Width / 110)));
		for (int i = 0; i < maxXLabels; i++)
		{
			double frac = (double)i / (maxXLabels - 1);
			double x = _plotRect.Left + frac * _plotRect.Width;
			DateTime dt = sameTime ? startLocal : startLocal.AddSeconds(frac * totalSeconds);
			TextBlock xl = UiKit.MakeText(dt.ToString(dateFmt, CultureInfo.CurrentCulture), 11, FontWeights.Normal, "TextMutedBrush", true);
			xl.Width = 84;
			if (i == 0)
			{
				xl.TextAlignment = TextAlignment.Left;
				Canvas.SetLeft(xl, x);
			}
			else if (i == maxXLabels - 1)
			{
				xl.TextAlignment = TextAlignment.Right;
				Canvas.SetLeft(xl, x - 84);
			}
			else
			{
				xl.TextAlignment = TextAlignment.Center;
				Canvas.SetLeft(xl, x - 42);
			}
			Canvas.SetTop(xl, _plotRect.Bottom + 8);
			_canvas.Children.Add(xl);
		}

		// Compute observed plot points
		for (int i = 0; i < _samples.Count; i++)
		{
			double xFrac = sameTime
				? (double)i / (_samples.Count - 1)
				: (EnsureUtc(_samples[i].Timestamp) - firstUtc).TotalSeconds / totalSeconds;
			double yFrac = (GetSampleGiB(_samples[i]) - minGiB) / rangeGiB;
			double px = _plotRect.Left + xFrac * _plotRect.Width;
			double py = _plotRect.Bottom - yFrac * _plotRect.Height;
			_plotPoints.Add(new Point(px, py));
		}

		Color accentColor = DesignTokens.GetColor(strokeKey);
		Color fillTop = Color.FromArgb(DesignTokens.IsDark ? (byte)64 : (byte)54, accentColor.R, accentColor.G, accentColor.B);
		Color fillBottom = Color.FromArgb(4, accentColor.R, accentColor.G, accentColor.B);

		// Soft gradient fill under observed line
		Polygon areaPoly = new Polygon();
		PointCollection areaPts = new PointCollection();
		areaPts.Add(new Point(_plotPoints[0].X, _plotRect.Bottom));
		for (int i = 0; i < _plotPoints.Count; i++)
			areaPts.Add(_plotPoints[i]);
		areaPts.Add(new Point(_plotPoints[_plotPoints.Count - 1].X, _plotRect.Bottom));
		areaPoly.Points = areaPts;
		LinearGradientBrush areaGrad = new LinearGradientBrush(fillTop, fillBottom, new Point(0, 0), new Point(0, 1));
		areaGrad.Freeze();
		areaPoly.Fill = areaGrad;
		_canvas.Children.Add(areaPoly);

		// Dashed forecast extension
		if (hasForecast && forecastDays > 0 && _plotPoints.Count > 0)
		{
			Point lastPt = _plotPoints[_plotPoints.Count - 1];
			double fx = _plotRect.Right;
			double fyFrac = (forecastEndGiB - minGiB) / rangeGiB;
			double fy = _plotRect.Bottom - fyFrac * _plotRect.Height;
			Point endPt = new Point(fx, fy);

			Line forecastLine = new Line();
			forecastLine.X1 = lastPt.X;
			forecastLine.Y1 = lastPt.Y;
			forecastLine.X2 = endPt.X;
			forecastLine.Y2 = endPt.Y;
			forecastLine.StrokeThickness = _useAccessiblePalette ? 2.4 : 1.9;
			forecastLine.StrokeDashArray = new DoubleCollection(new double[] { 4, 4 });
			forecastLine.StrokeStartLineCap = PenLineCap.Round;
			forecastLine.StrokeEndLineCap = PenLineCap.Round;
			forecastLine.Opacity = 0.85;
			forecastLine.SetResourceReference(Shape.StrokeProperty, strokeKey);
			_canvas.Children.Add(forecastLine);

			// Subtle terminal dot on forecast end
			Ellipse fDot = new Ellipse();
			fDot.Width = 6;
			fDot.Height = 6;
			fDot.StrokeThickness = 1.5;
			fDot.SetResourceReference(Shape.FillProperty, "SurfacePrimaryBrush");
			fDot.SetResourceReference(Shape.StrokeProperty, strokeKey);
			Canvas.SetLeft(fDot, endPt.X - 3);
			Canvas.SetTop(fDot, endPt.Y - 3);
			_canvas.Children.Add(fDot);
		}

		// Observed solid line
		Polyline line = new Polyline();
		line.Points = new PointCollection(_plotPoints);
		line.StrokeThickness = _useAccessiblePalette ? 2.6 : 2.1;
		line.StrokeLineJoin = PenLineJoin.Round;
		line.StrokeStartLineCap = PenLineCap.Round;
		line.StrokeEndLineCap = PenLineCap.Round;
		line.SetResourceReference(Shape.StrokeProperty, strokeKey);
		_canvas.Children.Add(line);

		// Data point markers (<= 60 points)
		if (_plotPoints.Count <= 60)
		{
			for (int i = 0; i < _plotPoints.Count; i++)
			{
				Point p = _plotPoints[i];
				if (_useAccessiblePalette)
				{
					Polygon diamond = new Polygon();
					diamond.Points = new PointCollection(new Point[]
					{
						new Point(p.X, p.Y - 4),
						new Point(p.X + 4, p.Y),
						new Point(p.X, p.Y + 4),
						new Point(p.X - 4, p.Y)
					});
					diamond.StrokeThickness = 1.5;
					diamond.SetResourceReference(Shape.FillProperty, strokeKey);
					diamond.SetResourceReference(Shape.StrokeProperty, "SurfacePrimaryBrush");
					diamond.IsHitTestVisible = false;
					_canvas.Children.Add(diamond);
				}
				else
				{
					Ellipse dot = new Ellipse();
					dot.Width = 6;
					dot.Height = 6;
					dot.StrokeThickness = 1.5;
					dot.SetResourceReference(Shape.FillProperty, strokeKey);
					dot.SetResourceReference(Shape.StrokeProperty, "SurfacePrimaryBrush");
					dot.IsHitTestVisible = false;
					Canvas.SetLeft(dot, p.X - 3);
					Canvas.SetTop(dot, p.Y - 3);
					_canvas.Children.Add(dot);
				}
			}
		}

		// Hover crosshair, focus marker, and tooltip card
		BuildHoverVisuals(strokeKey);
		UpdateHoverVisuals();
	}

	private void BuildLegend(string strokeKey, bool hasForecast)
	{
		StackPanel obsItem = new StackPanel();
		obsItem.Orientation = Orientation.Horizontal;
		obsItem.Margin = new Thickness(0, 0, 14, 0);
		obsItem.VerticalAlignment = VerticalAlignment.Center;

		Border swatch = new Border();
		swatch.Width = 14;
		swatch.Height = 3;
		swatch.CornerRadius = new CornerRadius(1.5);
		swatch.VerticalAlignment = VerticalAlignment.Center;
		swatch.Margin = new Thickness(0, 0, 6, 0);
		swatch.SetResourceReference(Border.BackgroundProperty, strokeKey);
		obsItem.Children.Add(swatch);
		obsItem.Children.Add(UiKit.MakeText(GetEffectiveSeriesLabel(), 12, FontWeights.Medium, "TextSecondaryBrush", false));
		_legendPanel.Children.Add(obsItem);

		if (hasForecast)
		{
			StackPanel fcItem = new StackPanel();
			fcItem.Orientation = Orientation.Horizontal;
			fcItem.VerticalAlignment = VerticalAlignment.Center;

			Line dash = new Line();
			dash.X1 = 0;
			dash.Y1 = 1;
			dash.X2 = 16;
			dash.Y2 = 1;
			dash.StrokeThickness = 2;
			dash.StrokeDashArray = new DoubleCollection(new double[] { 2.5, 2.5 });
			dash.VerticalAlignment = VerticalAlignment.Center;
			dash.Margin = new Thickness(0, 1, 6, 0);
			dash.SetResourceReference(Shape.StrokeProperty, strokeKey);
			fcItem.Children.Add(dash);

			string fcLabel = _trend.EstimatedDaysToFull.HasValue && _trend.EstimatedDaysToFull.Value > 0 && _trend.EstimatedDaysToFull.Value < 3650
				? string.Format(CultureInfo.CurrentCulture, "Forecast (~{0:0}d to full)", Math.Max(1, Math.Round(_trend.EstimatedDaysToFull.Value)))
				: "Forecast";
			fcItem.Children.Add(UiKit.MakeText(fcLabel, 12, FontWeights.Normal, "TextMutedBrush", false));
			_legendPanel.Children.Add(fcItem);
		}
	}

	private void BuildHoverVisuals(string strokeKey)
	{
		_crosshair = new Line();
		_crosshair.Y1 = _plotRect.Top;
		_crosshair.Y2 = _plotRect.Bottom;
		_crosshair.StrokeThickness = 1;
		_crosshair.StrokeDashArray = new DoubleCollection(new double[] { 3, 3 });
		_crosshair.Visibility = Visibility.Collapsed;
		_crosshair.IsHitTestVisible = false;
		_crosshair.SetResourceReference(Shape.StrokeProperty, "BorderStrongBrush");
		_canvas.Children.Add(_crosshair);

		_hoverRing = new Ellipse();
		_hoverRing.Width = 14;
		_hoverRing.Height = 14;
		_hoverRing.Visibility = Visibility.Collapsed;
		_hoverRing.IsHitTestVisible = false;
		_hoverRing.SetResourceReference(Shape.FillProperty, "SurfacePrimaryBrush");
		_hoverRing.SetResourceReference(Shape.StrokeProperty, strokeKey);
		_hoverRing.StrokeThickness = 2;
		_canvas.Children.Add(_hoverRing);

		_hoverDot = new Ellipse();
		_hoverDot.Width = 6;
		_hoverDot.Height = 6;
		_hoverDot.Visibility = Visibility.Collapsed;
		_hoverDot.IsHitTestVisible = false;
		_hoverDot.SetResourceReference(Shape.FillProperty, strokeKey);
		_canvas.Children.Add(_hoverDot);

		_tooltipCard = new Border();
		_tooltipCard.CornerRadius = DesignTokens.RadiusTooltip;
		_tooltipCard.Padding = new Thickness(10, 7, 10, 7);
		_tooltipCard.BorderThickness = new Thickness(1);
		_tooltipCard.Visibility = Visibility.Collapsed;
		_tooltipCard.IsHitTestVisible = false;
		_tooltipCard.SetResourceReference(Border.BackgroundProperty, "SurfaceElevatedBrush");
		_tooltipCard.SetResourceReference(Border.BorderBrushProperty, "BorderStrongBrush");

		StackPanel tipStack = new StackPanel();
		_tipPrimary = UiKit.MakeText(string.Empty, 11.5, FontWeights.SemiBold, "TextPrimaryBrush", true);
		_tipSecondary = UiKit.MakeText(string.Empty, 11.5, FontWeights.Normal, "TextSecondaryBrush", true);
		_tipSecondary.Margin = new Thickness(0, 2, 0, 0);
		tipStack.Children.Add(_tipPrimary);
		tipStack.Children.Add(_tipSecondary);
		_tooltipCard.Child = tipStack;
		_canvas.Children.Add(_tooltipCard);
	}

	private void OnCanvasMouseMove(object sender, MouseEventArgs e)
	{
		if (_plotPoints.Count < 2)
			return;

		Point pos = e.GetPosition(_canvas);
		if (pos.X < _plotRect.Left - 8 || pos.X > _plotRect.Right + 8 ||
			pos.Y < _plotRect.Top - 8 || pos.Y > _plotRect.Bottom + 8)
		{
			if (_hoverIndex != -1)
			{
				_hoverIndex = -1;
				UpdateHoverVisuals();
			}
			return;
		}

		int nearest = -1;
		double bestDist = double.MaxValue;
		for (int i = 0; i < _plotPoints.Count; i++)
		{
			double dx = Math.Abs(_plotPoints[i].X - pos.X);
			if (dx < bestDist)
			{
				bestDist = dx;
				nearest = i;
			}
		}

		if (nearest != _hoverIndex)
		{
			_hoverIndex = nearest;
			UpdateHoverVisuals();
		}
	}

	private void OnCanvasMouseLeave(object sender, MouseEventArgs e)
	{
		if (_hoverIndex != -1)
		{
			_hoverIndex = -1;
			UpdateHoverVisuals();
		}
	}

	private void UpdateHoverVisuals()
	{
		if (_crosshair == null || _hoverRing == null || _hoverDot == null || _tooltipCard == null)
			return;

		if (_hoverIndex < 0 || _hoverIndex >= _plotPoints.Count || _hoverIndex >= _samples.Count)
		{
			_crosshair.Visibility = Visibility.Collapsed;
			_hoverRing.Visibility = Visibility.Collapsed;
			_hoverDot.Visibility = Visibility.Collapsed;
			_tooltipCard.Visibility = Visibility.Collapsed;
			return;
		}

		Point p = _plotPoints[_hoverIndex];
		History.FreeSample s = _samples[_hoverIndex];

		_crosshair.X1 = p.X;
		_crosshair.X2 = p.X;
		_crosshair.Visibility = Visibility.Visible;

		Canvas.SetLeft(_hoverRing, p.X - 7);
		Canvas.SetTop(_hoverRing, p.Y - 7);
		_hoverRing.Visibility = Visibility.Visible;

		Canvas.SetLeft(_hoverDot, p.X - 3);
		Canvas.SetTop(_hoverDot, p.Y - 3);
		_hoverDot.Visibility = Visibility.Visible;

		double freeGiB = s.FreeBytes / History.BytesPerGiB;
		double totalGiB = s.TotalBytes / History.BytesPerGiB;
		string tsText = EnsureUtc(s.Timestamp).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
		string detail;
		if (totalGiB > 0)
		{
			if (_showUsedSpace)
			{
				double usedGiB = Math.Max(0, totalGiB - freeGiB);
				double pct = 100.0 * usedGiB / totalGiB;
				detail = string.Format(CultureInfo.CurrentCulture, "{0:0.0} GiB used / {1:0.0} GiB total ({2:0.0}%)", usedGiB, totalGiB, pct);
			}
			else
			{
				double pct = 100.0 * freeGiB / totalGiB;
				detail = string.Format(CultureInfo.CurrentCulture, "{0:0.0} GiB free / {1:0.0} GiB total ({2:0.0}%)", freeGiB, totalGiB, pct);
			}
		}
		else
		{
			detail = string.Format(CultureInfo.CurrentCulture, "{0:0.0} GiB free", freeGiB);
		}

		_tipPrimary.Text = tsText;
		_tipSecondary.Text = detail;
		_tooltipCard.Visibility = Visibility.Visible;
		_tooltipCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Size tipSize = _tooltipCard.DesiredSize;

		double tipX = p.X + 12;
		if (tipX + tipSize.Width > _canvas.ActualWidth - 4)
			tipX = p.X - tipSize.Width - 12;
		if (tipX < 4)
			tipX = 4;

		double tipY = p.Y - tipSize.Height - 10;
		if (tipY < 4)
			tipY = p.Y + 12;
		if (tipY + tipSize.Height > _canvas.ActualHeight - 4)
			tipY = Math.Max(4, _canvas.ActualHeight - tipSize.Height - 4);

		Canvas.SetLeft(_tooltipCard, tipX);
		Canvas.SetTop(_tooltipCard, tipY);
	}

	private static DateTime EnsureUtc(DateTime dt)
	{
		if (dt.Kind == DateTimeKind.Unspecified)
			return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
		return dt.ToUniversalTime();
	}
}
