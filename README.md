# Storage Watch

A lightweight, local Windows disk analyzer and storage monitor. Understand where your disk space goes, inspect exact NTFS usage without double-counting hard links, track free-space trends, and review developer artifacts before recycling anything.

> **Read-only by default** · Standalone single binary · 100% offline · Zero telemetry · Zero AI/API dependencies · MIT License

![Storage Watch preview](preview.png)

## Key Features

- **Storage Overview Dashboard:** Drive summary cards, free-space health indicators, folder comparisons (**Largest increases** and **Newly listed paths**), and quick access to inspection and settings.
- **Folder Analyzer & Interactive Treemap:** Drill down into any folder with sortable breakdowns (**Folder breakdown**, **File types**, **100 largest files**, recent files) and an interactive squarified treemap (`src/Treemap.cs`). Supports Fast and Detailed scan modes plus formula-safe UTF-8 CSV export.
- **Accurate NTFS Accounting:** Distinguishes **Logical** size, **Known Allocated** size, **Shared** (hard-link deduplicated) bytes, **Sparse** files, **NTFS-compressed** files, **Cloud placeholders** (skipped during hashing to prevent downloads), and **Unknown** allocations.
- **Developer Storage Intelligence:** Marker-verified, read-only classification across 7 ecosystems (**JavaScript / TypeScript**, **Rust**, **.NET**, **Python**, **Java / Android**, **Containers / WSL**, and **IDE / Editor**) with risk tiers and official cleanup command hints. Detection never grants delete permission.
- **Opt-In Staged Duplicate Finder:** On-demand, read-only duplicate detection scoped to a chosen folder using a size → 64 KiB partial hash → full SHA-256 pipeline. Flags hard-link-only groups so you don't delete links expecting freed space.
- **Historical Free-Space Trends & Forecasting:** Retains rolling free-space samples (up to 90 entries in `status.txt`) with an embedded trend chart and transparent, history-based runway estimates.
- **Settings & Optional System Tray:** Local configuration for thresholds, scan intervals, exclusions, and UI preferences without touching the registry.
- **Recycle-Bin-Only Safe Cleanup:** Disabled by default. Only explicitly allow-listed, manifest-verified project folders can be sent to the Windows Recycle Bin after explicit confirmation (default **No**) and post-confirmation revalidation.

## Quick Start (Build & Test)

Requires 64-bit Windows with inbox **.NET Framework 4.8** and **Windows PowerShell 5.1**. No NuGet packages or external SDKs are needed.

```powershell
.\build.ps1 -Test
.\bin\StorageWatch.exe
```

1. Click **Scan fixed drives** to build your first baseline report.
2. Browse **Top-level folders**, **Project dependencies & builds**, or open **Folder Analyzer** to explore a directory with the breakdown table and treemap.
3. After a second scan, check **Largest increases** and **Newly listed paths** to see what grew.
4. Use **Open folder** to inspect contents in Explorer before deciding to clean anything up.

## Packaging & Upgrading

Build a portable release package (`dist\StorageWatch-2.0.0-win-x64-portable.zip` and `dist\SHA256SUMS.txt`) or upgrade an existing local installation:

```powershell
# Create a portable zip release and SHA-256 checksums
.\scripts\package-release.ps1

# Upgrade a local Storage Watch copy in place
.\scripts\upgrade-local.ps1
```

> **Unsigned binary notice:** Local builds and portable release archives are **not code-signed**. Windows SmartScreen may show a warning on downloaded binaries. Always build from source or verify `dist\SHA256SUMS.txt` before running or scheduling `StorageWatch.exe`.

## Optional Daily Checks

To limit scheduled checks, drive cards and full scans, save one drive letter with a colon per line in `monitored-drives.txt` inside the reports directory. Without this file the app uses all ready fixed drives. Manual folder analysis is independent of this list.

Keep the executable in a stable folder writable only by trusted users, then register a limited-privilege Windows Task Scheduler job under your signed-in account:

```powershell
# Daily check at 10:00 AM local time
.\schedule.ps1

# Custom time
.\schedule.ps1 -At '18:30'

# Pause scheduled checks
.\schedule.ps1 -Mode Disable
```

| Action | Schedule |
| --- | --- |
| Check free space on ready fixed drives | Every scheduled start (`/check`) |
| Refresh the folder report | No prior report, or configured interval elapsed (default: 7 days) |
| Notify about disk usage | After a scheduled scan, or when free space falls below threshold (default: 15%) and cooldown elapsed |

Scheduled checks run with `-LogonType Interactive -RunLevel Limited` and **never** delete or recycle files.

## Optional Cleanup (`cleanup-roots.txt`)

**Recycle selected** stays disabled until you explicitly allow a project directory. Run the following from inside the project directory you trust:

```powershell
$reportFolder = Join-Path $env:LOCALAPPDATA 'StorageWatch\Reports'
$allowed = Join-Path $reportFolder 'cleanup-roots.txt'
(Get-Location).Path | Add-Content -LiteralPath $allowed -Encoding UTF8
```

