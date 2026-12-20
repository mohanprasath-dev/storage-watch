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
    internal static StreamWriter output;
    internal static long walk(string path, int depth, bool nested, out long last)
    {
        last = 0;
        Entry e;
        var h = FindFirstFileEx(@"\\?\" + path + @"\*", 1, out e, 0, IntPtr.Zero, 0);
        if (h == new IntPtr(-1))
        {
            if (Marshal.GetLastWin32Error() != 2)
                skipped++;
            return 0;
        }
        long size = 0;
        try
        {
            do
            {
                if (depth >= 256)
                {
                    skipped++;
                    continue;
                }
                if (e.name == "." || e.name == "..")
                    continue;
                if ((e.attr & 1024) != 0)
                {
                    skipped++;
                    continue;
                }
                if ((e.attr & 16) == 0)
                {
                    size += ((long)e.hi << 32) + e.lo;
                    last = Math.Max(last, ((long)e.write.high << 32) + e.write.low);
                }
                else
                {
                    string p = path + @"\" + e.name;
                    if (p.Equals(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "WinSxS"),
                                 StringComparison.OrdinalIgnoreCase))
                    {
                        skipped++;
                        continue;
                    }
                    string kind = "Folder";
                    if (!nested)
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
                    long bytes = walk(p, depth + 1, nested || kind != "Folder", out modified);
                    size += bytes;
                    last = Math.Max(last, modified);
                    if (kind != "Folder" || (!nested && (depth == 0 || bytes >= 100 * 1024 * 1024)))
                        output.WriteLine(kind + "\t" + bytes + "\t" + modified + "\t" + p);
                }
            } while (FindNextFile(h, out e));
            if (Marshal.GetLastWin32Error() != 18)
                skipped++;
        }
        finally
        {
            FindClose(h);
        }
        return size;
    }
    public static void Run()
    {
        skipped = 0;
        string temp = Path.Combine(home, Path.GetRandomFileName());
        using (output = new StreamWriter(new FileStream(temp, FileMode.CreateNew, FileAccess.Write),
                                         System.Text.Encoding.UTF8))
        {
            foreach (string root in Policy.Drives())
            {
                if (!new DriveInfo(root).IsReady)
                    throw new IOException(root + " unavailable");
                long last;
                long total = walk(root, 0, false, out last);

                output.WriteLine("Drive\t" + total + "\t" + last + "\t" + root);
                output.Flush();
            }
            output.WriteLine("Skipped\t" + skipped + "\t0\t-");
        }
        if (File.Exists(file))
            File.Replace(temp, file, home + "previous.tsv");
        else
            File.Move(temp, file);
    }
}
