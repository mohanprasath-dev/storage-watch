using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

internal sealed class Settings
{
    internal static readonly string DefaultPath = Path.Combine(Policy.Data, "settings.ini");

    private int _lowSpacePercent = Policy.LowPercent;
    private int _scanIntervalDays = Policy.IntervalDays;
    private int _snapshotRetention = 12;
    private int _freeSpaceLogDays = 365;
    private int _notificationCooldownDays = 7;
    private int _quietHoursStart = 22;
    private int _quietHoursEnd = 7;
    private bool _quietHoursEnabled;
    private double _suddenDropGiB = 5.0;
    private int _maxLargestFiles = 100;
    private bool _darkMode;
    private bool _fastScanDefault;
    private bool _enableTrayIcon;
    private List<string> _excludedPaths = new List<string>();

    internal int LowSpacePercent
    {
        get { return _lowSpacePercent; }
        set { _lowSpacePercent = Clamp(value, 1, 50); }
    }

    internal int ScanIntervalDays
    {
        get { return _scanIntervalDays; }
        set { _scanIntervalDays = Clamp(value, 1, 90); }
    }

    internal int SnapshotRetention
    {
        get { return _snapshotRetention; }
        set { _snapshotRetention = Clamp(value, 2, 100); }
    }

    internal int FreeSpaceLogDays
    {
        get { return _freeSpaceLogDays; }
        set { _freeSpaceLogDays = Clamp(value, 7, 1825); }
    }

    internal int NotificationCooldownDays
    {
        get { return _notificationCooldownDays; }
        set { _notificationCooldownDays = Clamp(value, 1, 90); }
    }

    internal int QuietHoursStart
    {
        get { return _quietHoursStart; }
        set { _quietHoursStart = Clamp(value, 0, 23); }
    }

    internal int QuietHoursEnd
    {
        get { return _quietHoursEnd; }
        set { _quietHoursEnd = Clamp(value, 0, 23); }
    }

    internal bool QuietHoursEnabled
    {
        get { return _quietHoursEnabled; }
        set { _quietHoursEnabled = value; }
    }

    internal double SuddenDropGiB
    {
        get { return _suddenDropGiB; }
        set { _suddenDropGiB = ClampDouble(value, 0.5, 500.0); }
    }

    internal int MaxLargestFiles
    {
        get { return _maxLargestFiles; }
        set { _maxLargestFiles = Clamp(value, 25, 1000); }
    }

    internal bool DarkMode
    {
        get { return _darkMode; }
        set { _darkMode = value; }
    }

    internal bool FastScanDefault
    {
        get { return _fastScanDefault; }
        set { _fastScanDefault = value; }
    }

    internal bool EnableTrayIcon
    {
        get { return _enableTrayIcon; }
        set { _enableTrayIcon = value; }
    }

    internal List<string> ExcludedPaths
    {
        get { return _excludedPaths; }
        set { _excludedPaths = SanitizePaths(value); }
    }

    internal static Settings Load(string path = null)
    {
        Settings settings = new Settings();
        string targetPath = string.IsNullOrEmpty(path) ? DefaultPath : path;

        string[] lines;
        try
        {
            if (!File.Exists(targetPath))
                return settings;
            lines = File.ReadAllLines(targetPath, Encoding.UTF8);
        }
        catch (IOException)
        {
            return settings;
        }
        catch (UnauthorizedAccessException)
        {
            return settings;
        }
        catch (ArgumentException)
        {
            return settings;
        }

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line == null)
                continue;

            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                continue;

            int sep = trimmed.IndexOf('=');
            if (sep <= 0)
                continue;