One absolute directory path per line, no quotes, no trailing slash, no drive roots or shared folders. Remove a line to revoke permission.

| Folder | Required manifest in parent directory |
| --- | --- |
| `node_modules` or `.next` | `package.json` |
| `target` | `Cargo.toml` |

Every cleanup request checks eligibility **before and after** confirmation (default **No**) and delegates exclusively to the Windows Recycle Bin. If Windows offers permanent deletion instead of recycling, **cancel that prompt to keep the files**. Storage Watch never empties the Recycle Bin.

## How Storage Sizes Are Measured

| Term | Meaning |
| --- | --- |
| **Logical** | Apparent file size reported by the filesystem (`EndOfFile`), before compression, sparseness, or hard-link sharing. |
| **Known Allocated** | Physical bytes allocated on disk queried via `GetFileInformationByHandleEx` (`FileStandardInfo` / `FileCompressionInfo`). |
| **Shared** | Files with `NumberOfLinks > 1`. Each unique `(Volume, FileId)` is counted once in **Allocated** totals so hard links are not double-counted. |
| **Unknown** | Files whose physical allocation was not queried (e.g., **Fast** scan mode) or could not be opened due to permissions. |
| **Cloud Placeholders** | Files carrying Windows cloud/recall/offline attributes. Tracked separately and skipped during duplicate hashing so on-demand files are never downloaded. |

## Comparison with Alternatives

| Tool | License | Stack / Runtime | Primary Strength | Key Trade-off |
| --- | --- | --- | --- | --- |
| **Storage Watch** | MIT | C# / .NET Framework 4.8 (WinForms) | Tiny single binary, offline, hard-link/sparse/cloud accounting, dev intelligence, trend history, Recycle-Bin-only safety | Windows-only; standard `FindFirstFileEx` walk (no MFT bypass) |
| **WinDirStat (2.x)** | GPL-3.0+ | C++ (MFC / Win32) | Iconic Windows UX, revived maintenance, optional elevated MFT scan | GPL-3.0; no built-in monitoring trends or dev-cache intelligence |
| **WizTree** | Freeware (commercial license for orgs) | Native Windows | Extremely fast NTFS MFT scanning | Proprietary / closed source; requires admin for MFT |
| **TreeSize** | Proprietary / Free tier | Native Windows | Mature enterprise features and reporting | Closed source; full features require paid license |
| **SquirrelDisk** | AGPL-3.0 | Rust (`egui`) | Cross-platform, live progressive sunburst & treemap | AGPL-3.0; no built-in scheduled Windows monitoring |
| **Czkawka** | MIT | Rust | Fast cross-platform duplicate & similarity finder | Dedicated duplicate/media tool, not a disk-growth monitor |

See [docs/research/competitive-analysis.md](docs/research/competitive-analysis.md) for the full 23-tool research breakdown.

## Privacy, Safety & Known Limitations

- **Local data only:** Reports, settings, and free-space history live in `%LOCALAPPDATA%\StorageWatch\Reports`. For a private, writable portable install, create an empty file named `StorageWatch.portable` beside the executable before launch. In that mode all data, including the cleanup allowlist, lives in the adjacent Reports subfolder. Keep this folder private and back it up before upgrading. Reports contain local paths, sizes, and timestamps—redact personal paths before sharing logs or screenshots.
- **No filesystem lock (TOCTOU):** Eligibility is revalidated before and after confirmation, but Windows does not lock the entire target subtree during Recycle Bin operations. Only allow-list trusted, inactive project folders.
- **No MFT elevation:** Standard Win32 traversal respects Windows permissions and runs without administrator rights; inaccessible folders, `WinSxS`, reparse points, and trees deeper than 256 levels are skipped.
- **Long path UI limits:** Scanning and metadata queries use `\\?\` extended-length paths, but Explorer reveal and Recycle Bin cleanup enforce safe Windows path rules (`Policy.Local`, ≤ 240 characters).
- **Performance reference:** See [docs/benchmark-results.md](docs/benchmark-results.md) for measured timings on a synthetic 2,352-file SSD fixture and [docs/performance.md](docs/performance.md) for scan architecture details.

## Uninstall

1. Delete the scheduled task named `StorageWatch-<your Windows SID>` in Task Scheduler (or run `.\schedule.ps1 -Mode Disable`).
2. Close Storage Watch.
3. Delete the application folder and, if desired, `%LOCALAPPDATA%\StorageWatch\Reports`.

## Documentation

- [Architecture](docs/architecture.md) · [Performance](docs/performance.md) · [Benchmark Results](docs/benchmark-results.md)
- [Security Model](docs/security-model.md) · [Troubleshooting](docs/troubleshooting.md) · [Competitive Analysis](docs/research/competitive-analysis.md)
- [Contributing](CONTRIBUTING.md) · [Code of Conduct](CODE_OF_CONDUCT.md) · [Security Policy](SECURITY.md) · [Changelog](CHANGELOG.md) · [MIT License](LICENSE)
