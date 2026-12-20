# Changelog

All notable changes to Storage Watch are documented in this file.

## [3.0.0]

- Introduced the WPF dashboard, guided recovery, sample mode, offline tutorials and keyboard zoom.
- Added per-drive warnings and improved history comparisons, sample isolation and cleanup confirmation.
- Aligned the executable, tray icons and in-app logo with the approved four-quadrant mark.
- Preserved the existing monitoring command and portable data layout for upgrades.

## [3.0.0-rc.3]

### Security & Sample Mode Isolation
- **Centralized `AppExecutionContext`** (`Normal` / `Sample` / `IsolatedTest`) enforcing strict boundaries at the service and persistence layers with a monotonically increasing `Generation` counter.
- Blocked production writes, scans, scheduled task queries/modifications, Recycle Bin calls, Explorer launches, and data-folder access while in Sample Mode across `AppServices`, `SchedulerService`, `TrayService`, `SettingsView`, `OnboardingView`, `CleanupCenterView`, `RecoveryWizardView`, `ExplorerView`, `DuplicateFinderView`, `DeveloperStorageView`, `HistoryView`, `AnalyticsView`, and `DashboardView`.
- Cloned onboarding settings in Sample Mode, saved/restored `ThemeMode`/`ReducedMotion`/`SidebarExpanded` on exit, blocked entering Sample Mode during active scans, and discarded stale async callbacks (including `SettingsView.ConfigureScheduledTask` and `RefreshLiveSchedulerStatusAsync`) using generation checks.
- Fixed `previous.tsv` clobber bug in `AppServices.RunDiskScan` — `Scan.Run`'s atomic `File.Replace` now rotates `previous.tsv` only after a successful, non-cancelled scan.
- Hardened `Policy.Local` (rejects `.` and `..` segments, canonicalizes via `Path.GetFullPath`, checks cloud placeholders up the ancestor chain) and `Policy.Eligible` (handles `null` roots safely).
- Aligned `ConfirmationDialog` simulated preview mode with a neutral `"Simulate action"` button, `"Simulated preview — nothing is moved or deleted."` footer note, non-scrolling layout, and proper `ShowSimulatedConfirmation` outcome handling in `RecoveryWizardView` while keeping `ShowConfirmation` returning `false` for simulated dialogs.

### Storage Accuracy & History
- Checked cloud placeholders **before** `REPARSE_POINT` for both files and directories in `Scan.cs` and `Duplicates.cs`, and added post-`CreateFile` handle attribute re-verification to prevent TOCTOU hydration/reparse swaps.
- Replaced mutable static scan state in `Scan.cs` with per-run `ScanState`; made folder matching case-insensitive and UNC-safe.
- Fixed `History.ListSnapshots` double-counting by summing deduplicated `Drive` rows (falling back to depth-0 `Folder` rows).
- Switched forecast regression to mean-centered OLS requiring ≥ 3 distinct calendar days and ≥ 2 days span; time-gated sudden-drop detection to 7 days; added `SafeAbs(long)` for `long.MinValue` (also applied in `AppServices.FormatSignedBytes`).
- Protected folders directly containing `.sqlite`, `.sqlite3`, `.db`, `.mdf`, `.ldf`, or virtual disks in `DevIntel.cs`, and aligned `AutoCleanupEligible = false` for artifact kinds unsupported by `Policy.Eligible`.

