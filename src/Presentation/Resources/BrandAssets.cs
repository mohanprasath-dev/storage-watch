using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

// Approved Storage Watch brand symbol vector geometry and logo variant builders.
// Four rounded quadrants inside a 128x128 viewBox separated by a crisp cross negative space:
// TL, BL, and BR follow smooth outer quarter-circle arcs; TR carries a sharp outer corner leaf accent.
internal static class BrandAssets
{
	// Exact geometry from assets/brand/logo-geometry.json (0..128 viewBox, active bounds 19..109, gap 8).
	// TL/BL/BR use smooth outer quarter-circle arcs; TR carries the signature teardrop/leaf accent.
	private const string QuadrantTopLeft =
		"M54,19A6,6 0 0 1 60,25V54A6,6 0 0 1 54,60H25A6,6 0 0 1 19,54A35,35 0 0 1 54,19Z";

	private const string QuadrantTopRight =
		"M93,19H104A5,5 0 0 1 109,24V35A25,25 0 0 1 84,60H74A6,6 0 0 1 68,54V44A25,25 0 0 1 93,19Z";

	private const string QuadrantBottomLeft =
		"M25,68H54A6,6 0 0 1 60,74V103A6,6 0 0 1 54,109A35,35 0 0 1 19,74A6,6 0 0 1 25,68Z";

	private const string QuadrantBottomRight =
		"M74,68H103A6,6 0 0 1 109,74A35,35 0 0 1 74,109A6,6 0 0 1 68,103V74A6,6 0 0 1 74,68Z";

	private static Geometry _tl;
	private static Geometry _tr;
	private static Geometry _bl;
	private static Geometry _br;

	private static void EnsureGeometries()
	{
		if (_tl != null)
			return;
		_tl = Geometry.Parse(QuadrantTopLeft); _tl.Freeze();
		_tr = Geometry.Parse(QuadrantTopRight); _tr.Freeze();
		_bl = Geometry.Parse(QuadrantBottomLeft); _bl.Freeze();
		_br = Geometry.Parse(QuadrantBottomRight); _br.Freeze();
	}

	internal enum LogoVariant
	{
		Carbon,
		White,
		Pastel,
		CarbonOnPorcelain,
		PastelOnCarbon,
		ThemeAdaptive
	}

	internal static FrameworkElement CreateLogo(double size, LogoVariant variant)
	{
		EnsureGeometries();
		Canvas c = new Canvas();
		c.Width = 128;
		c.Height = 128;

		bool hasBadge = (variant == LogoVariant.CarbonOnPorcelain || variant == LogoVariant.PastelOnCarbon);
		if (hasBadge)
		{
			Rectangle bg = new Rectangle();
			bg.Width = 128;
			bg.Height = 128;
			bg.RadiusX = 28;
			bg.RadiusY = 28;
			bg.Fill = variant == LogoVariant.CarbonOnPorcelain
				? DesignTokens.BrushFromHex("#F8F8F6")
				: DesignTokens.BrushFromHex("#191A1D");
			if (variant == LogoVariant.CarbonOnPorcelain)
			{
				bg.Stroke = DesignTokens.BrushFromHex("#E6E8E5");
				bg.StrokeThickness = 2;
			}
			c.Children.Add(bg);
		}

		Canvas mark = new Canvas();
		mark.Width = 128;
		mark.Height = 128;

		if (!hasBadge)
		{
			// Slightly enlarge bare marks so inline icons optically fill their Viewbox without extra whitespace.
			TransformGroup tg = new TransformGroup();
			tg.Children.Add(new ScaleTransform(1.22, 1.22, 64, 64));
			mark.RenderTransform = tg;
		}

		System.Windows.Shapes.Path pTL = CreatePath(_tl);
		System.Windows.Shapes.Path pTR = CreatePath(_tr);
		System.Windows.Shapes.Path pBL = CreatePath(_bl);
		System.Windows.Shapes.Path pBR = CreatePath(_br);

		if (variant == LogoVariant.Pastel || variant == LogoVariant.PastelOnCarbon)
		{
			pTL.Fill = DesignTokens.BrushFromHex(DesignTokens.PowderBlueHex);
			pTR.Fill = DesignTokens.BrushFromHex(DesignTokens.SoftSageHex);
			pBL.Fill = DesignTokens.BrushFromHex(DesignTokens.ButterYellowHex);
			pBR.Fill = DesignTokens.BrushFromHex(DesignTokens.MistLavenderHex);
		}
		else if (variant == LogoVariant.Carbon || variant == LogoVariant.CarbonOnPorcelain)
		{
			Brush carbon = DesignTokens.BrushFromHex(DesignTokens.CarbonBlackHex);
			pTL.Fill = carbon;
			pTR.Fill = carbon;
			pBL.Fill = carbon;
			pBR.Fill = carbon;
		}
		else if (variant == LogoVariant.White)
		{
			Brush white = DesignTokens.BrushFromHex("#F5F5F3");
			pTL.Fill = white;
			pTR.Fill = white;
			pBL.Fill = white;
			pBR.Fill = white;
		}
		else
		{
			pTL.SetResourceReference(Shape.FillProperty, "BrandMarkBrush");
			pTR.SetResourceReference(Shape.FillProperty, "BrandMarkBrush");
			pBL.SetResourceReference(Shape.FillProperty, "BrandMarkBrush");
			pBR.SetResourceReference(Shape.FillProperty, "BrandMarkBrush");
		}

		mark.Children.Add(pTL);
		mark.Children.Add(pTR);
		mark.Children.Add(pBL);
		mark.Children.Add(pBR);
		c.Children.Add(mark);

		Viewbox vb = new Viewbox();
		vb.Width = size;
		vb.Height = size;
		vb.Stretch = Stretch.Uniform;
		vb.Child = c;
		vb.IsHitTestVisible = false;
		return vb;
	}

