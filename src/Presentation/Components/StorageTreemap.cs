using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Public DTO representing a single folder or direct-files bucket in StorageTreemap.
public class TreemapItem
{
	public string Name;
	public string FullPath;
	public long Logical;
	public long Allocated;
	public long Unknown;
	public bool IsDirectory;
	public bool IsDirect;
}

// Bruls-Huizing-van Wijk squarified treemap rendered with rounded WPF tiles on a Canvas.
// Harmonized with the Carbon/Porcelain pastel brand palette and luminance-aware text contrast.
internal sealed class StorageTreemap : Border
{
	private sealed class TileLayout
	{
		internal TreemapItem Item;
		internal Rect Bounds;
		internal double Weight;
		internal double Share;
		internal Color BaseColor;
		internal Border Element;
	}

	// Harmonized Light theme palette (derived from Powder Blue, Soft Sage, Butter Yellow, Mist Lavender + warm slates)
	private static readonly string[] LightPaletteHex = new string[]
	{
		"#D6E5F5",
		"#DFECD6",
		"#FFF1BC",
		"#E9DDF5",
		"#E3E6E2",
		"#CADCF0",
		"#D4E5CA",
		"#F6E8AE",
		"#DFD0EF",
		"#D6D9D5"
	};

	// Harmonized Dark theme palette (deep muted equivalents preserving brand hue identity)
	private static readonly string[] DarkPaletteHex = new string[]
	{
		"#2E455C",
		"#2F4938",
		"#524725",
		"#423654",
		"#35373E",
		"#273B4F",
		"#344B3C",
		"#483F22",
		"#3B304B",
		"#2D2F36"
	};

	private readonly Grid _root = new Grid();
	private readonly Canvas _canvas = new Canvas();
	private readonly Border _emptyHost = new Border();
	private readonly List<TileLayout> _tiles = new List<TileLayout>();

	private IList<TreemapItem> _items;
	private bool _fastMode;
	private string _selectedPath;
	private bool _themeSubscribed;

	internal event Action<TreemapItem> ItemSelected;
	internal event Action<TreemapItem> ItemActivated;

	internal IList<TreemapItem> Items
	{
		get { return _items; }
		set
		{
			_items = value;
			Render();
		}
	}

	internal string SelectedPath
	{
		get { return _selectedPath; }
		set
		{
			_selectedPath = value;
			UpdateSelectionBorders();
		}
	}

