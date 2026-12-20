# Feature Matrix: Competitive Benchmarks vs. Storage Watch Opportunity

Legend: `Yes` = supported natively · `Partial` = limited, flag/edition-gated, or indirect · `No` = not supported · `N/A` = not applicable · `Planned` = recommended Storage Watch capability.

| Tool | License | Type | Windows Native | Primary Language | Scan Strategy | Allocated vs Logical | Hard Links Dedup | Sparse Files | Cloud Placeholders | Visualization | Cleanup / Safety Model | Dev Cache Intel | Trend / Alerts |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **WinDirStat (2.x)** | GPL-3.0+ | Open Source | Yes | C++ (MFC) | API + elevated MFT (2.x) | Partial (improved in 2.x) | Partial (improved in 2.x) | Partial | Partial | Treemap, Tree, Flame/Sunburst (2.x) | Recycle Bin / Delete / Actions | No | No |
| **QDirStat** | GPL-2.0-only | Open Source | No (Linux) | C++ (Qt) | Recursive POSIX + cache | Yes | Yes (proportional + Discover) | Yes (Discover) | N/A | Tree + Treemap | Custom actions, trash, filters | No | No |
| **Filelight** | GPL-2.0+ / GPL-3.0 | Open Source | Partial (KDE) | C++ (Qt/KDE) | Recursive API | No (logical focus) | No | No | No | Concentric rings (sunburst) | Basic delete / open | No | No |
| **Baobab** | GPL-2.0+ | Open Source | No (Linux) | Vala | Async GIO | No (logical, SI 1000-base) | No | No | No | Rings + Treemap | Move to Trash | No | No |
| **GrandPerspective** | GPL-2.0+ | Open Source | No (macOS) | Objective-C | Recursive API | Partial | No | No | No | Cushioned treemap | Trash, scan filters | No | No |
| **SquirrelDisk** | AGPL-3.0 | Open Source | Yes | Rust (`egui`) | Async concurrent + SSH/rclone | Yes | Yes (counted once) | Partial | Yes (0 local bytes) | Animated sunburst + treemap + live watch | System path guards, Trash | No | No |
| **DiskUsage (Android)** | GPL-2.0+ | Open Source | No (Android) | Java + C (JNI) | Native recursive | No (logical) | No | No | No | Zoomable proportional bars | Confirm delete | No | No |
| **ncdu** | MIT | Open Source | Partial (WSL/Cygwin) | C / Zig (v2) | Single-thread + JSON cache | Yes (`a` toggle) | Yes (modern inode tracking) | Partial | N/A | Interactive ncurses TUI | Confirm delete, `-r` read-only | No | No |
| **gdu** | MIT | Open Source | Yes | Go | Parallel SSD / seq HDD | Yes | Yes (inode tracking) | Partial | Partial | Interactive TUI + bars | Confirm delete, read-only | No | No |
| **dust** | Apache-2.0 | Open Source | Yes | Rust | Parallel traversal | Yes (default) | Partial | Partial | No | Instant CLI bar tree | Read-only (no delete) | No | No |
| **dua-cli** | MIT | Open Source | Yes | Rust | Parallel multi-thread | Yes | Yes (hard links + clones) | Partial | No | CLI summary + interactive TUI | Mark/stage + confirm | No | No |
| **BleachBit** | GPL-3.0 | Open Source | Yes | Python (GTK) | CleanerML XML rules | N/A (targeted files) | N/A | N/A | N/A | Category checkboxes | Mandatory preview, whitelist, shred | Partial (few) | No |
| **Czkawka / Krokiet** | MIT (core) / GPL-3.0 (Krokiet) | Open Source | Yes | Rust | Multi-stage hash + perceptual | Yes (exact bytes) | Partial (checks) | No | No | Grouped results table | Select rules, Trash, hardlink opt | No | No |
| **dupeGuru** | GPL-3.0 | Open Source | Yes | Python (Qt5) | Content / fuzzy / media match | N/A | N/A | N/A | N/A | Grouped match table | Reference-dir lock, Trash | No | No |
| **rmlint** | GPL-3.0 | Open Source | No (Linux) | C | Parallel + multi-stage hash | Yes | Yes (dedup option) | No | N/A | CLI | Generates reviewable shell script | No | No |
| **FSlint** | GPL-2.0+ | Open Source (Legacy) | No (Linux) | Python + sh | Shell/Python scans | No | Partial | No | N/A | Legacy GTK2 tabs | Manual select | No | No |
| **npkill** | MIT | Open Source | Yes (Node) | TypeScript | Recursive target search | No (logical) | No | No | No | Interactive CLI list | Spacebar delete, optional Trash | Yes (`node_modules`) | No |
| **Kondo** | MIT | Open Source | Yes | Rust | Project marker detection | No (logical) | No | No | No | CLI + optional `kondo-ui` | Per-project confirm, age filter | Yes (20+ stacks) | No |
| **cargo-cache** | Apache-2.0 OR MIT | Open Source | Yes | Rust | `$CARGO_HOME` inspection | No | No | No | No | CLI summary | `--dry-run`, retention rules | Yes (Cargo) | No |
| **cargo-sweep** | MIT | Open Source | Yes | Rust | Project `target/` + metadata | No | No | No | No | CLI summary | `--dry-run`, `--time`/toolchain | Yes (Cargo) | No |
| **WizTree** | Proprietary (Personal Free) | Benchmark | Yes | Native | Direct NTFS MFT + API fallback | Yes | Yes (counted once) | Yes | Yes (Allocated Size) | Treemap + Tree + Top Files | Recycle Bin / Delete | No | No |
| **TreeSize** | Proprietary (Free / Paid) | Benchmark | Yes | Native | MFT (local NTFS) + API | Yes | Yes | Yes | Yes | Tree, Treemap, Charts | Recycle Bin, Dedup (paid) | No | Paid |
| **SpaceSniffer** | Proprietary Freeware | Benchmark | Yes | Native | Recursive Windows API | Partial | No | No | Partial | Dynamic zoomable treemap | Filters + Explorer shell | No | No |
| **FolderSizes** | Proprietary Commercial | Benchmark | Yes | Native 64-bit | High-speed Windows API | Yes | Yes | Yes | Yes | Reports, Charts, Treemap | Reporting-first audits | No | Yes (Snapshots) |
| **Storage Watch (Target)** | **MIT** | **Open Source** | **Yes (.NET 4.8 WinForms)** | **C#** | **Progressive API + optional elevated NTFS fast scan** | **Planned** | **Planned (File ID)** | **Planned** | **Planned (0 local bytes)** | **Planned (Tree + Treemap + Dashboard)** | **Planned (Preview/Plan + Recycle Bin + Protected Paths)** | **Planned (Marker + Age)** | **Planned (Alerts + History)** |

---

## Capability Gaps Highlighted by the Matrix

1. **No MIT-licensed native Windows GUI disk analyzer** exists in the table above; all native Windows GUI tools are either proprietary or GPL/AGPL.
2. **Monitoring + Trend Alerts** are missing from almost every open-source analyzer (only commercial **FolderSizes** and paid **TreeSize** emphasize snapshots/history).
3. **Developer-cache cleanup** (`npkill`, `Kondo`, `cargo-cache`, `cargo-sweep`) lives exclusively in separate ecosystem CLI tools — none integrate into a unified Windows visual analyzer with safety previews.
4. **NTFS edge-case accuracy** (hard links, sparse files, OneDrive online-only placeholders) is a major differentiator separating modern leaders (WizTree, TreeSize, SquirrelDisk, QDirStat) from legacy directory walkers.
