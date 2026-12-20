# Storage Watch — Product Requirements (v2.0)

> Standalone, offline-first Windows disk reporting and safe developer-artifact cleanup.  
> Current baseline binary: `bin\StorageWatch.exe` (**42,496 bytes**, ~41.5 KiB) built with 64-bit .NET Framework 4.8 `csc.exe`.

---

## 1. Product Vision

Storage Watch gives Windows developers and power users **trustworthy, zero-telemetry answers** about where disk space went, how it changed over time, and which regenerable folders are safe to send to the Recycle Bin—without installing a runtime, opening a network socket, or risking accidental deletion.

---

## 2. User Outcomes: The 10 Core Questions

Every v2.0 screen, report, and analyzer exists to answer one or more of these ten questions:

1. **How much free space is left on each fixed drive, and is any drive running low?**  
   *Today:* `Watch.Measure()` formats GiB free and percentage per ready `DriveType.Fixed` drive, flagging `< Policy.LowPercent` (`15%`).
2. **Which top-level and large folders consume the most space?**  
   *Today:* `Scan.walk()` tracks root-level folders (`depth == 0`) and folders `>= 100 MiB` (`100 * 1024 * 1024` bytes) in `folders.tsv`.
3. **What is the difference between logical size and actual allocated size on disk (sparse, compressed, hard-linked)?**  
   *Today:* `Analysis.Allocation()` calls `GetFileInformationByHandleEx` (`FileStandardInfo`, `FileCompressionInfo`, `FileIdInfo`) and tracks `Logical`, `Allocated`, `Shared`, and `Unknown` separately.
4. **Which files and folders grew since the previous scan, and which paths are newly listed?**  
   *Today:* `Watch.loadReport()` diffs `folders.tsv` against `previous.tsv` by exact path (`StringComparer.OrdinalIgnoreCase`) to populate `Largest increases` and `Newly listed paths`.
5. **What file types dominate a specific directory or drive?**  
   *Today:* `Analysis.Types` buckets every visited file by case-insensitive extension (or `(no extension)`), ranked by logical/allocated bytes and share.
6. **What are the largest individual files inside a folder I am inspecting?**  
   *Today:* `Analysis.Largest` maintains a bounded `SortedSet<Bucket>` of the top 100 files by logical size with Explorer `/select,` reveal.
7. **Which developer build artifacts and dependency folders are safe candidates to reclaim?**  
   *Today:* `Scan.walk()` tags `node_modules` (`package.json`), `target` (`Cargo.toml`), and `.next` (`package.json`) as reclaimable kinds (`Node`, `Rust`, `Next.js`), and common caches (`docker`, `npm-cache`, `pnpm`, `.pnpm-store`, `.gradle`, `.cache`, `pip`, `nuget`, `cargo`, `.cargo`) as `Review`.
8. **Which exact folders are allowed to be recycled without touching OS, app data, or reparse-point targets?**  
   *Today:* `Policy.Eligible()` requires `Policy.Local()`, containment inside `%LOCALAPPDATA%\StorageWatch\Reports\cleanup-roots.txt`, exclusion of Windows/Program Files/AppData special folders, no reparse points anywhere on the ancestor chain, and the matching project marker file.
9. **What could not be measured accurately, and why?**  
   *Today:* `Skipped` counts inaccessible directories, depth `>= 256`, `WinSxS`, and reparse points (`attr & 1024`). `Unknown` marks files where `Allocation()` returned `-1`. `Repeated` counts duplicate hard-link identities (`Identity`).
10. **How has free space trended over recent weeks, and can I export findings safely?**  
    *Today:* `status.txt` retains the last 90 timestamped snapshots; `Inspector.Export()` writes UTF-8-with-BOM CSV with formula-injection quoting (`Quote()`).

---

## 3. Non-Negotiable Requirements

### Standalone & Offline-First
- **Zero network calls.** No telemetry, auto-updater, analytics, crash reporting, or remote HTTP/DNS requests.
- **Zero runtime installation.** Runs on stock 64-bit Windows with built-in .NET Framework 4.8.
- **Zero external dependencies.** Built strictly with `csc.exe /warnaserror /optimize+` and inbox Windows assemblies (plus `Microsoft.VisualBasic.dll` for Recycle Bin shell integration).
- **Single small executable.** Target budget `<= 150 KiB` (current v1.x baseline is ~41.5 KiB; v2.0 target is ~100 KiB).