### Windows Integration, Usability & Accessibility
- Added per-user single-instance GUI mutex (`Local\StorageWatchUI`), launched UI out-of-process from `/check`, and added clean exit disposal (`MainWindow.DisposeForExit`).
- Hardened `schedule.ps1` and `SchedulerService.cs`: no longer swallows `Get-ScheduledTask` errors, converts UTC/offset `StartBoundary` to local time, preserves custom trigger minutes (e.g. `09:30`) unless the user explicitly changes the hour, runs PowerShell asynchronously with UTF-8 encoding and timeout kill, and displays live Task Scheduler status in Settings → Monitoring.
- Updated `TrayService.cs` to follow the Windows taskbar theme (`SystemUsesLightTheme`) and High Contrast, and fixed an unmanaged `HICON` leak in `BrandAssets.cs`.
- Defaulted fresh `Settings.ScheduledMonitoringEnabled` to `false` (explicit opt-in), improved `OnboardingView` (deferred saves until Finish, cached Back state, `Escape` handling, plain-language copy), and upgraded `HelpContent.Search` with everyday synonyms and ranked partial-token fallback (**13/13** everyday questions verified).
- Added a **13th glossary entry** (`GiB (vs Windows GB)`), fixed `TutorialEngine` spotlight mappings (`alerts` → `settings.monitoring`, `step-dev-dups` → `Duplicates`/`nav.duplicates`), removed side effects from `SettingsView.GetSpotlightTarget`, and dynamically resolved all version badges to `3.0.0-rc.3`.
- Added placeholder text and accessible naming to the Dashboard folder search field, converted `TitleBar` search trigger to a focusable `Button`, added `SwComboBox` keyboard focus ring, fixed High Contrast token restoration in `DesignTokens.cs`, and preserved `ZoomHost` (`Ctrl+`/`Ctrl-` 80%–150% UI zoom).
- Hardened `scripts/upgrade-local.ps1` (millisecond+GUID backup/stage uniqueness, regular-file `-InstallDir` rejection, clean-install rollback cleanup) and `scripts/package-release.ps1` (strict manifest check, `storagewatch.portable`/`backup-*` guards, default `3.0.0-rc.3`).
- Removed unused `WindowsFormsIntegration.dll` reference from `build.ps1`.
- Added `tests/Rc3Tests.cs` (**42** new checks + **7** `ZoomHost` checks; total **330 passing**).

## [3.0.0-rc.2]

### Added
- **6-step Guided Storage Recovery Wizard (`Help me free up space`)**: Location → Focus → Indeterminate Scan → Explained Grouped Findings (no double-counting) → Item Review → Confirmation & Measured Results.
- **Isolated Sample Data Mode (`Try with sample data`)**: Pure in-memory realistic environment (`C:\Sample\...` / `D:\Sample\...`) with prominent banner; blocks real cleanup, Explorer launches, settings writes, and scheduler changes.
- **Action-oriented Dashboard:** Clickable KPI cards, evidence-backed **What needs attention** recommendation strip, compact Quick Actions, split **Scan now** options menu, and post-scan completion summary banner.
- **In-app Allowed Project Folders manager** in Review cleanup (`cleanup-roots.txt`) with strict validation blocking drive roots, UserProfile, and OS directories.
- **Explicit eligibility reasons** on every ineligible cleanup item (never unexplained disabled actions).
- **12-term Storage Measurement Glossary**, everyday help search synonyms (`disk full`, `remove junk`, `free space`, `slow scan`, `turn off notifications`), direct article actions, and contextual `F1` topic routing.
- **Scheduler compatibility (`schedule.ps1` + `SchedulerService.cs`):** Discovers and reuses existing legacy tasks (such as `Storage Watch - C and D`), preserves trigger time and enabled state, prevents duplicate SID-based tasks, and adds `Status` / `Preview` modes.
- **Assembly version metadata** (`3.0.0.0` / `3.0.0-rc.2`).
- **47 new RC.2 automated checks** (total **281 passing**).

### Fixed
- Aggregate **Available space** card no longer claims `Low space` overall when only one individual drive is low (now shows `39.4% free across 2 drives · 1 needs attention`).
- Navigation rail now defaults to **expanded (`224px`)** with plain-language groups (`OVERVIEW`, `ANALYZE`, `MANAGE`, `PREFERENCES`) for first-time discoverability.
- Fixed tutorial spotlight cutout calculation (`TutorialEngine.cs`) so dimmed scrim cutouts frame live controls reliably without covering them.
- Upgraded `scripts/upgrade-local.ps1` to perform manifest-driven staged deployment of EXE, fonts, brand icons, scripts, licenses, and docs with SHA-256 verification, full backup, and automatic rollback on failure.
- Adjusted Dashboard KPI grid breakpoint (`< 1100px` → 2×2) to prevent truncation at `1024×640`.

