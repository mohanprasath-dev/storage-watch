# Storage Watch v3.0.0-rc.3 — Release Readiness Checklist

| Gate | Status | Evidence |
| --- | --- | --- |
| Build compiles offline with `/warnaserror` | PASS | `build.ps1 -Test` zero warnings/errors |
| Automated regression suite | PASS | **330 / 330** checks passing |
| Sample Mode isolation (service + UI + async) | PASS | `AppExecutionContext`, `Rc3Tests.cs`, Wave 4 review (`W4-01`, `W4-02` fixed) |
| Cleanup confirmation & Recycle-Bin-only safety | PASS | `Policy.Request`, `ConfirmationDialog`, `ShowSimulatedConfirmation` (`W4-03` fixed) |
| Storage accuracy & snapshot accounting | PASS | Cloud-before-reparse, per-run `ScanState`, `ListSnapshots` Drive-row sum, OLS ≥3 days, `DevIntel` DB protection |
| Windows Task Scheduler compatibility | PASS | `schedule.ps1` error propagation, UTC→local parsing, custom trigger preservation, live UI status |
| Manifest-driven upgrade & rollback | PASS | 5/5 isolated `%TEMP%` upgrade tests passing |
| Synthetic benchmark (2,352 files) | PASS | All 4 workloads equal or faster than RC.2 (`79ms`, `4ms`, `3ms`, `43ms`) |
| Visual QA (off-screen `RenderTargetBitmap`) | PASS | 4 RC.3 screenshots inspected; 2 polish fixes applied & re-verified |
| Repository hygiene (no personal paths / AI refs) | PASS | 0 matches outside `.git`/`.agents` |
| Preserved `ZoomHost` feature | PASS | Intact in `MainWindow.cs`, `ConfirmationDialog.cs`, and 7 `Tests.cs` checks |
| Draft PR #3 & Windows CI | Pending push | Verified immediately after commit & push |
| Physical multi-monitor DPI (125%–200%) | NOT TESTED | Simulated 96 DPI renders only |
| Live human usability study (nontechnical users) | NOT TESTED | Engineering walkthroughs only; owner acceptance required |
| Live OneDrive offline placeholder test | NOT TESTED | Verified via attribute-order logic only |
| Production upgrade & scheduled task cutover | BLOCKED (by restriction) | Explicitly forbidden for RC.3; pending owner acceptance |

## Recommendation
**READY FOR OWNER ACCEPTANCE** (as Draft PR #3 release candidate — do not merge, tag, or upgrade production until owner completes [rc3-manual-acceptance.md](rc3-manual-acceptance.md)).