            string key = trimmed.Substring(0, sep).Trim().ToLowerInvariant();
            string rawValue = trimmed.Substring(sep + 1).Trim();
            ApplySetting(settings, key, rawValue);
        }

        return settings;
    }

    internal void Save(string path = null)
    {
        string targetPath = string.IsNullOrEmpty(path) ? DefaultPath : path;
        string dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("# Storage Watch settings (UTF-8 key=value)");
        sb.AppendLine("LowSpacePercent=" + LowSpacePercent.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("ScanIntervalDays=" + ScanIntervalDays.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("SnapshotRetention=" + SnapshotRetention.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("FreeSpaceLogDays=" + FreeSpaceLogDays.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("NotificationCooldownDays=" + NotificationCooldownDays.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("QuietHoursStart=" + QuietHoursStart.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("QuietHoursEnd=" + QuietHoursEnd.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("QuietHoursEnabled=" + (QuietHoursEnabled ? "true" : "false"));
        sb.AppendLine("SuddenDropGiB=" + SuddenDropGiB.ToString("0.###", CultureInfo.InvariantCulture));
        sb.AppendLine("MaxLargestFiles=" + MaxLargestFiles.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("DarkMode=" + (DarkMode ? "true" : "false"));
        sb.AppendLine("FastScanDefault=" + (FastScanDefault ? "true" : "false"));
        sb.AppendLine("EnableTrayIcon=" + (EnableTrayIcon ? "true" : "false"));
        sb.AppendLine("ExcludedPaths=" + string.Join(";", SanitizePaths(_excludedPaths).ToArray()));

        string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, null);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    internal bool IsQuietHour(DateTime localTime)
    {
        if (!_quietHoursEnabled)
            return false;

        int hour = localTime.Hour;
        if (_quietHoursStart == _quietHoursEnd)
            return false;

        if (_quietHoursStart < _quietHoursEnd)
            return hour >= _quietHoursStart && hour < _quietHoursEnd;

        // Overnight window, e.g. 22:00 to 07:00
        return hour >= _quietHoursStart || hour < _quietHoursEnd;
    }

    internal bool IsExcluded(string path)
    {
        if (string.IsNullOrEmpty(path))
            return false;

        string candidate = path.Trim();
        if (candidate.Length == 0)
            return false;

        for (int i = 0; i < _excludedPaths.Count; i++)
        {
            string rule = _excludedPaths[i];
            if (string.IsNullOrEmpty(rule))
                continue;

            string normalizedRule = rule.TrimEnd('\\');
            string normalizedCandidate = candidate.TrimEnd('\\');
            if (string.Equals(normalizedCandidate, normalizedRule, StringComparison.OrdinalIgnoreCase))
                return true;

            if (Policy.Inside(candidate, normalizedRule))
                return true;
        }

        return false;
    }

    private static void ApplySetting(Settings s, string key, string value)
    {
        int intVal;
        double dblVal;
        bool boolVal;

        switch (key)
        {
            case "lowspacepercent":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.LowSpacePercent = intVal;
                break;
            case "scanintervaldays":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.ScanIntervalDays = intVal;
                break;
            case "snapshotretention":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.SnapshotRetention = intVal;
                break;
            case "freespacelogdays":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.FreeSpaceLogDays = intVal;
                break;
            case "notificationcooldowndays":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.NotificationCooldownDays = intVal;
                break;
            case "quiethoursstart":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.QuietHoursStart = intVal;
                break;
            case "quiethoursend":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.QuietHoursEnd = intVal;
                break;
            case "quiethoursenabled":
                if (TryParseBool(value, out boolVal))
                    s.QuietHoursEnabled = boolVal;
                break;
            case "suddendropgib":
                if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out dblVal))
                    s.SuddenDropGiB = dblVal;
                break;
            case "maxlargestfiles":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.MaxLargestFiles = intVal;
                break;
            case "darkmode":
                if (TryParseBool(value, out boolVal))
                    s.DarkMode = boolVal;
                break;
            case "fastscandefault":
                if (TryParseBool(value, out boolVal))
                    s.FastScanDefault = boolVal;
                break;
            case "enabletrayicon":
                if (TryParseBool(value, out boolVal))
                    s.EnableTrayIcon = boolVal;
                break;
            case "excludedpaths":
                s.ExcludedPaths = ParseExcludedPaths(value);
                break;
        }
    }

    private static bool TryParseBool(string value, out bool result)
    {
        if (bool.TryParse(value, out result))
            return true;

        if (value == "1")
        {
            result = true;
            return true;
        }

        if (value == "0")
        {
            result = false;
            return true;
        }

        result = false;
        return false;
    }

    private static List<string> ParseExcludedPaths(string value)
    {
        List<string> result = new List<string>();
        if (string.IsNullOrEmpty(value))
            return result;

        string[] parts = value.Split(';');
        return SanitizePaths(parts);
    }

    private static List<string> SanitizePaths(IEnumerable<string> paths)
    {
        List<string> result = new List<string>();
        if (paths == null)
            return result;

        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in paths)
        {
            if (raw == null)
                continue;

            string trimmed = raw.Trim();
            if (trimmed.Length == 0 || trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                continue;

            if (trimmed.IndexOf(';') >= 0)
                continue;

            if (seen.Add(trimmed))
                result.Add(trimmed);
        }

        return result;
    }

    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
            return min;
        if (value > max)
            return max;
        return value;
    }

    private static double ClampDouble(double value, double min, double max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return min;
        if (value < min)
            return min;
        if (value > max)
            return max;
        return value;
    }
}
