using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;

class Watch : Form
{
	private const double GiB = 1073741824.0;
	private const double MiB = 1048576.0;

	private static readonly string home = Scan.home;
	private static readonly string statusPath = home + "status.txt";
	private static readonly string previousPath = home + "previous.tsv";
	private static readonly string noticePath = home + "notice.txt";

	private static Settings appSettings = new Settings();
	private static string summary = string.Empty;
	private static bool lowSpace;
	private static List<DriveMetric> driveMetrics = new List<DriveMetric>();

	private sealed class DriveMetric
	{
		public string Root;
		public bool Ready;
		public long FreeBytes;
		public long TotalBytes;
		public double FreePercent;
	}

	private sealed class Row
	{
		public string Path;
		public string Kind;
		public long Size;
		public long Delta;
		public long Modified;
		public bool Known;
		public bool Removed;
	}

	private sealed class SnapshotChoice
	{
		public string Label;
		public string FilePath;

		public override string ToString()
		{
			return Label;
		}
	}

	private sealed class DriveDashboardPanel : Panel
	{
		private List<DriveMetric> metrics = new List<DriveMetric>();
		private int lowThreshold = Policy.LowPercent;
		private bool darkMode;

		public DriveDashboardPanel()
		{
			SetStyle(
				ControlStyles.AllPaintingInWmPaint |
				ControlStyles.OptimizedDoubleBuffer |
				ControlStyles.ResizeRedraw |
				ControlStyles.UserPaint,
				true);
			DoubleBuffered = true;
			Height = 82;
		}

		public void UpdateState(List<DriveMetric> items, int lowPercent, bool dark)
		{
			metrics = items ?? new List<DriveMetric>();
			lowThreshold = lowPercent;
			darkMode = dark;
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			Graphics g = e.Graphics;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

			Color bg = darkMode ? Color.FromArgb(20, 24, 30) : Color.FromArgb(245, 248, 250);
			Color cardBg = darkMode ? Color.FromArgb(30, 35, 44) : Color.White;
			Color cardBorder = darkMode ? Color.FromArgb(52, 60, 72) : Color.FromArgb(218, 226, 232);
			Color textMain = darkMode ? Color.FromArgb(234, 238, 244) : Color.FromArgb(24, 32, 40);
			Color textMuted = darkMode ? Color.FromArgb(164, 174, 188) : Color.FromArgb(90, 102, 114);
			Color trackBg = darkMode ? Color.FromArgb(46, 53, 64) : Color.FromArgb(228, 234, 239);

			using (var bgBrush = new SolidBrush(bg))
				g.FillRectangle(bgBrush, ClientRectangle);

			using (var sepPen = new Pen(cardBorder, 1F))
				g.DrawLine(sepPen, 0, Height - 1, Width, Height - 1);

			if (metrics.Count == 0)
			{
				using (var mutedBrush = new SolidBrush(textMuted))
				using (var titleFont = new Font("Segoe UI", 10F, FontStyle.Regular))
					g.DrawString("No ready local fixed drives detected.", titleFont, mutedBrush, 18, (Height - 20) / 2F);
				return;
			}

			int outerPad = 14;
			int gap = 12;
			int count = metrics.Count;
			int availW = Math.Max(200, Width - outerPad * 2 - gap * (count - 1));
			int cardW = Math.Max(180, Math.Min(360, availW / count));
			int cardH = Height - 20;
			int y = 10;

			using (var driveFont = new Font("Segoe UI", 11F, FontStyle.Bold))
			using (var pctFont = new Font("Segoe UI", 10.5F, FontStyle.Bold))
			using (var metaFont = new Font("Segoe UI", 8.5F, FontStyle.Regular))
			using (var cardBrush = new SolidBrush(cardBg))
			using (var cardPen = new Pen(cardBorder, 1F))
			using (var mainBrush = new SolidBrush(textMain))
			using (var mutedBrush = new SolidBrush(textMuted))
			using (var trackBrush = new SolidBrush(trackBg))
			using (var rightFmt = new StringFormat { Alignment = StringAlignment.Far })
			{
				for (int i = 0; i < count; i++)
				{
					int x = outerPad + i * (cardW + gap);
					if (x + 120 > Width)
						break;
					int actualW = Math.Min(cardW, Width - outerPad - x);
					Rectangle card = new Rectangle(x, y, actualW, cardH);

					g.FillRectangle(cardBrush, card);
					g.DrawRectangle(cardPen, card);

					DriveMetric m = metrics[i];
					if (!m.Ready || m.TotalBytes <= 0)
					{
						g.DrawString(m.Root, driveFont, mainBrush, x + 12, y + 10);
						g.DrawString("Drive unavailable", metaFont, mutedBrush, x + 12, y + 36);
						continue;
					}

					double freeGiB = m.FreeBytes / GiB;
					double totalGiB = m.TotalBytes / GiB;
					double usedGiB = Math.Max(0.0, totalGiB - freeGiB);
					double usedFrac = Math.Max(0.0, Math.Min(1.0, usedGiB / totalGiB));

					Color barColor;
					if (m.FreePercent < lowThreshold)
						barColor = Color.FromArgb(217, 79, 68);      // Coral (low)
					else if (m.FreePercent < lowThreshold + 5)
						barColor = Color.FromArgb(217, 148, 42);     // Amber (warning)
					else
						barColor = darkMode ? Color.FromArgb(45, 190, 186) : Color.FromArgb(15, 128, 134); // Teal (healthy)

					g.DrawString(m.Root, driveFont, mainBrush, x + 12, y + 8);
					string pctText = string.Format(CultureInfo.CurrentCulture, "{0:0.0}% free", m.FreePercent);
					using (var pctBrush = new SolidBrush(barColor))
						g.DrawString(pctText, pctFont, pctBrush, new RectangleF(x + 60, y + 9, actualW - 72, 20), rightFmt);

					Rectangle barTrack = new Rectangle(x + 12, y + 34, Math.Max(40, actualW - 24), 8);
					g.FillRectangle(trackBrush, barTrack);
					int fillW = (int)Math.Round(barTrack.Width * usedFrac);
					if (fillW > 0)
					{
						using (var fillBrush = new SolidBrush(barColor))
							g.FillRectangle(fillBrush, barTrack.X, barTrack.Y, fillW, barTrack.Height);
					}

					string meta = string.Format(
						CultureInfo.CurrentCulture,
						"{0:0.0} GiB used / {1:0.0} GiB total  ·  {2:0.0} GiB free",
						usedGiB,
						totalGiB,
						freeGiB);
					g.DrawString(meta, metaFont, mutedBrush, new RectangleF(x + 12, y + 45, Math.Max(40, actualW - 24), 16));
				}
			}
		}
	}

