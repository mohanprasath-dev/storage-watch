# Storage Watch v3.0.0-rc.3 — Usability Review Results

> Note: This evaluation reflects structured engineering walkthroughs and automated tests — **not** an external human usability study. Final real-world usability acceptance remains with the repository owner.

## Summary of RC.3 Usability Improvements

| User Question / Task | RC.2 Gap | RC.3 Resolution | Verification |
| --- | --- | --- | --- |
| "Will setting up monitoring run automatically?" | Onboarding Step 3 defaulted ON and implied a task was created without calling the scheduler. | Default changed to `false` (explicit opt-in); plain-language explanation distinguishes daily checks from full scans; live Task Scheduler status shown in Settings → Monitoring. | `Rc3Tests.cs`, screenshot `rc3-settings-monitoring-demo-dark.png` |
| "Can I try it without touching my files?" | Sample Mode had service-layer gaps in Settings/Onboarding/Explorer/Duplicates. | Centralized `AppExecutionContext` blocks all mutations/scans/Explorer/task calls; prominent banner and read-only controls inside Settings. | `Rc3Tests.cs` (10 checks), Wave 4 review, screenshot |
| "How do I find answers using normal words?" | Help Search missed 6 of 13 everyday questions. | Added stopwords, word-boundary matching, everyday synonyms, and partial-token fallback. | `Rc3Tests.cs`: **13/13** everyday questions return hits |
| "Why does Storage Watch say GiB instead of GB?" | No glossary entry explaining binary GiB vs Windows decimal GB. | Added 13th glossary entry: `GiB (vs Windows GB)`. | `Rc3Tests.cs` |
| "How do I search folders on the Dashboard?" | Empty input box with tooltip only. | Added visible `"Filter folders..."` placeholder and `AutomationProperties.Name`. | Visually verified in `rc3-dashboard-dark.png` |
| "How do I inspect a folder quickly?" | Single-click on Dashboard row was a no-op; Growth sort mixed uncompared rows. | Single-click selects row and opens inline inspect bar (`Explore inside`); uncompared rows sort last under Growth. | Code review + screenshot |
| "What happened when I clicked Simulate action?" | Simulated dialog returned `false`, showing `"Cancelled"` in Recovery Wizard. | Added `ShowSimulatedConfirmation` returning simulated-click intent while keeping `ShowConfirmation` returning `false`; updated footer note to `"Simulated preview — nothing is moved or deleted."`. | Visually verified in `rc3-confirm-simulated-dark.png` + Wave 4 review |
| "Do the guided tours point to the right screen?" | `alerts` tour pointed at Appearance; `step-dev-dups` target mismatch. | Aligned `alerts` → `settings.monitoring` and `step-dev-dups` → `Duplicates` / `nav.duplicates`; removed side effects from `SettingsView.GetSpotlightTarget`. | `Rc3Tests.cs` |
| "Can I undo or cancel onboarding safely?" | `Escape` unhandled; Back dropped edits; premature drive save. | `Escape` exits cleanly; Back caches Step 2/3 selections; writes deferred until Finish. | Code review + `rc3-onboarding-welcome-light.png` |

## Known Remaining Scope Notes
- Interactive human testing with nontechnical first-time users is **not yet performed** (recommended during owner acceptance).
- `WinForms` remains used solely for the system tray (`NotifyIcon`) and native `FolderBrowserDialog`, which is accurate and noted in Help content.
