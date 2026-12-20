// Official Lucide Icons (https://lucide.dev/) — ISC License.
// Bundled locally for offline rendering with zero external dependencies.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

internal static class IconLibrary
{
	private static readonly Dictionary<string, string> Paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		{ "alert-circle", "M2,12 A10,10 0 1 0 22,12 A10,10 0 1 0 2,12 Z M12,8 L12,12 M12,16 L12.01,16" },
		{ "alert-triangle", "M21.73 18 l-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3 M12 9v4 M12 17h.01" },
		{ "arrow-left", "M12 19 l-7-7 7-7 M19 12H5" },
		{ "arrow-right", "M5 12h14 M12 5 l 7 7-7 7" },
		{ "arrow-up-down", "M21 16 l-4 4-4-4 M17 20V4 M3 8 l 4-4 4 4 M7 4v16" },
		{ "bell", "M10.268 21a2 2 0 0 0 3.464 0 M3.262 15.326A1 1 0 0 0 4 17h16a1 1 0 0 0 .74-1.673C19.41 13.956 18 12.499 18 8A6 6 0 0 0 6 8c0 4.499-1.411 5.956-2.738 7.326" },
		{ "book-open", "M12 5v16 M20.001 19A2 2 0 0 0 22 17V5a2 2 0 0 0-1.999-2L16 3.002A5 5 0 0 0 12 5a5 5 0 0 0-4-2H4a2 2 0 0 0-2 2v12a2 2 0 0 0 1.999 2H8a5 5 0 0 1 4 2 5 5 0 0 1 4-2z" },
		{ "calendar", "M8 2v3 M16 2v3 M5,3 H19 A2,2 0 0 1 21,5 V19 A2,2 0 0 1 19,21 H5 A2,2 0 0 1 3,19 V5 A2,2 0 0 1 5,3 Z M3 9h18" },
		{ "check-circle-2", "M2,12 A10,10 0 1 0 22,12 A10,10 0 1 0 2,12 Z M16 9 l-5.5 5.5L8 12" },
		{ "check", "M20 6 9 17l-5-5" },
		{ "chevron-down", "M6 9 l 6 6 6-6" },
		{ "chevron-left", "M15 18 l-6-6 6-6" },
		{ "chevron-right", "M9 18 l 6-6-6-6" },
		{ "chevron-up", "M18 15 l-6-6-6 6" },
		{ "clock", "M2,12 A10,10 0 1 0 22,12 A10,10 0 1 0 2,12 Z M12 6v6l4 2" },
		{ "code-2", "M18 16 l 4-4-4-4 M6 8 l-4 4 4 4 M14.5 4 l-5 16" },
		{ "compass", "M2,12 A10,10 0 1 0 22,12 A10,10 0 1 0 2,12 Z M16.24 7.76 l-1.804 5.411a2 2 0 0 1-1.265 1.265L7.76 16.24l1.804-5.411a2 2 0 0 1 1.265-1.265z" },
		{ "copy", "M10,8 H20 A2,2 0 0 1 22,10 V20 A2,2 0 0 1 20,22 H10 A2,2 0 0 1 8,20 V10 A2,2 0 0 1 10,8 Z M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2" },
		{ "database", "M3,5 A9,3 0 1 0 21,5 A9,3 0 1 0 3,5 Z M3 5v14a9 3 0 0 0 18 0V5 M3 12a9 3 0 0 0 18 0" },
		{ "download", "M12 15V3 M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4 M7 10 l 5 5 5-5" },
		{ "external-link", "M15 3h6v6 M10 14 21 3 M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" },
		{ "eye-off", "M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.8 10.8 0 0 1-1.444 2.49 M14.084 14.158a3 3 0 0 1-4.242-4.242 M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143 M2 2 l 20 20" },
		{ "eye", "M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0 M9,12 A3,3 0 1 0 15,12 A3,3 0 1 0 9,12 Z" },
		{ "file-text", "M6 22a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h8a2.4 2.4 0 0 1 1.704.706l3.588 3.588A2.4 2.4 0 0 1 20 8v12a2 2 0 0 1-2 2z M14 2v5a1 1 0 0 0 1 1h5 M10 9H8 M16 13H8 M16 17H8" },
		{ "file", "M6 22a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h8a2.4 2.4 0 0 1 1.704.706l3.588 3.588A2.4 2.4 0 0 1 20 8v12a2 2 0 0 1-2 2z M14 2v5a1 1 0 0 0 1 1h5" },
		{ "filter", "M10 20a1 1 0 0 0 .553.895l2 1A1 1 0 0 0 14 21v-7a2 2 0 0 1 .517-1.341L21.74 4.67A1 1 0 0 0 21 3H3a1 1 0 0 0-.742 1.67l7.225 7.989A2 2 0 0 1 10 14z" },
		{ "folder-open", "M6 14 l 1.5-2.9A2 2 0 0 1 9.24 10H20a2 2 0 0 1 1.94 2.5l-1.54 6a2 2 0 0 1-1.95 1.5H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H18a2 2 0 0 1 2 2v2" },
		{ "folder", "M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z" },
		{ "hard-drive", "M10 16h.01 M2.212 11.577a2 2 0 0 0-.212.896V18a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-5.527a2 2 0 0 0-.212-.896L18.55 5.11A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z M21.946 12.013H2.054 M6 16h.01" },
		{ "help-circle", "M2,12 A10,10 0 1 0 22,12 A10,10 0 1 0 2,12 Z M9 9.5a3 2.5 0 0 1 6 0c0 2-2 2-3 3.5 M12 17h.01" },
		{ "history", "M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8 M3 3v5h5 M12 7v5l4 2" },
		{ "info", "M2,12 A10,10 0 1 0 22,12 A10,10 0 1 0 2,12 Z M12 16v-4 M12 8h.01" },
		{ "keyboard", "M10 8h.01 M12 12h.01 M14 8h.01 M16 12h.01 M18 8h.01 M6 8h.01 M7 16h10 M8 12h.01 M4,4 H20 A2,2 0 0 1 22,6 V18 A2,2 0 0 1 20,20 H4 A2,2 0 0 1 2,18 V6 A2,2 0 0 1 4,4 Z" },
		{ "layers", "M12.83 2.18a2 2 0 0 0-1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83z M2 12a1 1 0 0 0 .58.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58-3.9A1 1 0 0 0 22 12 M2 17a1 1 0 0 0 .58.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58-3.9A1 1 0 0 0 22 17" },
		{ "layout-grid", "M4,3 H9 A1,1 0 0 1 10,4 V9 A1,1 0 0 1 9,10 H4 A1,1 0 0 1 3,9 V4 A1,1 0 0 1 4,3 Z M15,3 H20 A1,1 0 0 1 21,4 V9 A1,1 0 0 1 20,10 H15 A1,1 0 0 1 14,9 V4 A1,1 0 0 1 15,3 Z M15,14 H20 A1,1 0 0 1 21,15 V20 A1,1 0 0 1 20,21 H15 A1,1 0 0 1 14,20 V15 A1,1 0 0 1 15,14 Z M4,14 H9 A1,1 0 0 1 10,15 V20 A1,1 0 0 1 9,21 H4 A1,1 0 0 1 3,20 V15 A1,1 0 0 1 4,14 Z" },
		{ "line-chart", "M3 3v16a2 2 0 0 0 2 2h16 M19 9 l-5 5-4-4-3 3" },
		{ "lock", "M5,11 H19 A2,2 0 0 1 21,13 V20 A2,2 0 0 1 19,22 H5 A2,2 0 0 1 3,20 V13 A2,2 0 0 1 5,11 Z M7 11V7a5 5 0 0 1 10 0v4" },
		{ "maximize-2", "M15 3h6v6 M21 3 l-7 7 M3 21 l 7-7 M9 21H3v-6" },
		{ "minimize-2", "M14 10 l 7-7 M20 10h-6V4 M3 21 l 7-7 M4 14h6v6" },
		{ "minus", "M5 12h14" },
		{ "monitor", "M4,3 H20 A2,2 0 0 1 22,5 V15 A2,2 0 0 1 20,17 H4 A2,2 0 0 1 2,15 V5 A2,2 0 0 1 4,3 Z M8,21 L16,21 M12,17 L12,21" },
		{ "moon", "M20.985 12.486a9 9 0 1 1-9.473-9.472c.405-.022.617.46.402.803a6 6 0 0 0 8.268 8.268c.344-.215.825-.004.803.401" },
		{ "panel-left-close", "M5,3 H19 A2,2 0 0 1 21,5 V19 A2,2 0 0 1 19,21 H5 A2,2 0 0 1 3,19 V5 A2,2 0 0 1 5,3 Z M9 3v18 M16 15 l-3-3 3-3" },
		{ "panel-left-open", "M5,3 H19 A2,2 0 0 1 21,5 V19 A2,2 0 0 1 19,21 H5 A2,2 0 0 1 3,19 V5 A2,2 0 0 1 5,3 Z M9 3v18 M14 9 l 3 3-3 3" },
		{ "play", "M5 5a2 2 0 0 1 3.008-1.728l11.997 6.998a2 2 0 0 1 .003 3.458l-12 7A2 2 0 0 1 5 19z" },
		{ "plus", "M5 12h14 M12 5v14" },
		{ "refresh-cw", "M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8 M21 3v5h-5 M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16 M8 16H3v5" },
		{ "rotate-ccw", "M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8 M3 3v5h5" },
		{ "search", "M21 21 l-4.34-4.34 M3,11 A8,8 0 1 0 19,11 A8,8 0 1 0 3,11 Z" },
		{ "settings", "M9.671 4.136a2.34 2.34 0 0 1 4.659 0 2.34 2.34 0 0 0 3.319 1.915 2.34 2.34 0 0 1 2.33 4.033 2.34 2.34 0 0 0 0 3.831 2.34 2.34 0 0 1-2.33 4.033 2.34 2.34 0 0 0-3.319 1.915 2.34 2.34 0 0 1-4.659 0 2.34 2.34 0 0 0-3.32-1.915 2.34 2.34 0 0 1-2.33-4.033 2.34 2.34 0 0 0 0-3.831A2.34 2.34 0 0 1 6.35 6.051a2.34 2.34 0 0 0 3.319-1.915 M9,12 A3,3 0 1 0 15,12 A3,3 0 1 0 9,12 Z" },
		{ "shield-check", "M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z M9 12 l 2 2 4-4" },
		{ "sparkles", "M11.017 2.814a1 1 0 0 1 1.966 0l1.051 5.558a2 2 0 0 0 1.594 1.594l5.558 1.051a1 1 0 0 1 0 1.966l-5.558 1.051a2 2 0 0 0-1.594 1.594l-1.051 5.558a1 1 0 0 1-1.966 0l-1.051-5.558a2 2 0 0 0-1.594-1.594l-5.558-1.051a1 1 0 0 1 0-1.966l5.558-1.051a2 2 0 0 0 1.594-1.594z M20 2v4 M22 4h-4 M2,20 A2,2 0 1 0 6,20 A2,2 0 1 0 2,20 Z" },
		{ "square", "M5,3 H19 A2,2 0 0 1 21,5 V19 A2,2 0 0 1 19,21 H5 A2,2 0 0 1 3,19 V5 A2,2 0 0 1 5,3 Z" },
		{ "sun", "M8,12 A4,4 0 1 0 16,12 A4,4 0 1 0 8,12 Z M12 2v2 M12 20v2 M4.93 4.93 l 1.41 1.41 M17.66 17.66 l 1.41 1.41 M2 12h2 M20 12h2 M6.34 17.66 l-1.41 1.41 M19.07 4.93 l-1.41 1.41" },
		{ "trash-2", "M10 11v6 M14 11v6 M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6 M3 6h18 M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" },
		{ "trending-down", "M16 17h6v-6 M22 17 l-8.5-8.5-5 5L2 7" },
		{ "trending-up", "M16 7h6v6 M22 7 l-8.5 8.5-5-5L2 17" },
		{ "upload", "M12 3v12 M17 8 l-5-5-5 5 M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4" },
		{ "x-circle", "M2,12 A10,10 0 1 0 22,12 A10,10 0 1 0 2,12 Z M15 9 l-6 6 M9 9 l 6 6" },
		{ "x", "M18 6 6 18 M6 6 l 12 12" },
		{ "zap", "M15.914 4a1.5 1.5 0 0 0-2.474-1.561l-9 9A1.5 1.5 0 0 0 5.5 14h4.002a.5.5 0 0 1 .471.666L8.086 20a1.5 1.5 0 0 0 2.475 1.56l9-9A1.5 1.5 0 0 0 18.5 10h-3.997a.5.5 0 0 1-.472-.667z" },
	};

	private static readonly Dictionary<string, Geometry> Cache = new Dictionary<string, Geometry>(StringComparer.OrdinalIgnoreCase);

	internal static Geometry GetGeometry(string name)
	{
		if (string.IsNullOrEmpty(name))
			return Geometry.Empty;
		Geometry cached;
		if (Cache.TryGetValue(name, out cached))
			return cached;
		string data;
		if (!Paths.TryGetValue(name, out data) || string.IsNullOrEmpty(data))
			return Geometry.Empty;
		Geometry g = Geometry.Parse(data);
		g.Freeze();
		Cache[name] = g;
		return g;
	}

	internal static Path CreateIcon(string name, double size, Brush strokeBrush, double strokeThickness)
	{
		// Wrap inside a 24x24 viewbox canvas so stroke width and optical alignment match Lucide spec.
		Path p = new Path();
		p.Data = GetGeometry(name);
		p.Stroke = strokeBrush;
		p.StrokeThickness = strokeThickness;
		p.StrokeStartLineCap = PenLineCap.Round;
		p.StrokeEndLineCap = PenLineCap.Round;
		p.StrokeLineJoin = PenLineJoin.Round;
		p.Fill = Brushes.Transparent;
		p.Width = 24;
		p.Height = 24;
		p.SnapsToDevicePixels = false;
		p.IsHitTestVisible = false;
		return p;
	}

	internal static FrameworkElement CreateIconElement(string name, double size, Brush strokeBrush, double strokeThickness)
	{
		Path p = CreateIcon(name, 24, strokeBrush, strokeThickness);
		Viewbox vb = new Viewbox();
		vb.Width = size;
		vb.Height = size;
		vb.Stretch = Stretch.Uniform;
		vb.IsHitTestVisible = false;
		Canvas c = new Canvas();
		c.Width = 24;
		c.Height = 24;
		c.Children.Add(p);
		vb.Child = c;
		return vb;
	}

	internal static FrameworkElement CreateIconElement(string name, double size, string dynamicBrushKey, double strokeThickness)
	{
		Path p = new Path();
		p.Data = GetGeometry(name);
		p.SetResourceReference(Shape.StrokeProperty, dynamicBrushKey);
		p.StrokeThickness = strokeThickness;
		p.StrokeStartLineCap = PenLineCap.Round;
		p.StrokeEndLineCap = PenLineCap.Round;
		p.StrokeLineJoin = PenLineJoin.Round;
		p.Fill = Brushes.Transparent;
		p.Width = 24;
		p.Height = 24;
		p.IsHitTestVisible = false;
		Viewbox vb = new Viewbox();
		vb.Width = size;
		vb.Height = size;
		vb.Stretch = Stretch.Uniform;
		vb.IsHitTestVisible = false;
		Canvas c = new Canvas();
		c.Width = 24;
		c.Height = 24;
		c.Children.Add(p);
		vb.Child = c;
		return vb;
	}

	internal static bool HasIcon(string name)
	{
		return Paths.ContainsKey(name ?? string.Empty);
	}

	internal static int Count { get { return Paths.Count; } }
}
