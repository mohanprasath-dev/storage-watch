# Benchmark Results

Actual measured results produced by `benchmarks\run-benchmark.ps1` against a local synthetic directory fixture.

## Summary Table

| Benchmark | Elapsed | Files | Throughput | Peak Working Set | Notes |
| --- | ---: | ---: | ---: | ---: | --- |
| `Analysis.Run (Detailed)` | 82 ms | 2,352 | 28,683 files/sec | 26.38 MB | `Repeated=199`, `Sparse=1` |
| `Analysis.Run (Fast)` | 6 ms | 2,352 | 392,000 files/sec | 26.58 MB | `Unknown=2,352` |
| `Scan.walk (TSV)` | 4 ms | 2,352 | 588,000 files/sec | 26.65 MB | `Depth<=40` |
| `Duplicates.Find (SHA-256)` | 57 ms | 2,352 | 41,263 files/sec | 28.48 MB | `Groups=51`, `HardLinkOnly=1` |

## Workload Definition

The synthetic fixture created by `benchmarks\run-benchmark.ps1` contains **2,352 files**:

- **Small files:** 2,000 × 256 B files distributed across 20 subfolders.
- **Deep tree:** A directory hierarchy nested to depth 40.
- **Hard links:** 200 hard links referencing a single 64 KiB file (`Repeated=199` duplicate identities skipped in Detailed mode; `HardLinkOnly=1` group in duplicate detection).
- **Sparse file:** 1 sparse file with 1 GiB logical size (`Sparse=1`).
- **Duplicate set:** 50 duplicate pairs of 16 KiB files plus 50 unique files (`Groups=51` including the hard-link-only group).

## Environment

- **Runtime / Compiler:** .NET Framework 4.8 (`csc.exe`)
- **Platform:** Windows x64
- **Driver:** `benchmarks\run-benchmark.ps1`

## Caveats & Interpretation

- **Small synthetic SSD fixture:** 2,352 freshly created files sit largely in the Windows file-system cache on modern SSDs. These numbers measure relative overhead between modes and confirm correctness (hard-link deduplication, sparse detection, depth traversal, and SHA-256 grouping).
- **Not a multi-million-file HDD benchmark:** Real-world cold-cache scans across hundreds of thousands or millions of files on spinning disks (HDDs), heavily fragmented volumes, or antivirus-scanned directories will be substantially slower—especially in **Detailed** mode, which opens a metadata handle per file.
- **Running locally:** Run `.\benchmarks\run-benchmark.ps1` to measure on your own hardware before drawing conclusions about production drive scan times.
