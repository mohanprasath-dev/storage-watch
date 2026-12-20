using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed class SettingsDialog : Form
{
	private readonly Settings settings;

	private NumericUpDown numLowSpace;
	private NumericUpDown numScanInterval;
	private NumericUpDown numSnapshotRetention;
	private NumericUpDown numFreeSpaceDays;
	private NumericUpDown numCooldownDays;
	private NumericUpDown numSuddenDrop;
	private CheckBox chkQuietHours;
	private NumericUpDown numQuietStart;
	private NumericUpDown numQuietEnd;
	private NumericUpDown numMaxLargest;
	private CheckBox chkDarkMode;
	private CheckBox chkFastScan;
	private CheckBox chkTrayIcon;
	private TextBox txtExcluded;
	private Button btnSave;
	private Button btnCancel;

	internal SettingsDialog(Settings settings)
	{
		if (settings == null)
			throw new ArgumentNullException("settings");
		this.settings = settings;

		BuildUi();
		LoadValues();
		ApplyTheme(settings.DarkMode);
	}

	private void BuildUi()
	{
		Text = "Storage Watch — Settings";
		Font = new Font("Segoe UI", 9.5F);
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		ClientSize = new Size(520, 560);

		TableLayoutPanel layout = new TableLayoutPanel();
		layout.Dock = DockStyle.Fill;
		layout.Padding = new Padding(16, 14, 16, 12);
		layout.ColumnCount = 2;
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
		layout.AutoScroll = true;

		int row = 0;

		numLowSpace = AddNumberRow(layout, ref row, "Low-space alert threshold (%)", 1, 50, 0, 1);
		numScanInterval = AddNumberRow(layout, ref row, "Scheduled scan interval (days)", 1, 90, 0, 1);
		numSnapshotRetention = AddNumberRow(layout, ref row, "Snapshot retention count", 2, 100, 0, 1);
		numFreeSpaceDays = AddNumberRow(layout, ref row, "Free-space log retention (days)", 7, 1825, 0, 1);
		numCooldownDays = AddNumberRow(layout, ref row, "Notification cooldown (days)", 1, 90, 0, 1);
		numSuddenDrop = AddNumberRow(layout, ref row, "Sudden drop alert threshold (GiB)", 0.5M, 500M, 1, 0.5M);

		// Quiet hours row
		chkQuietHours = new CheckBox();
		chkQuietHours.Text = "Enable quiet hours (suppress alerts)";
		chkQuietHours.AutoSize = true;
		chkQuietHours.Margin = new Padding(3, 8, 3, 4);
		chkQuietHours.CheckedChanged += delegate
		{
			bool on = chkQuietHours.Checked;
			numQuietStart.Enabled = on;
			numQuietEnd.Enabled = on;
		};
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(chkQuietHours, 0, row);
		layout.SetColumnSpan(chkQuietHours, 2);
		row++;

		Label lblQuietRange = new Label();
		lblQuietRange.Text = "Quiet hours window (start – end, 0..23)";
		lblQuietRange.AutoSize = true;
		lblQuietRange.Anchor = AnchorStyles.Left;
		lblQuietRange.Margin = new Padding(22, 4, 6, 4);

		FlowLayoutPanel quietPanel = new FlowLayoutPanel();
		quietPanel.AutoSize = true;
		quietPanel.FlowDirection = FlowDirection.LeftToRight;
		quietPanel.WrapContents = false;
		quietPanel.Margin = new Padding(3, 2, 3, 2);

		numQuietStart = new NumericUpDown();
		numQuietStart.Minimum = 0;
		numQuietStart.Maximum = 23;
		numQuietStart.Width = 58;

		Label lblDash = new Label();
		lblDash.Text = "to";
		lblDash.AutoSize = true;
		lblDash.Margin = new Padding(6, 5, 6, 0);

		numQuietEnd = new NumericUpDown();
		numQuietEnd.Minimum = 0;
		numQuietEnd.Maximum = 23;
		numQuietEnd.Width = 58;

		quietPanel.Controls.Add(numQuietStart);
		quietPanel.Controls.Add(lblDash);
		quietPanel.Controls.Add(numQuietEnd);

		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(lblQuietRange, 0, row);
		layout.Controls.Add(quietPanel, 1, row);
		row++;

		numMaxLargest = AddNumberRow(layout, ref row, "Max largest files shown in Inspector", 25, 1000, 0, 25);

		// Checkboxes
		chkDarkMode = AddCheckRow(layout, ref row, "Dark mode interface");
		chkFastScan = AddCheckRow(layout, ref row, "Fast scan default (skip exact NTFS allocation checks)");
		chkTrayIcon = AddCheckRow(layout, ref row, "Enable system tray icon (opt-in)");

		// Excluded paths
		Label lblExcluded = new Label();
		lblExcluded.Text = "Excluded folder paths (one local folder path per line):";
		lblExcluded.AutoSize = true;
		lblExcluded.Margin = new Padding(3, 10, 3, 4);
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(lblExcluded, 0, row);
		layout.SetColumnSpan(lblExcluded, 2);
		row++;

		txtExcluded = new TextBox();
		txtExcluded.Multiline = true;
		txtExcluded.AcceptsReturn = true;
		txtExcluded.ScrollBars = ScrollBars.Vertical;
		txtExcluded.Height = 96;
		txtExcluded.Dock = DockStyle.Fill;
		txtExcluded.Margin = new Padding(3, 0, 3, 8);
		layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
		layout.Controls.Add(txtExcluded, 0, row);
		layout.SetColumnSpan(txtExcluded, 2);
		row++;

		// Buttons footer
		Panel footer = new Panel();
		footer.Dock = DockStyle.Bottom;
		footer.Height = 52;
        footer.Width = ClientSize.Width;
		footer.Padding = new Padding(16, 8, 16, 10);

		btnSave = new Button();
		btnSave.Text = "Save";
		btnSave.Width = 96;
		btnSave.Height = 32;
		btnSave.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
		btnSave.Location = new Point(ClientSize.Width - 216, 10);
		btnSave.Click += OnSaveClick;

		btnCancel = new Button();
		btnCancel.Text = "Cancel";
		btnCancel.Width = 96;
		btnCancel.Height = 32;
		btnCancel.DialogResult = DialogResult.Cancel;
		btnCancel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
		btnCancel.Location = new Point(ClientSize.Width - 112, 10);

		footer.Controls.Add(btnSave);
		footer.Controls.Add(btnCancel);

		AcceptButton = btnSave;
		CancelButton = btnCancel;

		Controls.Add(layout);
		Controls.Add(footer);
	}

	private static NumericUpDown AddNumberRow(
		TableLayoutPanel layout,
		ref int row,
		string labelText,
		decimal min,
		decimal max,
		int decimalPlaces,
		decimal increment)
	{
		Label lbl = new Label();
		lbl.Text = labelText;
		lbl.AutoSize = true;
		lbl.Anchor = AnchorStyles.Left;
		lbl.Margin = new Padding(3, 6, 6, 6);

		NumericUpDown num = new NumericUpDown();
		num.Minimum = min;
		num.Maximum = max;
		num.DecimalPlaces = decimalPlaces;
		num.Increment = increment;
		num.Width = 100;
		num.Anchor = AnchorStyles.Left;
		num.Margin = new Padding(3, 4, 3, 4);

		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(lbl, 0, row);
		layout.Controls.Add(num, 1, row);
		row++;
		return num;
	}

	private static CheckBox AddCheckRow(TableLayoutPanel layout, ref int row, string text)
	{
		CheckBox chk = new CheckBox();
		chk.Text = text;
		chk.AutoSize = true;
		chk.Margin = new Padding(3, 6, 3, 2);
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(chk, 0, row);
		layout.SetColumnSpan(chk, 2);
		row++;
		return chk;
	}

	private void LoadValues()
	{
		numLowSpace.Value = ClampDecimal(settings.LowSpacePercent, numLowSpace.Minimum, numLowSpace.Maximum);
		numScanInterval.Value = ClampDecimal(settings.ScanIntervalDays, numScanInterval.Minimum, numScanInterval.Maximum);
		numSnapshotRetention.Value = ClampDecimal(settings.SnapshotRetention, numSnapshotRetention.Minimum, numSnapshotRetention.Maximum);
		numFreeSpaceDays.Value = ClampDecimal(settings.FreeSpaceLogDays, numFreeSpaceDays.Minimum, numFreeSpaceDays.Maximum);
		numCooldownDays.Value = ClampDecimal(settings.NotificationCooldownDays, numCooldownDays.Minimum, numCooldownDays.Maximum);
		numSuddenDrop.Value = ClampDecimal((decimal)settings.SuddenDropGiB, numSuddenDrop.Minimum, numSuddenDrop.Maximum);
		chkQuietHours.Checked = settings.QuietHoursEnabled;
		numQuietStart.Value = ClampDecimal(settings.QuietHoursStart, numQuietStart.Minimum, numQuietStart.Maximum);
		numQuietEnd.Value = ClampDecimal(settings.QuietHoursEnd, numQuietEnd.Minimum, numQuietEnd.Maximum);
		numQuietStart.Enabled = settings.QuietHoursEnabled;
		numQuietEnd.Enabled = settings.QuietHoursEnabled;
		numMaxLargest.Value = ClampDecimal(settings.MaxLargestFiles, numMaxLargest.Minimum, numMaxLargest.Maximum);
		chkDarkMode.Checked = settings.DarkMode;
		chkFastScan.Checked = settings.FastScanDefault;
		chkTrayIcon.Checked = settings.EnableTrayIcon;
		txtExcluded.Text = string.Join(Environment.NewLine, settings.ExcludedPaths.ToArray());
	}

	private void OnSaveClick(object sender, EventArgs e)
	{
		List<string> excluded = new List<string>();
		string[] rawLines = txtExcluded.Text.Split(new string[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
		for (int i = 0; i < rawLines.Length; i++)
		{
			string line = rawLines[i].Trim();
			if (line.Length == 0)
				continue;

			if (line.IndexOf(';') >= 0 || line.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !Policy.Local(line))
			{
				MessageBox.Show(
					this,
					"Invalid excluded path:\n\n" + line + "\n\nEnter one accessible local fixed-drive folder path per line (for example: C:\\Users\\You\\Downloads).",
					"Invalid path",
					MessageBoxButtons.OK,
					MessageBoxIcon.Warning);
				txtExcluded.Focus();
				return;
			}

			excluded.Add(line);
		}

		settings.LowSpacePercent = (int)numLowSpace.Value;
		settings.ScanIntervalDays = (int)numScanInterval.Value;
		settings.SnapshotRetention = (int)numSnapshotRetention.Value;
		settings.FreeSpaceLogDays = (int)numFreeSpaceDays.Value;
		settings.NotificationCooldownDays = (int)numCooldownDays.Value;
		settings.SuddenDropGiB = (double)numSuddenDrop.Value;
		settings.QuietHoursEnabled = chkQuietHours.Checked;
		settings.QuietHoursStart = (int)numQuietStart.Value;
		settings.QuietHoursEnd = (int)numQuietEnd.Value;
		settings.MaxLargestFiles = (int)numMaxLargest.Value;
		settings.DarkMode = chkDarkMode.Checked;
		settings.FastScanDefault = chkFastScan.Checked;
		settings.EnableTrayIcon = chkTrayIcon.Checked;
		settings.ExcludedPaths = excluded;

		try
		{
			settings.Save();
		}
		catch (Exception ex)
		{
			MessageBox.Show(
				this,
				"Could not save settings:\n\n" + ex.Message,
				"Settings",
				MessageBoxButtons.OK,
				MessageBoxIcon.Error);
			return;
		}

		DialogResult = DialogResult.OK;
		Close();
	}

	private void ApplyTheme(bool dark)
	{
		Color bg = dark ? Color.FromArgb(24, 28, 34) : Color.White;
		Color surface = dark ? Color.FromArgb(34, 39, 48) : Color.FromArgb(248, 250, 252);
		Color fg = dark ? Color.FromArgb(228, 233, 240) : Color.FromArgb(28, 35, 43);

		BackColor = bg;
		ForeColor = fg;
		ApplyThemeRecursive(this, dark, bg, surface, fg);
	}

	private static void ApplyThemeRecursive(Control parent, bool dark, Color bg, Color surface, Color fg)
	{
		foreach (Control c in parent.Controls)
		{
			if (c is TextBox || c is NumericUpDown)
			{
				c.BackColor = dark ? Color.FromArgb(36, 42, 52) : Color.White;
				c.ForeColor = fg;
			}
			else if (c is Button)
			{
				Button b = (Button)c;
				b.FlatStyle = FlatStyle.Flat;
				b.FlatAppearance.BorderColor = dark ? Color.FromArgb(68, 78, 92) : Color.FromArgb(196, 206, 216);
				b.BackColor = dark ? Color.FromArgb(42, 49, 60) : surface;
				b.ForeColor = fg;
			}
			else if (c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel)
			{
				c.BackColor = bg;
				c.ForeColor = fg;
			}
			else
			{
				c.ForeColor = fg;
			}

			if (c.HasChildren)
				ApplyThemeRecursive(c, dark, bg, surface, fg);
		}
	}

	private static decimal ClampDecimal(decimal value, decimal min, decimal max)
	{
		if (value < min) return min;
		if (value > max) return max;
		return value;
	}
}
