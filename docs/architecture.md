# Storage Watch — Architecture & Technology Evaluation

> Reflects the Storage Watch repository (`src\Policy.cs`, `src\Scan.cs`, `src\Watch.cs`, `src\Analysis.cs`, `src\Inspector.cs`, `build.ps1`) and v2.0 modular extensions.

---

## 1. Runtime & Build Decision

Storage Watch **retains .NET Framework 4.8 + WinForms + zero-dependency `csc.exe` compilation**.

### Why Not Migrate to WPF, WinUI 3, or .NET 8?

| Dimension | .NET Framework 4.8 + WinForms + `csc.exe` (Retained) | WPF (.NET Framework) | WinUI 3 / Windows App SDK | .NET 8 (WinForms / WPF) |
| --- | --- | --- | --- | --- |
| **Output size** | **~41.5 KiB** today (`42,496 B`); **~100 KiB** target for v2.0 | ~50–150 KiB (higher XAML/BAML complexity) | 10s–100s MB (SDK/runtime deps) | ~150 KiB framework-dependent, or **60–150+ MB** self-contained |
| **Runtime install** | **None** — preinstalled on Windows 10/11 | None | Windows App Runtime required | .NET 8 Desktop Runtime required (unless self-contained) |
| **Build toolchain** | **Built-in** `Framework64\v4.0.30319\csc.exe` | MSBuild + XAML compiler | Visual Studio / Windows SDK / NuGet | .NET SDK + NuGet restore |
| **Offline build** | **100% offline**, zero NuGet restore | Needs MSBuild targets | Heavy online SDK/NuGet graph | Needs SDK + NuGet cache |
| **Cold startup** | **Instant** (native inbox framework, minimal JIT) | Slower (XAML parsing, DirectX init) | Slowest (WinRT/XAML/composition boot) | Fast, but extra deployment friction |
| **Memory overhead** | **Very low** (GDI `ListView` + `OwnerDraw`) | Higher (WPF visual tree + GPU textures) | Highest (composition + runtime overhead) | Low–moderate |
| **Auditability** | Entire app fits in a handful of `.cs` files | XAML + code-behind split | Large generated surface | Project files + transitive packages |
| **Win32 P/Invoke** | Direct (`FindFirstFileEx`, `CreateFile`, `GetFileInformationByHandleEx`) | Same | Same, more interop friction | Same |

### Concrete Engineering Justification
1. **Single tiny executable (~100 KiB budget):** Users can inspect, copy, or archive one binary smaller than a single JPEG. The current executable is `42,496` bytes.
2. **Zero runtime install:** Runs out of the box on stock 64-bit Windows machines where .NET Framework 4.8 is already present.
3. **Built-in compiler & zero supply-chain risk:** `build.ps1` compiles all `src\*.cs` files directly with:
   ```powershell
   csc.exe /nologo /warnaserror /optimize+ /target:winexe /reference:Microsoft.VisualBasic.dll /out:bin\StorageWatch.exe $files
   ```
   No NuGet restore, no lockfiles, no third-party DLLs, no transitive CVEs.
4. **Offline-only & low memory:** No background runtimes, no embedded browser engines, no network stacks.
5. **Fast native UI:** WinForms + `ListView` with `OwnerDraw` share bars provides snappy sorting, filtering, and rendering with minimal GDI overhead.

**Re-evaluation trigger:** Reconsider only if Windows removes inbox .NET Framework 4.8 or if ARM64 native compilation becomes a hard requirement that outweighs zero-install simplicity.

---

## 2. Current v1.x Baseline (As Implemented)

| File | Responsibility | Key Details |
| --- | --- | --- |
| `src\Policy.cs` | Safety policy & path validation | `Data` (`%LOCALAPPDATA%\StorageWatch\Reports`), `Roots` (`cleanup-roots.txt`), `LowPercent = 15`, `IntervalDays = 7`, `Drives()`, `Local()`, `Inside()`, `Eligible()`, `Request()` (TOCTOU double-check) |
| `src\Scan.cs` | Full-drive Win32 enumeration | P/Invoke `FindFirstFileEx` / `FindNextFile` / `FindClose` with `\\?\` prefix; skips `WinSxS`, reparse points (`attr & 1024`), depth `>= 256`; atomic `File.Replace` to `folders.tsv` with `previous.tsv` backup |
| `src\Analysis.cs` | Exact metadata & aggregation | P/Invoke `CreateFile` (`0x80`, share `7`) + `GetFileInformationByHandleEx` (`Standard`, `Compression`, `Identity`); tracks `Children`, `Types`, `Total`, bounded top-100 `Largest`, hard-link `seen` set |
| `src\Inspector.cs` | Folder inspection WinForms UI | Sortable `ListView` with owner-drawn disk-share bars, `Folder breakdown` / `File types` / `100 largest files` modes, Explorer `/select,` reveal, cancellation, formula-safe UTF-8 BOM CSV export |
| `src\Watch.cs` | Main app & scheduled `/check` | `Local\StorageWatchReport` mutex, free-space summary & 90-entry `status.txt` log, TSV diffing against `previous.tsv`, search/filter UI, gated single-folder Recycle Bin deletion via `Microsoft.VisualBasic.FileIO` |
| `build.ps1` | Build & test driver | Compiles `bin\StorageWatch.exe` and (with `-Test`) `bin\Tests.exe` from `src\*.cs`, `tests\Tests.cs`, `tests\AnalysisTests.cs` |

---

## 3. Target v2.0 Modular Architecture

Each module stays a focused `.cs` file in `src\` (one responsibility per file, zero external packages, all compiled together by `csc.exe`):

```text
StorageWatch.exe (single standalone WinForms binary)
├── UI Shell
│   ├── Watch.cs          — Main window, /check entry, scheduled alerts, gated Recycle Bin action
│   └── Inspector.cs      — Drill-down window, share bars, sorting, filtering, CSV export
├── Core Services & Domain Modules
│   ├── Settings.cs       — Local config load/save (thresholds, intervals, exclusions, UI prefs)
│   ├── Policy.cs         — Non-negotiable safety rules (Local, Drives, Eligible, Request)
│   ├── Scan.cs           — Win32 FindFirstFileEx walker, cancellation, progress, atomic output
│   ├── Analysis.cs       — Allocation/compression/hard-link accounting & folder/type/largest buckets
│   ├── DevIntel.cs       — Marker-verified developer artifact & cache classification + rebuild hints
│   ├── Duplicates.cs     — Opt-in read-only duplicate finder (size -> partial hash -> SHA-256)
│   └── History.cs        — Multi-scan snapshot retention & path/drive trend comparison
└── Verification (compiled separately, never shipped in StorageWatch.exe)
    ├── Benchmarks        — Repeatable scan, allocation, and hashing timing harness
    └── Tests             — Deterministic unit/safety tests (Tests.exe via build.ps1 -Test)