### Safety & Data Integrity
- **Reports and roots are data, never commands.** Every path is validated via `Policy.Local()` (drive letter, length `<= 240`, no wildcards, no forward slashes, no trailing dot/space segments, active fixed drive).
- **No recursive permanent delete.** Cleanup only invokes `FileSystem.DeleteDirectory(..., UIOption.AllDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException)`.
- **TOCTOU double-check.** `Policy.Request(allowed, confirm, recycle)` re-validates eligibility *after* user confirmation and immediately before calling Recycle Bin deletion.
- **Protected system exclusions.** `Windows`, `ProgramFiles`, `ProgramFilesX86`, `CommonApplicationData`, `LocalApplicationData`, and `ApplicationData` are unconditionally blocked from cleanup.
- **Reparse-point safety.** Scan never follows directory junctions/symlinks (`attr & 1024`); `Analysis.Run()` rejects symlinked roots/ancestors; `Policy.Eligible()` verifies the entire ancestor chain is free of reparse points.
- **Atomic report replacement.** `Scan.Run()` writes to a random temp file in `Policy.Data` and swaps via `File.Replace(temp, file, previous.tsv)` only after completion and cancellation check.
- **Single-instance scan guard.** `Local\StorageWatchReport` mutex prevents concurrent full-drive scans.
- **Formula-safe CSV export.** Leading `=`, `+`, `-`, `@` values are prefixed with `'` in `Inspector.Quote()`.

### Accuracy & Honesty
- **Do not fake certainty.** Hard links (`Links > 1`), unknown allocations (`*`), skipped paths, and overlapping folder sizes must be explicitly surfaced in the UI and exports.
- **Long-path aware enumeration.** Win32 `FindFirstFileEx` and `CreateFile` calls use `\\?\` prefixes to avoid `MAX_PATH` truncation during measurement.
- **Share-friendly metadata reads.** `CreateFile` uses desired access `0x80` (`FILE_READ_ATTRIBUTES`) and share mode `7` (`Read | Write | Delete`) so active builds are not blocked.

---

## 4. v2.0 Release Scope

### In Scope (Building on Existing v1.x Core)
- **Settings** — Persisted local configuration (low-space threshold, scan interval, min folder threshold, custom excluded paths, saved UI preferences) in `%LOCALAPPDATA%\StorageWatch\`.
- **Policy** — Hardened path validation, protected-folder exclusions, reparse-point checks, and explicit `cleanup-roots.txt` governance.
- **Analysis** — Exact logical vs. allocated vs. compressed vs. shared-link accounting (`GetFileInformationByHandleEx`), folder breakdown, extension breakdown, and top-N largest files.
- **DevIntel** — Expanded developer ecosystem detection (beyond Node/Rust/Next.js) with confidence/risk tiers and clear "regenerate command" hints (display-only, never auto-executed).
- **Duplicates** — Opt-in, read-only duplicate file finder using size bucketing + partial hash + full SHA-256 verification (never auto-deletes).
- **History** — Structured multi-scan history beyond a single `previous.tsv` diff so users can compare trends across multiple scans.
- **Scan** — Cancellable full-drive Win32 enumeration with live progress reporting, atomic report swap, and mutex protection.
- **Inspector** — Drill-down modal/window with sortable columns, inline disk-share bars, filtering, Explorer reveal, and safe CSV export.
- **Watch** — Main WinForms shell, `/check` scheduled-task mode with low-space and weekly-due notifications, and gated single-folder Recycle Bin workflow.
- **Benchmarks & Tests** — Headless test suite (`Tests.exe`) covering policy, analysis, scanning, and new modules, plus repeatable scan benchmark harness.

### Out of Scope for v2.0
- Permanent (`shred`/unrecoverable) file deletion or batch auto-cleanup.
- Background daemon/tray resident service consuming memory continuously.
- Network drives, cloud-only stub hydration, or Linux/macOS ports.
- Auto-updater, installer MSI, or package-manager publishing requirements.

---

## 5. Measurable Acceptance Criteria

| Criterion | Target | Verification |
| --- | --- | --- |
| Binary size | `bin\StorageWatch.exe <= 150 KiB` (goal ~100 KiB) | File size check after `build.ps1` |
| Build discipline | 0 warnings, 0 errors under `/warnaserror /optimize+` | `build.ps1 -Test` |
| Cold startup time | Main window interactive in `< 300 ms` with existing report | Stopwatch / manual check on warm OS cache |
| Idle memory footprint | `< 40 MiB` private working set before scan | Task Manager / Process metrics |
| Cancellation responsiveness | Full-drive scan or folder analysis cancels in `< 1 s` | `CancellationToken` check in `Scan.walk()` |
| Safety regression suite | 100% pass on path traversal, reparse points, protected roots, and TOCTOU tests | `bin\Tests.exe` exit code `0` |
| Network isolation | 0 outbound connections, 0 `System.Net` references | Code audit + firewall check |
| CSV export safety | Leading `=`, `+`, `-`, `@` payloads escaped with `'` | Unit test on `Inspector.Quote()` |
| Data preservation | Canceled or failed scan leaves `folders.tsv` and `previous.tsv` untouched | Atomic `File.Replace` test |
| Repeat-link accuracy | Hard-linked files counted once in `Allocated` and flagged in `Shared` / `Repeated` | `tests\AnalysisTests.cs` |
