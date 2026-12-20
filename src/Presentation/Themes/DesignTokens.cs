using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

// Centralized Storage Watch v3.0 brand palette, Carbon dark & Porcelain light semantic tokens,
// typography scale, spacing/radius/motion constants, system theme sync, and WCAG contrast helpers.
internal static class DesignTokens
{
	// Signature brand palette (fixed across both themes)
	internal const string PowderBlueHex = "#D6E5F5";
	internal const string SoftSageHex = "#DFECD6";
	internal const string ButterYellowHex = "#FFF1BC";
	internal const string MistLavenderHex = "#E9DDF5";
	internal const string CarbonBlackHex = "#191A1D";
	internal const string PorcelainWhiteHex = "#F8F8F6";

	// Accessible darker equivalents for chart strokes & thin borders on light surfaces
	internal const string PowderBlueStrokeLightHex = "#3B6FA0";
	internal const string SoftSageStrokeLightHex = "#3D7A52";
	internal const string ButterYellowStrokeLightHex = "#A07600";
	internal const string MistLavenderStrokeLightHex = "#6E5299";

	// Layout & spacing constants (4px base grid)
	internal const double Space1 = 4;
	internal const double Space2 = 8;
	internal const double Space3 = 12;
	internal const double Space4 = 16;
	internal const double Space5 = 20;
	internal const double Space6 = 24;
	internal const double Space7 = 28;
	internal const double Space8 = 32;
	internal const double Space10 = 40;
	internal const double Space12 = 48;
	internal const double Space16 = 64;

	internal const double SidebarCollapsedWidth = 80;
	internal const double SidebarExpandedWidth = 224;
	internal const double TitleBarHeight = 56;
	internal const double ContentPadding = 28;
	internal const double CardGap = 16;
	internal const double CardPadding = 20;
	internal const double TableRowHeight = 48;
	internal const double PrimaryButtonHeight = 40;
	internal const double InputHeight = 40;
	internal const double IconButtonSize = 40;

	// Corner radii
	internal static readonly CornerRadius RadiusMetricCard = new CornerRadius(18);
	internal static readonly CornerRadius RadiusPanel = new CornerRadius(16);
	internal static readonly CornerRadius RadiusDialog = new CornerRadius(20);
	internal static readonly CornerRadius RadiusButton = new CornerRadius(10);
	internal static readonly CornerRadius RadiusInput = new CornerRadius(10);
	internal static readonly CornerRadius RadiusTooltip = new CornerRadius(8);
	internal static readonly CornerRadius RadiusBadge = new CornerRadius(6);

	// Motion durations (ms) — collapsed to zero when reduced motion is active
	internal const int MotionButtonHoverMs = 120;
	internal const int MotionButtonPressMs = 80;
	internal const int MotionNavMs = 180;
	internal const int MotionPageMs = 200;
	internal const int MotionThemeMs = 250;
	internal const int MotionDialogMs = 180;
	internal const int MotionDrawerMs = 240;
	internal const int MotionProgressMs = 300;
	internal const int MotionChartMs = 400;

	// Active theme state
	private static string _themeMode = "System"; // System | Light | Dark
	private static bool _isDark;
	private static bool _reducedMotion;
	private static bool _listeningToSystem;
	private static bool _wasHighContrast;

	internal static event EventHandler ThemeChanged;

	internal static string ThemeMode { get { return _themeMode; } }
	internal static bool IsDark { get { return _isDark; } }
	internal static bool IsHighContrast { get { return SystemParameters.HighContrast; } }
	internal static bool ReducedMotion
	{
		get { return _reducedMotion || !SystemParameters.ClientAreaAnimation; }
		set { _reducedMotion = value; }
	}

	internal static TimeSpan EffectiveDuration(int ms)
	{
		return ReducedMotion ? TimeSpan.Zero : TimeSpan.FromMilliseconds(ms);
	}

	internal static void Initialize(string preferredMode, bool reducedMotion)
	{
		_reducedMotion = reducedMotion;
		_themeMode = NormalizeMode(preferredMode);
		_isDark = ResolveIsDark(_themeMode);
		_wasHighContrast = SystemParameters.HighContrast;
		ApplyResources(_isDark);

		if (!_listeningToSystem)
		{
			_listeningToSystem = true;
			try
			{
				SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
			}
			catch { }
		}
	}

