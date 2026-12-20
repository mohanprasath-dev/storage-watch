# Storage Watch v3.0.0-rc.2 — Migration, Upgrade & Scheduler Results

All tests were executed in isolated temporary directories and **read-only** scheduler modes. No production files, reports, settings, or scheduled tasks were modified.

## Upgrade Script Test Matrix (`scripts\upgrade-local.ps1`)

| Scenario | Result | Evidence |
| --- | --- | --- |
| DryRun makes zero changes | PASS | EXE and directory completely untouched |
| v2.0.0 to v3.0.0-rc.2 upgrade | PASS | All fonts/brand/scripts deployed; all user data + backup preserved |
| Clean installation | PASS | Installed EXE matches source SHA-256 and includes fonts/brand |
| Repeated upgrade (idempotent) | PASS | Second apply succeeded cleanly without errors |
| Failed upgrade automatic rollback | PASS | Original EXE and user settings automatically restored on failure |
| Upgrade with missing optional docs | PASS | Deployed cleanly without optional markdown docs |

## Scheduled Task Compatibility (`schedule.ps1`, read-only)

- **`schedule.ps1 -Mode Status`:** Detected existing legacy task `Storage Watch - C and D` (`enabled: true`, `dailyTime: "10:00"`, `isLegacy: true`), returned `matchedCount: 1`, `duplicateDetected: false`, `recommendedAction: "ReuseExisting"`.
- **`schedule.ps1 -Mode Preview -At 10:00`:** Reported dry-run plan `ReuseExisting` targeting `Storage Watch - C and D` in place, preserving trigger time `10:00` and enabled state without creating a duplicate SID-based task and without touching unrelated Windows tasks (such as `StorageSense`).