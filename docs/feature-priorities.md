# Storage Watch — Feature Priorities Matrix

Features are ranked into five tiers based on **user value**, **safety**, **measurement accuracy**, **runtime performance**, **maintenance burden**, and **zero-bloat discipline**.

| Tier | Meaning |
| --- | --- |
| **Essential** | Required for v2.0 correctness, safety, or core user outcomes. |
| **High Value** | Strongly amplifies usefulness with low complexity and minimal footprint. |
| **Optional** | Nice-to-have; include only if implementation stays clean, offline, and tiny. |
| **Deferred** | Valid idea, but pushed to v2.x/v3.x to keep v2.0 focused and shippable. |
| **Rejected** | Conflicts with standalone, offline, safety, or zero-bloat principles. |

---

## Feature Matrix

| Feature | Tier | Rationale (Value · Safety · Accuracy · Perf · Maintenance · Bloat) |
| --- | --- | --- |
| **Win32 `FindFirstFileEx` long-path scanner (`\\?\`)** | Essential | High speed, handles deep `node_modules`/build trees, avoids `MAX_PATH` failures. Zero dependencies. |
| **Allocated vs. logical size (`GetFileInformationByHandleEx`)** | Essential | Distinguishes real disk usage from sparse/compressed/hard-linked files. Prevents misleading cleanup choices. |
| **Hard-link deduplication (`Identity` set)** | Essential | Stops WinSxS/store hard links from double-counting. Surfaces `Shared` and `Repeated` honestly. |
| **Strict `Policy` guardrails + TOCTOU re-check** | Essential | Core trust guarantee: blocks OS/AppData paths, reparse points, invalid paths, and unauthorized roots. |
| **Recycle-Bin-only single-folder cleanup** | Essential | Recoverable by design. Never bypasses user confirmation or enables permanent deletion. |
| **Atomic report write (`File.Replace` + `previous.tsv`)** | Essential | Guarantees interrupted or failed scans never corrupt prior baselines. |
| **Single-instance `Mutex` (`Local\StorageWatchReport`)** | Essential | Prevents overlapping scheduled + manual scans from thrashing disk I/O or corrupting state. |
| **Cancellable async scans + progress throttling** | Essential | Keeps WinForms UI responsive; throttling every 2,048 files avoids UI thread saturation. |
| **Formula-safe CSV export (`Inspector.Quote`)** | Essential | Prevents spreadsheet formula injection when users open exported paths in Excel/Calc. |
| **Automated policy/analysis unit tests (`build.ps1 -Test`)** | Essential | Catches safety and accounting regressions directly via `csc.exe` with zero test framework bloat. |
| **Local `Settings` persistence** | High Value | Lets users tune `LowPercent`, `IntervalDays`, minimum folder threshold, and UI options without recompiling. |
| **Expanded `DevIntel` artifact detection** | High Value | Identifies more safe developer caches/builds (e.g., Python venv/pycache, .NET `bin`/`obj`, Gradle/Maven, Go, etc.) with low false-positive risk when marker-verified. |
| **Multi-scan `History` retention & diffing** | High Value | Extends single `previous.tsv` diff to trend lines across weeks so gradual bloat is unmistakable. |
| **Opt-in `Duplicates` finder (size → partial hash → SHA-256)** | High Value | High user demand; read-only and lazy (never slows default drive scan). Tiered hashing keeps I/O bounded. |
| **Repeatable `Benchmarks` harness** | High Value | Guards against silent regressions in scan throughput and memory allocation as analyzers grow. |
| **Extension/type grouping & top-N largest files** | High Value | Already in `Analysis.cs`; fast in-memory aggregation answers "what's eating this folder?" immediately. |
| **Inline disk-share bar rendering in `ListView`** | High Value | Instant visual hierarchy via owner-draw GDI—no charting library needed. |
| **Scheduled `/check` mode & quiet low-space alerts** | High Value | Already proven in `Watch.cs`; turns Storage Watch from reactive tool into proactive early warning. |
| **Saved Inspector presets / column state** | Optional | Small UX polish; negligible size cost if persisted in `Settings`. |
| **JSON report export alongside TSV/CSV** | Optional | Useful for scripting; only add if schema is tiny and requires no third-party serializer. |
| **Dark / high-contrast theme toggle** | Optional | Nice accessibility/comfort win in WinForms, provided it avoids fragile custom control rewrites. |
| **Folder age / staleness bucketing** | Optional | Helps prioritize old untouched build folders; cheap to compute from `FILETIME` already read during walk. |
| **NTFS USN Journal / MFT fast-scan mode** | Deferred | Potentially much faster on NTFS, but requires elevation/admin privileges and adds substantial edge-case complexity. Revisit in v3.x. |
| **Visual treemap / sunburst canvas** | Deferred | Helpful for exploration, but custom layout/hit-testing/DPI scaling adds UI complexity. List + share bars cover 90% of value in v2.0. |
| **Signed releases / Winget manifest** | Deferred | Distribution convenience for v2.x once architecture and CLI/UI surface stabilize. |
| **Removable / external drive profiling** | Deferred | Current `Policy.Drives()` intentionally restricts to `DriveType.Fixed` for safety and predictable availability. |
| **Background tray resident agent** | Rejected | Wastes RAM/handles continuously when a zero-footprint Task Scheduler `/check` run does the job. |
| **Auto-delete / silent scheduled cleanup** | Rejected | Unacceptable risk of deleting active work or unrecoverable data. Confirmation is non-negotiable. |
| **Permanent deletion / file shredder** | Rejected | Violates Recycle-Bin-only safety guarantee. Users have Explorer/CLI if they explicitly want permanent removal. |
| **Cloud sync / telemetry / auto-updater** | Rejected | Violates offline-first, zero-network, privacy-by-construction principles. |
| **Bundling Electron / WebView2 / .NET 8 self-contained** | Rejected | Inflates binary from ~42–100 KiB to 50–150+ MB, slows cold start, and breaks zero-runtime simplicity. |
| **Heuristic "registry / PC optimizer" cleaners** | Rejected | Low accuracy, high risk of breaking Windows, zero relevance to honest storage reporting. |
| **Following symlinks / junctions / `WinSxS` mutation** | Rejected | High risk of infinite loops, double-counting, and catastrophic cross-volume deletion. |

---

## Decision Rule for Future Proposals

Accept a new feature into the core binary only if it satisfies **at least three** of:
1. Directly answers one of the 10 core user outcomes.
2. Preserves read-only-by-default / Recycle-Bin-only safety.
3. Adds `< 15 KiB` compiled IL and zero external dependencies.
4. Does not measurably regress cold start, idle RAM, or default scan speed.
5. Can be covered by a deterministic test in `Tests.exe`.
