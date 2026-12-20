using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

internal static class Policy
{
    internal static readonly string Data = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StorageWatch", "Reports");
    internal static readonly string Roots = Path.Combine(Data, "cleanup-roots.txt");
    internal const int LowPercent = 15;
    internal const int IntervalDays = 7;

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
            path.IndexOf(':', 2) >= 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || path.Contains("/") ||
            path.Contains("*") || path.Contains("?"))
            return false;
        if (!Drives().Contains(path.Substring(0, 2), StringComparer.OrdinalIgnoreCase))
            return false;
        foreach (string part in path.Substring(3).Split('\\'))
            if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" "))
                return false;
        return true;
    }
    internal static bool Inside(string child, string parent)
    {
        return child.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Eligible(string path, string kind, IEnumerable<string> roots)
    {
        try
        {
            if (!Local(path) || !roots.Any(r => Local(r) && Inside(path, r)))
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
            if (d.Name != name)
                return false;
            for (var p = d; p != null; p = p.Parent)
                if (!p.Exists || (p.Attributes & FileAttributes.ReparsePoint) != 0)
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