```

### Dependency Rules
- `Policy` and `Settings` sit at the base; they **must not** reference WinForms (`System.Windows.Forms`).
- `Scan` delegates per-file accounting to `Analysis` (or writes summary rows when `report == null`) and consults `Policy` / `DevIntel` for path eligibility and classification.
- `DevIntel`, `Duplicates`, and `History` are **pure, headless logic modules**—no UI dependencies, directly testable in `Tests.exe`.
- `Watch` and `Inspector` are thin UI layers orchestrating background `Task.Run()` calls with `CancellationToken` and `IProgress<T>`.
- `Tests` and `Benchmarks` compile alongside `src\*.cs` without being bundled into `StorageWatch.exe`.

---

## 4. Shared Data Contracts

Keep contracts minimal, immutable-friendly, and allocation-conscious (matching the `csc.exe` C# 5 syntax target of inbox .NET Framework 4.8):

| Contract | Owner | Purpose |
| --- | --- | --- |
| `Analysis.Bucket` | `Analysis.cs` | Unified aggregate (`Name`, `Files`, `Logical`, `Allocated`, `Shared`, `Unknown`) used for child folders, file types, and largest files |
| `Analysis.Identity` | `Analysis.cs` | Hard-link identity key (`Volume`, `Low`, `High`) for single-counting allocated bytes |
| `folders.tsv` / `previous.tsv` | `Scan.cs` / `Watch.cs` | Tab-delimited 4-column report: `Kind\tBytes\tLastWriteFileTime\tPath` (`Drive` and `Skipped` footer rows) |
| `status.txt` | `Watch.cs` / `History.cs` | Rolling 90-entry timestamped free-space log (`yyyy-MM-dd HH:mm   ...`) |
| `cleanup-roots.txt` | `Policy.cs` | User-authored allowlist of parent directories eligible for single-folder Recycle Bin cleanup |
| `Row` (view model) | `Watch.cs` | Display row (`path`, `kind`, `size`, `delta`, `modified`, `known`) derived from TSV diff |
| `DuplicateGroup` *(v2.0)* | `Duplicates.cs` | Read-only group of verified identical files (`Size`, `Sha256`, `Paths[]`) |
| `DevArtifact` *(v2.0)* | `DevIntel.cs` | Classified folder (`Kind`, `MarkerFile`, `RiskTier`, `RebuildHint`) — display-only, never executed |

---

## 5. Extension Points for New Analyzers

Because `Scan.walk()` already handles long-path Win32 enumeration, `WinSxS` skipping, reparse-point safety, depth limiting (`256`), cancellation, and progress throttling, new analyzers should plug into the walk rather than reimplementing filesystem traversal:

1. **Per-file metadata hook:** Today `Scan.walk()` calls `report.Visit(path, bytesOnPath, e.attr)` on every non-directory entry. Extending or wrapping this hook allows new analyzers (e.g., age buckets, duplicate size indexing, media/VM categorizers) to reuse a single pass over the disk.
2. **Directory classification hook (`DevIntel`):** Replace the inline `if/else` chain in `Scan.walk()` (lines 93–102) with a deterministic lookup against marker-verified rules (`folderName` + required sibling marker file such as `package.json` or `Cargo.toml`).
3. **Policy coupling invariant:** Any new `DevIntel` rule that becomes eligible for Recycle Bin cleanup **must** also add explicit verification in `Policy.Eligible()`. Detection alone never grants cleanup permission.
4. **Post-scan aggregators:** `History` and `Duplicates` run *outside* the hot `FindFirstFileEx` loop—`History` consumes finalized scan outputs, and `Duplicates` runs on demand against a user-selected subtree so default scan latency stays untouched.
5. **Testability requirement:** Every new analyzer must compile cleanly under `csc.exe /warnaserror` and expose internal/headless entry points callable directly from `Tests.exe` without launching a WinForms message loop.
