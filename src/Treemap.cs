using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class TreemapItemEventArgs : EventArgs
{
	public readonly Analysis.Bucket Bucket;

	public TreemapItemEventArgs(Analysis.Bucket bucket)
	{
		Bucket = bucket;
	}
}

internal sealed class Treemap : Control
{
	sealed class Tile
	{
		public Analysis.Bucket Bucket;
		public RectangleF Bounds;
		public double Weight;
		public double Share;
		public string Label;
		public Color BaseColor;
	}

	readonly List<Tile> tiles = new List<Tile>();
	readonly ToolTip tip = new ToolTip();

	IList<Analysis.Bucket> sourceItems;
	string rootPath = string.Empty;
	bool darkMode;
	bool usingLogical;
	double totalWeight;
	int hoveredIndex = -1;
	int selectedIndex = -1;
	string selectedPath;

	Font labelFont;
	Font subLabelFont;
	Font emptyFont;

	// Muted flat teal/slate palette for light and dark themes.
	static readonly Color[] LightPalette = new Color[]
	{
		Color.FromArgb(24, 118, 124),
		Color.FromArgb(46, 134, 140),
		Color.FromArgb(68, 148, 152),
		Color.FromArgb(90, 158, 162),
		Color.FromArgb(72, 114, 128),
		Color.FromArgb(96, 132, 144),
		Color.FromArgb(116, 148, 158),
		Color.FromArgb(134, 164, 172),
		Color.FromArgb(60, 130, 118),
		Color.FromArgb(88, 148, 136)
	};

	static readonly Color[] DarkPalette = new Color[]
	{
		Color.FromArgb(22, 92, 98),
		Color.FromArgb(29, 106, 112),
		Color.FromArgb(37, 118, 122),
		Color.FromArgb(45, 96, 110),
		Color.FromArgb(56, 108, 120),
		Color.FromArgb(44, 110, 100),
		Color.FromArgb(52, 86, 102),
		Color.FromArgb(64, 98, 114),
		Color.FromArgb(34, 82, 88),
		Color.FromArgb(48, 124, 118)
	};

	internal event EventHandler<TreemapItemEventArgs> ItemSelected;
	internal event EventHandler<TreemapItemEventArgs> ItemActivated;

	internal Treemap()
	{
		SetStyle(
			ControlStyles.AllPaintingInWmPaint |
			ControlStyles.UserPaint |
			ControlStyles.OptimizedDoubleBuffer |
			ControlStyles.ResizeRedraw,
			true);
		DoubleBuffered = true;
		TabStop = true;
		BackColor = Color.FromArgb(245, 248, 249);
		ForeColor = Color.FromArgb(28, 38, 42);
		labelFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
		subLabelFont = new Font("Segoe UI", 7.5f, FontStyle.Regular);
		emptyFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
		tip.InitialDelay = 250;
		tip.ReshowDelay = 120;
		tip.AutoPopDelay = 10000;
		tip.ShowAlways = false;
	}

	internal bool DarkMode
	{
		get { return darkMode; }
		set
		{
			if (darkMode == value)
			{
				return;
			}
			darkMode = value;
			BackColor = darkMode ? Color.FromArgb(24, 29, 33) : Color.FromArgb(245, 248, 249);
			ForeColor = darkMode ? Color.FromArgb(220, 228, 232) : Color.FromArgb(28, 38, 42);
			RebuildLayout();
			Invalidate();
		}
	}

	internal void SetData(IList<Analysis.Bucket> items, string root)
	{
		sourceItems = items;
		rootPath = root == null ? string.Empty : root.TrimEnd('\\');
		hoveredIndex = -1;
		tip.SetToolTip(this, string.Empty);
		RebuildLayout();
		Invalidate();
	}

	internal void ClearData()
	{
		sourceItems = null;
		rootPath = string.Empty;
		selectedPath = null;
		selectedIndex = -1;
		hoveredIndex = -1;
		tiles.Clear();
		totalWeight = 0;
		tip.SetToolTip(this, string.Empty);
		Invalidate();
	}