	private sealed class RowComparer : IComparer
	{
		private readonly int column;
		private readonly bool descending;

		public RowComparer(int column, bool descending)
		{
			this.column = column;
			this.descending = descending;
		}

		public int Compare(object x, object y)
		{
			ListViewItem lx = x as ListViewItem;
			ListViewItem ly = y as ListViewItem;
			Row a = lx != null ? lx.Tag as Row : null;
			Row b = ly != null ? ly.Tag as Row : null;
			if (a == null || b == null)
				return 0;

			int result;
			switch (column)
			{
				case 0:
					result = string.Compare(a.Kind, b.Kind, StringComparison.OrdinalIgnoreCase);
					break;
				case 1:
					result = a.Size.CompareTo(b.Size);
					break;
				case 2:
					result = a.Delta.CompareTo(b.Delta);
					break;
				case 3:
					result = a.Modified.CompareTo(b.Modified);
					break;
				default:
					result = string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
					break;
			}

			return descending ? -result : result;
		}
	}

	private static void Measure()
	{
		lowSpace = false;
		driveMetrics = new List<DriveMetric>();
		var lines = new List<string>();
		foreach (string root in Policy.MonitoredDrives())
		{
			DriveInfo d;
			try
			{
				d = new DriveInfo(root);
				if (!d.IsReady || d.TotalSize <= 0)
				{
					lowSpace = true;
					driveMetrics.Add(new DriveMetric { Root = root, Ready = false });
					lines.Add(root + " unavailable");
					continue;
				}
				long freeBytes = d.AvailableFreeSpace;
				long totalBytes = d.TotalSize;
				double freeGiB = freeBytes / GiB;
				double pct = 100.0 * freeBytes / totalBytes;
				bool isLow = pct < appSettings.LowSpacePercent;
				lowSpace |= isLow;
				driveMetrics.Add(new DriveMetric
				{
					Root = root,
					Ready = true,
					FreeBytes = freeBytes,
					TotalBytes = totalBytes,
					FreePercent = pct
				});
				lines.Add(string.Format(
					CultureInfo.CurrentCulture,
					"{0}   {1:F1} GiB free   ({2:F1}%){3}",
					root,
					freeGiB,
					pct,
					isLow ? " LOW" : string.Empty));
			}
			catch (IOException)
			{
				lowSpace = true;
				driveMetrics.Add(new DriveMetric { Root = root, Ready = false });
				lines.Add(root + " unavailable");
			}
			catch (UnauthorizedAccessException)
			{
				lowSpace = true;
				driveMetrics.Add(new DriveMetric { Root = root, Ready = false });
				lines.Add(root + " unavailable");
			}
		}
		summary = string.Join("         ", lines.ToArray());
	}

