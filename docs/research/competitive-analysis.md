# Competitive Analysis: Disk Usage Analyzers & Cleanup Tools

> **Scope:** Factual, MIT-clean research of 19 open-source projects and 4 proprietary benchmarks to inform **Storage Watch** (MIT-licensed, standalone Windows C# / .NET Framework 4.8 / Windows Forms disk monitor and safe cleanup tool).
> **Note:** Research covers concepts, architectures, capabilities, and licensing only. No GPL/AGPL source code is copied or referenced for implementation.

---

## 1. Graphical Disk Space Analyzers (Open Source)

### WinDirStat (2.x)
- **Repository:** https://github.com/windirstat/windirstat
- **License:** GPL-3.0-or-later (legacy 1.1.2 was GPL-2.0)
- **Status:** Actively maintained (revived as 2.x after a long hiatus)
- **Platforms:** Windows
- **Language / Stack:** C++ (MFC / Win32)
- **Scanning Strategy:** Standard Windows enumeration by default; accelerated NTFS MFT-based scanning when elevated as Administrator in 2.x.
- **Accuracy:** Historically double-counted hard links and logical cloud sizes in 1.x; 2.x improves modern Windows compatibility and NTFS handling.
- **Visualization:** Squarified treemap, directory tree, extension breakdown, plus 2.x additions (flame graphs / sunburst views).
- **Safety Mechanisms:** Send to Recycle Bin or permanent delete, user-defined cleanup actions, confirmation prompts.
- **Strengths:** Iconic Windows UX, revived active maintenance, open source, MFT acceleration in 2.x.
- **Weaknesses:** GPL-3.0 prevents code reuse in MIT projects; C++ MFC legacy heritage; lacks built-in proactive disk monitoring/alerts and developer-cache intelligence.

### QDirStat
- **Repository:** https://github.com/shundhammer/qdirstat
- **License:** GPL-2.0-only
- **Status:** Actively maintained
- **Platforms:** Linux / Unix (Qt; independent of KDE libraries)
- **Language / Stack:** C++ (Qt)
- **Scanning Strategy:** Recursive POSIX directory traversal; supports reading cached scan files.
- **Accuracy:** Strong low-level accuracy. Tracks **allocated size** vs apparent size, handles hard links proportionally (`size / link_count`), and exposes dedicated **Discover** queries for sparse files, multiple hard links, broken symlinks, oldest/newest, and largest files.
- **Visualization:** Tree view + cushioned treemap.
- **Safety Mechanisms:** Customizable user-defined cleanup actions (move to trash, delete, compress, open terminal) with safety filters and confirmation prompts.
- **Strengths:** Best-in-class cleanup discovery ("Discover" menu), transparent allocated vs logical accounting, hard-link & sparse-file visibility.
- **Weaknesses:** Linux-only; no Windows build; GPL-2.0-only.

### Filelight
- **Repository:** https://github.com/KDE/filelight (read-only mirror of KDE GitLab)
- **License:** GPL-2.0-or-later / GPL-3.0
- **Status:** Actively maintained
- **Platforms:** Linux / KDE (also Windows/macOS builds available via KDE ecosystem)
- **Language / Stack:** C++ (Qt / KDE Frameworks)
- **Scanning Strategy:** Recursive directory traversal.
- **Accuracy:** Primarily logical/apparent file sizes; fewer low-level NTFS/sparse diagnostics than QDirStat.
- **Visualization:** Concentric ring (sunburst-style) radial chart with interactive drill-down.
- **Safety Mechanisms:** Delete/open actions integrated with KDE/Dolphin conventions.
- **Strengths:** Very intuitive radial visualization for non-technical users.
- **Weaknesses:** Heavy Qt/KDE runtime footprint on Windows; limited cleanup intelligence and NTFS accuracy controls.

### Baobab (GNOME Disk Usage Analyzer)
- **Repository:** https://github.com/GNOME/baobab (mirror of GNOME GitLab)
- **License:** GPL-2.0-or-later
- **Status:** Actively maintained
- **Platforms:** Linux (GNOME)
- **Language / Stack:** Vala (rewritten from C)
- **Scanning Strategy:** Asynchronous directory traversal via GIO/GLib.
- **Accuracy:** Logical/apparent sizes; displays decimal SI units (1000-based MB/GB), which can confuse users comparing against binary GiB tools.
- **Visualization:** Toggleable rings chart (sunburst) and treemap.
- **Safety Mechanisms:** Move to Trash via desktop integration.
- **Strengths:** Clean, minimalist UI; remote/network location support via GVfs.
- **Weaknesses:** Linux-only; SI vs binary unit ambiguity; no advanced cleanup rules or Windows support.

### GrandPerspective
- **Repository:** https://sourceforge.net/projects/grandperspectiv/ (community mirrors on GitHub)
- **License:** GPL-2.0-or-later
- **Status:** Actively maintained
- **Platforms:** macOS
- **Language / Stack:** Objective-C
- **Scanning Strategy:** Recursive filesystem walk on APFS/HFS+.
- **Accuracy:** Logical/apparent file size focus; configurable filtering (e.g., skipping invisible/system items).
- **Visualization:** Cushioned treemap with color mapping by file type, folder, or age.
- **Safety Mechanisms:** Reveal in Finder, move to Trash, scan filters.
- **Strengths:** Fast, focused macOS treemap workflow with saved scan snapshots.
- **Weaknesses:** macOS-only; no NTFS/Windows features.

### SquirrelDisk
- **Repository:** https://github.com/adileo/squirreldisk
- **License:** AGPL-3.0
- **Status:** Actively maintained
- **Platforms:** Windows, macOS, Linux
- **Language / Stack:** Rust (`egui` immediate-mode GUI; note: not Tauri/Electron)
- **Scanning Strategy:** Asynchronous concurrent scanning of local drives, SSH remotes, and rclone cloud storage; **progressive live-building** renders charts during scan.
- **Accuracy:** Counts hard links once, treats cloud-only placeholders as 0 bytes locally, guards critical system paths.
- **Visualization:** Animated sunburst chart and treemap with small-file grouping and live file-watcher updates.
- **Safety Mechanisms:** Critical system path protection and Recycle Bin / trash deletion.
- **Strengths:** Modern UX, progressive scan rendering, live watcher, honest hard-link & cloud-placeholder accounting, CLI JSON mode.
- **Weaknesses:** **AGPL-3.0** (strong copyleft); standard traversal rather than direct NTFS MFT parsing.

### DiskUsage (Android Variant)
- **Repository:** https://github.com/IvanVolosyuk/diskusage
- **License:** GPL-2.0-or-later
- **Status:** Legacy / slow maintenance
- **Platforms:** Android
- **Language / Stack:** Java + C (JNI native scanner)
- **Scanning Strategy:** Native recursive directory scan optimized for Android storage permissions.
- **Accuracy:** Logical file size reporting.
- **Visualization:** Signature zoomable proportional stacked horizontal bars (icicle-style layout).
- **Safety Mechanisms:** Confirmation before deletion; scoped to user-accessible storage.
- **Strengths:** Very intuitive zoomable proportional block diagram on constrained screens.
- **Weaknesses:** Android-only (not a Windows desktop tool); constrained by modern Android Scoped Storage; GPL-2.0-or-later.

---

## 2. Terminal / CLI Disk Usage Analyzers (Open Source)

### ncdu
- **Repository:** https://dev.yorhel.nl/ncdu (mirror/forks on GitHub such as https://github.com/rcalixte/ncdu)
- **License:** MIT
- **Status:** Actively maintained (v2.x Zig rewrite, latest noted v2.9.2)
- **Platforms:** Linux, macOS, BSD (Windows via WSL/Cygwin; not primarily native Windows GUI)
- **Language / Stack:** C (v1.x) / Zig (v2.x)
- **Scanning Strategy:** Single-threaded fast POSIX traversal with JSON export/import cache.
- **Accuracy:** Toggles apparent vs disk usage (`a` key); modern versions track hard links via inode deduplication.
- **Visualization:** Interactive ncurses text tree with proportional ASCII/bar indicators.
- **Safety Mechanisms:** Interactive confirmation before delete; read-only mode flag (`-r`).
- **Strengths:** MIT license, ultra-low memory footprint, portable JSON scan format, ubiquitous in server ops.
- **Weaknesses:** Terminal-only; not designed as a native Windows desktop tool.

### gdu
- **Repository:** https://github.com/dundee/gdu
- **License:** MIT
- **Status:** Actively maintained (v5.x / v6.x)
- **Platforms:** Linux, macOS, Windows (native binaries)
- **Language / Stack:** Go
- **Scanning Strategy:** Parallel traversal optimized for SSDs; sequential fallback option for HDDs.
- **Accuracy:** Tracks inodes/hard links to prevent double-counting; supports apparent vs allocated disk usage.
- **Visualization:** Interactive TUI with bars and keyboard navigation; non-interactive output.
- **Safety Mechanisms:** Delete confirmation, dry-run/safe flags, read-only browsing.
- **Strengths:** MIT license, very fast on NVMe/SSDs, native cross-platform binaries including Windows.
- **Weaknesses:** TUI only; no visual treemap/sunburst; no proactive cleanup rules or Recycle Bin-focused desktop UX.

### dust
- **Repository:** https://github.com/bootandy/dust
- **License:** Apache-2.0
- **Status:** Actively maintained (v1.2.x)
- **Platforms:** Linux, macOS, Windows (native binaries)
- **Language / Stack:** Rust
- **Scanning Strategy:** Parallel directory traversal.
- **Accuracy:** Block-allocated disk usage by default, optional apparent size flag; tree aggregation can differ on complex hard-link layouts depending on flags.
- **Visualization:** Compact instant terminal tree with scaled ASCII/Unicode bars (no interactive TUI required).
- **Safety Mechanisms:** Read-only by design (no built-in destructive deletion).
- **Strengths:** Apache-2.0, zero-risk read-only output, instant mental model of top consumers.
- **Weaknesses:** Read-only (no cleanup); no GUI.

### dua-cli
- **Repository:** https://github.com/Byron/dua-cli
- **License:** MIT
- **Status:** Actively maintained (v3.2.x)
- **Platforms:** Linux, macOS, Windows (native binaries, WinGet)
- **Language / Stack:** Rust
- **Scanning Strategy:** Parallel multi-threaded traversal.
- **Accuracy:** Explicitly handles hard links and filesystem clones; supports apparent vs allocated size views.
- **Visualization:** Fast non-interactive summary or interactive TUI (`dua interactive`).
- **Safety Mechanisms:** Mark-and-delete staging workflow with explicit confirmation in interactive mode.
- **Strengths:** MIT license, blazingly fast parallel I/O, Windows-native support, staged deletion UX.
- **Weaknesses:** Terminal-only; lacks scheduled monitoring, trend alerts, or visual treemaps.

---

## 3. System Cleaners & Duplicate Finders (Open Source)

### BleachBit
- **Repository:** https://github.com/bleachbit/bleachbit
- **License:** GPL-3.0
- **Status:** Actively maintained
- **Platforms:** Windows, Linux
- **Language / Stack:** Python (GTK GUI + CLI)
- **Scanning Strategy:** Rule-driven **CleanerML** XML definitions targeting known browser, OS, and application cache/temp paths.
- **Accuracy:** File-size summing of matched cleanup targets; does not provide full-drive disk space mapping.
- **Visualization:** Checkbox tree of cleanup categories with preview byte totals.
- **Safety Mechanisms:** Mandatory **Preview** mode before cleaning, allowlists/whitelists, optional secure file shredding.
- **Strengths:** Declarative rule format concept (XML definitions separated from code), preview-first workflow, deep Windows app cache coverage.
- **Weaknesses:** GPL-3.0; Python/GTK runtime overhead on Windows; no full-disk treemap or real-time monitoring.

### Czkawka (and Krokiet frontend)
- **Repository:** https://github.com/qarmin/czkawka
- **License:** **Mixed** — MIT for core/CLI/legacy GTK; GPL-3.0 for newer Slint-based **Krokiet** / Cedinia frontends.
- **Status:** Actively maintained (default GUI transitioned toward Krokiet)
- **Platforms:** Windows, macOS, Linux
- **Language / Stack:** Rust
- **Scanning Strategy:** Multi-threaded hashing (partial hash -> full hash pre-filtering), perceptual image hashing, empty folder/file scans.
- **Accuracy:** High precision for exact duplicates via BLAKE3/XXH3/SHA hashing and size pre-grouping; handles symlink/hardlink checks.
- **Visualization:** Tabular grouped results with previews (images, metadata).
- **Safety Mechanisms:** Dry-run/select rules (keep newest/oldest/shortest path), move to Trash option, hardlink/symlink replacement options.
- **Strengths:** Fast MIT-licensed Rust core concepts (multi-stage hashing, trash-first deletion, broad dedup modes).
- **Weaknesses:** Care required around mixed MIT/GPL-3.0 frontend licensing; no full-drive treemap or continuous storage alerting.

### dupeGuru
- **Repository:** https://github.com/arsenetar/dupeguru
- **License:** GPL-3.0
- **Status:** Active / maintenance mode (latest noted v4.3.1, installer + portable zip for Windows)
- **Platforms:** Windows, macOS, Linux
- **Language / Stack:** Python (Qt5 GUI on Windows)
- **Scanning Strategy:** Content, filename, music tag, and picture fuzzy matching.
- **Accuracy:** Good fuzzy duplicate detection with configurable hardness percentage.
- **Visualization:** Grouped table with match percentage and reference-row protection.
- **Safety Mechanisms:** Reference directory protection (cannot auto-delete originals), Send to Trash, copy/move instead of delete.
- **Strengths:** Reference-directory safety pattern prevents accidental deletion of primary backups/libraries.
- **Weaknesses:** GPL-3.0; slower release cadence; no full-drive space visualization.

### rmlint
- **Repository:** https://github.com/sahib/rmlint
- **License:** GPL-3.0
- **Status:** Actively maintained
- **Platforms:** Linux / Unix (no native Windows support)
- **Language / Stack:** C
- **Scanning Strategy:** Highly optimized parallel traversal, inode/device awareness, multi-stage content hashing.
- **Accuracy:** Very high; detects duplicates, empty files/dirs, broken symlinks, non-stripped binaries, and bad UIDs/GIDs.
- **Visualization:** CLI output; generates an executable shell script rather than deleting directly.
- **Safety Mechanisms:** **Script-generation / plan-before-execute** model—never deletes by default without reviewing/running the generated plan; supports dry-run and hardlink/reflink deduplication.
- **Strengths:** Industry-leading safety model ("generate a reviewable plan before acting").
- **Weaknesses:** Linux-only; GPL-3.0; CLI-only.

### FSlint
- **Repository:** https://github.com/pixelb/fslint
- **License:** GPL-2.0-or-later
- **Status:** Unmaintained / legacy (largely superseded by Czkawka and rmlint)
- **Platforms:** Linux
- **Language / Stack:** Python (legacy GTK2) + shell scripts
- **Scanning Strategy:** Shell/Python helper scripts for duplicates, empty dirs, temp files, bad names, broken links.
- **Accuracy:** Functional historically, slow on modern TB drives.
- **Visualization:** Legacy GTK2 tabbed lists.
- **Safety Mechanisms:** Manual selection, dry-run concepts.
- **Strengths:** Pioneered unified "filesystem lint" categories.
- **Weaknesses:** Abandoned; legacy dependencies; Linux-only; GPL-2.0-or-later.

---

## 4. Developer-Cache & Artifact Cleaners (Open Source)

### npkill
- **Repository:** https://github.com/voidcosmos/npkill
- **License:** MIT
- **Status:** Actively maintained
- **Platforms:** Windows, macOS, Linux (Node.js)
- **Language / Stack:** TypeScript
- **Scanning Strategy:** Recursive search specifically targeting `node_modules` (and configurable target folders) with async size calculation.
- **Accuracy:** Sums directory contents; displays last-modified age to identify stale projects.
- **Visualization:** Interactive CLI list sorted by size/age with live reclaimed-space counter.
- **Safety Mechanisms:** Interactive spacebar deletion, optional Trash support, exclude patterns.
- **Strengths:** MIT license, laser-focused on a real developer pain point, staleness/age indicators.
- **Weaknesses:** Requires Node.js runtime; focused mainly on JS ecosystems rather than whole-disk monitoring.

### Kondo
- **Repository:** https://github.com/tbillington/kondo
- **License:** MIT
- **Status:** Actively maintained
- **Platforms:** Windows (WinGet `kondo` / `kondo-ui`), macOS, Linux
- **Language / Stack:** Rust
- **Scanning Strategy:** Detects **project marker files** (`package.json`, `Cargo.toml`, `build.gradle`, etc.) across 20+ ecosystems and calculates reclaimable artifact folders (`node_modules`, `target`, `.gradle`, `__pycache__`, etc.).
- **Accuracy:** Project-scoped artifact size reporting with last-modified age filtering (e.g., older than N days).
- **Visualization:** Clean CLI output plus optional UI (`kondo-ui`).
- **Safety Mechanisms:** Confirms per project before deleting; age threshold protects active projects.
- **Strengths:** MIT license; marker-file detection prevents false positives; cross-platform native Windows binary.
- **Weaknesses:** Developer-artifact only (not a general-purpose disk analyzer or monitor).

### cargo-cache & cargo-sweep
- **Repositories:**
  - `cargo-cache`: https://github.com/matthiaskrgr/cargo-cache
  - `cargo-sweep`: https://github.com/holmgr/cargo-sweep
- **Licenses:**
  - `cargo-cache`: Dual **Apache-2.0 OR MIT**
  - `cargo-sweep`: **MIT**
- **Status:** Actively maintained / mature
- **Platforms:** Windows, macOS, Linux (Rust / Cargo ecosystem)
- **Language / Stack:** Rust
- **Scanning Strategy:** Inspects `$CARGO_HOME` registry/git caches (`cargo-cache`) or project `target/` directories (`cargo-sweep`) using toolchain/access-time metadata.
- **Accuracy:** Exact byte/file accounting for Rust build artifacts and crate caches.
- **Visualization:** Summary CLI tables and dry-run previews.
- **Safety Mechanisms:** `--dry-run` mode, time-based (`--time`) and toolchain-based retention rules.
- **Strengths:** Permissive licenses; time- and toolchain-aware retention rules prevent deleting active build outputs.
- **Weaknesses:** Single-ecosystem (Rust) only.

---

## 5. Proprietary Benchmarks (Windows)

### WizTree
- **Website:** https://diskanalyzer.com/
- **License:** Proprietary (free for personal use; paid Supporter Code required for commercial use)
- **Platforms:** Windows
- **Scanning Strategy:** Direct **NTFS Master File Table (MFT)** parsing (requires Admin for raw NTFS volume access), falling back to standard enumeration for non-NTFS/network drives.
- **Accuracy:** Counts **hard links once**, distinguishes **Allocated Size** vs logical size, handles **sparse files** and **OneDrive cloud placeholders** accurately when viewing Allocated Size.
- **Performance:** Industry benchmark — scans multi-terabyte NTFS volumes in seconds.
- **Visualization:** Fast treemap + directory tree + file-type breakdown + top files list.
- **Safety Mechanisms:** Recycle Bin or permanent delete, confirmation prompts.
- **Strengths:** Unmatched NTFS scan speed, accurate allocated/hard-link/cloud-placeholder accounting, portable build.
- **Weaknesses:** Closed source; commercial use requires paid license; no proactive monitoring/alerts or safe developer-cache intelligence.

### TreeSize (JAM Software)
- **Website:** https://www.jam-software.com/treesize_free
- **License:** Proprietary (TreeSize Free for personal use; paid Personal/Professional subscriptions for commercial/advanced features)
- **Platforms:** Windows
- **Scanning Strategy:** MFT scanning on local NTFS drives (both Free and paid editions) plus standard API traversal for network/cloud.
- **Accuracy:** Allocated size vs logical size, cloud placeholder awareness, hard-link handling.
- **Visualization:** Tree view, treemap, bar charts, age/size histograms (paid).
- **Safety Mechanisms:** Move to Recycle Bin, undo/restore patterns in paid tiers, duplicate search.
- **Strengths:** Enterprise polish, scheduling/reporting in paid tiers, Windows Explorer shell integration.
- **Weaknesses:** Closed source; advanced features (scheduling, deduplication, automation) are paywalled.

### SpaceSniffer
- **Website:** http://www.uderzo.it/main_products/space_sniffer/
- **License:** Proprietary freeware (free for personal and commercial use, donation-supported; closed source)
- **Platforms:** Windows
- **Scanning Strategy:** Standard recursive Windows folder traversal (no direct MFT parsing).
- **Accuracy:** Logical/apparent size focus; filterable views.
- **Visualization:** Animated, zoomable nested squarified treemap with color coding and live filesystem watching.
- **Safety Mechanisms:** Custom file filters, confirmation prompts, delegates file operations to Explorer/Windows shell.
- **Strengths:** Zero-cost commercial freeware; iconic dynamic treemap; portable single executable.
- **Weaknesses:** Closed source; slower scans than MFT tools; sparse/hard-link/cloud accounting lags modern NTFS benchmarks.

### FolderSizes
- **Website:** https://www.foldersizes.com/
- **License:** Proprietary commercial (free limited edition/trial; paid perpetual license)
- **Platforms:** Windows
- **Scanning Strategy:** High-speed 64-bit Windows file system scanning across local, network, and enterprise shares.
- **Accuracy:** Allocated vs logical size, sparse/compressed awareness, aging and file-type analytics.
- **Visualization:** Rich tabular reports, bar/pie/treemap charts, historical snapshots, and trend comparisons.
- **Safety Mechanisms:** Reporting-first workflow, scheduled snapshots, exportable audits.
- **Strengths:** Enterprise reporting, historical disk growth tracking, duplicate/stale file reports.
- **Weaknesses:** Closed source; expensive commercial licensing.

---

## 6. Strategic Opportunities for Storage Watch (MIT / Windows / .NET 4.8 WinForms)

Based on this competitive landscape, Storage Watch occupies a **rare, high-value niche**: an **MIT-licensed, standalone, portable Windows GUI** (zero runtime install beyond .NET Framework 4.8, which ships with Windows 10/11) that combines **monitoring + accurate scanning + safe cleanup**.

1. **MIT-Licensed Alternative to Closed-Source & Copyleft Windows Tools**
   - Every major Windows GUI benchmark is either **proprietary** (WizTree, TreeSize, SpaceSniffer, FolderSizes) or **GPL/AGPL** (WinDirStat, SquirrelDisk, BleachBit). Commercial teams and enterprise IT admins can adopt, audit, and customize Storage Watch freely under MIT.
2. **Proactive Disk Monitoring & Growth Alerts (Unmet Need)**
   - Nearly all open-source tools are *reactive* (you open them only after running out of space). Storage Watch can differentiate via lightweight background threshold alerts, directory growth deltas, and snapshot history inspired by FolderSizes' trend concept.
3. **First-Class NTFS Accuracy Without Requiring Admin by Default**
   - Clearly surface **Allocated Size (Size on Disk)** vs **Logical Size** in the UI.
   - Detect **OneDrive / cloud placeholders** (`FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS` / `FILE_ATTRIBUTE_OFFLINE` / sparse reparse points) and report 0 local allocated bytes so users never panic over online-only folders.
   - Deduplicate **hard links** (via file index / volume ID) and flag **sparse files** — adopting QDirStat's transparent "Discover" mindset in a native Windows UI.
   - Optional elevated fast-scan path (clean-room NTFS / `FSCTL_ENUM_USN_DATA` or MFT reader concept) with graceful non-admin fallback.
4. **Plan-Before-Execute Safety Model**
   - Combine **BleachBit's preview-first declarative rules** (JSON/XML ruleset for Windows/app caches), **rmlint's reviewable cleanup plan**, **dupeGuru's protected/reference paths**, and **Windows Recycle Bin default** (never permanent delete by default) with explicit system-path guardrails.
5. **Built-In Developer-Artifact Intelligence**
   - Integrate **Kondo-style project-marker detection** (`package.json`, `Cargo.toml`, `*.csproj`, `pom.xml`, `build.gradle`, `.venv`) directly into the GUI with last-modified age filters so Windows developers can safely reclaim `node_modules`, `target`, `bin/obj`, and NuGet/npm/pip caches without installing Node, Rust, or Python.
6. **Progressive Live Results & Zero-Dependency Portability**
   - Adopt SquirrelDisk's *progressive live-building* UX principle (show top consumers as scanning proceeds, not after a blocking spinner) while staying a single lightweight WinForms binary.
