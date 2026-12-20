# Storage Watch v3.0.0-rc.2 — Regression & Release Readiness

## Automated Test Results

- **Command:** `.\build.ps1 -Test` (`/warnaserror /optimize+`, zero warnings, zero errors)
- **Total Passing Checks:** **281 / 281**
  - Baseline v2.0.0 checks: **149**
  - v3.0 RC.1 checks (`tests/V3Tests.cs`): **85**
  - v3.0 RC.2 checks (`tests/Rc2Tests.cs`): **47** (aggregate vs drive-specific warnings, scheduler ownership/reuse/duplicate/disable planning, demo isolation, allowlist root validation, ineligibility explanations, help synonyms, 12-term glossary, `F1` routing, expanded sidebar default, tutorial aliases)

## Independent Product Acceptance Checklist (14 Questions)

| # | Question | Verified Evidence |
| --- | --- | --- |
| 1 | Can I understand the app's purpose immediately? | Yes — Overview header, expanded grouped sidebar, and plain-English onboarding explain everything directly. |
| 2 | Can I identify which drive needs attention? | Yes — aggregate card shows `1 needs attention`, drive card shows `Needs attention` badge, `What needs attention` names `C:` explicitly. |
| 3 | Can I discover how to scan without docs? | Yes — prominent `Scan now` primary button + secondary scan options dropdown. |
| 4 | Can I understand scan results? | Yes — post-scan summary banner reports files examined, folders recorded, skipped locations, and direct next actions. |
| 5 | Can I identify what's consuming storage? | Yes — Largest folders table, Quick actions, Explorer + Treemap, and Recovery Wizard Step 4. |
| 6 | Can I understand why storage is growing? | Yes — `Growth this week` card, `What needs attention` growth callout, Storage trends chart, and Storage history diff. |
| 7 | Can I find maintenance recommendations? | Yes — **`Help me free up space`** wizard + Developer files + Review cleanup. |
| 8 | Can I understand which actions are safe? | Yes — color + text badges (`Regenerable`, `Shared cache`, `Application-managed`, `Protected`) and explicit `"Why?"` reasons. |
| 9 | Can I decline cleanup without consequences? | Yes — `Cancel` is default focus, `Escape` closes, zero automatic deletion anywhere. |
| 10 | Can I configure monitoring? | Yes — Settings → Monitoring & `schedule.ps1` with legacy task reuse and duplicate detection. |
| 11 | Can I find help when confused? | Yes — `F1` / `?` icon opens contextual article; Help home accepts everyday search terms. |
| 12 | Can I complete the onboarding tutorial? | Yes — spotlight cutout frames live controls without covering them; `Skip`/`Esc`/replay all work. |
| 13 | Can I use the interface at smaller sizes? | Yes — verified at `1024×640` min window (clean 2×2 KPI wrap, scrollable body) and 100%–200% simulated DPI. |
| 14 | Are reports and preferences preserved? | Yes — verified in isolated v2→RC.2 upgrade & rollback matrix (`docs/qa/rc2-migration-results.md`). |

## Five-Minute Manual Acceptance Checklist (Product Owner)

1. Extract `StorageWatch-3.0.0-rc.2-win-x64-portable.zip` to a temporary folder, add empty `StorageWatch.portable`, and launch `StorageWatch.exe`.
2. On Welcome, click **Try with sample data** → confirm yellow sample-mode banner appears and `C:` shows `Needs attention` while overall says `39.4% free across 2 drives · 1 needs attention`.
3. Click **Help me free up space** → step through Steps 1 → 6 (verify simulated confirmation defaults to **Cancel** and touches zero files).
4. Open **Help & tutorials** → search `"disk full"` and click **Interactive tours** to verify spotlight cutout frames the KPI cards cleanly.
5. Click **Exit sample mode** and verify app returns to clean local state.

## Known Limitations

- **Unsigned executable:** Windows SmartScreen may show an unrecognized app prompt until a code-signing certificate is configured.
- **Physical multi-DPI testing:** Verified via simulated WPF `RenderTargetBitmap` at 100%–200% DPI; not tested across two physical displays with mixed DPI scaling.
- **Human usability testing:** Verified via structured audit and automated walkthroughs; product owner final subjective acceptance is pending on Draft PR #3.
- **Merge / production install / release:** Held back awaiting explicit product owner approval.
