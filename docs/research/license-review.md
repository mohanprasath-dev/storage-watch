# License Review & MIT-Clean Governance

> **Project:** Storage Watch — **MIT License** (Windows C# / .NET Framework 4.8 / Windows Forms)
> **Purpose:** Verify the exact license of each researched project and establish strict clean-room rules so Storage Watch remains 100% MIT-clean and safe for commercial and open-source adoption.

---

## 1. Verified License Summary

| Project | Repository / Official Site | Verified License | Category | Direct Code Reuse in MIT Project? |
| :--- | :--- | :--- | :--- | :--- |
| **ncdu** | https://dev.yorhel.nl/ncdu | MIT | Permissive | Allowed (with attribution; conceptual only here) |
| **gdu** | https://github.com/dundee/gdu | MIT | Permissive | Allowed (with attribution; Go) |
| **dua-cli** | https://github.com/Byron/dua-cli | MIT | Permissive | Allowed (with attribution; Rust) |
| **npkill** | https://github.com/voidcosmos/npkill | MIT | Permissive | Allowed (with attribution; TS) |
| **Kondo** | https://github.com/tbillington/kondo | MIT | Permissive | Allowed (with attribution; Rust) |
| **cargo-sweep** | https://github.com/holmgr/cargo-sweep | MIT | Permissive | Allowed (with attribution; Rust) |
| **cargo-cache** | https://github.com/matthiaskrgr/cargo-cache | Apache-2.0 OR MIT | Permissive (Dual) | Allowed under MIT option (with attribution; Rust) |
| **dust** | https://github.com/bootandy/dust | Apache-2.0 | Permissive | Compatible with notice requirements; note patent clause |
| **Czkawka (Core/CLI)** | https://github.com/qarmin/czkawka | **MIT** (Core/CLI/legacy GTK) | Permissive *(mixed repo)* | **Verify file-level license!** Core is MIT; **do NOT touch GPL-3.0 Krokiet/Cedinia frontends** |
| **QDirStat** | https://github.com/shundhammer/qdirstat | GPL-2.0-only | Strong Copyleft | **NO — concepts only** |
| **GrandPerspective** | https://sourceforge.net/projects/grandperspectiv/ | GPL-2.0-or-later | Strong Copyleft | **NO — concepts only** |
| **FSlint** | https://github.com/pixelb/fslint | GPL-2.0-or-later | Strong Copyleft | **NO — concepts only** |
| **DiskUsage (Android)** | https://github.com/IvanVolosyuk/diskusage | GPL-2.0-or-later | Strong Copyleft | **NO — concepts only** |
| **Baobab** | https://github.com/GNOME/baobab | GPL-2.0-or-later | Strong Copyleft | **NO — concepts only** |
| **Filelight** | https://github.com/KDE/filelight | GPL-2.0-or-later / GPL-3.0 | Strong Copyleft | **NO — concepts only** |
| **WinDirStat** | https://github.com/windirstat/windirstat | GPL-3.0-or-later (1.x was GPL-2.0) | Strong Copyleft | **NO — concepts only** |
| **BleachBit** | https://github.com/bleachbit/bleachbit | GPL-3.0 | Strong Copyleft | **NO — concepts/rule-format ideas only** |
| **dupeGuru** | https://github.com/arsenetar/dupeguru | GPL-3.0 | Strong Copyleft | **NO — concepts only** |
| **rmlint** | https://github.com/sahib/rmlint | GPL-3.0 | Strong Copyleft | **NO — concepts only** |
| **SquirrelDisk** | https://github.com/adileo/squirreldisk | AGPL-3.0 | Strong Network Copyleft | **NO — concepts only** |
| **WizTree** | https://diskanalyzer.com/ | Proprietary (Free personal / Paid commercial) | Closed Source | **NO — black-box benchmark only** |
| **TreeSize** | https://www.jam-software.com/treesize_free | Proprietary (Free tier / Paid subscription) | Closed Source | **NO — black-box benchmark only** |
| **SpaceSniffer** | http://www.uderzo.it/main_products/space_sniffer/ | Proprietary Freeware | Closed Source | **NO — black-box benchmark only** |
| **FolderSizes** | https://www.foldersizes.com/ | Proprietary Commercial | Closed Source | **NO — black-box benchmark only** |

---

## 2. Important Nuances & Risks Identified

1. **Mixed-License Repositories (`Czkawka`)**:
   - The `qarmin/czkawka` repository contains MIT-licensed core/CLI code alongside **GPL-3.0** GUI frontends (`Krokiet` / `Cedinia`). Any future inspiration or dependency review must check the exact file/crate license header rather than assuming the entire repo is MIT.
2. **Legacy vs. Modern License Changes (`WinDirStat`)**:
   - Older WinDirStat 1.x releases (SourceForge) were GPL-2.0, while modern 2.x (GitHub) is GPL-3.0-or-later. Both are incompatible with MIT code reuse.
3. **Commercial Freeware Confusion (`WizTree`, `SpaceSniffer`, `TreeSize`)**:
   - "Free to download" does **not** mean open source or commercially unrestricted:
     - **WizTree** requires a paid license for commercial use.
     - **TreeSize Free** is personal-use only; enterprise features require paid subscriptions.
     - **SpaceSniffer** is free for commercial use but remains closed-source proprietary freeware.
4. **AGPL-3.0 (`SquirrelDisk`)**:
   - Strongest copyleft license in the set. Never copy source code, shaders, or asset files from SquirrelDisk into Storage Watch.
5. **Dual-Licensed & Apache-2.0 Tools (`cargo-cache`, `dust`)**:
   - `cargo-cache` allows election of MIT; `dust` is Apache-2.0 (which includes a patent grant and NOTICE obligations). Because Storage Watch is written in C# (.NET Framework 4.8), no Rust/Go/TS code needs to be vendored anyway—reimplementing general algorithms in clean C# keeps dependency licensing minimal.

---

## 3. Clean-Room Rules for Storage Watch Contributors

To protect Storage Watch's **MIT license**:

1. **Never copy or port code** from GPL-2.0, GPL-3.0, AGPL-3.0, or proprietary tools — including XML rule files (`BleachBit` CleanerML files are GPL-3.0 data files; author Storage Watch's JSON/XML cleanup rules from scratch based on public vendor documentation).
2. **Never copy UI artwork, icons, or exact wording/descriptions** from competing tools.
3. **Only adopt non-copyrightable ideas and industry-standard algorithms**, implemented independently in C#:
   - Squarified treemap layout (Bruls, Huizing, van Wijk — published academic algorithm).
   - Multi-stage duplicate hashing (group by size -> partial hash -> full SHA-256).
   - Allocated size vs logical size reporting via documented Win32 APIs (`GetCompressedFileSizeW`, `GetFileInformationByHandle`, `FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS`, `FILE_ATTRIBUTE_SPARSE_FILE`).
   - Hard-link deduplication via `(VolumeSerialNumber, FileIndexHigh/Low)`.
   - Preview/plan-before-execute cleanup with Recycle Bin default (`Microsoft.VisualBasic.FileIO.FileSystem` or `SHFileOperationW`).
   - Project-marker detection (`package.json`, `Cargo.toml`, `*.csproj`, `pom.xml`, etc.) with age thresholds.
4. **Third-party NuGet packages** added to Storage Watch must be strictly permissive (MIT, BSD-2/3-Clause, Apache-2.0, ISC) and recorded in `THIRD-PARTY-NOTICES.md` if bundled.