	private static void RecordLegacy()
	{
		try
		{
			var log = File.Exists(statusPath) ? File.ReadAllLines(statusPath).ToList() : new List<string>();
			log.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "   " + summary);
			File.WriteAllLines(statusPath, log.Skip(Math.Max(0, log.Count - 90)).ToArray());
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	private static void MigrateLegacyStatusIfNeeded()
	{
		try
		{
			if (!File.Exists(History.FreeLogPath) && File.Exists(statusPath))
			{
				List<History.FreeSample> migrated = History.ParseLegacyStatusLog(statusPath);
				if (migrated.Count > 0)
					History.AppendFreeSamples(migrated, appSettings.FreeSpaceLogDays);
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	[STAThread]
	private static void Main(string[] args)
	{
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(false);
		try
		{
			Directory.CreateDirectory(home);
			appSettings = Settings.Load();
			MigrateLegacyStatusIfNeeded();
			Measure();

			if (args.Contains("/check"))
			{
				RecordLegacy();
				History.RecordCurrentFreeSpace(appSettings.FreeSpaceLogDays);

				bool due = !File.Exists(Scan.file) ||
						   File.GetLastWriteTime(Scan.file).Date <= DateTime.Today.AddDays(-appSettings.ScanIntervalDays);
				if (due)
				{
					RefreshDisk(default(CancellationToken), null, appSettings.ExcludedPaths);
					History.ArchiveSnapshot(Scan.file, appSettings.SnapshotRetention);
				}

				bool suddenDrop = false;
				string dropDetail = string.Empty;
				List<History.FreeSample> allSamples = History.LoadFreeSamples();
				foreach (DriveMetric m in driveMetrics)
				{
					if (!m.Ready)
						continue;
					History.TrendResult tr = History.AnalyzeTrend(m.Root, allSamples, appSettings.SuddenDropGiB);
					if (tr.SuddenDropDetected)
					{
						suddenDrop = true;
						dropDetail = string.Format(
							CultureInfo.CurrentCulture,
							"{0} dropped {1:0.0} GiB since previous check.",
							m.Root,
							tr.RecentDropGiB);
						break;
					}
				}

				bool cooldownElapsed = !File.Exists(noticePath) ||
									   File.GetLastWriteTime(noticePath).Date <= DateTime.Today.AddDays(-appSettings.NotificationCooldownDays);
				bool quietNow = appSettings.IsQuietHour(DateTime.Now);
				bool shouldNotify = !quietNow && (due || ((lowSpace || suddenDrop) && cooldownElapsed));

				if (shouldNotify)
				{
					File.WriteAllText(noticePath, summary);
					string reason = due
						? "Scheduled report ready."
						: suddenDrop
							? "Sudden free-space drop detected. " + dropDetail
							: "Low free space.";
					if (MessageBox.Show(
						summary + "\n\n" + reason + " Open Storage Watch?",
						"Storage Watch",
						MessageBoxButtons.YesNo,
						MessageBoxIcon.Information,
						MessageBoxDefaultButton.Button2) != DialogResult.Yes)
					{
						return;
					}
				}
				else
				{
					return;
				}
			}

			using (var f = new Watch())
			{
				Application.Run(f);
			}
		}
		catch (Exception ex)
		{
			Environment.ExitCode = 1;
			MessageBox.Show(ex.Message, "Storage Watch", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}

	private static void RefreshDisk(
		CancellationToken token,
		Action<long> progress,
		IEnumerable<string> excludedPaths)
	{
		using (var guard = new Mutex(false, @"Local\StorageWatchReport"))
		{
			try
			{
				if (!guard.WaitOne(0))
					throw new Exception("Scan already running.");
			}
			catch (AbandonedMutexException)
			{
			}
			try
			{
				Scan.Run(token, progress, excludedPaths);
			}
			finally
			{
				guard.ReleaseMutex();
			}
		}
	}

	private CancellationTokenSource running;
	private readonly List<Row> rows = new List<Row>();
	private string lastScanFooter = "Click Scan fixed drives to create your first report.";
	private int sortColumn = 1;
	private bool sortDescending = true;

	private DriveDashboardPanel dashboard;
	private TabControl tabs;
	private TabPage tabOverview;
	private TabPage tabTrends;

	// Overview controls
	private ComboBox filter;
	private ComboBox snapshotBox;
	private TextBox search;
	private ListView table;
	private Button scanBtn;
	private Button analyzeBtn;
	private Button inspectBtn;
	private Button browseBtn;
	private Button copyPathBtn;
	private Button cleanBtn;
	private Button settingsBtn;

	// Detail & Safety Strip controls
	private Panel detailPanel;
	private Label detailBadge;
	private Label detailEcosystem;
	private Label detailWhy;
	private Label detailImpact;
	private Label detailCommand;

	// Trends controls
	private ComboBox trendDriveBox;
	private TrendChart trendChart;
	private Panel forecastPanel;
	private Label forecastBadge;
	private Label forecastStats;
	private Label forecastNote;
	private Label forecastWarning;
	private Button openLogBtn;
	private Button refreshTrendsBtn;

	// Footer & Tray
	private Label foot;
	private NotifyIcon trayIcon;
	private ContextMenuStrip trayMenu;

	private Row SelectedRow
	{
		get { return table.SelectedItems.Count == 1 ? table.SelectedItems[0].Tag as Row : null; }
	}

	private static bool IsEligible(Row r)
	{
		try
		{
			return r != null && !r.Removed && File.Exists(Policy.Roots) &&
				   Policy.Eligible(r.Path, r.Kind, File.ReadAllLines(Policy.Roots));
		}
		catch (IOException)
		{
			return false;
		}
		catch (UnauthorizedAccessException)
		{
			return false;
		}
	}

	private void Inspect(string path)
	{
		using (var window = new Inspector(path, appSettings))
			window.ShowDialog(this);
	}

	private static Dictionary<string, Row> ParseScanFile(string path)
	{
		var map = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
		if (string.IsNullOrEmpty(path) || !File.Exists(path))
			return map;

		foreach (string line in File.ReadLines(path))
		{
			string[] p = line.Split('\t');
			if (p.Length != 4)
				continue;
			if (p[0] == "Skipped" || p[0] == "Drive")
				continue;

			long bytes;
			long modified;
			if (!long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out bytes))
				continue;
			if (!long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out modified) || modified > DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc).ToFileTimeUtc())
				modified = 0;

			map[p[3]] = new Row
			{
				Kind = p[0],
				Size = bytes,
				Modified = modified,
				Path = p[3]
			};
		}
		return map;
	}

	private void LoadSnapshotChoices()
	{
		string previousSelectedPath = null;
		SnapshotChoice existing = snapshotBox.SelectedItem as SnapshotChoice;
		if (existing != null)
			previousSelectedPath = existing.FilePath;

		snapshotBox.BeginUpdate();
		snapshotBox.Items.Clear();

		if (File.Exists(previousPath))
		{
			snapshotBox.Items.Add(new SnapshotChoice
			{
				Label = "Previous scan (previous.tsv)",
				FilePath = previousPath
			});
		}

		List<History.SnapshotInfo> snapshots = History.ListSnapshots();
		for (int i = 0; i < snapshots.Count; i++)
		{
			History.SnapshotInfo info = snapshots[i];
			snapshotBox.Items.Add(new SnapshotChoice
			{
				Label = string.Format(
					CultureInfo.CurrentCulture,
					"Snapshot {0:yyyy-MM-dd HH:mm}",
					info.Timestamp),
				FilePath = info.Path
			});
		}

		if (snapshotBox.Items.Count == 0)
		{
			snapshotBox.Items.Add(new SnapshotChoice
			{
				Label = "No baseline snapshot yet",
				FilePath = null
			});
		}

		int restoreIndex = 0;
		if (!string.IsNullOrEmpty(previousSelectedPath))
		{
			for (int i = 0; i < snapshotBox.Items.Count; i++)
			{
				SnapshotChoice c = snapshotBox.Items[i] as SnapshotChoice;
				if (c != null && string.Equals(c.FilePath, previousSelectedPath, StringComparison.OrdinalIgnoreCase))
				{
					restoreIndex = i;
					break;
				}
			}
		}

		snapshotBox.SelectedIndex = restoreIndex;
		snapshotBox.EndUpdate();
	}

	private void LoadReport()
	{
		Measure();
		dashboard.UpdateState(driveMetrics, appSettings.LowSpacePercent, appSettings.DarkMode);

		rows.Clear();
		if (!File.Exists(Scan.file))
		{
			lastScanFooter = "Click Scan fixed drives to create your first report.";
			foot.Text = lastScanFooter;
			ShowRows();
			UpdateDetailStrip();
			return;
		}

		SnapshotChoice baselineChoice = snapshotBox.SelectedItem as SnapshotChoice;
		string baselinePath = baselineChoice != null ? baselineChoice.FilePath : null;
		Dictionary<string, Row> baseline = ParseScanFile(baselinePath);
		Dictionary<string, Row> current = ParseScanFile(Scan.file);

		string skippedCount = "0";
		foreach (string line in File.ReadLines(Scan.file))
		{
			string[] p = line.Split('\t');
			if (p.Length == 4 && p[0] == "Skipped")
			{
				skippedCount = p[1];
				break;
			}
		}

		foreach (KeyValuePair<string, Row> kvp in current)
		{
			Row cur = kvp.Value;
			Row oldRow;
			cur.Known = baseline.TryGetValue(cur.Path, out oldRow);
			cur.Delta = cur.Known ? (cur.Size - oldRow.Size) : 0;
			cur.Removed = false;
			rows.Add(cur);
		}

		foreach (KeyValuePair<string, Row> kvp in baseline)
		{
			if (!current.ContainsKey(kvp.Key))
			{
				Row oldRow = kvp.Value;
				rows.Add(new Row
				{
					Kind = oldRow.Kind,
					Path = oldRow.Path,
					Size = 0,
					Delta = -oldRow.Size,
					Modified = oldRow.Modified,
					Known = true,
					Removed = true
				});
			}
		}

		string compareNote = baseline.Count == 0
			? "Growth starts after a second scan."
			: "Comparing against " + (baselineChoice != null ? baselineChoice.Label : "baseline") + ".";
		lastScanFooter = string.Format(
			CultureInfo.CurrentCulture,
			"Scanned {0:g}   |   {1} links or inaccessible entries skipped. Sizes overlap. {2}",
			File.GetLastWriteTime(Scan.file),
			skippedCount,
			compareNote);
		foot.Text = lastScanFooter;
		ShowRows();
		UpdateDetailStrip();
	}

	private void ShowRows()
	{
		table.BeginUpdate();
		table.Items.Clear();

		int mode = filter.SelectedIndex;
		string q = search.Text.Trim();
		bool hasBaseline = false;
		SnapshotChoice bc = snapshotBox.SelectedItem as SnapshotChoice;
		if (bc != null && !string.IsNullOrEmpty(bc.FilePath) && File.Exists(bc.FilePath))
			hasBaseline = true;

		IEnumerable<Row> filtered = rows
			.Where(x => q.Length == 0 || x.Path.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
			.Where(x =>
				mode == 0 ? (!x.Removed && x.Path.LastIndexOf('\\') == 2) :
				mode == 1 ? (!x.Removed && (x.Kind == "Rust" || x.Kind == "Node" || x.Kind == "Next.js")) :
				mode == 2 ? (!x.Removed && x.Kind == "Review") :
				mode == 3 ? (!x.Removed && x.Known && x.Delta > 0) :
				mode == 4 ? (!x.Removed && !x.Known && hasBaseline) :
				mode == 5 ? x.Removed :
				!x.Removed);

		foreach (Row r in filtered)
		{
			string age = r.Modified > 0
				? DateTime.FromFileTimeUtc(r.Modified).ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
				: string.Empty;
			string changeText = !r.Known
				? (hasBaseline ? "New" : "-")
				: r.Removed
					? "-" + Analysis.Format(Math.Abs(r.Delta)) + " (removed)"
					: (r.Delta > 0 ? "+" : string.Empty) + Analysis.Format(r.Delta);
			string sizeText = r.Removed ? "0 B" : Analysis.Format(r.Size);

			ListViewItem item = new ListViewItem(new string[] { r.Kind, sizeText, changeText, age, r.Path });
			item.Tag = r;
			table.Items.Add(item);
		}

		table.ListViewItemSorter = new RowComparer(sortColumn, sortDescending);
		table.Sort();
		table.EndUpdate();
		UpdateSelectionButtons();
	}

	private void UpdateSelectionButtons()
	{
		Row r = SelectedRow;
		bool localOk = r != null && !r.Removed && Policy.Local(r.Path);
		inspectBtn.Enabled = localOk;
		browseBtn.Enabled = localOk && Directory.Exists(r.Path);
		copyPathBtn.Enabled = r != null;
		cleanBtn.Enabled = IsEligible(r);
	}

	private void UpdateDetailStrip()
	{
		Row r = SelectedRow;
		if (r == null)
		{
			detailBadge.Text = "No folder selected";
			detailBadge.ForeColor = appSettings.DarkMode ? Color.FromArgb(168, 178, 192) : Color.FromArgb(95, 106, 118);
			detailEcosystem.Text = "Select a folder row above to inspect its ecosystem, safety classification, and cleanup guidance.";
			detailWhy.Text = string.Empty;
			detailImpact.Text = string.Empty;
			detailCommand.Text = string.Empty;
			return;
		}

		string folderName = Path.GetFileName(r.Path.TrimEnd('\\'));
		string parentPath = Path.GetDirectoryName(r.Path.TrimEnd('\\'));
		ArtifactInfo info = DevIntel.Classify(r.Path, folderName, parentPath);

		string classText = DevIntel.FormatClass(info.Classification);
		detailBadge.Text = classText.ToUpperInvariant();
		detailBadge.ForeColor = ClassificationColor(info.Classification, appSettings.DarkMode);

		string netNote = info.RequiresInternetToRestore ? " · Requires internet to restore" : " · Local restore/rebuild";
		string sharedNote = info.SharedAcrossProjects ? " · Shared across projects" : string.Empty;
		detailEcosystem.Text = (string.IsNullOrEmpty(info.Ecosystem) ? r.Kind : info.Ecosystem) + netNote + sharedNote;

		detailWhy.Text = string.IsNullOrEmpty(info.WhyExists)
			? "Why: No specific developer artifact rule matched this path."
			: "Why: " + info.WhyExists;
		detailImpact.Text = string.IsNullOrEmpty(info.RemovalImpact)
			? "Impact: Review contents carefully before removing any files."
			: "Impact: " + info.RemovalImpact;
		detailCommand.Text = string.IsNullOrEmpty(info.OfficialCleanupCommand)
			? string.Empty
			: "Read-only hint: " + info.OfficialCleanupCommand;
	}

	private static Color ClassificationColor(ArtifactClass c, bool dark)
	{
		switch (c)
		{
			case ArtifactClass.Regenerable:
				return dark ? Color.FromArgb(62, 200, 170) : Color.FromArgb(14, 128, 104);
			case ArtifactClass.PossiblyRegenerable:
				return dark ? Color.FromArgb(234, 180, 74) : Color.FromArgb(172, 114, 12);
			case ArtifactClass.SharedCache:
				return dark ? Color.FromArgb(100, 176, 238) : Color.FromArgb(24, 100, 171);
			case ArtifactClass.ApplicationManaged:
			case ArtifactClass.ReviewRequired:
				return dark ? Color.FromArgb(236, 152, 92) : Color.FromArgb(182, 86, 20);
			case ArtifactClass.Protected:
				return dark ? Color.FromArgb(235, 106, 98) : Color.FromArgb(184, 48, 40);
			default:
				return dark ? Color.FromArgb(168, 178, 192) : Color.FromArgb(90, 102, 114);
		}
	}

	private void RecycleSelected()
	{
		Row r = SelectedRow;
		if (!IsEligible(r))
			return;

		string folderName = Path.GetFileName(r.Path.TrimEnd('\\'));
		string parentPath = Path.GetDirectoryName(r.Path.TrimEnd('\\'));
		ArtifactInfo info = DevIntel.Classify(r.Path, folderName, parentPath);

		string prompt =
			"Send this entire folder and its contents to the Recycle Bin?\n\n" +
			r.Path + "\n\n" +
			"Last scan size: " + Analysis.Format(r.Size) + " (current contents may differ)\n" +
			"Classification: " + DevIntel.FormatClass(info.Classification) +
			(info.RequiresInternetToRestore ? " (requires internet to restore)" : string.Empty) + "\n" +
			(string.IsNullOrEmpty(info.RemovalImpact) ? string.Empty : "Impact: " + info.RemovalImpact + "\n") +
			"\nRecovery: Close the project first. Items sent to the Recycle Bin can be restored until you empty the bin.\n" +
			"If Windows offers permanent deletion, choose Cancel to keep the files.";

		Policy.Request(
			() => IsEligible(r),
			() => MessageBox.Show(
				this,
				prompt,
				"Confirm Recycle Bin — one folder",
				MessageBoxButtons.YesNo,
				MessageBoxIcon.Warning,
				MessageBoxDefaultButton.Button2) == DialogResult.Yes,
			() => FileSystem.DeleteDirectory(
				r.Path,
				UIOption.AllDialogs,
				RecycleOption.SendToRecycleBin,
				UICancelOption.ThrowException));

		if (!Directory.Exists(r.Path))
		{
			rows.Remove(r);
			ShowRows();
			UpdateDetailStrip();
			foot.Text = "Rescan to update totals. Recycled files still use disk space until you empty the Recycle Bin.";
		}
	}

	private void PopulateTrendDrives()
	{
		string currentDrive = trendDriveBox.SelectedItem as string;
		trendDriveBox.BeginUpdate();
		trendDriveBox.Items.Clear();

		var drives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (DriveMetric m in driveMetrics)
			drives.Add(m.Root);
		List<History.FreeSample> samples = History.LoadFreeSamples();
		foreach (History.FreeSample s in samples)
		{
			if (!string.IsNullOrEmpty(s.Drive))
				drives.Add(s.Drive);
		}

		List<string> sorted = drives.ToList();
		sorted.Sort(StringComparer.OrdinalIgnoreCase);
		foreach (string d in sorted)
			trendDriveBox.Items.Add(d);

		if (trendDriveBox.Items.Count > 0)
		{
			int idx = 0;
			if (!string.IsNullOrEmpty(currentDrive))
			{
				int found = trendDriveBox.Items.IndexOf(currentDrive);
				if (found >= 0)
					idx = found;
			}
			trendDriveBox.SelectedIndex = idx;
		}
		trendDriveBox.EndUpdate();
		RefreshTrendView();
	}

	private void RefreshTrendView()
	{
		string drive = trendDriveBox.SelectedItem as string;
		if (string.IsNullOrEmpty(drive))
		{
			trendChart.DriveName = string.Empty;
			trendChart.SetSamples(null);
			forecastBadge.Text = "INSUFFICIENT DATA";
			forecastStats.Text = "No drive selected.";
			forecastNote.Text = string.Empty;
			forecastWarning.Visible = false;
			return;
		}

		List<History.FreeSample> all = History.LoadFreeSamples();
		List<History.FreeSample> filtered = all
			.Where(s => string.Equals(s.Drive, drive, StringComparison.OrdinalIgnoreCase))
			.ToList();

		trendChart.DriveName = drive;
		trendChart.DarkMode = appSettings.DarkMode;
		trendChart.SetSamples(filtered);

		History.TrendResult tr = History.AnalyzeTrend(drive, all, appSettings.SuddenDropGiB);
		string badge = string.IsNullOrEmpty(tr.Classification) ? "Insufficient data" : tr.Classification;
		forecastBadge.Text = badge.ToUpperInvariant();
		forecastBadge.ForeColor = tr.SufficientData
			? (appSettings.DarkMode ? Color.FromArgb(45, 190, 186) : Color.FromArgb(15, 128, 134))
			: (appSettings.DarkMode ? Color.FromArgb(174, 184, 198) : Color.FromArgb(90, 102, 114));

		string rateText;
		if (!tr.SufficientData)
		{
			rateText = string.Format(
				CultureInfo.CurrentCulture,
				"Observed samples: {0}   ·   Span: {1:0.0} days   ·   Slope: not calculated yet",
				tr.SampleCount,
				tr.SpanDays);
		}
		else
		{
			double absBytes = Math.Abs(tr.BytesPerDayChange);
			string sign = tr.BytesPerDayChange > 0 ? "+" : (tr.BytesPerDayChange < 0 ? "-" : string.Empty);
			string mag = absBytes >= GiB
				? string.Format(CultureInfo.CurrentCulture, "{0:0.00} GiB/day", absBytes / GiB)
				: string.Format(CultureInfo.CurrentCulture, "{0:0.0} MiB/day", absBytes / MiB);
			string daysFull = tr.EstimatedDaysToFull.HasValue
				? string.Format(CultureInfo.CurrentCulture, "   ·   Est. days to full: {0:0}", tr.EstimatedDaysToFull.Value)
				: string.Empty;
			rateText = string.Format(
				CultureInfo.CurrentCulture,
				"Samples: {0}   ·   Span: {1:0.0} days   ·   Slope: {2}{3}{4}",
				tr.SampleCount,
				tr.SpanDays,
				sign,
				mag,
				daysFull);
		}
		forecastStats.Text = rateText;
		forecastNote.Text = tr.ConfidenceNote ?? string.Empty;

		if (tr.SuddenDropDetected)
		{
			forecastWarning.Text = string.Format(
				CultureInfo.CurrentCulture,
				"Sudden drop detected: {0} lost {1:0.0} GiB free space compared with the previous reading (threshold: {2:0.0} GiB).",
				drive,
				tr.RecentDropGiB,
				appSettings.SuddenDropGiB);
			forecastWarning.Visible = true;
		}
		else
		{
			forecastWarning.Visible = false;
		}
	}

	private void OpenSettings()
	{
		using (var dlg = new SettingsDialog(appSettings))
		{
			if (dlg.ShowDialog(this) == DialogResult.OK)
			{
				ApplyTheme();
				ConfigureTrayIcon();
				dashboard.UpdateState(driveMetrics, appSettings.LowSpacePercent, appSettings.DarkMode);
				UpdateDetailStrip();
				RefreshTrendView();
			}
		}
	}

	private void ConfigureTrayIcon()
	{
		if (appSettings.EnableTrayIcon)
		{
			if (trayIcon == null)
			{
				trayMenu = new ContextMenuStrip();
				ToolStripMenuItem openItem = new ToolStripMenuItem("Open Storage Watch");
				openItem.Click += delegate
				{
					Show();
					if (WindowState == FormWindowState.Minimized)
						WindowState = FormWindowState.Normal;
					Activate();
				};

				ToolStripMenuItem checkItem = new ToolStripMenuItem("Run Check Now");
				checkItem.Click += delegate
				{
					History.RecordCurrentFreeSpace(appSettings.FreeSpaceLogDays);
					RecordLegacy();
					Measure();
					dashboard.UpdateState(driveMetrics, appSettings.LowSpacePercent, appSettings.DarkMode);
					PopulateTrendDrives();
					foot.Text = "Free-space check recorded at " + DateTime.Now.ToString("t", CultureInfo.CurrentCulture) + ".";
				};

				ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
				exitItem.Click += delegate
				{
					Close();
				};

				trayMenu.Items.Add(openItem);
				trayMenu.Items.Add(checkItem);
				trayMenu.Items.Add(new ToolStripSeparator());
				trayMenu.Items.Add(exitItem);

				trayIcon = new NotifyIcon();
				trayIcon.Text = "Storage Watch";
				trayIcon.Icon = SystemIcons.Application;
				trayIcon.ContextMenuStrip = trayMenu;
				trayIcon.DoubleClick += delegate
				{
					Show();
					if (WindowState == FormWindowState.Minimized)
						WindowState = FormWindowState.Normal;
					Activate();
				};
			}
			trayIcon.Visible = true;
		}
		else
		{
			DisposeTrayIcon();
		}
	}

	private void DisposeTrayIcon()
	{
		if (trayIcon != null)
		{
			trayIcon.Visible = false;
			trayIcon.Dispose();
			trayIcon = null;
		}
		if (trayMenu != null)
		{
			trayMenu.Dispose();
			trayMenu = null;
		}
	}

	private void ApplyTheme()
	{
		bool dark = appSettings.DarkMode;
		Color bg = dark ? Color.FromArgb(20, 24, 30) : Color.FromArgb(245, 248, 250);
		Color surface = dark ? Color.FromArgb(26, 30, 36) : Color.White;
		Color fg = dark ? Color.FromArgb(228, 233, 240) : Color.FromArgb(26, 34, 42);
		Color muted = dark ? Color.FromArgb(164, 174, 188) : Color.FromArgb(88, 100, 112);
		Color border = dark ? Color.FromArgb(56, 65, 78) : Color.FromArgb(204, 214, 222);

		BackColor = bg;
		ForeColor = fg;
		tabOverview.BackColor = bg;
		tabOverview.ForeColor = fg;
		tabTrends.BackColor = bg;
		tabTrends.ForeColor = fg;

		table.BackColor = surface;
		table.ForeColor = fg;

		search.BackColor = surface;
		search.ForeColor = fg;
		filter.BackColor = surface;
		filter.ForeColor = fg;
		snapshotBox.BackColor = surface;
		snapshotBox.ForeColor = fg;
		trendDriveBox.BackColor = surface;
		trendDriveBox.ForeColor = fg;

		detailPanel.BackColor = surface;
		detailEcosystem.ForeColor = fg;
		detailWhy.ForeColor = muted;
		detailImpact.ForeColor = muted;
		detailCommand.ForeColor = dark ? Color.FromArgb(116, 192, 252) : Color.FromArgb(18, 92, 160);

		forecastPanel.BackColor = surface;
		forecastStats.ForeColor = fg;
		forecastNote.ForeColor = muted;
		forecastWarning.ForeColor = dark ? Color.FromArgb(244, 130, 120) : Color.FromArgb(176, 42, 34);

		foot.BackColor = bg;
		foot.ForeColor = muted;

		Button[] buttons = new Button[]
		{
			scanBtn, analyzeBtn, inspectBtn, browseBtn, copyPathBtn, cleanBtn, settingsBtn,
			openLogBtn, refreshTrendsBtn
		};
		foreach (Button b in buttons)
		{
			b.FlatStyle = FlatStyle.Flat;
			b.FlatAppearance.BorderColor = border;
			b.BackColor = dark ? Color.FromArgb(36, 42, 52) : Color.White;
			b.ForeColor = fg;
		}

		dashboard.UpdateState(driveMetrics, appSettings.LowSpacePercent, dark);
		trendChart.DarkMode = dark;
	}

	private Watch()
	{
		Text = "Storage Watch — Local Disk Reports";
		Font = new Font("Segoe UI", 9.5F);
		ClientSize = new Size(1160, 720);
		MinimumSize = new Size(980, 580);
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.Dpi;

		// Header dashboard
		dashboard = new DriveDashboardPanel();
		dashboard.Dock = DockStyle.Top;

		// Footer status line
		foot = new Label();
		foot.Dock = DockStyle.Bottom;
		foot.Height = 30;
		foot.Padding = new Padding(14, 6, 14, 4);
		foot.AutoEllipsis = true;

		// Main TabControl
		tabs = new TabControl();
		tabs.Dock = DockStyle.Fill;
		tabs.Padding = new Point(14, 6);

		tabOverview = new TabPage("Storage Overview");
		tabOverview.Padding = new Padding(10);
		tabTrends = new TabPage("Trends & History");
		tabTrends.Padding = new Padding(10);

		BuildOverviewTab();
		BuildTrendsTab();

		tabs.TabPages.Add(tabOverview);
		tabs.TabPages.Add(tabTrends);

		Controls.Add(tabs);
		Controls.Add(foot);
		Controls.Add(dashboard);

		FormClosing += delegate(object sender, FormClosingEventArgs ev)
		{
			if (running != null)
			{
				ev.Cancel = true;
				running.Cancel();
				return;
			}
			DisposeTrayIcon();
		};

		ApplyTheme();
		ConfigureTrayIcon();
		LoadSnapshotChoices();
		LoadReport();
		PopulateTrendDrives();
	}

	private void BuildOverviewTab()
	{
		// Top toolbar container (2 clean rows)
		Panel topBar = new Panel();
		topBar.Dock = DockStyle.Top;
		topBar.Height = 82;
        topBar.Width = 900;

		filter = new ComboBox();
		filter.SetBounds(2, 6, 226, 28);
		filter.DropDownStyle = ComboBoxStyle.DropDownList;
		filter.Items.AddRange(new object[]
		{
			"Top-level folders",
			"Project dependencies & builds",
			"Docker & caches",
			"Largest increases",
			"Newly listed paths",
			"Removed since last scan",
			"All tracked folders"
		});
		filter.SelectedIndex = 0;
		filter.SelectedIndexChanged += delegate { ShowRows(); };

		snapshotBox = new ComboBox();
		snapshotBox.SetBounds(238, 6, 250, 28);
		snapshotBox.DropDownStyle = ComboBoxStyle.DropDownList;
		snapshotBox.SelectedIndexChanged += delegate { LoadReport(); };

		Label findLbl = new Label { Text = "Find:", AutoSize = true };
		findLbl.Location = new Point(502, 10);

		search = new TextBox();
		search.SetBounds(542, 6, 240, 27);
		search.Anchor = AnchorStyles.Top | AnchorStyles.Left;
		search.TextChanged += delegate { ShowRows(); };

		settingsBtn = new Button { Text = "Settings..." };
		settingsBtn.SetBounds(topBar.Width - 104, 4, 100, 30);
		settingsBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        topBar.Resize += delegate {
            settingsBtn.Left = topBar.ClientSize.Width - settingsBtn.Width - 4;
            search.Width = Math.Max(32, settingsBtn.Left - search.Left - 12);
        };
		settingsBtn.Click += delegate { OpenSettings(); };

		// Row 2: Actions
		scanBtn = new Button { Text = "Scan fixed drives" };
		scanBtn.SetBounds(2, 42, 150, 32);
		scanBtn.Click += async delegate
		{
			if (running != null)
			{
				running.Cancel();
				scanBtn.Enabled = false;
				return;
			}
			var source = running = new CancellationTokenSource();
			scanBtn.Text = "Cancel scan";
			SetOverviewInputsEnabled(false);
			IProgress<long> progress = new Progress<long>(n =>
			{
				if (running == source)
					foot.Text = string.Format(CultureInfo.CurrentCulture, "Scanning fixed drives   |   {0:N0} files", n);
			});
			foot.Text = "Scanning fixed drives. This can take several minutes...";
			try
			{
				List<string> excluded = new List<string>(appSettings.ExcludedPaths);
				await Task.Run(() => RefreshDisk(source.Token, progress.Report, excluded));
				History.ArchiveSnapshot(Scan.file, appSettings.SnapshotRetention);
				History.RecordCurrentFreeSpace(appSettings.FreeSpaceLogDays);
				RecordLegacy();
				LoadSnapshotChoices();
				LoadReport();
				PopulateTrendDrives();
			}
			catch (Exception ex)
			{
				foot.Text = ex is OperationCanceledException
					? "Scan canceled. Previous report retained."
					: ex.Message;
			}
			finally
			{
				running = null;
				source.Dispose();
				scanBtn.Text = "Scan fixed drives";
				scanBtn.Enabled = true;
				SetOverviewInputsEnabled(true);
				UpdateSelectionButtons();
			}
		};

		analyzeBtn = new Button { Text = "Analyze folder..." };
		analyzeBtn.SetBounds(160, 42, 134, 32);
		analyzeBtn.Click += delegate
		{
			using (var picker = new FolderBrowserDialog
			{
				Description = "Choose a local drive or folder to measure",
				ShowNewFolderButton = false
			})
			{
				if (picker.ShowDialog(this) == DialogResult.OK)
					Inspect(picker.SelectedPath);
			}
		};

		inspectBtn = new Button { Text = "Analyze selected", Enabled = false };
		inspectBtn.SetBounds(302, 42, 134, 32);
		inspectBtn.Click += delegate
		{
			Row r = SelectedRow;
			if (r != null && !r.Removed && Policy.Local(r.Path))
				Inspect(r.Path);
		};

		browseBtn = new Button { Text = "Open folder", Enabled = false };
		browseBtn.SetBounds(444, 42, 110, 32);
		browseBtn.Click += delegate
		{
			Row r = SelectedRow;
			if (r != null && !r.Removed && Policy.Local(r.Path) && Directory.Exists(r.Path))
			{
				Process.Start(
					Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
					"\"" + r.Path + "\"");
			}
		};

		copyPathBtn = new Button { Text = "Copy path", Enabled = false };
		copyPathBtn.SetBounds(562, 42, 98, 32);
		copyPathBtn.Click += delegate
		{
			Row r = SelectedRow;
			if (r != null && !string.IsNullOrEmpty(r.Path))
			{
				Clipboard.SetText(r.Path);
				foot.Text = "Copied path to clipboard: " + r.Path;
			}
		};

		cleanBtn = new Button { Text = "Recycle selected...", Enabled = false };
		cleanBtn.SetBounds(668, 42, 152, 32);
		cleanBtn.Click += delegate
		{
			try
			{
				RecycleSelected();
			}
			catch (OperationCanceledException)
			{
			}
			catch (Exception ex)
			{
				MessageBox.Show(this, ex.Message, "Storage Watch", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		};

		topBar.Controls.AddRange(new Control[]
		{
			filter, snapshotBox, findLbl, search, settingsBtn,
			scanBtn, analyzeBtn, inspectBtn, browseBtn, copyPathBtn, cleanBtn
		});

		// Detail & Safety Strip at bottom of Overview tab
		detailPanel = new Panel { Width = 1104 };
		detailPanel.Dock = DockStyle.Bottom;
		detailPanel.Height = 96;
		detailPanel.Padding = new Padding(12, 8, 12, 8);
		detailPanel.BorderStyle = BorderStyle.FixedSingle;

		detailBadge = new Label();
		detailBadge.AutoSize = true;
		detailBadge.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
		detailBadge.Location = new Point(12, 8);

		detailEcosystem = new Label();
		detailEcosystem.AutoSize = true;
		detailEcosystem.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
		detailEcosystem.Location = new Point(180, 8);

		detailWhy = new Label();
		detailWhy.SetBounds(12, 30, 1080, 20);
		detailWhy.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		detailWhy.AutoEllipsis = true;
		detailWhy.Font = new Font("Segoe UI", 8.75F);

		detailImpact = new Label();
		detailImpact.SetBounds(12, 50, 1080, 20);
		detailImpact.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		detailImpact.AutoEllipsis = true;
		detailImpact.Font = new Font("Segoe UI", 8.75F);

		detailCommand = new Label();
		detailCommand.SetBounds(12, 70, 1080, 20);
		detailCommand.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		detailCommand.AutoEllipsis = true;
		detailCommand.Font = new Font("Consolas", 8.5F);

		detailPanel.Controls.AddRange(new Control[]
		{
			detailBadge, detailEcosystem, detailWhy, detailImpact, detailCommand
		});

		// Sortable ListView
		table = new ListView();
		table.Dock = DockStyle.Fill;
		table.View = View.Details;
		table.FullRowSelect = true;
		table.HideSelection = false;
		table.MultiSelect = false;
		table.GridLines = true;
		table.Columns.Add("Type", 92);
		table.Columns.Add("Logical", 112);
		table.Columns.Add("Change", 148);
		table.Columns.Add("Latest write", 108);
		table.Columns.Add("Folder", 640);

		table.ColumnClick += delegate(object sender, ColumnClickEventArgs e)
		{
			if (sortColumn == e.Column)
				sortDescending = !sortDescending;
			else
			{
				sortColumn = e.Column;
				sortDescending = (e.Column == 1 || e.Column == 2 || e.Column == 3);
			}
			table.ListViewItemSorter = new RowComparer(sortColumn, sortDescending);
			table.Sort();
		};
		table.SelectedIndexChanged += delegate
		{
			UpdateSelectionButtons();
			UpdateDetailStrip();
		};
		table.ItemActivate += delegate
		{
			if (inspectBtn.Enabled)
				inspectBtn.PerformClick();
		};

		tabOverview.Controls.Add(table);
		tabOverview.Controls.Add(detailPanel);
		tabOverview.Controls.Add(topBar);
	}

	private void SetOverviewInputsEnabled(bool enabled)
	{
		table.Enabled = enabled;
		search.Enabled = enabled;
		filter.Enabled = enabled;
		snapshotBox.Enabled = enabled;
		analyzeBtn.Enabled = enabled;
		settingsBtn.Enabled = enabled;
		if (!enabled)
		{
			inspectBtn.Enabled = false;
			browseBtn.Enabled = false;
			copyPathBtn.Enabled = false;
			cleanBtn.Enabled = false;
		}
	}

	private void BuildTrendsTab()
	{
		Panel topBar = new Panel();
		topBar.Dock = DockStyle.Top;
		topBar.Height = 44;

		Label driveLbl = new Label { Text = "Drive:", AutoSize = true };
		driveLbl.Location = new Point(4, 12);

		trendDriveBox = new ComboBox();
		trendDriveBox.SetBounds(56, 8, 120, 28);
		trendDriveBox.DropDownStyle = ComboBoxStyle.DropDownList;
		trendDriveBox.SelectedIndexChanged += delegate { RefreshTrendView(); };

		refreshTrendsBtn = new Button { Text = "Refresh" };
		refreshTrendsBtn.SetBounds(188, 6, 92, 30);
		refreshTrendsBtn.Click += delegate { PopulateTrendDrives(); };

		openLogBtn = new Button { Text = "Open free space log" };
		openLogBtn.SetBounds(290, 6, 156, 30);
		openLogBtn.Click += delegate
		{
			string target = File.Exists(History.FreeLogPath) ? History.FreeLogPath : statusPath;
			if (File.Exists(target))
			{
				Process.Start(
					Path.Combine(Environment.SystemDirectory, "notepad.exe"),
					"\"" + target + "\"");
			}
			else
			{
				MessageBox.Show(
					this,
					"No free-space log file exists yet. Run a check or scan first.",
					"Storage Watch",
					MessageBoxButtons.OK,
					MessageBoxIcon.Information);
			}
		};

		topBar.Controls.AddRange(new Control[] { driveLbl, trendDriveBox, refreshTrendsBtn, openLogBtn });

		forecastPanel = new Panel { Width = 1104 };
		forecastPanel.Dock = DockStyle.Bottom;
		forecastPanel.Height = 104;
		forecastPanel.Padding = new Padding(14, 10, 14, 10);
		forecastPanel.BorderStyle = BorderStyle.FixedSingle;

		forecastBadge = new Label();
		forecastBadge.AutoSize = true;
		forecastBadge.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
		forecastBadge.Location = new Point(14, 10);

		forecastStats = new Label();
		forecastStats.SetBounds(14, 32, 1080, 22);
		forecastStats.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		forecastStats.AutoEllipsis = true;
		forecastStats.Font = new Font("Segoe UI", 9.5F);

		forecastNote = new Label();
		forecastNote.SetBounds(14, 54, 1080, 20);
		forecastNote.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		forecastNote.AutoEllipsis = true;
		forecastNote.Font = new Font("Segoe UI", 8.75F);

		forecastWarning = new Label();
		forecastWarning.SetBounds(14, 76, 1080, 20);
		forecastWarning.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		forecastWarning.AutoEllipsis = true;
		forecastWarning.Font = new Font("Segoe UI", 8.75F, FontStyle.Bold);
		forecastWarning.Visible = false;

		forecastPanel.Controls.AddRange(new Control[]
		{
			forecastBadge, forecastStats, forecastNote, forecastWarning
		});

		trendChart = new TrendChart();
		trendChart.Dock = DockStyle.Fill;

		tabTrends.Controls.Add(trendChart);
		tabTrends.Controls.Add(forecastPanel);
		tabTrends.Controls.Add(topBar);
	}
}
