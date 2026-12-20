using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

[assembly: AssemblyTitle("Storage Watch")]
[assembly: AssemblyDescription("Offline-first Windows storage monitor and safe cleanup assistant.")]
[assembly: AssemblyProduct("Storage Watch")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.0")]
[assembly: AssemblyInformationalVersion("3.0.0-rc.3")]

// Entry point for Storage Watch v3.0.
// Preserves the exact /check scheduled task contract from v2.0.0 with zero destructive behavior.
internal static class StorageWatchApp
{
	[STAThread]
	internal static void Main(string[] args)
	{
		try
		{
			Directory.CreateDirectory(Scan.home);
			Settings settings = Settings.Load();
			AppServices.MigrateLegacyStatusIfNeeded(settings);
			List<DriveMetric> drives = AppServices.MeasureDrives(settings, false);

			if (args != null && args.Any(a => string.Equals(a, "/check", StringComparison.OrdinalIgnoreCase)))
			{
				RunScheduledCheck(settings, drives);
				return;
			}

			LaunchWpfApplication(settings, drives);
		}
		catch (Exception ex)
		{
			Environment.ExitCode = 1;
			try
			{
				MessageBox.Show(ex.Message, "Storage Watch", MessageBoxButton.OK, MessageBoxImage.Error);
			}
			catch
			{
				Console.Error.WriteLine(ex.Message);
			}
		}
	}

	private static void RunScheduledCheck(Settings settings, List<DriveMetric> drives)
	{
		AppServices.RecordLegacyStatus(drives);
		History.RecordCurrentFreeSpace(settings.FreeSpaceLogDays);

		bool due = !File.Exists(Scan.file) ||
			File.GetLastWriteTime(Scan.file).Date <= DateTime.Today.AddDays(-settings.ScanIntervalDays);

		if (due)
		{
			try
			{
				AppServices.RunDiskScan(settings, System.Threading.CancellationToken.None, null);
				drives = AppServices.MeasureDrives(settings, false);
			}
			catch (InvalidOperationException)
			{
				// Another scan is already running — skip duplicate background scan safely.
			}
		}

		bool lowSpace = drives.Any(d => d.LowSpace);
		bool suddenDrop = false;
		string suddenDetail = string.Empty;
		List<History.FreeSample> allSamples = History.LoadFreeSamples();
		for (int i = 0; i < drives.Count; i++)
		{
			DriveMetric dm = drives[i];
			if (!dm.Ready) continue;
			History.TrendResult tr = History.AnalyzeTrend(dm.Root, allSamples, settings.SuddenDropGiB);
			if (tr.SuddenDropDetected)
			{
				suddenDrop = true;
				suddenDetail = string.Format(CultureInfo.InvariantCulture,
					"Sudden free-space drop on {0} ({1:F1} GiB).", dm.Root, tr.RecentDropGiB);
				break;
			}
		}

		bool cooldownElapsed = !File.Exists(AppServices.NoticePath) ||
			File.GetLastWriteTime(AppServices.NoticePath).Date <= DateTime.Today.AddDays(-settings.NotificationCooldownDays);
		bool quietNow = settings.IsQuietHour(DateTime.Now);
		bool shouldNotify = !quietNow && (due || ((lowSpace || suddenDrop) && cooldownElapsed));

		if (!shouldNotify)
			return;

		string summary = AppServices.FormatDriveSummaryLine(drives);
		try
		{
			Policy.WriteTextAtomic(AppServices.NoticePath, summary + Environment.NewLine, new System.Text.UTF8Encoding(false));
		}
		catch { }

		string headline = due
			? "Scheduled storage report is ready."
			: suddenDrop
				? suddenDetail
				: "You're running low on space.";

		MessageBoxResult open = MessageBox.Show(
			headline + Environment.NewLine + Environment.NewLine + summary + Environment.NewLine + Environment.NewLine + "Open Storage Watch now?",
			"Storage Watch",
			MessageBoxButton.YesNo,
			MessageBoxImage.Information,
			MessageBoxResult.No);

		if (open == MessageBoxResult.Yes)
		{
			try
			{
				string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
				System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
			}
			catch
			{
				LaunchWpfApplication(settings, drives);
			}
		}
	}

	private static void LaunchWpfApplication(Settings settings, List<DriveMetric> initialDrives)
	{
		bool createdNew;
		using (System.Threading.Mutex uiMutex = new System.Threading.Mutex(true, @"Local\StorageWatchUI", out createdNew))
		{
			if (!createdNew)
			{
				MessageBox.Show("Storage Watch is already open.", "Storage Watch", MessageBoxButton.OK, MessageBoxImage.Information);
				return;
			}

			Application app = new Application();
			app.ShutdownMode = ShutdownMode.OnMainWindowClose;

			// Initialize theme resources and Geist fonts BEFORE creating any window to prevent dark-mode white flash.
			BrandFonts.EnsureInitialized();
			DesignTokens.Initialize(settings.ThemeMode, settings.ReducedMotion);
			ControlStyles.Register(app.Resources);

			MainWindow window = new MainWindow(settings, initialDrives);
			app.MainWindow = window;
			app.SessionEnding += delegate { window.DisposeForExit(); DesignTokens.Shutdown(); };
			app.Exit += delegate { window.DisposeForExit(); DesignTokens.Shutdown(); };
			app.Run(window);
		}
	}
}