	internal StorageTreemap()
	{
		CornerRadius = DesignTokens.RadiusPanel;
		Padding = new Thickness(8);
		BorderThickness = new Thickness(1);
		ClipToBounds = true;
		SnapsToDevicePixels = true;
		MinHeight = 200;
		SetResourceReference(BackgroundProperty, "SurfacePrimaryBrush");
		SetResourceReference(BorderBrushProperty, "BorderSubtleBrush");

		_canvas.Background = Brushes.Transparent;
		_canvas.ClipToBounds = true;
		_root.Children.Add(_canvas);

		_emptyHost.Visibility = Visibility.Collapsed;
		_emptyHost.Child = UiKit.MakeEmptyState(
			"layers",
			"No folder data to visualize",
			"Run a scan to inspect how disk space is distributed across subfolders.",
			null,
			null);
		_root.Children.Add(_emptyHost);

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

	internal void SetItems(IList<TreemapItem> items, bool fastMode)
	{
		_items = items;
		_fastMode = fastMode;
		Render();
	}

	private void Render()
	{
		_canvas.Children.Clear();
		_tiles.Clear();

		if (_items == null || _items.Count == 0)
		{
			ShowEmpty();
			return;
		}

		// Use Allocated bytes when available; fall back to Logical in Fast mode or when all Allocated are 0.
		double totalAllocated = 0;
		double totalLogical = 0;
		for (int i = 0; i < _items.Count; i++)
		{
			TreemapItem it = _items[i];
			if (it == null) continue;
			if (it.Allocated > 0) totalAllocated += it.Allocated;
			if (it.Logical > 0) totalLogical += it.Logical;
		}

		bool useLogical = _fastMode || totalAllocated <= 0;
		double totalWeight = useLogical ? totalLogical : totalAllocated;
		if (totalWeight <= 0)
		{
			ShowEmpty();
			return;
		}

		_emptyHost.Visibility = Visibility.Collapsed;
		_canvas.Visibility = Visibility.Visible;

		double width = _canvas.ActualWidth;
		double height = _canvas.ActualHeight;
		if (width < 20 || height < 20)
			return;

		List<TileLayout> weighted = new List<TileLayout>();
		for (int i = 0; i < _items.Count; i++)
		{
			TreemapItem it = _items[i];
			if (it == null) continue;
			double w = useLogical ? (double)it.Logical : (double)it.Allocated;
			if (w <= 0) continue;

			TileLayout tl = new TileLayout();
			tl.Item = it;
			tl.Weight = w;
			tl.Share = w / totalWeight;
			weighted.Add(tl);
		}

		if (weighted.Count == 0)
		{
			ShowEmpty();
			return;
		}

		weighted.Sort(CompareTilesDescending);

		string[] paletteHex = DesignTokens.IsDark ? DarkPaletteHex : LightPaletteHex;
		for (int i = 0; i < weighted.Count; i++)
			weighted[i].BaseColor = DesignTokens.ParseColor(paletteHex[i % paletteHex.Length]);

		Rect area = new Rect(0, 0, width, height);
		LayoutSquarified(weighted, 0, weighted.Count, area, totalWeight);

		Color lightInk = DesignTokens.ParseColor("#F5F5F3");
		Color darkInk = DesignTokens.ParseColor("#191A1D");

		for (int i = 0; i < weighted.Count; i++)
		{
			TileLayout t = weighted[i];
			const double gap = 2.0;
			double tx = t.Bounds.X + gap * 0.5;
			double ty = t.Bounds.Y + gap * 0.5;
			double tw = t.Bounds.Width - gap;
			double th = t.Bounds.Height - gap;
			if (tw < 2 || th < 2)
				continue;

			SolidColorBrush baseBrush = FreezeBrush(new SolidColorBrush(t.BaseColor));
			Color hoverCol = AdjustBrightness(t.BaseColor, DesignTokens.IsDark ? 16 : -12);
			SolidColorBrush hoverBrush = FreezeBrush(new SolidColorBrush(hoverCol));

			double lum = DesignTokens.RelativeLuminance(t.BaseColor);
			Color inkColor = lum > 0.36 ? darkInk : lightInk;
			SolidColorBrush inkBrush = FreezeBrush(new SolidColorBrush(inkColor));
			SolidColorBrush subInkBrush = FreezeBrush(new SolidColorBrush(Color.FromArgb(200, inkColor.R, inkColor.G, inkColor.B)));

			Border tile = new Border();
			tile.Width = tw;
			tile.Height = th;
			tile.CornerRadius = new CornerRadius(Math.Min(7, Math.Min(tw, th) * 0.2));
			tile.Background = baseBrush;
			tile.BorderThickness = new Thickness(1);
			tile.BorderBrush = Brushes.Transparent;
			tile.Cursor = Cursors.Hand;
			tile.ClipToBounds = true;
			tile.SnapsToDevicePixels = true;

			string displayName = string.IsNullOrEmpty(t.Item.Name) ? t.Item.FullPath : t.Item.Name;
			string sizeText = Analysis.Format((long)t.Weight) + " · " + t.Share.ToString("P1");
			AutomationProperties.SetName(tile, displayName + ", " + sizeText);

			// Informative tooltip
			string allocText = _fastMode
				? "Fast mode / unknown"
				: Analysis.Format(t.Item.Allocated) + (t.Item.Unknown > 0 ? " (partial)" : string.Empty);
			string tipText = (t.Item.FullPath ?? displayName) + "\n" +
				"Logical: " + Analysis.Format(t.Item.Logical) + "\n" +
				"Allocated: " + allocText + "\n" +
				"Share: " + t.Share.ToString("P1");
			tile.ToolTip = tipText;

			// Tile text labels when space permits
			if (tw >= 52 && th >= 22)
			{
				StackPanel textPanel = new StackPanel();
				textPanel.Margin = new Thickness(8, 6, 8, 6);
				textPanel.VerticalAlignment = VerticalAlignment.Top;

				TextBlock nameTb = new TextBlock();
				nameTb.Text = displayName;
				nameTb.FontFamily = BrandFonts.Ui;
				nameTb.FontSize = 12;
				nameTb.FontWeight = FontWeights.Medium;
				nameTb.Foreground = inkBrush;
				nameTb.TextTrimming = TextTrimming.CharacterEllipsis;
				textPanel.Children.Add(nameTb);

				if (tw >= 72 && th >= 42)
				{
					TextBlock subTb = new TextBlock();
					subTb.Text = sizeText;
					subTb.FontFamily = BrandFonts.Mono;
					subTb.FontSize = 10.5;
					subTb.Foreground = subInkBrush;
					subTb.Margin = new Thickness(0, 2, 0, 0);
					subTb.TextTrimming = TextTrimming.CharacterEllipsis;
					textPanel.Children.Add(subTb);
				}

				tile.Child = textPanel;
			}

			TreemapItem captured = t.Item;
			tile.MouseEnter += delegate
			{
				tile.Background = hoverBrush;
			};
			tile.MouseLeave += delegate
			{
				tile.Background = baseBrush;
			};
			tile.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
			{
				_selectedPath = captured.FullPath;
				UpdateSelectionBorders();
				if (e.ClickCount >= 2)
				{
					Action<TreemapItem> act = ItemActivated;
					if (act != null)
						act(captured);
				}
				else
				{
					Action<TreemapItem> sel = ItemSelected;
					if (sel != null)
						sel(captured);
				}
				e.Handled = true;
			};

			t.Element = tile;
			_tiles.Add(t);

			Canvas.SetLeft(tile, tx);
			Canvas.SetTop(tile, ty);
			_canvas.Children.Add(tile);
		}

		UpdateSelectionBorders();
	}

	private void ShowEmpty()
	{
		_canvas.Visibility = Visibility.Collapsed;
		_emptyHost.Visibility = Visibility.Visible;
	}

	private void UpdateSelectionBorders()
	{
		for (int i = 0; i < _tiles.Count; i++)
		{
			TileLayout t = _tiles[i];
			if (t.Element == null) continue;
			bool selected = !string.IsNullOrEmpty(_selectedPath) &&
				string.Equals(t.Item.FullPath, _selectedPath, StringComparison.OrdinalIgnoreCase);
			if (selected)
			{
				t.Element.BorderThickness = new Thickness(2);
				t.Element.SetResourceReference(Border.BorderBrushProperty, "FocusRingBrush");
				Panel.SetZIndex(t.Element, 10);
			}
			else
			{
				t.Element.BorderThickness = new Thickness(1);
				t.Element.BorderBrush = Brushes.Transparent;
				Panel.SetZIndex(t.Element, 0);
			}
		}
	}

	private static int CompareTilesDescending(TileLayout a, TileLayout b)
	{
		int cmp = b.Weight.CompareTo(a.Weight);
		if (cmp != 0) return cmp;
		return StringComparer.OrdinalIgnoreCase.Compare(a.Item.FullPath ?? string.Empty, b.Item.FullPath ?? string.Empty);
	}

	// Bruls-Huizing-van Wijk squarified treemap layout for clean aspect ratios.
	private static void LayoutSquarified(List<TileLayout> items, int start, int count, Rect rect, double remainingWeight)
	{
		if (count <= 0 || rect.Width <= 0.5 || rect.Height <= 0.5 || remainingWeight <= 0)
			return;

		if (count == 1)
		{
			items[start].Bounds = rect;
			return;
		}

		int idx = start;
		int end = start + count;
		Rect free = rect;
		double freeWeight = remainingWeight;

		while (idx < end && free.Width > 0.5 && free.Height > 0.5 && freeWeight > 0)
		{
			double totalArea = free.Width * free.Height;
			double scale = totalArea / freeWeight;
			bool horizontal = free.Width >= free.Height;
			double side = horizontal ? free.Height : free.Width;

			double rowWeight = items[idx].Weight;
			double rowMin = items[idx].Weight;
			double rowMax = items[idx].Weight;
			int rowEnd = idx + 1;
			double bestRatio = WorstAspectRatio(rowWeight, rowMin, rowMax, scale, side);

			while (rowEnd < end)
			{
				double nextW = items[rowEnd].Weight;
				double candWeight = rowWeight + nextW;
				double candMin = nextW < rowMin ? nextW : rowMin;
				double candMax = nextW > rowMax ? nextW : rowMax;
				double candRatio = WorstAspectRatio(candWeight, candMin, candMax, scale, side);
				if (candRatio <= bestRatio)
				{
					rowWeight = candWeight;
					rowMin = candMin;
					rowMax = candMax;
					bestRatio = candRatio;
					rowEnd++;
				}
				else
				{
					break;
				}
			}

			double rowArea = rowWeight * scale;
			if (horizontal)
			{
				double colWidth = side > 0 ? (rowArea / side) : 0;
				if (colWidth > free.Width) colWidth = free.Width;
				double y = free.Y;
				for (int i = idx; i < rowEnd; i++)
				{
					double h = rowWeight > 0 ? (free.Height * (items[i].Weight / rowWeight)) : 0;
					if (i == rowEnd - 1)
						h = (free.Y + free.Height) - y;
					items[i].Bounds = new Rect(free.X, y, Math.Max(0, colWidth), Math.Max(0, h));
					y += h;
				}
				free = new Rect(free.X + colWidth, free.Y, Math.Max(0, free.Width - colWidth), free.Height);
			}
			else
			{
				double rowHeight = side > 0 ? (rowArea / side) : 0;
				if (rowHeight > free.Height) rowHeight = free.Height;
				double x = free.X;
				for (int i = idx; i < rowEnd; i++)
				{
					double w = rowWeight > 0 ? (free.Width * (items[i].Weight / rowWeight)) : 0;
					if (i == rowEnd - 1)
						w = (free.X + free.Width) - x;
					items[i].Bounds = new Rect(x, free.Y, Math.Max(0, w), Math.Max(0, rowHeight));
					x += w;
				}
				free = new Rect(free.X, free.Y + rowHeight, free.Width, Math.Max(0, free.Height - rowHeight));
			}

			freeWeight -= rowWeight;
			idx = rowEnd;
		}
	}

	private static double WorstAspectRatio(double sumWeight, double minWeight, double maxWeight, double scale, double side)
	{
		if (sumWeight <= 0 || minWeight <= 0 || maxWeight <= 0 || side <= 0 || scale <= 0)
			return double.MaxValue;
		double sumArea = sumWeight * scale;
		double minArea = minWeight * scale;
		double maxArea = maxWeight * scale;
		double sideSq = side * side;
		double r1 = (sideSq * maxArea) / (sumArea * sumArea);
		double r2 = (sumArea * sumArea) / (sideSq * minArea);
		return r1 > r2 ? r1 : r2;
	}

	private static Color AdjustBrightness(Color c, int delta)
	{
		return Color.FromRgb(ClampByte(c.R + delta), ClampByte(c.G + delta), ClampByte(c.B + delta));
	}

	private static byte ClampByte(int value)
	{
		if (value < 0) return 0;
		if (value > 255) return 255;
		return (byte)value;
	}

	private static SolidColorBrush FreezeBrush(SolidColorBrush b)
	{
		if (b.CanFreeze) b.Freeze();
		return b;
	}
}
