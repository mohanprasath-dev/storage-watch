# Storage Watch v3.0.0-rc.3 — Regression & Integration Results

## 1. Automated Test Suite (`.\build.ps1 -Test`)
- Compiler: inbox .NET Framework 4.8 `csc.exe /warnaserror /optimize+` (zero warnings, zero errors)
- Result: **330 / 330 PASS** (up from 234 in RC.1 and 281 in RC.2)
- Breakdown:
  - Core, Policy, Analysis, Settings, History, DevIntel, Duplicates, and `ZoomHost` checks (7 checks)
  - v3.0 design-system, help, tutorial, and presentation checks
  - RC.2 usability, aggregate warning, scheduler planning, demo isolation, allowlist, and glossary checks
  - **42 RC.3 checks** in `tests/Rc3Tests.cs` (Sample Mode guards for all mutating/OS calls + `GetLiveStatus`, `Generation` transitions, 13/13 everyday Help queries, `GiB` glossary, opt-in monitoring default, tutorial target alignments, `ListSnapshots` Drive-row sum, sudden-drop 7-day gate, ≥3-day forecast gate, `Policy.Local` traversal, `Policy.Eligible` null roots, `DevIntel` `.sqlite` protection & `__pycache__` alignment, dynamic `3.0.0-rc.3` version consistency, and `FormatSignedBytes(long.MinValue)`)

## 2. Isolated Upgrade & Rollback Verification (`scripts/upgrade-local.ps1`)
Executed strictly inside a temporary directory under `%TEMP%` with **zero** contact with the production installation:
1. **PASS** — Clean install to path with spaces & Unicode (`Storage Watch — Café Test`)
2. **PASS** — Rapid repeated upgrades produced 3 distinct millisecond+GUID `backup-before-upgrade-*` folders and preserved user `settings.ini`
3. **PASS** — Regular file passed as `-InstallDir` rejected cleanly
4. **PASS** — `-SimulateFailure` rollback on existing install restored 20 files and preserved `settings.ini`
5. **PASS** — `-SimulateFailure` rollback on clean install removed all 20 staged files and the empty target directory

## 3. Clean-Room Release Package Verification
Verified via `scripts/package-release.ps1 -Version 3.0.0-rc.3`:
- All 20 manifest files (13 required + 7 optional docs) verified by SHA-256
- Zero forbidden files (`storagewatch.portable`, `backup-*`, personal reports/settings)
- Clean ZIP extraction launch verification executed (re-run numbers recorded in the final RC.3 release packaging step)

## 4. Production Isolation Confirmation
- Installed production app was **not** modified.
- Production scheduled task was **not** modified.
- Real user files and Recycle Bin were **not** touched.
