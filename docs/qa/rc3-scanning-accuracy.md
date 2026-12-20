# Storage Watch v3.0.0-rc.3 — Scanning Accuracy & Benchmark Report

## 1. Accuracy Fixes Verified in RC.3

| Area | File | Fix |
| --- | --- | --- |
| Cloud placeholders | `Scan.cs`, `Duplicates.cs` | Cloud placeholder attribute check runs **before** `REPARSE_POINT` for both files and directories to prevent unintentional hydration or misclassification. |
| Concurrent scan state | `Scan.cs` | Replaced mutable static progress/output/visited/skipped state with per-run `ScanState` instances. |
| UNC & case sensitivity | `Scan.cs`, `Duplicates.cs` | UNC-safe `ToExtendedPath` and trailing-backslash normalization; case-insensitive folder matching (`node_modules`, `target`, `.next`). |
| Duplicate TOCTOU & hard links | `Duplicates.cs` | Re-reads `BasicInfo` on open file handles before hashing; checks `EndOfFile` and exact byte counts; deduplicates hard links by `FileIdInfo`; estimates reclaimable space using `AllocatedBytes` when available. |
| Snapshot double-counting | `History.cs` | `ListSnapshots` sums deduplicated `Drive` rows (falling back to depth-0 `Folder` rows) rather than summing nested folders. |
| Forecast & sudden drop | `History.cs` | Mean-centered OLS slope requiring ≥ 3 distinct calendar days and ≥ 2 days span; sudden-drop detection time-gated to `0 <= gapDays <= 7.0`; `SafeAbs(long)` handles `long.MinValue`. |
| Developer artifact safety | `DevIntel.cs` | Folders directly containing `.sqlite`, `.sqlite3`, `.db`, `.mdf`, `.ldf`, or virtual disks are downgraded to `Protected`; `AutoCleanupEligible = false` aligned with `Policy.Eligible`. |
| Baseline preservation | `AppServices.cs` | Removed pre-scan `folders.tsv` → `previous.tsv` copy; atomic `File.Replace` runs only after successful completion. |

## 2. Deterministic Benchmark Results

Executed via `benchmarks\run-benchmark.ps1` against the deterministic **2,352-file** synthetic fixture (comparing RC.2 vs RC.3 on the same machine):

| Workload | RC.2 | RC.3 | Throughput (RC.3) | Notes |
| --- | --- | --- | --- | --- |
| `Analysis.Run` (Detailed) | 83 ms | **79 ms** | 29,772 files/s | 26.45 MB fixture |
| `Analysis.Run` (Fast) | 5 ms | **4 ms** | 588,000 files/s | 26.65 MB fixture |
| `Scan.walk` (TSV) | 4 ms | **3 ms** | 784,000 files/s | 26.76 MB fixture |
| `Duplicates.Find` (SHA-256) | 53 ms | **43 ms** | 54,698 files/s | 28.58 MB fixture |

## 3. Unsupported / Environment-Limited Conditions
- Live OneDrive/iCloud offline placeholder dehydration was verified via attribute-order logic rather than a live cloud sync tenant.
- Real multi-terabyte external/disconnected drives were not attached during automated runs; disconnected/unavailable drive guards are handled via `try/catch` and `Policy.Drives()`.