	internal void SelectPath(string path)
	{
		selectedPath = path;
		selectedIndex = -1;
		if (!string.IsNullOrEmpty(path))
		{
			for (int i = 0; i < tiles.Count; i++)
			{
				if (string.Equals(tiles[i].Bucket.Name, path, StringComparison.OrdinalIgnoreCase))
				{
					selectedIndex = i;
					break;
				}
			}
		}
		Invalidate();
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		RebuildLayout();
		Invalidate();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			if (tip != null)
			{
				tip.Dispose();
			}
			if (labelFont != null)
			{
				labelFont.Dispose();
				labelFont = null;
			}
			if (subLabelFont != null)
			{
				subLabelFont.Dispose();
				subLabelFont = null;
			}
			if (emptyFont != null)
			{
				emptyFont.Dispose();
				emptyFont = null;
			}
		}
		base.Dispose(disposing);
	}

	void RebuildLayout()
	{
		tiles.Clear();
		totalWeight = 0;
		hoveredIndex = -1;
		selectedIndex = -1;

		if (sourceItems == null || sourceItems.Count == 0)
		{
			return;
		}

		RectangleF area = new RectangleF(1f, 1f, Math.Max(0, ClientSize.Width - 2), Math.Max(0, ClientSize.Height - 2));
		if (area.Width < 4f || area.Height < 4f)
		{
			return;
		}

		// Prefer Allocated bytes; fall back to Logical when Allocated is zero (e.g., Fast mode).
		double totalAllocated = 0;
		double totalLogical = 0;
		for (int i = 0; i < sourceItems.Count; i++)
		{
			Analysis.Bucket b = sourceItems[i];
			if (b == null)
			{
				continue;
			}
			if (b.Allocated > 0)
			{
				totalAllocated += b.Allocated;
			}
			if (b.Logical > 0)
			{
				totalLogical += b.Logical;
			}
		}

		usingLogical = totalAllocated <= 0;
		double total = usingLogical ? totalLogical : totalAllocated;
		if (total <= 0)
		{
			return;
		}

		List<Tile> weighted = new List<Tile>();
		for (int i = 0; i < sourceItems.Count; i++)
		{
			Analysis.Bucket b = sourceItems[i];
			if (b == null)
			{
				continue;
			}
			double w = usingLogical ? (double)b.Logical : (double)b.Allocated;
			if (w <= 0)
			{
				continue;
			}
			Tile t = new Tile();
			t.Bucket = b;
			t.Weight = w;
			t.Share = w / total;
			t.Label = GetDisplayName(b.Name);
			weighted.Add(t);
		}

		if (weighted.Count == 0)
		{
			return;
		}

		weighted.Sort(CompareTilesDescending);
		totalWeight = total;

		Color[] palette = darkMode ? DarkPalette : LightPalette;
		for (int i = 0; i < weighted.Count; i++)
		{
			weighted[i].BaseColor = palette[i % palette.Length];
		}

		LayoutSquarified(weighted, 0, weighted.Count, area, totalWeight);

		for (int i = 0; i < weighted.Count; i++)
		{
			tiles.Add(weighted[i]);
			if (!string.IsNullOrEmpty(selectedPath) &&
				string.Equals(weighted[i].Bucket.Name, selectedPath, StringComparison.OrdinalIgnoreCase))
			{
				selectedIndex = i;
			}
		}
	}

	static int CompareTilesDescending(Tile a, Tile b)
	{
		int cmp = b.Weight.CompareTo(a.Weight);
		if (cmp != 0)
		{
			return cmp;
		}
		return StringComparer.OrdinalIgnoreCase.Compare(a.Bucket.Name, b.Bucket.Name);
	}

	// Bruls-Huizing-van Wijk squarified treemap layout for clean aspect ratios.
	void LayoutSquarified(List<Tile> items, int start, int count, RectangleF rect, double remainingWeight)
	{
		if (count <= 0 || rect.Width <= 0.5f || rect.Height <= 0.5f || remainingWeight <= 0)
		{
			return;
		}

		if (count == 1)
		{
			items[start].Bounds = rect;
			return;
		}

		int idx = start;
		int end = start + count;
		RectangleF free = rect;
		double freeWeight = remainingWeight;

		while (idx < end && free.Width > 0.5f && free.Height > 0.5f && freeWeight > 0)
		{
			double totalArea = (double)free.Width * (double)free.Height;
			double scale = totalArea / freeWeight;
			bool horizontal = free.Width >= free.Height;
			double side = horizontal ? (double)free.Height : (double)free.Width;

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
				float colWidth = side > 0 ? (float)(rowArea / side) : 0f;
				if (colWidth > free.Width)
				{
					colWidth = free.Width;
				}
				float y = free.Y;
				for (int i = idx; i < rowEnd; i++)
				{
					float h = rowWeight > 0 ? (float)(free.Height * (items[i].Weight / rowWeight)) : 0f;
					if (i == rowEnd - 1)
					{
						h = (free.Y + free.Height) - y;
					}
					items[i].Bounds = new RectangleF(free.X, y, colWidth, Math.Max(0f, h));
					y += h;
				}
				free = new RectangleF(free.X + colWidth, free.Y, Math.Max(0f, free.Width - colWidth), free.Height);
			}
			else
			{
				float rowHeight = side > 0 ? (float)(rowArea / side) : 0f;
				if (rowHeight > free.Height)
				{
					rowHeight = free.Height;
				}
				float x = free.X;
				for (int i = idx; i < rowEnd; i++)
				{
					float w = rowWeight > 0 ? (float)(free.Width * (items[i].Weight / rowWeight)) : 0f;
					if (i == rowEnd - 1)
					{
						w = (free.X + free.Width) - x;
					}
					items[i].Bounds = new RectangleF(x, free.Y, Math.Max(0f, w), rowHeight);
					x += w;
				}
				free = new RectangleF(free.X, free.Y + rowHeight, free.Width, Math.Max(0f, free.Height - rowHeight));
			}

			freeWeight -= rowWeight;
			idx = rowEnd;
		}
	}

	static double WorstAspectRatio(double sumWeight, double minWeight, double maxWeight, double scale, double side)
	{
		if (sumWeight <= 0 || minWeight <= 0 || maxWeight <= 0 || side <= 0 || scale <= 0)
		{
			return double.MaxValue;
		}
		double sumArea = sumWeight * scale;
		double minArea = minWeight * scale;
		double maxArea = maxWeight * scale;
		double sideSq = side * side;
		double r1 = (sideSq * maxArea) / (sumArea * sumArea);
		double r2 = (sumArea * sumArea) / (sideSq * minArea);
		return r1 > r2 ? r1 : r2;
	}

	string GetDisplayName(string fullName)
	{
		if (string.IsNullOrEmpty(fullName))
		{
			return string.Empty;
		}
		if (fullName == Analysis.Direct)
		{
			return fullName;
		}
		if (rootPath.Length > 0 && fullName.Length > rootPath.Length + 1 &&
			fullName.StartsWith(rootPath + "\\", StringComparison.OrdinalIgnoreCase))
		{
			return fullName.Substring(rootPath.Length + 1);
		}
		int slash = fullName.LastIndexOf('\\');
		if (slash >= 0 && slash < fullName.Length - 1)
		{
			return fullName.Substring(slash + 1);
		}
		return fullName;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.SmoothingMode = SmoothingMode.None;
		g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

		Color bgColor = darkMode ? Color.FromArgb(24, 29, 33) : Color.FromArgb(245, 248, 249);
		using (SolidBrush bg = new SolidBrush(bgColor))
		{
			g.FillRectangle(bg, ClientRectangle);
		}

		if (tiles.Count == 0)
		{
			Color emptyTextColor = darkMode ? Color.FromArgb(148, 162, 170) : Color.FromArgb(95, 112, 120);
			TextRenderer.DrawText(
				g,
				"No measurable data to visualize",
				emptyFont,
				ClientRectangle,
				emptyTextColor,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
			return;
		}

		Color borderColor = darkMode ? Color.FromArgb(20, 24, 28) : Color.FromArgb(245, 248, 249);
		Color hoverBorderColor = darkMode ? Color.FromArgb(230, 242, 244) : Color.FromArgb(16, 62, 68);
		Color selectBorderColor = darkMode ? Color.FromArgb(118, 214, 218) : Color.FromArgb(12, 74, 82);

		using (Pen borderPen = new Pen(borderColor, 1f))
		using (Pen hoverPen = new Pen(hoverBorderColor, 1.5f))
		using (Pen selectPen = new Pen(selectBorderColor, 2f))
		using (SolidBrush tileBrush = new SolidBrush(Color.Empty))
		{
			for (int i = 0; i < tiles.Count; i++)
			{
				Tile t = tiles[i];
				Rectangle rect = Rectangle.Round(t.Bounds);
				if (rect.Width <= 0 || rect.Height <= 0)
				{
					continue;
				}

				Color fill = t.BaseColor;
				if (i == hoveredIndex)
				{
					fill = AdjustBrightness(fill, darkMode ? 18 : 14);
				}
				tileBrush.Color = fill;
				g.FillRectangle(tileBrush, rect);
				g.DrawRectangle(borderPen, rect.X, rect.Y, Math.Max(0, rect.Width - 1), Math.Max(0, rect.Height - 1));

				if (rect.Width >= 52 && rect.Height >= 22)
				{
					Color textColor = IsDarkColor(fill) ? Color.FromArgb(242, 248, 249) : Color.FromArgb(18, 28, 32);
					Color subColor = IsDarkColor(fill) ? Color.FromArgb(206, 224, 228) : Color.FromArgb(40, 56, 62);
					Rectangle textRect = new Rectangle(rect.X + 4, rect.Y + 3, Math.Max(0, rect.Width - 8), Math.Max(0, rect.Height - 6));

					TextRenderer.DrawText(
						g,
						t.Label,
						labelFont,
						textRect,
						textColor,
						TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

					if (rect.Height >= 38 && rect.Width >= 68)
					{
						string sizeText = Analysis.Format((long)t.Weight) + " (" + t.Share.ToString("P1") + ")";
						Rectangle subRect = new Rectangle(rect.X + 4, rect.Y + 19, Math.Max(0, rect.Width - 8), Math.Max(0, rect.Height - 22));
						TextRenderer.DrawText(
							g,
							sizeText,
							subLabelFont,
							subRect,
							subColor,
							TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
					}
				}
			}

			// Draw selection and hover outlines on top so borders stay crisp.
			if (selectedIndex >= 0 && selectedIndex < tiles.Count)
			{
				Rectangle sr = Rectangle.Round(tiles[selectedIndex].Bounds);
				if (sr.Width > 2 && sr.Height > 2)
				{
					g.DrawRectangle(selectPen, sr.X + 1, sr.Y + 1, sr.Width - 3, sr.Height - 3);
				}
			}

			if (hoveredIndex >= 0 && hoveredIndex < tiles.Count && hoveredIndex != selectedIndex)
			{
				Rectangle hr = Rectangle.Round(tiles[hoveredIndex].Bounds);
				if (hr.Width > 1 && hr.Height > 1)
				{
					g.DrawRectangle(hoverPen, hr.X, hr.Y, hr.Width - 1, hr.Height - 1);
				}
			}
		}

		// Subtle outer frame border.
		Color frameColor = darkMode ? Color.FromArgb(52, 62, 68) : Color.FromArgb(204, 216, 220);
		using (Pen framePen = new Pen(frameColor, 1f))
		{
			g.DrawRectangle(framePen, 0, 0, Math.Max(0, ClientSize.Width - 1), Math.Max(0, ClientSize.Height - 1));
		}
	}

	static Color AdjustBrightness(Color c, int delta)
	{
		int r = ClampByte(c.R + delta);
		int g = ClampByte(c.G + delta);
		int b = ClampByte(c.B + delta);
		return Color.FromArgb(r, g, b);
	}

	static int ClampByte(int value)
	{
		if (value < 0) return 0;
		if (value > 255) return 255;
		return value;
	}

	static bool IsDarkColor(Color c)
	{
		double luminance = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B);
		return luminance < 150.0;
	}

	int HitTestTile(Point pt)
	{
		for (int i = 0; i < tiles.Count; i++)
		{
			if (tiles[i].Bounds.Contains(pt.X, pt.Y))
			{
				return i;
			}
		}
		return -1;
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		int idx = HitTestTile(e.Location);
		if (idx == hoveredIndex)
		{
			return;
		}
		hoveredIndex = idx;
		if (idx >= 0 && idx < tiles.Count)
		{
			Tile t = tiles[idx];
			Analysis.Bucket b = t.Bucket;
			string sizeNote = usingLogical ? " (sized by logical — Fast mode)" : string.Empty;
			string text = b.Name + "\n" +
				"Logical: " + Analysis.Format(b.Logical) + "\n" +
				"Allocated: " + Analysis.Format(b.Allocated) + (b.Unknown > 0 ? " (partial)" : string.Empty) + "\n" +
				"Share: " + t.Share.ToString("P1") + sizeNote;
			tip.SetToolTip(this, text);
			Cursor = Cursors.Hand;
		}
		else
		{
			tip.SetToolTip(this, string.Empty);
			Cursor = Cursors.Default;
		}
		Invalidate();
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		if (hoveredIndex != -1)
		{
			hoveredIndex = -1;
			tip.SetToolTip(this, string.Empty);
			Cursor = Cursors.Default;
			Invalidate();
		}
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		base.OnMouseClick(e);
		if (e.Button != MouseButtons.Left)
		{
			return;
		}
		int idx = HitTestTile(e.Location);
		if (idx >= 0 && idx < tiles.Count)
		{
			selectedIndex = idx;
			selectedPath = tiles[idx].Bucket.Name;
			Invalidate();
			EventHandler<TreemapItemEventArgs> handler = ItemSelected;
			if (handler != null)
			{
				handler(this, new TreemapItemEventArgs(tiles[idx].Bucket));
			}
		}
	}

	protected override void OnMouseDoubleClick(MouseEventArgs e)
	{
		base.OnMouseDoubleClick(e);
		if (e.Button != MouseButtons.Left)
		{
			return;
		}
		int idx = HitTestTile(e.Location);
		if (idx >= 0 && idx < tiles.Count)
		{
			selectedIndex = idx;
			selectedPath = tiles[idx].Bucket.Name;
			Invalidate();
			EventHandler<TreemapItemEventArgs> handler = ItemActivated;
			if (handler != null)
			{
				handler(this, new TreemapItemEventArgs(tiles[idx].Bucket));
			}
		}
	}
}
