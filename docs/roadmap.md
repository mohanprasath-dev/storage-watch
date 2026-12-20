# Storage Watch — Phased Roadmap

This roadmap moves deliberately from the hardened v2.0 foundation through targeted v2.x ergonomics and carefully gated v3.x investigations—without sacrificing the standalone, offline, zero-dependency executable model.

---

## Phase 1: v2.0 — Modular Core & Expanded Insight (Current Release)

**Goal:** Evolve the compact v1.x utility (~41.5 KiB) into a clean, modular, ~100 KiB standalone disk-intelligence tool with zero regressions in safety or portability.

- **Architecture Modularization**
  - Extract configuration into `Settings` (local file persistence, defaults matching `Policy.LowPercent = 15` and `Policy.IntervalDays = 7`).
  - Keep `Policy` focused strictly on drive eligibility, path validation, protected-folder exclusions, reparse-point checks, and TOCTOU `Request()`.
  - Keep `Scan` and `Analysis` cleanly decoupled via shared data contracts (`FolderEntry`, `Analysis.Bucket`, scan metadata).
- **Developer & Storage Intelligence**
  - **`DevIntel`:** Expand marker-verified detection beyond Node (`node_modules`), Rust (`target`), and Next.js (`.next`), adding clear category labels, risk hints, and non-executable rebuild guidance.
  - **`Duplicates`:** Opt-in, read-only duplicate detection (size bucket → partial hash → full SHA-256) strictly scoped to a user-chosen folder.
  - **`History`:** Retain structured multi-scan snapshots beyond a single `previous.tsv` diff so users can inspect growth over multiple weeks.
- **UI & Verification**
  - Maintain responsive `Watch` and `Inspector` WinForms views with owner-drawn share bars, sorting, filtering, cancellation, and formula-safe CSV export.
  - Add repeatable **`Benchmarks`** harness for scan throughput, allocation overhead, and duplicate hashing.
  - Expand **`Tests`** suite covering `Policy`, `Analysis`, `Settings`, `DevIntel`, `Duplicates`, and `History`—all compiling and running via `build.ps1 -Test`.

**Exit Criteria:** All v2.0 acceptance criteria in [product-requirements.md](product-requirements.md) met; `bin\StorageWatch.exe <= 200 KiB` (actual v2.0 build: 162.0 KiB); zero `/warnaserror` issues; zero network calls.

---

## Phase 2: v2.x — Ergonomics, Visibility & Performance Polish

**Goal:** Make repeat investigations faster and more informative for daily developers while keeping the core binary lean and unprivileged.

- **v2.1 — Better Inspection UX**
  - Persist `Inspector` column sort, filter, and window geometry via `Settings`.
  - Add staleness / last-modified age filters (e.g., untouched `> 30d`, `> 90d`, `> 180d`) using `FILETIME` data already collected during enumeration.
  - Add keyboard-first navigation shortcuts (filter focus, drill-down, back, Explorer reveal).
- **v2.2 — Richer Trends & Reporting**
  - Visual sparkline or lightweight GDI trend bar for drive free space and tracked folder growth from `History`.
  - Optional dependency-free JSON export alongside TSV/CSV for local power-user scripts.
  - Clearer summary diff view showing top growers, biggest drops, and net change between any two retained snapshots.
- **v2.3 — Scan Efficiency & Packaging**
  - Profile and reduce per-file allocations in `Scan.walk()` and `Analysis.Visit()` guided by `Benchmarks`.
  - Optional parallel directory-metadata reads where SSD measurements show real wins without destabilizing HDDs or exceeding memory targets.
  - Publish clean release automation (checksums, reproducible build notes, optional WinGet manifest once stable).

**Guardrail:** No new runtime dependencies, no always-on tray daemon, no permanent-delete paths.

---

## Phase 3: v3.x — High-Impact Optional Investigations

**Goal:** Explore ambitious capabilities only after proving they fit within Storage Watch's safety, simplicity, and maintenance constraints.

- **Opt-In Elevated NTFS Fast Scan (USN Journal / MFT)**
  - Strict fallback to standard unprivileged `FindFirstFileEx` walk.
  - Only shipped if benchmarks show dramatic speedups *and* hard-link/compression accuracy matches `Analysis.cs`.
- **Lightweight GDI Treemap View**
  - Interactive proportional rectangle view inside `Inspector` using pure `System.Drawing` (no third-party charting/WebGL stack).
  - Strictly read-only navigation synchronized with the folder breakdown grid.
- **Configurable Safe-Root Manager UI**
  - Guided in-app editor for `cleanup-roots.txt` with real-time `Policy.Local()` validation and protected-folder rejection previews.
- **Staged Analyzer Plugin Contract (Compile-Time)**
  - Evaluate whether additional domain analyzers (e.g., VM disks, container layers, game libraries) justify a formalized internal `IAnalyzer` registry while preserving single-exe compilation.

**Explicit Non-Goals Across All Phases:** Telemetry, cloud sync, auto-updaters, silent/unconfirmed deletion, permanent shredding, or migrating away from a tiny standalone executable without a compelling platform mandate.
