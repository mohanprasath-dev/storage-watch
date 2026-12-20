# Performance Architecture

Storage Watch is engineered for predictable, low-memory scanning on stock 64-bit Windows using inbox .NET Framework 4.8 APIs and direct Win32 P/Invoke—with zero external packages or background indexing services.

## 1. Enumeration Strategy

Folder scanning in `src/Scan.cs` uses direct Win32 calls rather than managed `DirectoryInfo` / `FileInfo` object graphs:

- **`FindFirstFileEx` / `FindNextFile` / `FindClose`:** Uses `FindExInfoBasic` (`info = 1`) to skip short 8.3 name generation where not needed and avoid per-entry managed allocations.
- **Extended-length paths (`\\?\`):** Prefixes directory paths with `\\?\` when calling `FindFirstFileEx` and `CreateFile`, allowing traversal and metadata inspection beyond the legacy 260-character `MAX_PATH` limit.
- **Early filtering:** Skips `.` and `..`, skips reparse points (`attr & 1024`) to prevent symlink/junction loops and out-of-scope traversal, skips `WinSxS`, and respects user-configured exclusions before descending.
- **Single-pass accounting:** During a scan, `Scan.walk()` feeds each non-directory entry directly into `Analysis.Visit(...)` so folder totals, extension buckets, largest files, and recent files are computed without re-walking the tree.

## 2. Fast vs. Detailed Scan Modes

`Analysis` supports two modes that trade per-file NTFS precision for raw traversal speed:

| Aspect | Fast Mode (`FastMode = true`) | Detailed Mode (`FastMode = false`) |
| --- | --- | --- |
| Win32 handle open | None — uses `FindFirstFileEx` metadata only | Opens each file with `CreateFile` (`FILE_READ_ATTRIBUTES`, `FILE_SHARE_READ \| WRITE \| DELETE`, `FILE_FLAG_OPEN_REPARSE_POINT`) |
| Allocation size | Not queried (recorded as **Unknown**) | Queries `FileStandardInfo` (`AllocationSize`, `NumberOfLinks`) |
| Compressed & sparse files | Detected via attributes only; physical size unknown | Queries `FileCompressionInfo` when attributes `512` (sparse) or `2048` (compressed) are set |
| Hard-link deduplication | Not performed | Queries `FileIdInfo` (`Volume`, `Low`, `High`) when `NumberOfLinks > 1` so shared bytes are counted once |
| Best for | Rapidly identifying large folders by logical size | Accurate disk-usage audits with hard links, sparse files, and NTFS compression |

## 3. Bounded Memory & Traversal Depth

- **Maximum depth:** Both `Scan.walk()` and `Duplicates` enforce a hard recursion limit of **256** levels (`depth >= 256`). Deeper entries are counted as skipped rather than risking stack overflow.
- **Bounded top lists:** `Analysis` keeps a bounded `SortedSet` for the **largest files** (default cap: `100`, configurable via `maxLargest`) and the **50 most recent files** (`MaxRecent = 50`). It does not retain an unbounded list of every file path in memory.
- **Hard-link identity set:** Only files with `NumberOfLinks > 1` are inserted into the `seen` `HashSet<Identity>`. Single-link files consume zero identity-set memory.
- **History retention:** Rolling free-space samples in `status.txt` are capped at **90** entries.

## 4. Progress Reporting & Cancellation

- **`Stopwatch`-throttled updates:** `Scan.walk()` tracks elapsed milliseconds with a `Stopwatch` and invokes the UI progress callback at throttled intervals instead of marshaling every file visit across the WinForms UI thread.
- **Cooperative cancellation:** `token.ThrowIfCancellationRequested()` is checked on directory entry and inside each enumeration loop, as well as during duplicate discovery, so cancelling a scan exits promptly without waiting for the entire subtree to finish.
- **Atomic report replacement:** Full-drive reports are written to a temporary file and swapped into `folders.tsv` (preserving `previous.tsv`), preventing partial reads or corrupted baselines if a scan is cancelled or interrupted.

## 5. Staged Duplicate Detection

Duplicate finding in `src/Duplicates.cs` is strictly **opt-in** and runs outside the default drive scan against a user-selected directory so normal scan latency is unaffected:

1. **Candidate walk & safety filtering:** Walks with `FindFirstFileEx` (`\\?\` prefix, depth limit `256`), skips reparse points (`1024`), and skips cloud placeholders (`0x400000 | 0x40000 | 0x1000`) to avoid triggering on-demand downloads.
2. **Exact size grouping:** Files with a unique logical size are discarded immediately without opening file content.
3. **Partial content hashing:** Candidates sharing a size are hashed using the first/sampled `64 KiB` (`PARTIAL_CHUNK_BYTES`) before reading full files.
4. **Full SHA-256 verification:** Only partial-hash collisions are streamed sequentially (`FILE_FLAG_SEQUENTIAL_SCAN`, `128 KiB` buffer) to compute full SHA-256 digests.
5. **Hard-link awareness:** Groups whose members all share the same `(Volume, FileId)` are flagged as **hard-link-only** (`HardLinkOnlyGroups`) so users are not misled into thinking deleting one link will reclaim space.

For measured timings on a synthetic test fixture, see [benchmark-results.md](benchmark-results.md).
