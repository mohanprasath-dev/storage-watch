# Changelog

All notable changes to Storage Watch are documented in this file.

## [3.0.0-rc.1] — Unreleased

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
