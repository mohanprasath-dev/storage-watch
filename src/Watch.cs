using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using Microsoft.VisualBasic.FileIO;
class Watch : Form
{
    const double GB = 1073741824.0;
    static string home = Scan.home, status = home + "status.txt", previous = home + "previous.tsv";
    static string summary;
    static bool low;
    static void Measure()
    {
        low = false;
        var lines = new List<string>();
        foreach (string root in Policy.Drives())
        {
            var d = new DriveInfo(root);
            if (!d.IsReady)
            {
                low = true;
                lines.Add(root + " unavailable");
                continue;
            }
            double free = d.AvailableFreeSpace / GB, pct = 100 * free / (d.TotalSize / GB);
            low |= pct < Policy.LowPercent;
            lines.Add(String.Format("{0}   {1:F1} GiB free   ({2:F1}%) {3}", root, free, pct,
                                    pct < Policy.LowPercent ? " LOW" : ""));
        }
        summary = String.Join("         ", lines);
    }
    static void Record()
    {
        var log = File.Exists(status) ? File.ReadAllLines(status).ToList() : new List<string>();
        log.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   " + summary);
        File.WriteAllLines(status, log.Skip(Math.Max(0, log.Count - 90)));
    }
    [STAThread]
    static void Main(string[] a)
    {
        Application.EnableVisualStyles();
        try
        {
            Directory.CreateDirectory(home);
            Measure();
            if (a.Contains("/check"))
            {
                Record();
                bool due = !File.Exists(Scan.file) ||
                           File.GetLastWriteTime(Scan.file).Date <= DateTime.Today.AddDays(-Policy.IntervalDays);
                if (due)
                    RefreshDisk();
                string stamp = home + "notice.txt";
                if (due || low && (!File.Exists(stamp) ||
                                   File.GetLastWriteTime(stamp).Date <= DateTime.Today.AddDays(-Policy.IntervalDays)))
                {
                    File.WriteAllText(stamp, summary);
                    if (MessageBox.Show(summary + "\n\n" + (due ? "Weekly report ready." : "Low free space.") +
                                            " Open Storage Watch?",
                                        "Storage Watch", MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        return;
                }
                else
                    return;
            }
            using (var f = new Watch())
            {
                Application.Run(f);
            }
        }
        catch (Exception ex)
        {
            Environment.ExitCode = 1;
            MessageBox.Show(ex.Message, "Storage Watch");
        }
    }
    static void RefreshDisk()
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
                Scan.Run();
            }
            finally
            {
                guard.ReleaseMutex();
            }
        }
    }
    ListView table = new ListView();
    ComboBox filter = new ComboBox();
    Label header = new Label(), foot = new Label();
    Button clean = new Button(), scan = new Button(), browse = new Button();
    class Row
    {
        public string path, kind;
        public long size, delta, modified;
        public bool known;
    }
    List<Row> rows = new List<Row>();
    Row selected
    {
        get {
            return table.SelectedItems.Count == 1 ? (Row)table.SelectedItems[0].Tag : null;
        }
    }
    static bool eligible(Row r)
    {
        try
        {
            return r != null && File.Exists(Policy.Roots) &&
                   Policy.Eligible(r.path, r.kind, File.ReadAllLines(Policy.Roots));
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
    void recycle()
    {
        Row r = selected;
        if (!eligible(r))
            return;
        string prompt = "Send this entire folder and its contents to the Recycle Bin?\n\n" + r.path +
                        "\n\nLast scan: " + (r.size / GB).ToString("F2") +
                        (" GiB. Current contents may differ.\nClose the project first. You may need to rebuild or " +
                         "reinstall packages.\nIf Windows offers permanent deletion, choose Cancel to keep the files.");
        Policy.Request(() => eligible(r),
                       () =>
                           MessageBox.Show(this, prompt, "Confirm one folder", MessageBoxButtons.YesNo,
                                           MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes,
                       () => FileSystem.DeleteDirectory(r.path, UIOption.AllDialogs, RecycleOption.SendToRecycleBin,
                                                        UICancelOption.ThrowException));
        if (!Directory.Exists(r.path))
        {
            rows.Remove(r);
            showRows();
            foot.Text = "Rescan to update totals. Recycled files still use disk space until you empty the bin.";
        }
    }
    void loadReport()
    {
        Measure();
        header.Text = summary;
        rows.Clear();
        if (!File.Exists(Scan.file))
        {
            foot.Text = "Click Scan fixed drives to create your first report.";
            showRows();
            return;
        }
        var old = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(previous))
            foreach (string s in File.ReadLines(previous))
            {
                var p = s.Split('\t');
                if (p.Length != 4)
                    continue;
                old[p[3]] = long.Parse(p[1]);
            }
        foreach (string s in File.ReadLines(Scan.file))
        {
            var p = s.Split('\t');
            if (p.Length != 4)
                continue;
            if (p[0] == "Skipped")
            {
                foot.Text = "Scanned " + File.GetLastWriteTime(Scan.file).ToString("g") + "   |   " + p[1] +
                            " links or inaccessible entries skipped. Sizes overlap. " +
                            (old.Count == 0 ? "Growth starts next scan." : "Growth compares matched paths.");
                continue;
            }
            if (p[0] == "Drive")
                continue;
            long before;
            var r = new Row { kind = p[0], path = p[3], size = long.Parse(p[1]), modified = long.Parse(p[2]) };
            r.known = old.TryGetValue(r.path, out before);
            r.delta = r.size - before;
            rows.Add(r);
        }
        showRows();
    }
    void showRows()
    {
        table.BeginUpdate();
        table.Items.Clear();
        clean.Enabled = browse.Enabled = false;
        int mode = filter.SelectedIndex;
        foreach (var r in rows
                     .Where(x => mode == 0   ? x.path.LastIndexOf('\\') == 2
                                 : mode == 1 ? (x.kind == "Rust" || x.kind == "Node" || x.kind == "Next.js")
                                 : mode == 2 ? x.kind == "Review"
                                 : mode == 3 ? x.known && x.delta > 0
                                 : mode == 4 ? !x.known && File.Exists(previous)
                                             : true)
                     .OrderByDescending(x => mode == 3 ? x.delta : x.size))
        {
            string age =
                r.modified > 0 ? DateTime.FromFileTimeUtc(r.modified).ToLocalTime().ToString("yyyy-MM-dd") : "";
            var item =
                new ListViewItem(new[] { r.kind, (r.size / GB).ToString("F2"),
                                         r.known ? (r.delta / GB).ToString("+0.00;-0.00;0.00") : "-", age, r.path });
            item.Tag = r;
            table.Items.Add(item);
        }
        table.EndUpdate();
    }
    Watch()
    {
        Text = "Storage Watch    /    Local disk reports";
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(1050, 620);
        MinimumSize = new Size(920, 440);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        header.SetBounds(18, 5, 1000, 49);
        header.AutoEllipsis = true;
        header.Font = new Font("Segoe UI", 14, FontStyle.Bold);
        header.ForeColor = Color.FromArgb(15, 83, 95);
        filter.SetBounds(18, 60, 230, 32);
        filter.DropDownStyle = ComboBoxStyle.DropDownList;
        filter.Items.AddRange(new[] { "Top-level folders", "Project dependencies & builds", "Docker & caches",
                                      "Largest increases", "Newly listed paths", "All tracked folders" });
        filter.SelectedIndex = 0;
        filter.SelectedIndexChanged += delegate
        {
            showRows();
        };
        scan.SetBounds(260, 57, 158, 33);
        scan.Text = "Scan fixed drives";
        browse.SetBounds(432, 57, 135, 33);
        browse.Text = "Open folder";
        clean.SetBounds(580, 57, 194, 33);
        clean.Text = "Recycle selected...";
        var history = new Button { Text = "Free space log" };
        history.SetBounds(786, 57, 135, 33);
        history.Click += delegate
        {
            if (File.Exists(status))
                Process.Start(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"" + status + "\"");
        };
        table.SetBounds(18, 105, 1014, 467);
        table.View = View.Details;
        table.FullRowSelect = true;
        table.HideSelection = false;
        table.MultiSelect = false;
        table.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        table.Columns.Add("Type", 82);
        table.Columns.Add("GiB", 75);
        table.Columns.Add("Change GiB", 110);
        table.Columns.Add("Latest write", 110);
        table.Columns.Add("Folder", 800);
        table.SelectedIndexChanged += delegate
        {
            browse.Enabled = selected != null;
            clean.Enabled = eligible(selected);
        };
        browse.Click += delegate
        {
            var r = selected;
            if (r != null && Policy.Local(r.path) && Directory.Exists(r.path))
                Process.Start(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                    "\"" + r.path + "\"");
        };
        clean.Click += delegate
        {
            try
            {
                recycle();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        };
        foot.SetBounds(18, 584, 1014, 32);
        foot.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        scan.Click += async delegate
        {
            scan.Enabled = table.Enabled = clean.Enabled = filter.Enabled = false;
            foot.Text = "Scanning fixed drives. This can take several minutes...";
            try
            {
                await System.Threading.Tasks.Task.Run((Action)RefreshDisk);
                loadReport();
                Record();
            }
            catch (Exception ex)
            {
                foot.Text = ex.Message;
            }
            finally
            {
                scan.Enabled = table.Enabled = filter.Enabled = true;
            }
        };
        FormClosing += delegate(object sender, FormClosingEventArgs ev)
        {
            ev.Cancel = !scan.Enabled;
        };
        Controls.AddRange(new Control[] { header, filter, scan, browse, clean, history, table, foot });
        loadReport();
    }
}
