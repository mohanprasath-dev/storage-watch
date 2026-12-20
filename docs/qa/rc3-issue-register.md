# Storage Watch v3.0.0-rc.3 — Prioritized Issue Register

Consolidated from independent Wave 1 audits against baseline commit `293fc4c` (plus preserved `ZoomHost` work) and updated after Wave 2 implementation, Wave 3 verification, and Wave 4 independent code review.

Severity: **P0** Critical (data loss / sample-mode escape) · **P1** High (accuracy / broken flow / misleading state) · **P2** Medium (usability / a11y / safety polish) · **P3** Low (jargon / minor polish)

---

## P0 — Critical (Release Blockers)

| ID | Component | Issue | Root Cause | Status |
| --- | --- | --- | --- | --- |
| RC3-01 | `SettingsView.cs`, `AppServices.cs`, `MainWindow.cs` | Sample Mode could write real `monitored-drives.txt` and modify real Task Scheduler | No centralized execution-mode guard; `SaveSelectedDrives` and `TryConfigureScheduledTask` called before `SettingsSaved` event. | Resolved & verified (`AppExecutionContext` + UI guards + `Rc3Tests.cs`) |
| RC3-02 | `ExplorerView.cs`, `DuplicateFinderView.cs`, `DeveloperStorageView.cs` | Sample Mode could run real disk scans, SHA-256 hashing, and launch Explorer | Views lacked `SetDemoMode` guards; drive combo merged real `Policy.Drives()`. | Resolved & verified (`SetDemoMode` + `AppServices` guards) |
| RC3-03 | `OnboardingView.cs`, `MainWindow.cs` | Replaying onboarding from Sample Mode wrote real `monitored-drives.txt` and mutated real `_settings` | `ShowOnboarding` passed real `_settings` without demo-mode isolation. | Resolved & verified (cloned settings + deferred saves + `SetDemoMode`) |

## P1 — High

| ID | Component | Issue | Status |
| --- | --- | --- | --- |
| RC3-04 | `AppServices.cs` | `RunDiskScan` copied `folders.tsv` → `previous.tsv` before scan completed, clobbering baseline on cancel/error | Resolved & verified (removed pre-copy; atomic `File.Replace` on success) |
| RC3-05 | `SettingsView.cs`, `HistoryView.cs`, `AnalyticsView.cs`, `CleanupCenterView.cs` | Sample Mode leaked real `Policy.Data`, `cleanup-roots.txt`, `history-free.tsv`, `MeasureDrives`, and `OpenDataFolder` | Resolved & verified (`AppExecutionContext` + view guards) |
| RC3-06 | `MainWindow.cs`, views | `ExitDemoMode` failed to restore `ThemeMode`/`ReducedMotion`/`SidebarExpanded` and left stale synthetic views/banners | Resolved & verified (full state save/restore + `ClearState`/`ClearScanSummary`) |
| RC3-07 | `MainWindow.cs`, views | Background scan cancellation & stale callback races around Sample Mode | Resolved & verified (`Generation` counter + scan-busy guard on `EnterDemoMode` + Wave 4 fix in `SettingsView.ConfigureScheduledTask`) |
| RC3-08 | `Scan.cs`, `Duplicates.cs` | Cloud placeholders carrying `REPARSE_POINT` misclassified before cloud attribute check | Resolved & verified (cloud check precedes reparse for files & dirs) |
| RC3-09 | `Scan.cs` | Static mutable progress/output state raced under concurrent `Analysis.Run` | Resolved & verified (per-run `ScanState`) |
| RC3-10 | `History.cs` | `ListSnapshots` summed nested folder rows (double/N-counting `TotalBytes`); corrupted/empty TSV silently showed mass removals | Resolved & verified (deduplicated `Drive` rows + `Rc3Tests.cs`) |
| RC3-11 | `Duplicates.cs` | TOCTOU missing cloud/reparse/size re-check after `CreateFile` and logical vs allocated reclaimable estimate | Resolved & verified (post-`CreateFile` `ReadBasicInfo`, exact byte checks, `AllocatedBytes` estimate) |
| RC3-12 | `Policy.cs` | Un-canonicalized `..` check, missing null-roots guard, missing `IsCloudPlaceholder` ancestor check | Resolved & verified (`Path.GetFullPath`, null guard, ancestor cloud check + `Rc3Tests.cs`) |
| RC3-13 | `OnboardingView.cs`, `Settings.cs` | Onboarding Step 3 defaulted scheduling ON and claimed to create a task without invoking scheduler | Resolved & verified (default `false`, explicit opt-in copy + `Rc3Tests.cs`) |
| RC3-14 | `HelpContent.cs` | Help Search returned 0 or wrong results on 6 of 13 everyday user questions | Resolved & verified (13/13 everyday questions hit + `Rc3Tests.cs`) |
| RC3-15 | `RecoveryWizardView.cs` | Reopened on stale step, kept stale `_actionResult`, and leaked cross-drive folders on empty fallback | Resolved & verified (`Configure` resets step/result; cross-drive leak removed) |
| RC3-16 | `SettingsView.cs`, `SchedulerService.cs` | Settings → Monitoring showed hardcoded/assumed state instead of live Task Scheduler status | Resolved & verified (async live `GetLiveStatus()` guarded in Sample Mode) |
| RC3-17 | `DesignTokens.cs`, `ControlStyles.cs` | High Contrast left resource keys unset/stale and got stuck when turned off | Resolved & verified (all keys populated, `_wasHighContrast` restore) |
| RC3-18 | `schedule.ps1` | `Get-AllScheduledTasksSafe` swallowed query errors as `@()`, risking duplicate registration | Resolved & verified (emits JSON `error = true` and exits 1) |

