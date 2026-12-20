using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Inspector : Form
{
	const int ModeFolders = 0;
	const int ModeTypes = 1;
	const int ModeLargest = 2;
	const int ModeRecent = 3;
	const int ModeDevArtifacts = 4;
	const int ModeDuplicates = 5;

	sealed class ArtifactRow
	{
		public Analysis.Bucket Bucket;
		public string DisplayName;
		public ArtifactInfo Info;
	}

	sealed class ThemeColors
	{
		public Color Background;
		public Color Surface;
		public Color SurfaceAlt;
		public Color Border;
		public Color Text;
		public Color TextMuted;
		public Color Accent;
		public Color BarTrack;
		public Color BarFill;
		public Color SelectionBg;
		public Color SelectionText;
		public Color ControlBg;
		public Color ButtonBg;
		public Color DetailBg;
	}

	readonly Settings settings;
	readonly bool darkMode;
	readonly ThemeColors theme;

	readonly Label title = new Label();
	readonly Label stats = new Label();
	readonly ComboBox mode = new ComboBox();
	readonly CheckBox fastScan = new CheckBox();
	readonly Button treemapToggle = new Button();
	readonly Label findLabel = new Label();
	readonly TextBox query = new TextBox();
	readonly Button back = new Button();
	readonly Button refresh = new Button();
	readonly Button copyPath = new Button();
	readonly Button open = new Button();
	readonly Button export = new Button();
	readonly Button stop = new Button();

	readonly SplitContainer split = new SplitContainer();
	readonly ListView grid = new ListView();
	readonly Treemap treemap = new Treemap();

	readonly Panel detailPanel = new Panel();
	readonly Button scanDuplicatesBtn = new Button();
	readonly Label detailLabel = new Label();
	readonly Label status = new Label();

	readonly Stack<string> trail = new Stack<string>();
	readonly ToolTip tips = new ToolTip();

	Font titleFont;
	Font statsFont;
	Font detailFont;
	Font statusFont;

	Analysis data;
	List<ArtifactRow> cachedArtifacts;
	DuplicateReport duplicateReport;
	string duplicateRoot;
	bool duplicatesScanning;

	CancellationTokenSource running;
	int sort = 2;
	bool desc = true;
	string root;
	bool showTreemap = true;
	bool syncingSelection;

	internal Inspector(string initial) : this(initial, null)
	{
	}

	internal Inspector(string initial, Settings currentSettings)
	{
		settings = currentSettings != null ? currentSettings : Settings.Load();
		darkMode = settings.DarkMode;
		theme = CreateTheme(darkMode);

		Text = "Storage Watch  /  Folder Analysis";
		Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
		ClientSize = new Size(1180, 720);
		MinimumSize = new Size(920, 560);
		StartPosition = FormStartPosition.CenterParent;
		BackColor = theme.Background;
		ForeColor = theme.Text;

		titleFont = new Font("Segoe UI", 11.5f, FontStyle.Bold);
		statsFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
		detailFont = new Font("Segoe UI", 9f, FontStyle.Regular);
		statusFont = new Font("Segoe UI", 8.75f, FontStyle.Regular);

		BuildLayout();
		ApplyTheme();
		WireEvents();

		fastScan.Checked = settings.FastScanDefault;
		root = initial;
		title.Text = initial;
		tips.SetToolTip(title, initial);
		UpdateTreemapVisibility();
		Busy(false);
	}

	static ThemeColors CreateTheme(bool dark)
	{
		if (dark)
		{
			return new ThemeColors
			{
				Background = Color.FromArgb(24, 28, 32),
				Surface = Color.FromArgb(30, 36, 41),
				SurfaceAlt = Color.FromArgb(35, 42, 48),
				Border = Color.FromArgb(54, 64, 72),
				Text = Color.FromArgb(228, 234, 238),
				TextMuted = Color.FromArgb(160, 174, 182),
				Accent = Color.FromArgb(72, 188, 192),
				BarTrack = Color.FromArgb(46, 56, 64),
				BarFill = Color.FromArgb(40, 152, 156),
				SelectionBg = Color.FromArgb(32, 92, 98),
				SelectionText = Color.FromArgb(245, 250, 250),
				ControlBg = Color.FromArgb(36, 43, 49),
				ButtonBg = Color.FromArgb(42, 50, 57),
				DetailBg = Color.FromArgb(28, 33, 38)
			};
		}

		return new ThemeColors
		{
			Background = Color.FromArgb(250, 252, 252),
			Surface = Color.White,
			SurfaceAlt = Color.FromArgb(242, 247, 248),
			Border = Color.FromArgb(212, 224, 228),
			Text = Color.FromArgb(24, 34, 38),
			TextMuted = Color.FromArgb(90, 108, 114),
			Accent = Color.FromArgb(16, 108, 114),
			BarTrack = Color.FromArgb(220, 232, 235),
			BarFill = Color.FromArgb(24, 134, 136),
			SelectionBg = Color.FromArgb(212, 235, 236),
			SelectionText = Color.FromArgb(16, 40, 44),
			ControlBg = Color.White,
			ButtonBg = Color.FromArgb(244, 248, 249),
			DetailBg = Color.FromArgb(244, 248, 249)
		};
	}

	void BuildLayout()
	{
		TableLayoutPanel layout = new TableLayoutPanel();
		layout.Dock = DockStyle.Fill;
		layout.ColumnCount = 1;
		layout.RowCount = 4;
		layout.Padding = new Padding(12, 10, 12, 10);
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

		// Header panel
		Panel headerPanel = new Panel();
		headerPanel.Dock = DockStyle.Fill;
		headerPanel.AutoSize = true;
		headerPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
		headerPanel.Padding = new Padding(2, 0, 2, 6);

		TableLayoutPanel headerTable = new TableLayoutPanel();
		headerTable.Dock = DockStyle.Top;
		headerTable.AutoSize = true;
		headerTable.ColumnCount = 1;
		headerTable.RowCount = 2;
		headerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		headerTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		headerTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

		title.AutoSize = false;
		title.Height = 26;
		title.Dock = DockStyle.Fill;
		title.AutoEllipsis = true;
		title.Font = titleFont;

		stats.AutoSize = true;
		stats.Dock = DockStyle.Fill;
		stats.Font = statsFont;
		stats.Margin = new Padding(0, 2, 0, 0);

		headerTable.Controls.Add(title, 0, 0);
		headerTable.Controls.Add(stats, 0, 1);
		headerPanel.Controls.Add(headerTable);

		// Toolbar
		FlowLayoutPanel toolbar = new FlowLayoutPanel();
		toolbar.Dock = DockStyle.Fill;
		toolbar.AutoSize = true;
		toolbar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
		toolbar.WrapContents = true;
		toolbar.FlowDirection = FlowDirection.LeftToRight;
		toolbar.Padding = new Padding(0, 2, 0, 6);

		ConfigureButton(back, "Back", 66);
		ConfigureButton(refresh, "Rescan", 74);

		mode.DropDownStyle = ComboBoxStyle.DropDownList;
		mode.Width = 178;
		mode.Margin = new Padding(4, 3, 6, 3);
		mode.Items.AddRange(new object[]
		{
			"Folder breakdown",
			"File types",
			"Largest files",
			"Recently modified",
			"Developer artifacts",
			"Duplicate files (opt-in)"
		});
		mode.SelectedIndex = ModeFolders;

		fastScan.Text = "Fast scan";
		fastScan.AutoSize = true;
		fastScan.Margin = new Padding(4, 6, 8, 3);
		tips.SetToolTip(fastScan, "Skip per-file allocation metadata (faster, logical sizes only).");

		ConfigureButton(treemapToggle, "Hide Treemap", 104);
		tips.SetToolTip(treemapToggle, "Show or hide the interactive treemap below the folder breakdown.");

		findLabel.Text = "Find";
		findLabel.AutoSize = true;
		findLabel.Margin = new Padding(6, 7, 2, 3);

		query.Width = 156;
		query.Margin = new Padding(2, 4, 8, 3);

		ConfigureButton(copyPath, "Copy path", 84);
		ConfigureButton(open, "Show in Explorer", 124);
		ConfigureButton(export, "Export CSV", 92);
		ConfigureButton(stop, "Cancel", 70);

		toolbar.Controls.Add(back);
		toolbar.Controls.Add(refresh);
		toolbar.Controls.Add(mode);
		toolbar.Controls.Add(fastScan);
		toolbar.Controls.Add(treemapToggle);
		toolbar.Controls.Add(findLabel);
		toolbar.Controls.Add(query);
		toolbar.Controls.Add(copyPath);
		toolbar.Controls.Add(open);
		toolbar.Controls.Add(export);
		toolbar.Controls.Add(stop);

		// Main split area (ListView top + Treemap bottom)
		split.Dock = DockStyle.Fill;
		split.Orientation = Orientation.Horizontal;
		split.SplitterWidth = 6;
		split.Panel1MinSize = 140;
		split.Panel2MinSize = 120;
		split.BorderStyle = BorderStyle.None;

		grid.Dock = DockStyle.Fill;
		grid.View = View.Details;
		grid.OwnerDraw = true;
		grid.MultiSelect = false;
		grid.FullRowSelect = true;
		grid.HideSelection = false;
		grid.ShowItemToolTips = true;
		grid.BorderStyle = BorderStyle.FixedSingle;
		grid.Columns.Add("Name", 340);
		grid.Columns.Add("Logical", 120);
		grid.Columns.Add("Allocated", 126);
		grid.Columns.Add("Disk share", 156);
		grid.Columns.Add("Paths", 90);
		grid.Columns.Add("Linked", 86);
		grid.Columns.Add("Unknown", 88);

		treemap.Dock = DockStyle.Fill;
		treemap.DarkMode = darkMode;

		split.Panel1.Controls.Add(grid);
		split.Panel2.Controls.Add(treemap);
		split.SplitterDistance = 320;

		// Footer: detail panel + status bar
		TableLayoutPanel footer = new TableLayoutPanel();
		footer.Dock = DockStyle.Fill;
		footer.AutoSize = true;
		footer.ColumnCount = 1;
		footer.RowCount = 2;
		footer.Margin = new Padding(0, 6, 0, 0);
		footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

		detailPanel.Dock = DockStyle.Fill;
		detailPanel.AutoSize = true;
		detailPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
		detailPanel.Padding = new Padding(8, 6, 8, 6);
		detailPanel.Margin = new Padding(0, 0, 0, 4);
		detailPanel.BorderStyle = BorderStyle.FixedSingle;
		detailPanel.Visible = false;

		TableLayoutPanel detailLayout = new TableLayoutPanel();
		detailLayout.Dock = DockStyle.Fill;
		detailLayout.AutoSize = true;
		detailLayout.ColumnCount = 2;
		detailLayout.RowCount = 1;
		detailLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		detailLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

		detailLabel.Dock = DockStyle.Fill;
		detailLabel.AutoSize = true;
		detailLabel.Font = detailFont;
		detailLabel.MaximumSize = new Size(1060, 0);
		detailLabel.Margin = new Padding(0, 2, 8, 2);

		scanDuplicatesBtn.Text = "Scan Duplicates...";
		scanDuplicatesBtn.AutoSize = true;
		scanDuplicatesBtn.Height = 28;
		scanDuplicatesBtn.Visible = false;
		scanDuplicatesBtn.Margin = new Padding(4, 2, 0, 2);

		detailLayout.Controls.Add(detailLabel, 0, 0);
		detailLayout.Controls.Add(scanDuplicatesBtn, 1, 0);
		detailPanel.Controls.Add(detailLayout);

		status.Dock = DockStyle.Fill;
		status.AutoSize = true;
		status.Font = statusFont;
		status.Padding = new Padding(2, 2, 2, 0);

		footer.Controls.Add(detailPanel, 0, 0);
		footer.Controls.Add(status, 0, 1);

		layout.Controls.Add(headerPanel, 0, 0);
		layout.Controls.Add(toolbar, 0, 1);
		layout.Controls.Add(split, 0, 2);
		layout.Controls.Add(footer, 0, 3);

		Controls.Add(layout);
	}

	static void ConfigureButton(Button btn, string text, int width)
	{
		btn.Text = text;
		btn.Width = width;
		btn.Height = 29;
		btn.Margin = new Padding(0, 2, 5, 2);
		btn.FlatStyle = FlatStyle.Flat;
	}

	void ApplyTheme()
	{
		BackColor = theme.Background;
		ForeColor = theme.Text;
		title.ForeColor = theme.Accent;
		stats.ForeColor = theme.Text;
		findLabel.ForeColor = theme.TextMuted;
		fastScan.ForeColor = theme.Text;
		status.ForeColor = theme.TextMuted;

		grid.BackColor = theme.Surface;
		grid.ForeColor = theme.Text;

		query.BackColor = theme.ControlBg;
		query.ForeColor = theme.Text;

		mode.BackColor = theme.ControlBg;
		mode.ForeColor = theme.Text;

		detailPanel.BackColor = theme.DetailBg;
		detailLabel.ForeColor = theme.Text;

		split.BackColor = theme.Background;
		treemap.DarkMode = darkMode;

		Button[] buttons = new Button[] { back, refresh, treemapToggle, copyPath, open, export, stop, scanDuplicatesBtn };
		for (int i = 0; i < buttons.Length; i++)
		{
			buttons[i].FlatStyle = FlatStyle.Flat;
			buttons[i].BackColor = theme.ButtonBg;
			buttons[i].ForeColor = theme.Text;
			buttons[i].FlatAppearance.BorderColor = theme.Border;
			buttons[i].FlatAppearance.BorderSize = 1;
		}
	}

	void WireEvents()
	{
		grid.DrawColumnHeader += OnDrawColumnHeader;
		grid.DrawSubItem += OnDrawSubItem;
		grid.ColumnClick += OnColumnClick;
		grid.SelectedIndexChanged += OnGridSelectionChanged;
		grid.ItemActivate += OnGridItemActivate;

		treemap.ItemSelected += OnTreemapItemSelected;
		treemap.ItemActivated += OnTreemapItemActivated;

		mode.SelectedIndexChanged += OnModeChanged;
		query.TextChanged += delegate { Render(); };
		treemapToggle.Click += OnToggleTreemap;

		copyPath.Click += delegate { CopySelectedPath(); };
		open.Click += delegate { Reveal(); };
		stop.Click += delegate { if (running != null) running.Cancel(); };
		refresh.Click += delegate { Start(root, 0); };
		back.Click += delegate { if (trail.Count > 0) Start(trail.Peek(), -1); };
		export.Click += delegate { Export(); };
		scanDuplicatesBtn.Click += delegate { StartDuplicateScanConfirmed(); };

		Resize += OnFormResize;
		FormClosing += OnFormClosing;
		Shown += delegate { Start(root, 0); };
	}

	void OnFormResize(object sender, EventArgs e)
	{
		detailLabel.MaximumSize = new Size(Math.Max(300, ClientSize.Width - 220), 0);
	}

	void OnFormClosing(object sender, FormClosingEventArgs e)
	{
		if (running != null)
		{
			running.Cancel();
			e.Cancel = true;
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			if (tips != null) tips.Dispose();
			if (titleFont != null) { titleFont.Dispose(); titleFont = null; }
			if (statsFont != null) { statsFont.Dispose(); statsFont = null; }
			if (detailFont != null) { detailFont.Dispose(); detailFont = null; }
			if (statusFont != null) { statusFont.Dispose(); statusFont = null; }
		}
		base.Dispose(disposing);
	}

	void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
	{
		using (SolidBrush bg = new SolidBrush(theme.SurfaceAlt))
		using (Pen border = new Pen(theme.Border, 1f))
		{
			e.Graphics.FillRectangle(bg, e.Bounds);
			e.Graphics.DrawLine(border, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
			e.Graphics.DrawLine(border, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
		}
		Rectangle textBounds = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 10), e.Bounds.Height);
		TextRenderer.DrawText(
			e.Graphics,
			e.Header.Text,
			grid.Font,
			textBounds,
			theme.Text,
			TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
	}

	void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
	{
		bool selected = e.Item.Selected;
		Color rowBg = selected ? theme.SelectionBg : e.Item.BackColor;
		Color rowFg = selected ? theme.SelectionText : e.Item.ForeColor;
		int currentMode = mode.SelectedIndex;

		bool drawShareBar = (currentMode == ModeFolders || currentMode == ModeTypes || currentMode == ModeLargest) && e.ColumnIndex == 3;
		if (!drawShareBar)
		{
			using (SolidBrush bg = new SolidBrush(rowBg))
			{
				e.Graphics.FillRectangle(bg, e.Bounds);
			}
			Rectangle textBounds = new Rectangle(e.Bounds.X + 5, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 8), e.Bounds.Height);
			TextRenderer.DrawText(
				e.Graphics,
				e.SubItem.Text,
				grid.Font,
				textBounds,
				rowFg,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			return;
		}

		using (SolidBrush bg = new SolidBrush(rowBg))
		{
			e.Graphics.FillRectangle(bg, e.Bounds);
		}

		Analysis.Bucket b = e.Item.Tag as Analysis.Bucket;
		double share = 0;
		if (data != null && b != null)
		{
			if (data.FastMode || data.Total.Allocated <= 0)
			{
				share = data.Total.Logical > 0 ? (double)b.Logical / data.Total.Logical : 0;
			}
			else
			{
				share = (double)b.Allocated / data.Total.Allocated;
			}
		}

		int barLeft = e.Bounds.X + 58;
		int barWidth = Math.Max(0, e.Bounds.Right - barLeft - 8);
		if (barWidth > 8)
		{
			Rectangle track = new Rectangle(barLeft, e.Bounds.Y + e.Bounds.Height / 2 - 3, barWidth, 6);
			using (SolidBrush trackBrush = new SolidBrush(theme.BarTrack))
			{
				e.Graphics.FillRectangle(trackBrush, track);
			}
			int fillWidth = (int)Math.Round(barWidth * Math.Max(0.0, Math.Min(1.0, share)));
			if (fillWidth > 0)
			{
				Rectangle fill = new Rectangle(track.X, track.Y, fillWidth, track.Height);
				using (SolidBrush fillBrush = new SolidBrush(theme.BarFill))
				{
					e.Graphics.FillRectangle(fillBrush, fill);
				}
			}
		}

		Rectangle pctBounds = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, 52, e.Bounds.Height);
		TextRenderer.DrawText(
			e.Graphics,
			e.SubItem.Text,
			grid.Font,
			pctBounds,
			rowFg,
			TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
	}

	void OnColumnClick(object sender, ColumnClickEventArgs e)
	{
		desc = sort == e.Column ? !desc : e.Column != 0;
		sort = e.Column;
		Render();
	}

	void OnModeChanged(object sender, EventArgs e)
	{
		int m = mode.SelectedIndex;
		if (m == ModeLargest)
		{
			sort = 1;
			desc = true;
		}
		else if (m == ModeRecent)
		{
			sort = 3;
			desc = true;
		}
		else if (m == ModeDevArtifacts)
		{
			sort = 5;
			desc = true;
		}
		else if (m == ModeDuplicates)
		{
			sort = 5;
			desc = true;
		}
		else
		{
			sort = 2;
			desc = true;
		}

		UpdateTreemapVisibility();
		Render();
	}

	void OnToggleTreemap(object sender, EventArgs e)
	{
		showTreemap = !showTreemap;
		UpdateTreemapVisibility();
		if (showTreemap && mode.SelectedIndex == ModeFolders)
		{
			UpdateTreemapData();
		}
	}

	void UpdateTreemapVisibility()
	{
		bool canShow = mode.SelectedIndex == ModeFolders;
		treemapToggle.Enabled = canShow;
		treemapToggle.Text = showTreemap ? "Hide Treemap" : "Show Treemap";
		bool collapsed = !(canShow && showTreemap);
		if (split.Panel2Collapsed != collapsed)
		{
			split.Panel2Collapsed = collapsed;
		}
	}

	void Busy(bool active)
	{
		stop.Enabled = active;
		back.Enabled = !active && trail.Count > 0;
		refresh.Enabled = !active;
		fastScan.Enabled = !active;
		mode.Enabled = !active && data != null;
		query.Enabled = !active && data != null;
		grid.Enabled = !active && data != null;
		export.Enabled = !active && data != null;
		scanDuplicatesBtn.Enabled = !active && !duplicatesScanning && !string.IsNullOrEmpty(root);
		UpdateTreemapVisibility();
		UpdateSelectionButtons();
	}

	void UpdateSelectionButtons()
	{
		bool hasSelection = running == null && SelectedPath() != null;
		open.Enabled = hasSelection;
		copyPath.Enabled = hasSelection;
	}

	async void Start(string path, int direction)
	{
		if (running != null)
		{
			return;
		}

		CancellationTokenSource source = new CancellationTokenSource();
		running = source;
		bool useFast = fastScan.Checked;
		int maxLargest = settings.MaxLargestFiles;

		Busy(true);
		status.Text = "Reading file metadata for " + path;

		IProgress<long> progress = new Progress<long>(delegate(long n)
		{
			if (source == running)
			{
				status.Text = string.Format("Measured {0:N0} files in {1}", n, path);
			}
		});

		try
		{
			Analysis result = await Task.Run(delegate
			{
				return Analysis.Run(path, source.Token, progress.Report, useFast, maxLargest);
			});

			if (direction == 1)
			{
				trail.Push(root);
			}
			else if (direction == -1 && trail.Count > 0)
			{
				trail.Pop();
			}

			root = path;
			data = result;
			cachedArtifacts = null;
			if (!string.Equals(duplicateRoot, path, StringComparison.OrdinalIgnoreCase))
			{
				duplicateReport = null;
				duplicateRoot = null;
			}

			title.Text = path;
			tips.SetToolTip(title, path);

			if (direction != 0)
			{
				query.Clear();
				mode.SelectedIndex = ModeFolders;
			}

			Render();
		}
		catch (OperationCanceledException)
		{
			status.Text = "Scan canceled. Previous view kept.";
		}
		catch (Exception ex)
		{
			status.Text = ex.Message;
		}
		finally
		{
			running = null;
			source.Dispose();
			Busy(false);
		}
	}

	async void StartDuplicateScanConfirmed()
	{
		if (running != null || string.IsNullOrEmpty(root))
		{
			return;
		}

		DialogResult confirm = MessageBox.Show(
			this,
			"Duplicate detection reads file contents on disk (SHA-256) for files >= 1 KiB that share the same size.\n\n" +
			"This operation is strictly read-only and never deletes files, but it may be I/O-intensive on large folders.\n\n" +
			"Scan folder:\n" + root,
			"Start Duplicate Scan",
			MessageBoxButtons.YesNo,
			MessageBoxIcon.Question,
			MessageBoxDefaultButton.Button2);

		if (confirm != DialogResult.Yes)
		{
			return;
		}

		CancellationTokenSource source = new CancellationTokenSource();
		running = source;
		duplicatesScanning = true;
		string scanRoot = root;

		Busy(true);
		status.Text = "Starting duplicate content scan in " + scanRoot + "...";

		IProgress<string> progress = new Progress<string>(delegate(string message)
		{
			if (source == running && !string.IsNullOrEmpty(message))
			{
				status.Text = message;
			}
		});

		try
		{
			DuplicateReport report = await Task.Run(delegate
			{
				return Duplicates.Find(scanRoot, 1024L, source.Token, progress.Report);
			});
			duplicateReport = report;
			duplicateRoot = scanRoot;
			Render();
		}
		catch (OperationCanceledException)
		{
			status.Text = "Duplicate scan canceled.";
		}
		catch (Exception ex)
		{
			status.Text = "Duplicate scan failed: " + ex.Message;
		}
		finally
		{
			duplicatesScanning = false;
			running = null;
			source.Dispose();
			Busy(false);
		}
	}

	string SelectedPath()
	{
		if (grid.SelectedItems.Count != 1)
		{
			return null;
		}

		int m = mode.SelectedIndex;
		object tag = grid.SelectedItems[0].Tag;

		if (m == ModeTypes)
		{
			return null;
		}

		if (m == ModeDevArtifacts)
		{
			ArtifactRow row = tag as ArtifactRow;
			return row != null && row.Bucket != null ? row.Bucket.Name : null;
		}

		if (m == ModeDuplicates)
		{
			DuplicateGroup group = tag as DuplicateGroup;
			if (group != null && group.Entries.Count > 0)
			{
				return group.Entries[0].Path;
			}
			return null;
		}

		Analysis.Bucket bucket = tag as Analysis.Bucket;
		if (bucket == null)
		{
			return null;
		}
		return bucket.Name == Analysis.Direct ? root : bucket.Name;
	}

	void CopySelectedPath()
	{
		string path = SelectedPath();
		if (string.IsNullOrEmpty(path))
		{
			return;
		}
		try
		{
			Clipboard.SetText(path);
			status.Text = "Copied path: " + path;
		}
		catch (Exception ex)
		{
			status.Text = "Unable to copy path: " + ex.Message;
		}
	}

	void Reveal()
	{
		string path = SelectedPath();
		if (string.IsNullOrEmpty(path))
		{
			return;
		}
		try
		{
			if (path.Contains("\"") || (!File.Exists(path) && !Directory.Exists(path)))
			{
				throw new IOException("Path unavailable.");
			}
			int m = mode.SelectedIndex;
			bool isFile = m == ModeLargest || m == ModeRecent || m == ModeDuplicates || File.Exists(path);
			string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
			Process.Start(explorer, (isFile ? "/select," : string.Empty) + "\"" + path + "\"");
		}
		catch (Exception ex)
		{
			status.Text = ex.Message;
		}
	}

	void OnGridSelectionChanged(object sender, EventArgs e)
	{
		UpdateSelectionButtons();
		UpdateDetailPanel();

		if (syncingSelection || mode.SelectedIndex != ModeFolders)
		{
			return;
		}

		if (grid.SelectedItems.Count == 1)
		{
			Analysis.Bucket b = grid.SelectedItems[0].Tag as Analysis.Bucket;
			syncingSelection = true;
			try
			{
				treemap.SelectPath(b != null ? b.Name : null);
			}
			finally
			{
				syncingSelection = false;
			}
		}
	}

	void OnGridItemActivate(object sender, EventArgs e)
	{
		string path = SelectedPath();
		if (path == null)
		{
			return;
		}

		int m = mode.SelectedIndex;
		if ((m == ModeFolders || m == ModeDevArtifacts) && path != root && Directory.Exists(path))
		{
			Start(path, 1);
		}
		else
		{
			Reveal();
		}
	}

	void OnTreemapItemSelected(object sender, TreemapItemEventArgs e)
	{
		if (syncingSelection || e == null || e.Bucket == null)
		{
			return;
		}

		syncingSelection = true;
		try
		{
			for (int i = 0; i < grid.Items.Count; i++)
			{
				Analysis.Bucket b = grid.Items[i].Tag as Analysis.Bucket;
				if (b != null && string.Equals(b.Name, e.Bucket.Name, StringComparison.OrdinalIgnoreCase))
				{
					grid.Items[i].Selected = true;
					grid.Items[i].Focused = true;
					grid.EnsureVisible(i);
					break;
				}
			}
		}
		finally
		{
			syncingSelection = false;
		}
	}

	void OnTreemapItemActivated(object sender, TreemapItemEventArgs e)
	{
		if (e == null || e.Bucket == null)
		{
			return;
		}
		string path = e.Bucket.Name == Analysis.Direct ? root : e.Bucket.Name;
		if (path != root && Directory.Exists(path))
		{
			Start(path, 1);
		}
	}

	List<ArtifactRow> EnsureArtifacts()
	{
		if (cachedArtifacts != null)
		{
			return cachedArtifacts;
		}

		List<ArtifactRow> list = new List<ArtifactRow>();
		if (data == null)
		{
			return list;
		}

		foreach (Analysis.Bucket b in data.Children.Values)
		{
			if (b.Name == Analysis.Direct)
			{
				continue;
			}
			string folderName = b.Name.Length > data.Root.Length + 1
				? b.Name.Substring(data.Root.Length + 1)
				: Path.GetFileName(b.Name);
			ArtifactInfo info = DevIntel.Classify(b.Name, folderName, data.Root);
			ArtifactRow row = new ArtifactRow();
			row.Bucket = b;
			row.DisplayName = folderName;
			row.Info = info;
			list.Add(row);
		}

		cachedArtifacts = list;
		return list;
	}

	IEnumerable<Analysis.Bucket> VisibleStandardRows()
	{
		IEnumerable<Analysis.Bucket> items;
		int m = mode.SelectedIndex;
		if (m == ModeFolders)
		{
			items = data.Children.Values;
		}
		else if (m == ModeTypes)
		{
			items = data.Types.Values;
		}
		else if (m == ModeRecent)
		{
			items = data.Recent;
		}
		else
		{
			items = data.Largest;
		}

		string filter = query.Text.Trim();
		if (filter.Length > 0)
		{
			items = items.Where(x => x.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		Func<Analysis.Bucket, object> key = delegate(Analysis.Bucket x)
		{
			switch (sort)
			{
				case 0: return x.Name;
				case 1: return x.Logical;
				case 3: return m == ModeRecent ? (object)x.LastWriteTicks : (object)(data.FastMode ? x.Logical : x.Allocated);
				case 4: return x.Files;
				case 5: return x.Shared;
				case 6: return x.Unknown;
				default: return x.Allocated;
			}
		};

		return desc ? items.OrderByDescending(key) : items.OrderBy(key);
	}

	IEnumerable<ArtifactRow> VisibleArtifactRows()
	{
		IEnumerable<ArtifactRow> items = EnsureArtifacts();
		string filter = query.Text.Trim();
		if (filter.Length > 0)
		{
			items = items.Where(x =>
				x.DisplayName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
				(x.Info.Ecosystem != null && x.Info.Ecosystem.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) ||
				DevIntel.FormatClass(x.Info.Classification).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
		}

		Func<ArtifactRow, object> key = delegate(ArtifactRow x)
		{
			switch (sort)
			{
				case 0: return x.DisplayName;
				case 1: return x.Info.Ecosystem ?? string.Empty;
				case 2: return DevIntel.FormatClass(x.Info.Classification);
				case 3: return x.Info.AutoCleanupEligible ? 1 : 0;
				case 4: return x.Bucket.Logical;
				case 6: return x.Bucket.Files;
				default: return x.Bucket.Allocated;
			}
		};

		return desc ? items.OrderByDescending(key) : items.OrderBy(key);
	}

	IEnumerable<DuplicateGroup> VisibleDuplicateRows()
	{
		if (duplicateReport == null)
		{
			return Enumerable.Empty<DuplicateGroup>();
		}

		IEnumerable<DuplicateGroup> items = duplicateReport.Groups;
		string filter = query.Text.Trim();
		if (filter.Length > 0)
		{
			items = items.Where(g =>
				(g.HashHex != null && g.HashHex.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0) ||
				g.Entries.Any(e => e.Path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0));
		}

		Func<DuplicateGroup, object> key = delegate(DuplicateGroup g)
		{
			switch (sort)
			{
				case 0: return g.Entries.Count > 0 ? g.Entries[0].Path : string.Empty;
				case 1: return g.HashHex ?? string.Empty;
				case 2: return g.DistinctCopyCount;
				case 3: return g.HardLinkPathCount;
				case 4: return g.FileSize;
				case 6: return g.Entries.Count;
				default: return g.ReclaimableEstimate;
			}
		};

		return desc ? items.OrderByDescending(key) : items.OrderBy(key);
	}

	void UpdateHeaderStats()
	{
		if (data == null)
		{
			stats.Text = string.Empty;
			return;
		}

		Analysis.Bucket t = data.Total;
		string allocatedPart = data.FastMode
			? "Fast mode — logical only"
			: Analysis.Format(t.Allocated) + " allocated" + (t.Unknown > 0 ? " (partial)" : string.Empty);

		StringBuilder sb = new StringBuilder();
		sb.AppendFormat("{0:N0} paths", t.Files);
		sb.Append("  |  ");
		sb.Append(Analysis.Format(t.Logical));
		sb.Append(" logical  |  ");
		sb.Append(allocatedPart);

		if (data.SharedAllocatedBytes > 0)
		{
			sb.AppendFormat("  |  {0} shared", Analysis.Format(data.SharedAllocatedBytes));
		}
		if (data.CloudSkipped > 0)
		{
			sb.AppendFormat("  |  {0:N0} cloud skipped", data.CloudSkipped);
		}
		if (data.Repeated > 0)
		{
			sb.AppendFormat("  |  {0:N0} repeat links excluded", data.Repeated);
		}

		stats.Text = sb.ToString();
	}

	void UpdateDetailPanel()
	{
		int m = mode.SelectedIndex;
		if (m == ModeDevArtifacts)
		{
			detailPanel.Visible = true;
			scanDuplicatesBtn.Visible = false;

			if (grid.SelectedItems.Count == 1)
			{
				ArtifactRow row = grid.SelectedItems[0].Tag as ArtifactRow;
				if (row != null && row.Info != null)
				{
					ArtifactInfo info = row.Info;
					StringBuilder sb = new StringBuilder();
					sb.Append(row.DisplayName);
					sb.Append("  —  ");
					sb.Append(info.Ecosystem ?? "Unknown");
					sb.Append(" / ");
					sb.Append(DevIntel.FormatClass(info.Classification));
					sb.Append(info.AutoCleanupEligible ? "  [Auto-cleanup eligible]" : "  [Manual review]");
					if (info.SharedAcrossProjects) sb.Append("  [Shared across projects]");
					if (info.RequiresInternetToRestore) sb.Append("  [Needs internet to restore]");
					sb.AppendLine();
					if (!string.IsNullOrEmpty(info.WhyExists))
					{
						sb.Append("Why it exists: ");
						sb.AppendLine(info.WhyExists);
					}
					if (!string.IsNullOrEmpty(info.RemovalImpact))
					{
						sb.Append("Removal impact: ");
						sb.AppendLine(info.RemovalImpact);
					}
					if (!string.IsNullOrEmpty(info.OfficialCleanupCommand))
					{
						sb.Append("Official guidance (read-only): ");
						sb.Append(info.OfficialCleanupCommand);
					}
					detailLabel.Text = sb.ToString();
					return;
				}
			}

			detailLabel.Text = "Select an immediate child folder to view developer artifact classification, removal impact, and official cleanup guidance (read-only).";
			return;
		}

		if (m == ModeDuplicates)
		{
			detailPanel.Visible = true;
			scanDuplicatesBtn.Visible = true;
			scanDuplicatesBtn.Enabled = running == null && !duplicatesScanning && !string.IsNullOrEmpty(root);

			if (duplicateReport == null)
			{
				scanDuplicatesBtn.Text = "Scan Duplicates...";
				detailLabel.Text = "Opt-in content scan: compares files >= 1 KiB using size, hard-link identity (FileIdInfo), and SHA-256. Strictly read-only — never deletes files.";
				return;
			}

			scanDuplicatesBtn.Text = "Rescan Duplicates...";
			if (grid.SelectedItems.Count == 1)
			{
				DuplicateGroup group = grid.SelectedItems[0].Tag as DuplicateGroup;
				if (group != null)
				{
					StringBuilder sb = new StringBuilder();
					sb.AppendFormat(
						"SHA-256: {0}  |  {1} distinct copies, {2} hard-link path(s), reclaimable est.: {3}",
						string.IsNullOrEmpty(group.HashHex) ? "(hard-link-only group)" : group.HashHex,
						group.DistinctCopyCount,
						group.HardLinkPathCount,
						Analysis.Format(group.ReclaimableEstimate));
					sb.AppendLine();
					int shown = Math.Min(group.Entries.Count, 8);
					for (int i = 0; i < shown; i++)
					{
						DuplicateEntry e = group.Entries[i];
						sb.Append("  • ");
						sb.Append(e.Path);
						if (e.IsHardLinkShared) sb.Append("  (hard link)");
						if (i < shown - 1) sb.AppendLine();
					}
					if (group.Entries.Count > shown)
					{
						sb.AppendLine();
						sb.AppendFormat("  ... and {0} more path(s).", group.Entries.Count - shown);
					}
					detailLabel.Text = sb.ToString();
					return;
				}
			}

			detailLabel.Text = string.Format(
				"Read-only duplicate report: {0:N0} files scanned, {1:N0} group(s), {2:N0} hard-link-only group(s), {3} reclaimable estimate. Select a group to inspect paths.",
				duplicateReport.FilesScanned,
				duplicateReport.Groups.Count,
				duplicateReport.HardLinkOnlyGroups,
				Analysis.Format(duplicateReport.TotalReclaimableEstimate));
			return;
		}

		detailPanel.Visible = false;
		scanDuplicatesBtn.Visible = false;
	}

	void UpdateTreemapData()
	{
		if (data == null || mode.SelectedIndex != ModeFolders)
		{
			treemap.ClearData();
			return;
		}

		List<Analysis.Bucket> visible = VisibleStandardRows().ToList();
		treemap.SetData(visible, data.Root);
	}

	void SetColumns(string[] headers, int[] widths)
	{
		for (int i = 0; i < grid.Columns.Count && i < headers.Length; i++)
		{
			grid.Columns[i].Text = headers[i] + (sort == i ? (desc ? " \u2193" : " \u2191") : string.Empty);
			if (widths != null && i < widths.Length && grid.Columns[i].Width != widths[i])
			{
				grid.Columns[i].Width = widths[i];
			}
		}
	}

	void Render()
	{
		if (data == null)
		{
			return;
		}

		UpdateHeaderStats();
		int m = mode.SelectedIndex;

		grid.BeginUpdate();
		grid.Items.Clear();

		if (m == ModeDevArtifacts)
		{
			SetColumns(
				new string[] { "Folder", "Ecosystem", "Classification", "Auto-cleanup", "Logical", "Allocated", "Paths" },
				new int[] { 250, 160, 150, 110, 115, 120, 90 });

			List<ArtifactRow> rows = VisibleArtifactRows().ToList();
			for (int i = 0; i < rows.Count; i++)
			{
				ArtifactRow r = rows[i];
				string autoLabel = r.Info.AutoCleanupEligible ? "Yes" : "No";
				ListViewItem item = new ListViewItem(new string[]
				{
					r.DisplayName,
					r.Info.Ecosystem ?? "Unknown",
					DevIntel.FormatClass(r.Info.Classification),
					autoLabel,
					Analysis.Format(r.Bucket.Logical),
					data.FastMode ? "—" : Analysis.Format(r.Bucket.Allocated) + (r.Bucket.Unknown > 0 ? " *" : string.Empty),
					r.Bucket.Files.ToString("N0")
				});
				item.Tag = r;
				item.ToolTipText = r.Bucket.Name + "\n" + (r.Info.WhyExists ?? string.Empty);
				item.BackColor = i % 2 == 1 ? theme.SurfaceAlt : theme.Surface;
				item.ForeColor = theme.Text;
				grid.Items.Add(item);
			}

			status.Text = string.Format(
				"{0:N0} folder(s) classified  |  Double-click a folder to open it  |  No files are ever deleted automatically.",
				rows.Count);
		}
		else if (m == ModeDuplicates)
		{
			SetColumns(
				new string[] { "Representative file", "SHA-256 prefix", "Copies", "Hard links", "File size", "Reclaimable", "Paths" },
				new int[] { 340, 130, 80, 90, 110, 120, 80 });

			List<DuplicateGroup> groups = VisibleDuplicateRows().ToList();
			for (int i = 0; i < groups.Count; i++)
			{
				DuplicateGroup g = groups[i];
				string rep = g.Entries.Count > 0 ? g.Entries[0].Path : "(none)";
				if (rep.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) && rep.Length > root.Length + 1)
				{
					rep = rep.Substring(root.Length + 1);
				}
				string prefix = string.IsNullOrEmpty(g.HashHex)
					? "(hard-link)"
					: (g.HashHex.Length > 12 ? g.HashHex.Substring(0, 12) : g.HashHex);

				ListViewItem item = new ListViewItem(new string[]
				{
					rep,
					prefix,
					g.DistinctCopyCount.ToString("N0"),
					g.HardLinkPathCount.ToString("N0"),
					Analysis.Format(g.FileSize),
					Analysis.Format(g.ReclaimableEstimate),
					g.Entries.Count.ToString("N0")
				});
				item.Tag = g;
				item.ToolTipText = rep + "\nSHA-256: " + (g.HashHex ?? "hard-link-only");
				item.BackColor = i % 2 == 1 ? theme.SurfaceAlt : theme.Surface;
				item.ForeColor = theme.Text;
				grid.Items.Add(item);
			}

			if (duplicateReport == null)
			{
				status.Text = "Duplicate scan not run yet. Click \"Scan Duplicates...\" to start an explicit read-only content scan.";
			}
			else
			{
				status.Text = string.Format(
					"{0:N0} duplicate group(s) shown  |  {1:N0} skipped  |  {2:N0} cloud skipped  |  Total reclaimable est.: {3}",
					groups.Count,
					duplicateReport.FilesSkipped,
					duplicateReport.CloudPlaceholdersSkipped,
					Analysis.Format(duplicateReport.TotalReclaimableEstimate));
			}
		}
		else
		{
			bool isRecent = m == ModeRecent;
			SetColumns(
				new string[] { "Name", "Logical", "Allocated", isRecent ? "Modified" : "Disk share", "Paths", "Linked", "Unknown" },
				new int[] { 340, 120, 126, 156, 90, 86, 88 });

			Analysis.Bucket t = data.Total;
			List<Analysis.Bucket> rows = VisibleStandardRows().ToList();
			for (int i = 0; i < rows.Count; i++)
			{
				Analysis.Bucket b = rows[i];
				double denom = (data.FastMode || t.Allocated <= 0) ? t.Logical : t.Allocated;
				double numer = (data.FastMode || t.Allocated <= 0) ? b.Logical : b.Allocated;
				double fraction = denom <= 0 ? 0 : numer / denom;

				string name;
				if (m == ModeLargest || m == ModeRecent)
				{
					int slash = b.Name.LastIndexOf('\\');
					name = slash >= 0 && slash < b.Name.Length - 1 ? b.Name.Substring(slash + 1) : b.Name;
				}
				else if (m == ModeFolders && b.Name != Analysis.Direct && b.Name.Length > data.Root.Length + 1)
				{
					name = b.Name.Substring(data.Root.Length + 1);
				}
				else
				{
					name = b.Name;
				}

				string col3 = isRecent
					? FormatTimestamp(b.LastWriteTicks)
					: fraction.ToString("P1");

				string allocText = data.FastMode
					? "—"
					: Analysis.Format(b.Allocated) + (b.Unknown > 0 ? " *" : string.Empty);

				ListViewItem item = new ListViewItem(new string[]
				{
					name,
					Analysis.Format(b.Logical),
					allocText,
					col3,
					b.Files.ToString("N0"),
					b.Shared.ToString("N0"),
					b.Unknown.ToString("N0")
				});
				item.Tag = b;
				item.ToolTipText = b.Name + "\nLogical bytes: " + b.Logical + "   Known allocated bytes: " + b.Allocated;
				item.BackColor = i % 2 == 1 ? theme.SurfaceAlt : theme.Surface;
				item.ForeColor = theme.Text;
				grid.Items.Add(item);
			}

			string shareNote = data.FastMode
				? "Fast mode — shares use logical size."
				: "Shares use known allocation. Shared bytes count at the first path seen.";

			status.Text = string.Format(
				"{0:N0} rows  |  {1:N0} skipped  |  {2:N0} unknown (*)  |  {3:N0} cloud skipped  |  {4}",
				rows.Count,
				data.Skipped,
				t.Unknown,
				data.CloudSkipped,
				shareNote);
		}

		grid.EndUpdate();

		if (m == ModeFolders && showTreemap)
		{
			UpdateTreemapData();
		}
		else
		{
			treemap.ClearData();
		}

		UpdateDetailPanel();
		UpdateSelectionButtons();
	}

	static string FormatTimestamp(long fileTimeOrTicks)
	{
		if (fileTimeOrTicks <= 0)
		{
			return "—";
		}
		try
		{
			DateTime dt = new DateTime(fileTimeOrTicks, DateTimeKind.Utc).ToLocalTime();
			return dt.ToString("yyyy-MM-dd HH:mm");
		}
		catch (ArgumentOutOfRangeException)
		{
			try
			{
				DateTime dt = DateTime.FromFileTimeUtc(fileTimeOrTicks).ToLocalTime();
				return dt.ToString("yyyy-MM-dd HH:mm");
			}
			catch (ArgumentOutOfRangeException)
			{
				return "—";
			}
		}
	}

	internal static string Quote(string value)
	{
		if (value == null)
		{
			return "\"\"";
		}
		if (value.TrimStart().Length > 0 && "=+-@".Contains(value.TrimStart()[0]))
		{
			value = "'" + value;
		}
		return "\"" + value.Replace("\"", "\"\"") + "\"";
	}

	void Export()
	{
		if (data == null)
		{
			return;
		}

		using (SaveFileDialog dialog = new SaveFileDialog
		{
			Filter = "CSV report (*.csv)|*.csv",
			FileName = "storage-analysis.csv",
			Title = "Save visible rows including private paths"
		})
		{
			if (dialog.ShowDialog(this) != DialogResult.OK)
			{
				return;
			}

			try
			{
				using (StreamWriter writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true)))
				{
					int m = mode.SelectedIndex;
					if (m == ModeDevArtifacts)
					{
						writer.WriteLine("Root,Path,Ecosystem,Classification,AutoCleanupEligible,LogicalBytes,KnownAllocatedBytes,Paths,OfficialCleanupCommand");
						foreach (ArtifactRow r in VisibleArtifactRows())
						{
							writer.WriteLine(
								"{0},{1},{2},{3},{4},{5},{6},{7},{8}",
								Quote(root),
								Quote(r.Bucket.Name),
								Quote(r.Info.Ecosystem ?? "Unknown"),
								Quote(DevIntel.FormatClass(r.Info.Classification)),
								r.Info.AutoCleanupEligible ? "true" : "false",
								r.Bucket.Logical,
								r.Bucket.Allocated,
								r.Bucket.Files,
								Quote(r.Info.OfficialCleanupCommand ?? string.Empty));
						}
					}
					else if (m == ModeDuplicates)
					{
						writer.WriteLine("Root,HashPrefix,HashFull,DistinctCopies,HardLinkPaths,FileSizeBytes,ReclaimableEstimateBytes,Paths");
						foreach (DuplicateGroup g in VisibleDuplicateRows())
						{
							string prefix = string.IsNullOrEmpty(g.HashHex)
								? "(hard-link)"
								: (g.HashHex.Length > 12 ? g.HashHex.Substring(0, 12) : g.HashHex);
							string joined = string.Join(" | ", g.Entries.Select(e => e.Path).ToArray());
							writer.WriteLine(
								"{0},{1},{2},{3},{4},{5},{6},{7}",
								Quote(root),
								Quote(prefix),
								Quote(g.HashHex ?? string.Empty),
								g.DistinctCopyCount,
								g.HardLinkPathCount,
								g.FileSize,
								g.ReclaimableEstimate,
								Quote(joined));
						}
					}
					else
					{
						writer.WriteLine("Root,Name,LogicalBytes,KnownAllocatedBytes,Paths,LinkedPaths,UnknownAllocations,SkippedEntries,CloudPlaceholders");
						foreach (Analysis.Bucket b in VisibleStandardRows())
						{
							writer.WriteLine(
								"{0},{1},{2},{3},{4},{5},{6},{7},{8}",
								Quote(root),
								Quote(b.Name),
								b.Logical,
								b.Allocated,
								b.Files,
								b.Shared,
								b.Unknown,
								data.Skipped,
								b.CloudPlaceholders);
						}
					}
				}
				status.Text = "Exported CSV to " + dialog.FileName;
			}
			catch (Exception ex)
			{
				status.Text = ex.Message;
			}
		}
	}
}
