# Storage Watch — Architecture

> Reflects the current Storage Watch v3.0.0-rc.3 WPF architecture on .NET Framework 4.8 (`src/`, `assets/`, `scripts/`, `build.ps1`). The superseded v2.0 WinForms UI files (`Watch.cs`, `Inspector.cs`, `SettingsDialog.cs`, `Treemap.cs`, `TrendChart.cs`) were removed in v3.0.0-rc.2 and remain preserved in the `v2.0.0` Git tag.

---

## 1. Runtime & Build Architecture

Storage Watch runs on **Windows 10/11 (64-bit)** using **WPF on inbox .NET Framework 4.8**, compiled offline with the built-in C# compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, C# 5 syntax, `/warnaserror /optimize+`).

- **Zero external NuGet packages or runtime installers:** Compiles directly against .NET Framework 4.8 and WPF inbox assemblies (`PresentationCore`, `PresentationFramework`, `WindowsBase`, `UIAutomationProvider`, `UIAutomationTypes`, `System.Xaml`, `System.Windows.Forms` for `NotifyIcon` and `FolderBrowserDialog`, `System.Drawing`, `Microsoft.VisualBasic` for Recycle Bin APIs).
- **Standalone offline operation:** No telemetry, cloud services, accounts, embedded browser engines, or background HTTP servers.
- **Bundled local assets:** Static **Geist** / **Geist Mono** fonts (SIL OFL 1.1) in `fonts/`, approved multi-resolution `StorageWatch.ico` (16–256 px) and taskbar-theme tray icons in `brand/`, and 61 Lucide vector icon paths compiled into `IconLibrary.cs` (ISC).

---

## 2. Module Layout

```text
StorageWatch.exe (single standalone WPF binary + fonts/ + brand/ + schedule.ps1)
├── Core Engine (headless, zero UI dependencies)
│   ├── src/Policy.cs           — Safety rules: Local, Drives, Eligible, Request (TOCTOU double-check), cloud/reparse checks
│   ├── src/Scan.cs             — Win32 FindFirstFileEx walker with per-run ScanState, cancellation, atomic File.Replace
│   ├── src/Analysis.cs         — Allocation, compression, hard-link identity accounting, folder/type/largest buckets
│   ├── src/DevIntel.cs         — Marker-verified developer artifact classification & DB/virtual-disk protection
│   ├── src/Duplicates.cs       — Opt-in SHA-256 duplicate finder with TOCTOU handle re-verification & hard-link dedupe
│   ├── src/History.cs          — Multi-scan snapshots (Drive-row sum, no double-count), mean-centered OLS forecast, diffs
│   └── src/Settings.cs         — Local settings load/save with opt-in scheduling default (false) & v2.0 migration
├── Presentation Layer (src/Presentation/)
│   ├── App.cs                  — Entry point, /check mode, Local\StorageWatchUI mutex, AssemblyInformationalVersion
│   ├── Services/
│   │   ├── AppExecutionContext.cs — Centralized Normal / Sample / IsolatedTest mode guard & Generation counter
│   │   ├── AppServices.cs         — Managed facade enforcing AppExecutionContext on writes, scans, Explorer & cleanup
│   │   ├── DemoDataProvider.cs    — Synthetic isolated Sample Mode dataset (C:\Sample\... & D:\Sample\...)
│   │   ├── SchedulerService.cs    — Task Scheduler discovery, reuse, status JSON parsing, guarded Apply/GetLiveStatus
│   │   ├── HelpContent.cs         — 20 offline help articles, synonym search, 13-term measurement glossary
│   │   └── TutorialEngine.cs      — Spotlight tour definitions (main tour + contextual mini-tours)
│   ├── Shell/
│   │   ├── MainWindow.cs          — Custom WindowChrome shell, navigation, demo transitions, Exit disposal
│   │   ├── NavigationRail.cs      — Collapsible sidebar (80px / 224px, default expanded) with grouped items
│   │   └── ZoomHost.cs            — Ctrl+ / Ctrl- UI zoom (80%–150%) for main window and confirmation dialogs
│   ├── Themes/
│   │   ├── DesignTokens.cs        — Carbon Dark, Porcelain Light, Follow System, and High Contrast tokens
│   │   └── ControlStyles.cs       — Reusable accessible templates and keyboard focus rings
│   ├── Resources/
│   │   ├── BrandAssets.cs         — Embedded vector mark geometry & safe HICON-disposed tray/window icons
│   │   ├── BrandFonts.cs          — Private Geist & Geist Mono font loading
│   │   └── IconLibrary.cs         — 61 bundled Lucide icon paths
│   ├── Components/                — TitleBar, GlobalSearchOverlay, ConfirmationDialog, TrayService, TutorialOverlay, UiKit, charts/treemap
│   └── Views/                     — DashboardView, ExplorerView, DuplicateFinderView, DeveloperStorageView, AnalyticsView,
│                                    HistoryView, CleanupCenterView, RecoveryWizardView, OnboardingView, SettingsView, HelpView
└── Scripts & Verification (never bundled inside StorageWatch.exe)
    ├── build.ps1                  — Compiles StorageWatch.exe and (with -Test) runs tests/Tests.exe
    ├── schedule.ps1               — Per-user Windows Task Scheduler helper (Status/Enable/Disable/Preview)
    ├── scripts/upgrade-local.ps1  — Manifest-driven staged upgrade with SHA-256 checks, backups & automatic rollback
    ├── scripts/package-release.ps1— Portable ZIP builder with forbidden-file checks and SHA-256 verification
    └── tests/                     — 330 automated checks across core, v3, RC.2, and RC.3 suites
```

---

## 3. Safety & Execution-Mode Invariants

1. **Centralized execution context:** `AppExecutionContext` separates `Normal`, `Sample`, and `IsolatedTest`. Every mutating/OS-interacting service method (`AppServices` and `SchedulerService`) enforces `GuardProductionOperation` / `RequireProductionOperation`.
2. **Async callback isolation:** Entering or exiting Sample Mode increments `AppExecutionContext.Generation`. Background scan, duplicate, recovery, and scheduler callbacks verify both generation and mode before updating UI or state.
3. **Read-only scanning & Recycle-Bin-only cleanup:** `Policy.Request` verifies eligibility before and after `CleanupConfirmationDialog` (default focus on **Cancel**, `IsDefault = true`). Real cleanup uses `Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin` with no permanent-delete fallback.
4. **Simulated preview isolation:** `CleanupConfirmationDialog.ShowSimulatedConfirmation` uses a neutral `"Simulate action"` control and never sets `_confirmed = true`; `ShowConfirmation` always returns `false` for simulated dialogs.
5. **Atomic report persistence:** `Scan.Run` rotates `previous.tsv` via `File.Replace` only after a successful, non-cancelled scan completes.
6. **Non-overlapping snapshot accounting:** `History.ListSnapshots` sums deduplicated `Drive` rows (falling back to depth-0 `Folder` rows) so nested folders are never double-counted.