	internal static void Shutdown()
	{
		if (_listeningToSystem)
		{
			_listeningToSystem = false;
			try
			{
				SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
			}
			catch { }
		}
	}

	internal static void SetThemeMode(string mode)
	{
		string normalized = NormalizeMode(mode);
		bool dark = ResolveIsDark(normalized);
		_themeMode = normalized;
		_isDark = dark;
		ApplyResources(dark);
		EventHandler handler = ThemeChanged;
		if (handler != null)
			handler(null, EventArgs.Empty);
	}

	internal static string NormalizeMode(string mode)
	{
		if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) return "Light";
		if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase)) return "Dark";
		return "System";
	}

	internal static bool IsSystemDarkTheme()
	{
		try
		{
			object val = Registry.GetValue(
				@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
				"AppsUseLightTheme",
				1);
			if (val is int)
				return ((int)val) == 0;
		}
		catch { }
		return false;
	}

	internal static bool ResolveIsDark(string mode)
	{
		if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase)) return true;
		if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase)) return false;
		return IsSystemDarkTheme();
	}

	private static void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
	{
		bool hcNow = SystemParameters.HighContrast;
		bool hcChanged = hcNow != _wasHighContrast;
		if (!hcChanged && _themeMode != "System")
			return;
		Application app = Application.Current;
		if (app == null)
			return;
		app.Dispatcher.BeginInvoke(new Action(delegate
		{
			bool nextDark = ResolveIsDark(_themeMode);
			bool currentHc = SystemParameters.HighContrast;
			if (nextDark != _isDark || currentHc != _wasHighContrast)
			{
				_isDark = nextDark;
				_wasHighContrast = currentHc;
				ApplyResources(nextDark);
				EventHandler handler = ThemeChanged;
				if (handler != null)
					handler(null, EventArgs.Empty);
			}
		}));
	}

	internal static void ApplyResources(bool dark)
	{
		Application app = Application.Current;
		if (app == null)
			return;
		ApplyToDictionary(app.Resources, dark);
	}

	internal static void ApplyToDictionary(ResourceDictionary dict, bool dark)
	{
		if (dict == null)
			return;

		// Fixed pastel brand accents (always paired with dark foreground text)
		SetBrush(dict, "BrandPowderBlueBrush", PowderBlueHex);
		SetBrush(dict, "BrandSoftSageBrush", SoftSageHex);
		SetBrush(dict, "BrandButterYellowBrush", ButterYellowHex);
		SetBrush(dict, "BrandMistLavenderBrush", MistLavenderHex);
		SetBrush(dict, "BrandCardInkBrush", CarbonBlackHex);
		SetBrush(dict, "BrandCardSubInkBrush", "#3A3C42");

		// Chart strokes calibrated for readable contrast on active theme background
		if (dark)
		{
			SetBrush(dict, "ChartCapacityBrush", "#A8C9EB");
			SetBrush(dict, "ChartAvailableBrush", "#A8DAB3");
			SetBrush(dict, "ChartWarningBrush", "#FFE18B");
			SetBrush(dict, "ChartGrowthBrush", "#CCB8E8");
		}
		else
		{
			SetBrush(dict, "ChartCapacityBrush", PowderBlueStrokeLightHex);
			SetBrush(dict, "ChartAvailableBrush", SoftSageStrokeLightHex);
			SetBrush(dict, "ChartWarningBrush", ButterYellowStrokeLightHex);
			SetBrush(dict, "ChartGrowthBrush", MistLavenderStrokeLightHex);
		}

		if (SystemParameters.HighContrast)
		{
			dict["BgBrush"] = SystemColors.WindowBrush;
			dict["SidebarBrush"] = SystemColors.WindowBrush;
			dict["SurfacePrimaryBrush"] = SystemColors.WindowBrush;
			dict["SurfaceSecondaryBrush"] = SystemColors.ControlBrush;
			dict["SurfaceElevatedBrush"] = SystemColors.WindowBrush;
			dict["HoverBrush"] = SystemColors.HighlightBrush;
			dict["PressedBrush"] = SystemColors.HighlightBrush;
			dict["SelectedBrush"] = SystemColors.HighlightBrush;
			dict["TextPrimaryBrush"] = SystemColors.WindowTextBrush;
			dict["TextSecondaryBrush"] = SystemColors.WindowTextBrush;
			dict["TextMutedBrush"] = SystemColors.GrayTextBrush;
			dict["BorderSubtleBrush"] = SystemColors.WindowFrameBrush;
			dict["BorderStrongBrush"] = SystemColors.WindowTextBrush;
			dict["PrimaryBtnBgBrush"] = SystemColors.HighlightBrush;
			dict["PrimaryBtnHoverBrush"] = SystemColors.HighlightBrush;
			dict["PrimaryBtnFgBrush"] = SystemColors.HighlightTextBrush;
			dict["NavActiveBgBrush"] = SystemColors.HighlightBrush;
			dict["NavActiveFgBrush"] = SystemColors.HighlightTextBrush;
			dict["FocusRingBrush"] = SystemColors.HighlightBrush;
			dict["DisabledFgBrush"] = SystemColors.GrayTextBrush;
			dict["SuccessFgBrush"] = SystemColors.WindowTextBrush;
			dict["SuccessBgBrush"] = SystemColors.ControlBrush;
			dict["WarningFgBrush"] = SystemColors.WindowTextBrush;
			dict["WarningBgBrush"] = SystemColors.ControlBrush;
			dict["CriticalFgBrush"] = SystemColors.WindowTextBrush;
			dict["CriticalBgBrush"] = SystemColors.ControlBrush;
			dict["InfoFgBrush"] = SystemColors.WindowTextBrush;
			dict["InfoBgBrush"] = SystemColors.ControlBrush;
			dict["BrandMarkBrush"] = SystemColors.WindowTextBrush;
			dict["InputBgBrush"] = SystemColors.WindowBrush;
			dict["BarTrackBrush"] = SystemColors.ControlBrush;
			dict["ScrollThumbBrush"] = SystemColors.ControlDarkBrush;
			dict["ScrollThumbHoverBrush"] = SystemColors.HighlightBrush;
			dict["FolderBlueBrush"] = SystemColors.ControlBrush;
			dict["FolderSageBrush"] = SystemColors.ControlBrush;
			dict["FolderYellowBrush"] = SystemColors.ControlBrush;
			dict["FolderLavenderBrush"] = SystemColors.ControlBrush;
			dict["ScrimBrush"] = FreezeBrush(new SolidColorBrush(Color.FromArgb(190, 0, 0, 0)));
			dict["BgColor"] = SystemColors.WindowColor;
			dict["SurfacePrimaryColor"] = SystemColors.WindowColor;
			dict["TextPrimaryColor"] = SystemColors.WindowTextColor;
			dict["BorderSubtleColor"] = SystemColors.WindowFrameColor;
			return;
		}

		if (dark)
		{
			// Carbon Dark Theme
			SetBrush(dict, "BgBrush", "#191A1D");
			SetBrush(dict, "SidebarBrush", "#232426");
			SetBrush(dict, "SurfacePrimaryBrush", "#222326");
			SetBrush(dict, "SurfaceSecondaryBrush", "#27282B");
			SetBrush(dict, "SurfaceElevatedBrush", "#2B2C30");
			SetBrush(dict, "HoverBrush", "#343539");
			SetBrush(dict, "PressedBrush", "#3C3D42");
			SetBrush(dict, "SelectedBrush", "#404145");
			SetBrush(dict, "TextPrimaryBrush", "#F5F5F3");
			SetBrush(dict, "TextSecondaryBrush", "#B6B7BC");
			SetBrush(dict, "TextMutedBrush", "#999BA2");
			SetBrush(dict, "BorderSubtleBrush", "#38393E");
			SetBrush(dict, "BorderStrongBrush", "#55565C");
			SetBrush(dict, "PrimaryBtnBgBrush", "#F8F6EE");
			SetBrush(dict, "PrimaryBtnHoverBrush", "#FFFFFF");
			SetBrush(dict, "PrimaryBtnFgBrush", "#17181A");
			SetBrush(dict, "NavActiveBgBrush", "#F5F5F3");
			SetBrush(dict, "NavActiveFgBrush", "#191A1D");
			SetBrush(dict, "FocusRingBrush", "#B9D8FA");
			SetBrush(dict, "DisabledFgBrush", "#77797F");
			SetBrush(dict, "SuccessFgBrush", "#A8DAB3");
			SetBrush(dict, "SuccessBgBrush", "#203326");
			SetBrush(dict, "WarningFgBrush", "#FFE18B");
			SetBrush(dict, "WarningBgBrush", "#352E1B");
			SetBrush(dict, "CriticalFgBrush", "#FF9C9C");
			SetBrush(dict, "CriticalBgBrush", "#3B2223");
			SetBrush(dict, "InfoFgBrush", "#B9D8FA");
			SetBrush(dict, "InfoBgBrush", "#1F2B38");
			SetBrush(dict, "BrandMarkBrush", "#F5F5F3");
			SetBrush(dict, "InputBgBrush", "#1E1F22");
			SetBrush(dict, "BarTrackBrush", "#38393E");
			SetBrush(dict, "ScrollThumbBrush", "#4A4B52");
			SetBrush(dict, "ScrollThumbHoverBrush", "#66676F");
			SetBrush(dict, "FolderBlueBrush", "#D6E5F5");
			SetBrush(dict, "FolderSageBrush", "#DFECD6");
			SetBrush(dict, "FolderYellowBrush", "#FFF1BC");
			SetBrush(dict, "FolderLavenderBrush", "#E9DDF5");
			dict["ScrimBrush"] = FreezeBrush(new SolidColorBrush(Color.FromArgb(165, 10, 11, 13)));
			dict["BgColor"] = ParseColor("#191A1D");
			dict["SurfacePrimaryColor"] = ParseColor("#222326");
			dict["TextPrimaryColor"] = ParseColor("#F5F5F3");
			dict["BorderSubtleColor"] = ParseColor("#38393E");
		}
		else
		{
			// Porcelain Light Theme
			SetBrush(dict, "BgBrush", "#F7F8F6");
			SetBrush(dict, "SidebarBrush", "#EFF1EE");
			SetBrush(dict, "SurfacePrimaryBrush", "#FFFFFF");
			SetBrush(dict, "SurfaceSecondaryBrush", "#F8F9F7");
			SetBrush(dict, "SurfaceElevatedBrush", "#FFFFFF");
			SetBrush(dict, "HoverBrush", "#F0F1EF");
			SetBrush(dict, "PressedBrush", "#E4E6E3");
			SetBrush(dict, "SelectedBrush", "#E5EEE8");
			SetBrush(dict, "TextPrimaryBrush", "#191A1D");
			SetBrush(dict, "TextSecondaryBrush", "#51545A");
			SetBrush(dict, "TextMutedBrush", "#686C73");
			SetBrush(dict, "BorderSubtleBrush", "#E6E8E5");
			SetBrush(dict, "BorderStrongBrush", "#CFD2CF");
			SetBrush(dict, "PrimaryBtnBgBrush", "#191A1D");
			SetBrush(dict, "PrimaryBtnHoverBrush", "#2B2D32");
			SetBrush(dict, "PrimaryBtnFgBrush", "#FFFFFF");
			SetBrush(dict, "NavActiveBgBrush", "#191A1D");
			SetBrush(dict, "NavActiveFgBrush", "#FFFFFF");
			SetBrush(dict, "FocusRingBrush", "#315E91");
			SetBrush(dict, "DisabledFgBrush", "#92968F");
			SetBrush(dict, "SuccessFgBrush", "#276640");
			SetBrush(dict, "SuccessBgBrush", "#E6F2E9");
			SetBrush(dict, "WarningFgBrush", "#805500");
			SetBrush(dict, "WarningBgBrush", "#FFF5D6");
			SetBrush(dict, "CriticalFgBrush", "#B42324");
			SetBrush(dict, "CriticalBgBrush", "#FCEAEA");
			SetBrush(dict, "InfoFgBrush", "#234F7E");
			SetBrush(dict, "InfoBgBrush", "#E8F0FA");
			SetBrush(dict, "BrandMarkBrush", "#191A1D");
			SetBrush(dict, "InputBgBrush", "#FFFFFF");
			SetBrush(dict, "BarTrackBrush", "#E6E8E5");
			SetBrush(dict, "ScrollThumbBrush", "#C7CAC6");
			SetBrush(dict, "ScrollThumbHoverBrush", "#A2A6A1");
			SetBrush(dict, "FolderBlueBrush", "#7FA8D4");
			SetBrush(dict, "FolderSageBrush", "#8BB883");
			SetBrush(dict, "FolderYellowBrush", "#D6B049");
			SetBrush(dict, "FolderLavenderBrush", "#A48AC6");
			dict["ScrimBrush"] = FreezeBrush(new SolidColorBrush(Color.FromArgb(120, 25, 26, 29)));
			dict["BgColor"] = ParseColor("#F7F8F6");
			dict["SurfacePrimaryColor"] = ParseColor("#FFFFFF");
			dict["TextPrimaryColor"] = ParseColor("#191A1D");
			dict["BorderSubtleColor"] = ParseColor("#E6E8E5");
		}
	}

	internal static Color ParseColor(string hex)
	{
		return (Color)ColorConverter.ConvertFromString(hex);
	}

	internal static SolidColorBrush BrushFromHex(string hex)
	{
		return FreezeBrush(new SolidColorBrush(ParseColor(hex)));
	}

	internal static Brush GetBrush(string key)
	{
		Application app = Application.Current;
		if (app != null && app.Resources.Contains(key))
		{
			Brush b = app.Resources[key] as Brush;
			if (b != null) return b;
		}
		return Brushes.Transparent;
	}

	internal static Color GetColor(string key)
	{
		SolidColorBrush sb = GetBrush(key) as SolidColorBrush;
		if (sb != null) return sb.Color;
		return Colors.Transparent;
	}

	private static void SetBrush(ResourceDictionary dict, string key, string hex)
	{
		dict[key] = BrushFromHex(hex);
	}

	private static SolidColorBrush FreezeBrush(SolidColorBrush b)
	{
		if (b.CanFreeze) b.Freeze();
		return b;
	}

	// WCAG 2.1 relative luminance and contrast ratio (used by automated tests and accessibility checks)
	internal static double RelativeLuminance(Color c)
	{
		double r = SrgbToLinear(c.R / 255.0);
		double g = SrgbToLinear(c.G / 255.0);
		double b = SrgbToLinear(c.B / 255.0);
		return 0.2126 * r + 0.7152 * g + 0.0722 * b;
	}

	internal static double ContrastRatio(string hexA, string hexB)
	{
		double l1 = RelativeLuminance(ParseColor(hexA));
		double l2 = RelativeLuminance(ParseColor(hexB));
		double hi = Math.Max(l1, l2);
		double lo = Math.Min(l1, l2);
		return (hi + 0.05) / (lo + 0.05);
	}

	private static double SrgbToLinear(double channel)
	{
		if (channel <= 0.03928)
			return channel / 12.92;
		return Math.Pow((channel + 0.055) / 1.055, 2.4);
	}

	internal static string[] PastelFolderKeys()
	{
		return new string[] { "FolderBlueBrush", "FolderSageBrush", "FolderYellowBrush", "FolderLavenderBrush" };
	}

	internal static Brush OnboardingGradientBrush(bool dark)
	{
		LinearGradientBrush g = new LinearGradientBrush();
		g.StartPoint = new Point(0, 0);
		g.EndPoint = new Point(1, 1);
		if (dark)
		{
			g.GradientStops.Add(new GradientStop(Color.FromRgb(0x1D, 0x24, 0x2D), 0.0));
			g.GradientStops.Add(new GradientStop(Color.FromRgb(0x1D, 0x25, 0x20), 0.35));
			g.GradientStops.Add(new GradientStop(Color.FromRgb(0x24, 0x22, 0x1D), 0.68));
			g.GradientStops.Add(new GradientStop(Color.FromRgb(0x24, 0x20, 0x2B), 1.0));
		}
		else
		{
			g.GradientStops.Add(new GradientStop(ParseColor("#E3EEF9"), 0.0));
			g.GradientStops.Add(new GradientStop(ParseColor("#E7F2E2"), 0.38));
			g.GradientStops.Add(new GradientStop(ParseColor("#FFF6D4"), 0.70));
			g.GradientStops.Add(new GradientStop(ParseColor("#EFE6F8"), 1.0));
		}
		g.Freeze();
		return g;
	}
}