### Removed
- Removed 5 superseded WinForms UI source files (`src/Watch.cs`, `src/Inspector.cs`, `src/SettingsDialog.cs`, `src/Treemap.cs`, `src/TrendChart.cs`), preserved in the `v2.0.0` tag and Git history.

## [3.0.0-rc.1]

### Added
- Complete brand identity and design system (`docs/design-system/`), including editable SVG logo variants, multi-resolution `StorageWatch.ico` (16–256 px), theme-aware tray icons, `logo-geometry.json`, machine-readable `tokens.json`, and GitHub social preview.
- Bundled static **Geist** and **Geist Mono** fonts (loaded privately from `fonts/` without global OS installation) plus 61 local **Lucide** vector icons.
- Native WPF presentation layer compiled with inbox .NET Framework 4.8 `csc.exe` (zero external runtime or NuGet dependencies).
- Carbon Dark (`#191A1D`) and Porcelain Light (`#F7F8F6`) themes with **Follow system** synchronization, Windows High Contrast adaptation, and reduced-motion support.
- Custom native `WindowChrome` shell with approved logo, global search palette (`Ctrl+K`), notification indicator, collapsible navigation rail (`80px` / `224px`), keyboard shortcuts, and opt-in system tray bridge.
- Redesigned screens: **Overview**, **Storage Explorer** (with squarified treemap & details drawer), **Analytics** (with historical trend chart, forecast dashed line, demo preview, and accessible data table), **Developer Storage** (expandable ecosystem groups), **Duplicate Finder** (opt-in SHA-256), **Cleanup Center** (custom accessible Recycle Bin confirmation dialog), **History** (snapshot comparison), **Settings** (9 grouped sections with visual theme swatches), and **Help & Tutorials**.
- 5-step first-launch pastel gradient onboarding wizard and dismissible upgrade welcome banner for existing v2.0.0 users.
- Interactive spotlight tutorial engine with a 10-step main guided tour (using isolated simulated cleanup confirmation and reversible theme preview) and 8 contextual replayable mini-tours.
- 20 searchable offline help articles, keyboard shortcuts reference, privacy commitments, release history, and third-party notices.
- 85 new automated v3.0 checks in `tests/V3Tests.cs` (total **234 passing checks**).

### Preserved
- All 7 core storage engine files (`Analysis.cs`, `DevIntel.cs`, `Duplicates.cs`, `History.cs`, `Policy.cs`, `Scan.cs`, `Settings.cs`), `/check` scheduled task contract, `Local\StorageWatchReport` mutex, portable `StorageWatch.portable` mode, `cleanup-roots.txt` allowlist, `monitored-drives.txt`, and `folders.tsv` / `history-free.tsv` formats.
- Read-only default scanning, Recycle-Bin-only cleanup, TOCTOU eligibility revalidation, and CSV formula-injection neutralization.

### Changed
- `Settings.cs` extended backward-compatibly with v3 presentation, onboarding, and tutorial keys; existing v2.0.0 `DarkMode=true` automatically migrates to `ThemeMode=Dark`.
- `benchmarks\run-benchmark.ps1` updated to include `src\Settings.cs`.
- `scripts\package-release.ps1` updated to bundle `fonts\`, `brand\`, `LUCIDE-LICENSE.txt`, and `user-guide.md`.

## [2.0.0]

- Added WinForms dashboard, folder analyzer (`Inspector`), squarified treemap, free-space trend chart, OLS forecasting, developer artifact intelligence (`DevIntel`), opt-in SHA-256 duplicate finder, settings dialog, portable mode, and 149 automated checks.

## [1.0.0]

- Initial local Windows disk usage watcher with scheduled `/check` reporting and Recycle-Bin-only allowlisted cleanup.
