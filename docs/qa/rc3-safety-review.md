# Storage Watch v3.0.0-rc.3 — Safety & Sample Mode Isolation Review

## 1. Execution Mode Boundary (`AppExecutionContext`)

RC.3 introduces `src/Presentation/Services/AppExecutionContext.cs` separating:
- `Normal` — production execution
- `Sample` — isolated in-memory exploration (`Try with sample data`)
- `IsolatedTest` — disposable test fixtures

A monotonically increasing `Generation` counter increments on every transition between modes so stale async callbacks (scans, duplicate hashing, recovery steps, and Task Scheduler queries/updates) are discarded cleanly.

### Guarded Service & Persistence Entry Points
- `AppServices.RecordLegacyStatus`
- `AppServices.SaveMonitoredDrives`
- `AppServices.RunDiskScan`
- `AppServices.SaveCleanupRoots`
- `AppServices.RevealInExplorer`
- `AppServices.OpenDataFolder`
- `AppServices.RecycleDirectory`
- `SchedulerService.Apply`
- `SchedulerService.GetLiveStatus` *(added in Wave 4)*

`MainWindow` additionally:
- Blocks entering Sample Mode while an active scan is running.
- Clones `Settings` when launching Onboarding inside Sample Mode.
- Saves and restores `ThemeMode`, `ReducedMotion`, and `SidebarExpanded` when exiting Sample Mode.
- Calls `SetDemoMode` and `ClearState`/`ClearScanSummary` on all views across mode transitions.
- Guards `SettingsView.ConfigureScheduledTask` and `RefreshLiveSchedulerStatusAsync` completion callbacks with both `Generation` and `IsEffectivelyDemo`.

## 2. Cleanup Safety Guarantees

- **No auto-selection for deletion:** `RecoveryWizardView.PickPreferredReviewItem` only focuses an item for inspection.
- **Explicit confirmation defaulting to Cancel:** `CleanupConfirmationDialog` sets `Cancel` to `IsDefault = true`, `IsCancel = true`, and initial keyboard focus. `Escape` and window close cancel. A `submitted` guard blocks double-click re-entrancy.
- **No permanent-delete fallback:** `AppServices.RecycleDirectory` uses `Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin` with `UICancelOption.ThrowException` only.
- **TOCTOU revalidation:** `Policy.Request` checks `Policy.Eligible` both before and after confirmation. `Policy.Local` rejects `.` / `..` segments, canonicalizes paths with `Path.GetFullPath`, and verifies cloud placeholders + reparse points up the ancestor chain. `Policy.Eligible` handles `null` roots safely.
- **Simulated preview isolation:** `CleanupConfirmationDialog.ShowSimulatedConfirmation` uses a neutral `"Simulate action"` button, never sets `_confirmed = true`, and leaves `ShowConfirmation` returning `false`.

## 3. Baseline Report & Data Integrity

- Fixed `AppServices.RunDiskScan` so it no longer pre-copies `folders.tsv` to `previous.tsv` before scanning completes. `Scan.Run` rotates `previous.tsv` atomically via `File.Replace` only on a successful, non-cancelled scan.
- Real `Policy.Data` is hidden from `BuildDiagnosticsReport` in Sample Mode.
- Zero production files, settings, scheduled tasks, or Recycle Bin items were modified during verification.

## 4. Verification Summary
- Automated tests: `tests/Rc3Tests.cs` confirms Sample Mode blocks all 9 guarded operations, `Generation` increments across repeated transitions, `Policy.Local` rejects traversal, `Policy.Eligible` handles `null`, and `SchedulerService.GetLiveStatus` is blocked in Sample Mode.
- Wave 4 independent read-only review: **PASS** after fixing `W4-01` through `W4-04` (zero remaining P0/P1 issues).
