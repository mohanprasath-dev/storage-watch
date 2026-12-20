using System;
using System.IO;
using System.Windows.Media;

// Loads locally bundled Geist and Geist Mono static TTF fonts privately (no global OS install),
// with Segoe UI Variable and Segoe UI fallbacks for offline reliability on every Windows version.
internal static class BrandFonts
{
	private static FontFamily _ui;
	private static FontFamily _mono;
	private static bool _initialized;

	internal static FontFamily Ui
	{
		get
		{
			EnsureInitialized();
			return _ui;
		}
	}

	internal static FontFamily Mono
	{
		get
		{
			EnsureInitialized();
			return _mono;
		}
	}

	internal static bool IsGeistLoaded { get; private set; }
	internal static bool IsGeistMonoLoaded { get; private set; }
	internal static string FontsDirectory { get; private set; }

	internal static void EnsureInitialized()
	{
		if (_initialized)
			return;
		_initialized = true;

		string baseDir = AppDomain.CurrentDomain.BaseDirectory;
		string[] candidates = new string[]
		{
			Path.Combine(baseDir, "fonts"),
			Path.Combine(baseDir, "assets", "fonts"),
			Path.Combine(baseDir, "..", "assets", "fonts")
		};

		string foundDir = null;
		for (int i = 0; i < candidates.Length; i++)
		{
			try
			{
				string full = Path.GetFullPath(candidates[i]);
				if (Directory.Exists(full) && File.Exists(Path.Combine(full, "Geist-Regular.ttf")))
				{
					foundDir = full;
					break;
				}
			}
			catch (IOException) { }
			catch (ArgumentException) { }
		}

		FontsDirectory = foundDir ?? string.Empty;

		if (!string.IsNullOrEmpty(foundDir))
		{
			try
			{
				string uriDir = new Uri(foundDir.TrimEnd('\\') + "\\").AbsoluteUri;
				_ui = new FontFamily(uriDir + "#Geist, Segoe UI Variable Text, Segoe UI Variable, Segoe UI");
				IsGeistLoaded = true;
			}
			catch
			{
				_ui = new FontFamily("Segoe UI Variable Text, Segoe UI Variable, Segoe UI");
			}

			try
			{
				if (File.Exists(Path.Combine(foundDir, "GeistMono-Regular.ttf")))
				{
					string uriDir = new Uri(foundDir.TrimEnd('\\') + "\\").AbsoluteUri;
					_mono = new FontFamily(uriDir + "#Geist Mono, Cascadia Mono, Consolas");
					IsGeistMonoLoaded = true;
				}
				else
				{
					_mono = new FontFamily("Cascadia Mono, Consolas");
				}
			}
			catch
			{
				_mono = new FontFamily("Cascadia Mono, Consolas");
			}
		}
		else
		{
			_ui = new FontFamily("Segoe UI Variable Text, Segoe UI Variable, Segoe UI");
			_mono = new FontFamily("Cascadia Mono, Consolas");
		}
	}
}
