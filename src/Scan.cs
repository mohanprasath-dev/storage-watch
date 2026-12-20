using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;

class Scan
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Entry
    {
        public uint attr;
        public longPair created, access, write;
        public uint hi, lo, r1, r2;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
        public string alt;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct longPair
    {
        public uint low, high;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr FindFirstFileEx(string path, int info, out Entry data, int search, IntPtr filter, int flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool FindNextFile(IntPtr h, out Entry data);
    [DllImport("kernel32.dll")]
    static extern bool FindClose(IntPtr h);
    public static string home = Policy.Data + Path.DirectorySeparatorChar;
    public static string file = Path.Combine(home, "folders.tsv");
    static int skipped;
    static long visited;
    static readonly Stopwatch progressClock = new Stopwatch();
    static long lastProgressMs;
    static readonly string Components = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"WinSxS");
    static void Skip(Analysis report){
        if(report==null)skipped++;else report.Skipped++;
    }
    static bool IsExcluded(string path, HashSet<string> excluded)
    {
        if (excluded == null || excluded.Count == 0)
            return false;
        if (excluded.Contains(path))
            return true;
        foreach (string ex in excluded)
        {
            if (Policy.Inside(path, ex))
                return true;
        }
        return false;
    }
    internal static StreamWriter output;
    internal static long walk(string path, int depth, bool nested, out long last, Analysis report=null, CancellationToken token=default(CancellationToken), Action<long> progress=null, HashSet<string> excluded=null)
    {
        last = 0;token.ThrowIfCancellationRequested();
        if (progress != null && !progressClock.IsRunning)
        {
            lastProgressMs = 0;
            progressClock.Start();
        }
        Entry e;
        var h = FindFirstFileEx(@"\\?\" + path + @"\*", 1, out e, 0, IntPtr.Zero, 0);
        if (h == IntPtr.Zero || h == new IntPtr(-1))
        {
            int err = Marshal.GetLastWin32Error();
            if (err != 2 && err != 3)
            {
                if (err == 5 && report != null)
                    report.AccessDenied++;
                Skip(report);
            }
            return 0;
        }
        long size = 0;
        try
        {
            do
            {
                token.ThrowIfCancellationRequested(); if (depth >= 256)
                {
                    Skip(report);
                    continue;
                }
                if (e.name == "." || e.name == "..")
                    continue;
                if ((e.attr & 16) != 0 && Policy.IsCloudPlaceholder(e.attr))
                {
                    if (report != null) report.CloudSkipped++;
                    Skip(report);
                    continue;
                }
                if ((e.attr & 1024) != 0)
                {
                    if (report != null)
                        report.ReparseSkipped++;
                    Skip(report);
                    continue;
                }
                if ((e.attr & 16) == 0)
                {
                    long bytesOnPath=((long)e.hi << 32) + e.lo;
                    long writeTicks=((long)e.write.high << 32) + e.write.low;
                    size += bytesOnPath;
                    if(report!=null)report.Visit(path+@"\"+e.name,bytesOnPath,e.attr,writeTicks);
                    long count=report==null?++visited:report.Total.Files;
                    if(progress!=null && (count==1 || count%2048==0 || progressClock.ElapsedMilliseconds - lastProgressMs >= 100))
                    {
                        lastProgressMs = progressClock.ElapsedMilliseconds;
                        progress(count);
                    }
                    last = Math.Max(last, writeTicks);
                }
                else
                {
                    string p = path + @"\" + e.name;
                    if (IsExcluded(p, excluded))
                        continue;
                    if (p.Equals(Components,
                                 StringComparison.OrdinalIgnoreCase))
                    {
                        Skip(report);
                        continue;
                    }
                    string kind = "Folder";
                    if (report==null && !nested)
                    {
                        if (e.name == "node_modules" && File.Exists(path + @"\package.json"))
                            kind = "Node";
                        else if (e.name == "target" && File.Exists(path + @"\Cargo.toml"))
                            kind = "Rust";
                        else if (e.name == ".next" && File.Exists(path + @"\package.json"))
                            kind = "Next.js";
                        else if (new[] { "docker", "npm-cache", "pnpm", ".pnpm-store", ".gradle", ".cache", "pip",
                                         "nuget", "cargo", ".cargo" }
                                     .Contains(e.name.ToLowerInvariant()))
                            kind = "Review";
                    }
                    long modified;
                    long bytes = walk(p, depth + 1, nested || kind != "Folder", out modified,report,token,progress,excluded);
                    size += bytes;
                    last = Math.Max(last, modified);
                    if (report==null && (kind != "Folder" || (!nested && (depth == 0 || bytes >= 100 * 1024 * 1024))))
                        output.WriteLine(kind + "\t" + bytes + "\t" + modified + "\t" + p);
                }
            } while (FindNextFile(h, out e));
            int endErr = Marshal.GetLastWin32Error();
            if (endErr != 18)
            {
                if (endErr == 5 && report != null)
                    report.AccessDenied++;
                Skip(report);
            }
        }
        finally
        {
            FindClose(h);
        }
        return size;
    }
    public static void Run(CancellationToken token,Action<long> progress)
    {
        Run(token, progress, null);
    }
    internal static void Run(CancellationToken token, Action<long> progress, IEnumerable<string> excludedPaths)
    {
        skipped = 0;visited=0;
        lastProgressMs = 0;
        progressClock.Restart();
        HashSet<string> excluded = null;
        if (excludedPaths != null)
        {
            excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string item in excludedPaths)
            {
                if (!string.IsNullOrWhiteSpace(item))
                    excluded.Add(item.Trim().TrimEnd('\\'));
            }
        }
        if (!Directory.Exists(home))
            Directory.CreateDirectory(home);
        string temp = Path.Combine(home, Path.GetRandomFileName() + ".tmp");
        string previous = Path.Combine(home, "previous.tsv");
        try{
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (output = new StreamWriter(fs, System.Text.Encoding.UTF8))
            {
                foreach (string root in Policy.MonitoredDrives())
                {
                    if (IsExcluded(root, excluded)) continue;
                    if (!new DriveInfo(root).IsReady)
                        throw new IOException(root + " unavailable");
                    long last;
                    long total = walk(root, 0, false, out last,null,token,progress,excluded);

                    output.WriteLine("Drive\t" + total + "\t" + last + "\t" + root);
                    output.Flush();
                }
                output.WriteLine("Skipped\t" + skipped + "\t0\t-");
                output.Flush();
                fs.Flush(true);
            }
            token.ThrowIfCancellationRequested();
            if (File.Exists(file))
                File.Replace(temp, file, previous, true);
            else
                File.Move(temp, file);
        } finally {if(File.Exists(temp))File.Delete(temp);}
    }
}
