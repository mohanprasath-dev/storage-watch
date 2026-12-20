using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

internal static class Policy
{
    internal static readonly string Data =
        File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "StorageWatch.portable"))
        ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Reports")
        : Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StorageWatch", "Reports");
    internal static readonly string Roots = Path.Combine(Data, "cleanup-roots.txt");
    internal const int LowPercent = 15;
    internal const int IntervalDays = 7;

    static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    static readonly HashSet<string> ProtectedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".vhdx", ".vdi", ".vmdk", ".sqlite", ".sqlite3", ".db", ".mdf", ".ldf"
    };

    // An explicit list keeps scheduled checks scoped even when virtual drives appear.
    internal static IEnumerable<string> MonitoredDrives()
    {
        string path = Path.Combine(Data, "monitored-drives.txt");
        string[] lines;
        try { lines = File.ReadAllLines(path); }
        catch (FileNotFoundException) { return Drives(); }
        catch (DirectoryNotFoundException) { return Drives(); }
        return SelectDrives(Drives(), lines);
    }

    internal static IEnumerable<string> SelectDrives(IEnumerable<string> available, IEnumerable<string> lines)
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in lines)
        {
            string value = line.Trim().TrimEnd('\\');
            if (value.Length == 0) continue;
            if (value.Length != 2 || value[1] != ':' || !char.IsLetter(value[0]))
                throw new InvalidDataException("Use one drive letter followed by a colon per line in monitored-drives.txt.");
            allowed.Add(value);
        }
        var selected = available.Where(allowed.Contains).ToArray();
        if (selected.Length == 0)
            throw new IOException("None of the drives listed in monitored-drives.txt are ready.");
        return selected;
    }

    internal static IEnumerable<string> Drives()
    {
        foreach (var d in DriveInfo.GetDrives())
        {
            bool available;
            try
            {
                available = d.DriveType == DriveType.Fixed && d.IsReady;
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }
            if (available)
                yield return d.Name.TrimEnd('\\');
        }
    }

    // Reports and user-supplied roots are data, never executable commands.
    internal static bool Local(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Length < 3 || path.Length > 240 || path[1] != ':' || path[2] != '\\' ||
            path.IndexOf('\0') >= 0 || path.IndexOf(':', 2) >= 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 ||
            path.Contains("/") || path.Contains("*") || path.Contains("?"))
            return false;
        if (!Drives().Contains(path.Substring(0, 2), StringComparer.OrdinalIgnoreCase))
            return false;
        foreach (string part in path.Substring(3).Split('\\'))
        {
            if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".") || part.EndsWith(" "))
                return false;
            int dot = part.IndexOf('.');
            string stem = (dot >= 0 ? part.Substring(0, dot) : part).TrimEnd(' ');
            if (ReservedDeviceNames.Contains(stem))
                return false;
        }
        return true;
    }

    internal static bool IsCloudPlaceholder(uint attributes)
    {
        // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS | FILE_ATTRIBUTE_RECALL_ON_OPEN | FILE_ATTRIBUTE_OFFLINE
        return (attributes & (0x400000u | 0x40000u | 0x1000u)) != 0;
    }

    internal static bool IsProtectedFile(string path)
    {
        if (string.IsNullOrEmpty(path))
            return false;
        string normalized = path.Replace('/', '\\');
        if (normalized.IndexOf(@"\.git\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalized.EndsWith(@"\.git", StringComparison.OrdinalIgnoreCase))
            return true;
        string ext = Path.GetExtension(normalized);
        return ext.Length > 0 && ProtectedExtensions.Contains(ext);
    }

    internal static void WriteTextAtomic(string targetPath, string content, Encoding encoding)
    {
        if (string.IsNullOrEmpty(targetPath))
            throw new ArgumentException("Target path is required.", "targetPath");
        string fullTarget = Path.GetFullPath(targetPath);
        string dir = Path.GetDirectoryName(fullTarget);
        if (string.IsNullOrEmpty(dir))
            dir = ".";
        else if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);
        string temp = Path.Combine(dir, Path.GetRandomFileName() + ".tmp");
        try
        {
            using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs, encoding ?? Encoding.UTF8))
            {
                writer.Write(content ?? string.Empty);
                writer.Flush();
                fs.Flush(true);
            }
            if (File.Exists(fullTarget))
                File.Replace(temp, fullTarget, null, true);
            else
                File.Move(temp, fullTarget);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    internal static bool Inside(string child, string parent)
    {
        return child.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Eligible(string path, string kind, IEnumerable<string> roots)
    {
        try
        {
            if (roots == null || !Local(path) || !roots.Any(r => Local(r) && Inside(path, r)))
                return false;
            path = Path.GetFullPath(path);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (userProfile.Length > 0 && path.TrimEnd('\\').Equals(userProfile.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                return false;
            foreach (var folder in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles,
                                           Environment.SpecialFolder.ProgramFilesX86,
                                           Environment.SpecialFolder.CommonApplicationData,
                                           Environment.SpecialFolder.LocalApplicationData,
                                           Environment.SpecialFolder.ApplicationData })
            {
                string protectedPath = Environment.GetFolderPath(folder);
                if (protectedPath.Length > 0 && Inside(path, protectedPath))
                    return false;
            }
            var d = new DirectoryInfo(path);
            if (d.Parent == null || d.Parent.Parent == null)
                return false;
            string name = kind == "Node"      ? "node_modules"
                          : kind == "Rust"    ? "target"
                          : kind == "Next.js" ? ".next"
                                              : null;
            if (!string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))
                return false;
            for (var p = d; p != null; p = p.Parent)
                if (!p.Exists || (p.Attributes & FileAttributes.ReparsePoint) != 0 || IsCloudPlaceholder((uint)p.Attributes))
                    return false;
            return File.Exists(Path.Combine(d.Parent.FullName, kind == "Rust" ? "Cargo.toml" : "package.json"));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
    internal static void Request(Func<bool> allowed, Func<bool> confirm, Action recycle)
    {
        if (allowed() && confirm() && allowed())
            recycle();
    }
}
