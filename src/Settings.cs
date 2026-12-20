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
    // v3.0 presentation, onboarding, and tutorial preferences (backward-compatible with v2.0 settings.ini)
    private string _themeMode = "System"; // System | Light | Dark
    private bool _sidebarExpanded = true; // Expanded by default for first-time discoverability
    private bool _onboardingCompleted;
    private int _onboardingVersion;
    private bool _tourCompleted;
    private bool _upgradeWelcomeDismissed;
    private bool _reducedMotion;
    private string _defaultPage = "Overview";
    private bool _minimizeToTray;
    private bool _startWithWindows;
    private string _selectedDrive = "";
    private bool _scheduledMonitoringEnabled; // Opt-in by default; never assumes a scheduled task exists
    private int _preferredNotificationHour = 10;
    private List<string> _completedTutorials = new List<string>();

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

    internal string ThemeMode
    {
        get { return _themeMode; }
        set
        {
            string normalized = NormalizeThemeMode(value);
            _themeMode = normalized;
            if (normalized == "Dark") _darkMode = true;
            else if (normalized == "Light") _darkMode = false;
        }
    }

    internal bool SidebarExpanded
    {
        get { return _sidebarExpanded; }
        set { _sidebarExpanded = value; }
    }

    internal bool OnboardingCompleted
    {
        get { return _onboardingCompleted; }
        set { _onboardingCompleted = value; }
    }

    internal int OnboardingVersion
    {
        get { return _onboardingVersion; }
        set { _onboardingVersion = Clamp(value, 0, 100); }
    }

    internal bool TourCompleted
    {
        get { return _tourCompleted; }
        set { _tourCompleted = value; }
    }

    internal bool UpgradeWelcomeDismissed
    {
        get { return _upgradeWelcomeDismissed; }
        set { _upgradeWelcomeDismissed = value; }
    }

    internal bool ReducedMotion
    {
        get { return _reducedMotion; }
        set { _reducedMotion = value; }
    }

    internal string DefaultPage
    {
        get { return _defaultPage; }
        set { _defaultPage = string.IsNullOrEmpty(value) ? "Overview" : value.Trim(); }
    }

    internal bool MinimizeToTray
    {
        get { return _minimizeToTray; }
        set { _minimizeToTray = value; }
    }

    internal bool StartWithWindows
    {
        get { return _startWithWindows; }
        set { _startWithWindows = value; }
    }

    internal string SelectedDrive
    {
        get { return _selectedDrive; }
        set { _selectedDrive = value == null ? "" : value.Trim().TrimEnd('\\'); }
    }

    internal bool ScheduledMonitoringEnabled
    {
        get { return _scheduledMonitoringEnabled; }
        set { _scheduledMonitoringEnabled = value; }
    }

    internal int PreferredNotificationHour
    {
        get { return _preferredNotificationHour; }
        set { _preferredNotificationHour = Clamp(value, 0, 23); }
    }

    internal List<string> CompletedTutorials
    {
        get { return _completedTutorials; }
        set { _completedTutorials = SanitizeTokens(value); }
    }

    internal bool HasCompletedTutorial(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < _completedTutorials.Count; i++)
        {
            if (string.Equals(_completedTutorials[i], id, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    internal void MarkTutorialCompleted(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        string trimmed = id.Trim();
        if (trimmed.Length == 0 || trimmed.IndexOf(';') >= 0) return;
        if (!HasCompletedTutorial(trimmed))
            _completedTutorials.Add(trimmed);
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

        bool sawThemeMode = false;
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
            if (key == "thememode")
                sawThemeMode = true;
            ApplySetting(settings, key, rawValue);
        }

        // Preserve explicit v2 DarkMode choice when upgrading to v3 before ThemeMode was saved.
        if (!sawThemeMode && settings.DarkMode)
            settings._themeMode = "Dark";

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
        sb.AppendLine("ThemeMode=" + NormalizeThemeMode(_themeMode));
        sb.AppendLine("SidebarExpanded=" + (SidebarExpanded ? "true" : "false"));
        sb.AppendLine("OnboardingCompleted=" + (OnboardingCompleted ? "true" : "false"));
        sb.AppendLine("OnboardingVersion=" + OnboardingVersion.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("TourCompleted=" + (TourCompleted ? "true" : "false"));
        sb.AppendLine("UpgradeWelcomeDismissed=" + (UpgradeWelcomeDismissed ? "true" : "false"));
        sb.AppendLine("ReducedMotion=" + (ReducedMotion ? "true" : "false"));
        sb.AppendLine("DefaultPage=" + (string.IsNullOrEmpty(DefaultPage) ? "Overview" : DefaultPage));
        sb.AppendLine("MinimizeToTray=" + (MinimizeToTray ? "true" : "false"));
        sb.AppendLine("StartWithWindows=" + (StartWithWindows ? "true" : "false"));
        sb.AppendLine("SelectedDrive=" + (SelectedDrive ?? ""));
        sb.AppendLine("ScheduledMonitoringEnabled=" + (ScheduledMonitoringEnabled ? "true" : "false"));
        sb.AppendLine("PreferredNotificationHour=" + PreferredNotificationHour.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("CompletedTutorials=" + string.Join(";", SanitizeTokens(_completedTutorials).ToArray()));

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
            case "thememode":
                s.ThemeMode = value;
                break;
            case "sidebarexpanded":
                if (TryParseBool(value, out boolVal))
                    s.SidebarExpanded = boolVal;
                break;
            case "onboardingcompleted":
                if (TryParseBool(value, out boolVal))
                    s.OnboardingCompleted = boolVal;
                break;
            case "onboardingversion":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.OnboardingVersion = intVal;
                break;
            case "tourcompleted":
                if (TryParseBool(value, out boolVal))
                    s.TourCompleted = boolVal;
                break;
            case "upgradewelcomedismissed":
                if (TryParseBool(value, out boolVal))
                    s.UpgradeWelcomeDismissed = boolVal;
                break;
            case "reducedmotion":
                if (TryParseBool(value, out boolVal))
                    s.ReducedMotion = boolVal;
                break;
            case "defaultpage":
                s.DefaultPage = value;
                break;
            case "minimizetotray":
                if (TryParseBool(value, out boolVal))
                    s.MinimizeToTray = boolVal;
                break;
            case "startwithwindows":
                if (TryParseBool(value, out boolVal))
                    s.StartWithWindows = boolVal;
                break;
            case "selecteddrive":
                s.SelectedDrive = value;
                break;
            case "scheduledmonitoringenabled":
                if (TryParseBool(value, out boolVal))
                    s.ScheduledMonitoringEnabled = boolVal;
                break;
            case "preferrednotificationhour":
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intVal))
                    s.PreferredNotificationHour = intVal;
                break;
            case "completedtutorials":
                s.CompletedTutorials = string.IsNullOrEmpty(value) ? new List<string>() : SanitizeTokens(value.Split(';'));
                break;
        }
    }

    private static string NormalizeThemeMode(string value)
    {
        if (string.Equals(value, "Light", StringComparison.OrdinalIgnoreCase)) return "Light";
        if (string.Equals(value, "Dark", StringComparison.OrdinalIgnoreCase)) return "Dark";
        return "System";
    }

    private static List<string> SanitizeTokens(IEnumerable<string> tokens)
    {
        List<string> result = new List<string>();
        if (tokens == null) return result;
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in tokens)
        {
            if (raw == null) continue;
            string t = raw.Trim();
            if (t.Length == 0 || t.IndexOf(';') >= 0) continue;
            if (seen.Add(t)) result.Add(t);
        }
        return result;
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
