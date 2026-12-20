using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

internal sealed class TrendChart : Control
{
	private readonly List<History.FreeSample> samples = new List<History.FreeSample>();
	private readonly List<PointF> plotPoints = new List<PointF>();
	private bool darkMode;
	private string driveName = string.Empty;
	private int hoverIndex = -1;
	private Rectangle plotRect;

	internal TrendChart()
	{
		SetStyle(
			ControlStyles.AllPaintingInWmPaint |
			ControlStyles.OptimizedDoubleBuffer |
			ControlStyles.ResizeRedraw |
			ControlStyles.UserPaint,
			true);
		DoubleBuffered = true;
		Font = new Font("Segoe UI", 9F);
		BackColor = Color.White;
		ForeColor = Color.FromArgb(30, 36, 43);
		MinimumSize = new Size(320, 180);
	}

	internal bool DarkMode
	{
		get { return darkMode; }
		set
		{
			if (darkMode != value)
			{
				darkMode = value;
				BackColor = darkMode ? Color.FromArgb(26, 30, 36) : Color.White;
				ForeColor = darkMode ? Color.FromArgb(228, 232, 238) : Color.FromArgb(30, 36, 43);
				Invalidate();
			}
		}
	}

	internal string DriveName
	{
		get { return driveName; }
		set
		{
			driveName = value ?? string.Empty;
			Invalidate();
		}
	}

	internal void SetSamples(IList<History.FreeSample> data)
	{
		samples.Clear();
		hoverIndex = -1;
		if (data != null)
		{
			for (int i = 0; i < data.Count; i++)
			{
				History.FreeSample s = data[i];
				if (s != null && s.FreeBytes >= 0 && s.TotalBytes >= 0)
					samples.Add(s);
			}
		}
		samples.Sort(CompareByTimestamp);
		Invalidate();
	}