## P2 — Medium

| ID | Component | Issue | Status |
| --- | --- | --- | --- |
| RC3-19 | `SchedulerService.cs`, `SettingsView.cs` | Pipe deadlock risk, missing UTF-8 encoding, UI-thread blocking, hardcoded success message | Resolved & verified (async stream reads, UTF-8, timeout kill, off-UI execution) |
| RC3-20 | `SettingsView.cs`, `SchedulerService.cs` | Clicking Enable overwrote custom trigger minute (e.g. `09:30` → `10:00`) | Resolved & verified (`int? hour` preserves custom time unless changed) |
| RC3-21 | `App.cs` | No single-instance GUI mutex (`Local\StorageWatchUI`); `/check` launched UI in-process | Resolved & verified |
| RC3-22 | `TrayService.cs`, `BrandAssets.cs` | Tray icon used app theme instead of taskbar theme; procedural fallback leaked `HICON` | Resolved & verified (`SystemUsesLightTheme` + `DestroyIcon` in `finally`) |
| RC3-23 | `ControlStyles.cs`, `TitleBar.cs`, `GlobalSearchOverlay.cs` | `SwComboBox` lacked focus ring; `_searchBtn` non-focusable `Border`; search rows lacked `AutomationProperties.Name`/`BringIntoView()` | Resolved & verified |
| RC3-24 | `upgrade-local.ps1`, `package-release.ps1` | Backup timestamp collision in same second; manifest drift; missing `storagewatch.portable`/`backup-*` forbidden checks; stale default version | Resolved & verified (5/5 isolated upgrade checks + clean ZIP verify) |
| RC3-25 | `RecoveryWizardView.cs`, `CleanupCenterView.cs`, `ConfirmationDialog.cs` | Unconditional `recycled = true`, canceled dialog reported as critical error, missing permanent-delete warning, silent no-op in CleanupCenter, simulated button wording/outcome | Resolved & verified (incl. Wave 4 `ShowSimulatedConfirmation` + footer note fix) |
| RC3-26 | `History.cs`, `DevIntel.cs` | Uncentered OLS, time-blind sudden drop, UTC/local snapshot naming, `AutoCleanupEligible` mismatch vs `Policy.Eligible`, virtual-disk check too late | Resolved & verified (`Rc3Tests.cs`) |
| RC3-27 | `TutorialEngine.cs`, `SettingsView.cs` | `alerts` tour spotlighted Appearance; `GetSpotlightTarget` mutated UI on `LayoutUpdated`; `step-dev-dups` mismatch | Resolved & verified (`Rc3Tests.cs`) |
| RC3-28 | `OnboardingView.cs`, `DashboardView.cs` | Onboarding `Escape` unhandled, Back discarded edits, premature disk save; Dashboard single-click no-op, Growth sort mixed uncompared rows, `Scan <drive>` ignored drive, blank search box placeholder | Resolved & verified (incl. `"Filter folders..."` placeholder) |
| RC3-29 | `App.cs`, `SettingsView.cs`, `HelpView.cs`, `AppServices.cs` | Version labels drifted (`rc.2`, `rc.1`, `3.0.0`) instead of single dynamic `3.0.0-rc.3` | Resolved & verified (`Rc3Tests.cs`) |

## P3 — Low

| ID | Component | Issue | Status |
| --- | --- | --- | --- |
| RC3-30 | `Scan.cs`, `Policy.cs`, `History.cs`, `AppServices.cs` | Case-sensitive folder names, `ParseLegacyStatusLog` missing `continue;`, `new DriveInfo` outside `try`, `long.MinValue` negate | Resolved & verified (incl. Wave 4 `FormatSignedBytes` fix + test) |
| RC3-31 | UI copy & docs | Plain-language terminology alignment, `GiB` glossary entry, obsolete `Watch.cs`/`Inspector.cs` refs in `docs/architecture.md`, unused `WindowsFormsIntegration.dll` ref in `build.ps1` | Resolved & verified |

## Wave 4 Independent Review Findings (Resolved)

| ID | Component | Issue | Status |
| --- | --- | --- | --- |
| W4-01 | `SettingsView.cs` | `ConfigureScheduledTask` `Dispatcher.BeginInvoke` lacked `AppExecutionContext.Generation` / `IsEffectivelyDemo` check | Resolved & verified |
| W4-02 | `SchedulerService.cs` | `GetLiveStatus()` lacked defense-in-depth `AppExecutionContext.GuardProductionOperation` | Resolved & verified (`Rc3Tests.cs`) |
| W4-03 | `RecoveryWizardView.cs`, `ConfirmationDialog.cs` | Clicking `"Simulate action"` returned `false`, showing `"Cancelled"` instead of simulated-complete state | Resolved & verified (`ShowSimulatedConfirmation`) |
| W4-04 | `AppServices.cs` | `FormatSignedBytes(long.MinValue)` called `Math.Abs(delta)` | Resolved & verified (`Rc3Tests.cs`) |