	internal static ImageSource CreateWindowIconSource()
	{
		string icoPath = FindIcoPath();
		if (!string.IsNullOrEmpty(icoPath) && File.Exists(icoPath))
		{
			try
			{
				BitmapImage bmp = new BitmapImage();
				bmp.BeginInit();
				bmp.UriSource = new Uri(icoPath, UriKind.Absolute);
				bmp.CacheOption = BitmapCacheOption.OnLoad;
				bmp.EndInit();
				bmp.Freeze();
				return bmp;
			}
			catch { }
		}

		// Vector fallback if ICO isn't alongside executable
		EnsureGeometries();
		DrawingGroup dg = new DrawingGroup();
		using (DrawingContext dc = dg.Open())
		{
			dc.DrawRoundedRectangle(DesignTokens.BrushFromHex("#F8F8F6"),
				new Pen(DesignTokens.BrushFromHex("#D7DAD6"), 2),
				new Rect(1, 1, 126, 126), 28, 28);
			Brush fill = DesignTokens.BrushFromHex(DesignTokens.CarbonBlackHex);
			dc.DrawGeometry(fill, null, _tl);
			dc.DrawGeometry(fill, null, _tr);
			dc.DrawGeometry(fill, null, _bl);
			dc.DrawGeometry(fill, null, _br);
		}
		dg.Freeze();
		DrawingImage img = new DrawingImage(dg);
		img.Freeze();
		return img;
	}

	internal static System.Drawing.Icon LoadTrayIcon(bool darkTaskbar)
	{
		string baseDir = AppDomain.CurrentDomain.BaseDirectory;
		string[] names = darkTaskbar
			? new string[] { "tray-dark.ico", "StorageWatch.ico" }
			: new string[] { "tray-light.ico", "StorageWatch.ico" };

		for (int i = 0; i < names.Length; i++)
		{
			string[] dirs = new string[]
			{
				baseDir,
				System.IO.Path.Combine(baseDir, "brand"),
				System.IO.Path.Combine(baseDir, "assets", "brand"),
				System.IO.Path.Combine(baseDir, "..", "assets", "brand")
			};
			for (int j = 0; j < dirs.Length; j++)
			{
				try
				{
					string candidate = System.IO.Path.GetFullPath(System.IO.Path.Combine(dirs[j], names[i]));
					if (File.Exists(candidate))
						return new System.Drawing.Icon(candidate, 32, 32);
				}
				catch { }
			}
		}

		// Clean procedural monochrome tray icon fallback
		using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(32, 32))
		using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
		{
			g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
			g.Clear(System.Drawing.Color.Transparent);
			System.Drawing.Color c = darkTaskbar
				? System.Drawing.Color.FromArgb(245, 245, 243)
				: System.Drawing.Color.FromArgb(25, 26, 29);
			using (System.Drawing.SolidBrush b = new System.Drawing.SolidBrush(c))
			{
				g.FillEllipse(b, 2, 2, 28, 28);
			}
			using (System.Drawing.SolidBrush b = new System.Drawing.SolidBrush(System.Drawing.Color.Transparent))
			{
				g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
				g.FillRectangle(b, 14, 0, 4, 32);
				g.FillRectangle(b, 0, 14, 32, 4);
			}
			using (System.Drawing.SolidBrush b = new System.Drawing.SolidBrush(c))
			{
				g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
				g.FillRectangle(b, 22, 2, 8, 8);
			}
			IntPtr hIcon = bmp.GetHicon();
			try
			{
				using (System.Drawing.Icon temp = System.Drawing.Icon.FromHandle(hIcon))
				{
					return (System.Drawing.Icon)temp.Clone();
				}
			}
			finally
			{
				DestroyIcon(hIcon);
			}
		}
	}

	[System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
	private static extern bool DestroyIcon(IntPtr hIcon);

	private static string FindIcoPath()
	{
		string baseDir = AppDomain.CurrentDomain.BaseDirectory;
		string[] candidates = new string[]
		{
			System.IO.Path.Combine(baseDir, "StorageWatch.ico"),
			System.IO.Path.Combine(baseDir, "brand", "StorageWatch.ico"),
			System.IO.Path.Combine(baseDir, "assets", "brand", "StorageWatch.ico"),
			System.IO.Path.Combine(baseDir, "..", "assets", "brand", "StorageWatch.ico")
		};
		for (int i = 0; i < candidates.Length; i++)
		{
			try
			{
				string full = System.IO.Path.GetFullPath(candidates[i]);
				if (File.Exists(full))
					return full;
			}
			catch { }
		}
		return null;
	}

	private static System.Windows.Shapes.Path CreatePath(Geometry g)
	{
		System.Windows.Shapes.Path p = new System.Windows.Shapes.Path();
		p.Data = g;
		return p;
	}
}