	private static int CompareByTimestamp(History.FreeSample a, History.FreeSample b)
	{
		return a.Timestamp.CompareTo(b.Timestamp);
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (plotPoints.Count < 2 || !plotRect.Contains(e.Location))
		{
			if (hoverIndex != -1)
			{
				hoverIndex = -1;
				Invalidate();
			}
			return;
		}

		int nearest = -1;
		float bestDist = float.MaxValue;
		for (int i = 0; i < plotPoints.Count; i++)
		{
			float dx = Math.Abs(plotPoints[i].X - e.X);
			if (dx < bestDist)
			{
				bestDist = dx;
				nearest = i;
			}
		}

		if (nearest != hoverIndex)
		{
			hoverIndex = nearest;
			Invalidate();
		}
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		if (hoverIndex != -1)
		{
			hoverIndex = -1;
			Invalidate();
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		Graphics g = e.Graphics;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

		Color bg = darkMode ? Color.FromArgb(26, 30, 36) : Color.White;
		Color border = darkMode ? Color.FromArgb(52, 59, 69) : Color.FromArgb(220, 226, 232);
		Color gridColor = darkMode ? Color.FromArgb(46, 52, 62) : Color.FromArgb(232, 236, 240);
		Color axisText = darkMode ? Color.FromArgb(165, 174, 188) : Color.FromArgb(95, 106, 118);
		Color accent = darkMode ? Color.FromArgb(45, 190, 186) : Color.FromArgb(15, 118, 128);
		Color areaTop = Color.FromArgb(darkMode ? 72 : 52, accent.R, accent.G, accent.B);
		Color areaBottom = Color.FromArgb(6, accent.R, accent.G, accent.B);

		using (var bgBrush = new SolidBrush(bg))
			g.FillRectangle(bgBrush, ClientRectangle);

		Rectangle outer = new Rectangle(0, 0, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
		using (var borderPen = new Pen(border, 1F))
			g.DrawRectangle(borderPen, outer);

		if (samples.Count < 2)
		{
			string message = "Collect daily checks to visualize free-space trends over time";
			string detail = samples.Count == 1
				? "1 sample recorded" + (driveName.Length > 0 ? " for " + driveName : string.Empty) + ". At least 2 samples are needed to draw a trend line."
				: "No free-space samples recorded yet" + (driveName.Length > 0 ? " for " + driveName : string.Empty) + ".";

			using (var msgBrush = new SolidBrush(darkMode ? Color.FromArgb(212, 218, 226) : Color.FromArgb(58, 66, 76)))
			using (var subBrush = new SolidBrush(axisText))
			using (var titleFont = new Font("Segoe UI", 11F, FontStyle.Regular))
			using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
			{
				RectangleF r1 = new RectangleF(24, Height / 2F - 26, Math.Max(10, Width - 48), 28);
				RectangleF r2 = new RectangleF(24, Height / 2F + 4, Math.Max(10, Width - 48), 24);
				g.DrawString(message, titleFont, msgBrush, r1, sf);
				g.DrawString(detail, Font, subBrush, r2, sf);
			}
			plotPoints.Clear();
			return;
		}

		int padLeft = 72;
		int padRight = 24;
		int padTop = 26;
		int padBottom = 42;
		plotRect = new Rectangle(
			padLeft,
			padTop,
			Math.Max(40, Width - padLeft - padRight),
			Math.Max(40, Height - padTop - padBottom));

		// Compute value range in GiB
		double minGiB = double.MaxValue;
		double maxGiB = double.MinValue;
		for (int i = 0; i < samples.Count; i++)
		{
			double val = samples[i].FreeBytes / History.BytesPerGiB;
			if (val < minGiB) minGiB = val;
			if (val > maxGiB) maxGiB = val;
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
			minGiB = Math.Max(0.0, minGiB - span * 0.12);
			maxGiB = maxGiB + span * 0.12;
		}

		double rangeGiB = maxGiB - minGiB;
		if (rangeGiB <= 0.0) rangeGiB = 1.0;

		DateTime firstTime = samples[0].Timestamp.ToLocalTime();
		DateTime lastTime = samples[samples.Count - 1].Timestamp.ToLocalTime();
		double totalTicks = (lastTime - firstTime).TotalSeconds;
		bool sameTime = totalTicks < 1.0;

		// Horizontal gridlines & Y-axis labels
		int gridSteps = 4;
		using (var gridPen = new Pen(gridColor, 1F))
		using (var labelBrush = new SolidBrush(axisText))
		using (var yFormat = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
		{
			for (int i = 0; i <= gridSteps; i++)
			{
				float frac = (float)i / gridSteps;
				float y = plotRect.Bottom - frac * plotRect.Height;
				g.DrawLine(gridPen, plotRect.Left, y, plotRect.Right, y);

				double labelVal = minGiB + frac * rangeGiB;
				string yText = labelVal.ToString(labelVal >= 100 ? "0" : "0.0", CultureInfo.CurrentCulture) + " GiB";
				g.DrawString(yText, Font, labelBrush, new RectangleF(4, y - 10, padLeft - 12, 20), yFormat);
			}
		}

		// Compute plot coordinates
		plotPoints.Clear();
		for (int i = 0; i < samples.Count; i++)
		{
			double xFrac = sameTime
				? (double)i / (samples.Count - 1)
				: (samples[i].Timestamp.ToLocalTime() - firstTime).TotalSeconds / totalTicks;
			double yFrac = (samples[i].FreeBytes / History.BytesPerGiB - minGiB) / rangeGiB;
			float px = plotRect.Left + (float)(xFrac * plotRect.Width);
			float py = plotRect.Bottom - (float)(yFrac * plotRect.Height);
			plotPoints.Add(new PointF(px, py));
		}

		// X-axis baseline & date labels
		using (var axisPen = new Pen(border, 1F))
			g.DrawLine(axisPen, plotRect.Left, plotRect.Bottom, plotRect.Right, plotRect.Bottom);

		string dateFmt = (lastTime - firstTime).TotalDays > 180 ? "yyyy-MM-dd" : "MMM d";
		int maxXLabels = Math.Min(6, Math.Max(2, plotRect.Width / 110));
		using (var labelBrush = new SolidBrush(axisText))
		using (var xFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
		{
			for (int i = 0; i < maxXLabels; i++)
			{
				float frac = (float)i / (maxXLabels - 1);
				float x = plotRect.Left + frac * plotRect.Width;
				DateTime dt = sameTime
					? firstTime
					: firstTime.AddSeconds(frac * totalTicks);
				string label = dt.ToString(dateFmt, CultureInfo.CurrentCulture);
				if (i == 0)
					xFormat.Alignment = StringAlignment.Near;
				else if (i == maxXLabels - 1)
					xFormat.Alignment = StringAlignment.Far;
				else
					xFormat.Alignment = StringAlignment.Center;

				RectangleF lr = i == 0
					? new RectangleF(x, plotRect.Bottom + 8, 90, 20)
					: i == maxXLabels - 1
						? new RectangleF(x - 90, plotRect.Bottom + 8, 90, 20)
						: new RectangleF(x - 45, plotRect.Bottom + 8, 90, 20);
				g.DrawString(label, Font, labelBrush, lr, xFormat);
			}
		}

		// Filled gradient area under line
		PointF[] areaPoly = new PointF[plotPoints.Count + 2];
		areaPoly[0] = new PointF(plotPoints[0].X, plotRect.Bottom);
		for (int i = 0; i < plotPoints.Count; i++)
			areaPoly[i + 1] = plotPoints[i];
		areaPoly[areaPoly.Length - 1] = new PointF(plotPoints[plotPoints.Count - 1].X, plotRect.Bottom);

		using (var areaBrush = new LinearGradientBrush(
			new PointF(0, plotRect.Top),
			new PointF(0, plotRect.Bottom + 1),
			areaTop,
			areaBottom))
		{
			g.FillPolygon(areaBrush, areaPoly);
		}

		// Line stroke
		using (var linePen = new Pen(accent, 2.2F) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
			g.DrawLines(linePen, plotPoints.ToArray());

		// Data point markers (skip dense markers when > 60 points, except hover)
		bool drawAllDots = plotPoints.Count <= 60;
		using (var dotBrush = new SolidBrush(accent))
		using (var ringBrush = new SolidBrush(bg))
		{
			if (drawAllDots)
			{
				for (int i = 0; i < plotPoints.Count; i++)
				{
					PointF p = plotPoints[i];
					float r = (i == hoverIndex) ? 5.5F : 3F;
					g.FillEllipse(ringBrush, p.X - r - 1.5F, p.Y - r - 1.5F, (r + 1.5F) * 2, (r + 1.5F) * 2);
					g.FillEllipse(dotBrush, p.X - r, p.Y - r, r * 2, r * 2);
				}
			}
			else if (hoverIndex >= 0 && hoverIndex < plotPoints.Count)
			{
				PointF p = plotPoints[hoverIndex];
				float r = 5.5F;
				g.FillEllipse(ringBrush, p.X - r - 1.5F, p.Y - r - 1.5F, (r + 1.5F) * 2, (r + 1.5F) * 2);
				g.FillEllipse(dotBrush, p.X - r, p.Y - r, r * 2, r * 2);
			}
		}

		// Hover crosshair and tooltip badge
		if (hoverIndex >= 0 && hoverIndex < plotPoints.Count && hoverIndex < samples.Count)
		{
			PointF p = plotPoints[hoverIndex];
			History.FreeSample s = samples[hoverIndex];
			using (var crossPen = new Pen(Color.FromArgb(120, accent.R, accent.G, accent.B), 1F) { DashStyle = DashStyle.Dash })
				g.DrawLine(crossPen, p.X, plotRect.Top, p.X, plotRect.Bottom);

			double freeGiB = s.FreeBytes / History.BytesPerGiB;
			double totalGiB = s.TotalBytes / History.BytesPerGiB;
			double pct = totalGiB > 0 ? (100.0 * freeGiB / totalGiB) : 0.0;
			string line1 = s.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
			string line2 = string.Format(CultureInfo.CurrentCulture, "{0:0.0} GiB free / {1:0.0} GiB total ({2:0.0}%)", freeGiB, totalGiB, pct);

			SizeF s1 = g.MeasureString(line1, Font);
			SizeF s2 = g.MeasureString(line2, Font);
			float tipW = Math.Max(s1.Width, s2.Width) + 20;
			float tipH = s1.Height + s2.Height + 12;
			float tipX = p.X + 12;
			if (tipX + tipW > plotRect.Right)
				tipX = p.X - tipW - 12;
			if (tipX < plotRect.Left)
				tipX = plotRect.Left + 4;
			float tipY = p.Y - tipH - 10;
			if (tipY < plotRect.Top)
				tipY = p.Y + 12;

			RectangleF tipRect = new RectangleF(tipX, tipY, tipW, tipH);
			Color tipBg = darkMode ? Color.FromArgb(240, 42, 48, 58) : Color.FromArgb(246, 250, 252, 255);
			Color tipBorder = darkMode ? Color.FromArgb(84, 96, 114) : Color.FromArgb(196, 208, 218);
			Color tipText = darkMode ? Color.FromArgb(236, 240, 246) : Color.FromArgb(28, 36, 44);
			Color tipMuted = darkMode ? Color.FromArgb(174, 184, 198) : Color.FromArgb(88, 100, 112);

			using (var tipBrush = new SolidBrush(tipBg))
			using (var tipPen = new Pen(tipBorder, 1F))
			using (var boldFont = new Font(Font, FontStyle.Bold))
			using (var textBrush = new SolidBrush(tipText))
			using (var mutedBrush = new SolidBrush(tipMuted))
			{
				g.FillRectangle(tipBrush, tipRect);
				g.DrawRectangle(tipPen, tipRect.X, tipRect.Y, tipRect.Width, tipRect.Height);
				g.DrawString(line1, boldFont, textBrush, tipX + 10, tipY + 6);
				g.DrawString(line2, Font, mutedBrush, tipX + 10, tipY + 6 + s1.Height);
			}
		}
	}
}
