# Storage Watch v3.0.0-rc.2 — Regression Results

## Test Suite Summary

- **Compiler:** `.NET Framework 4.8 csc.exe /warnaserror /optimize+` (0 warnings, 0 errors)
- **Passing Assertions:** **281 / 281** (up from 149 in v2.0.0 and 234 in RC.1)
  - Core safety, policy, hard links, sparse files, settings, history, DevIntel, duplicates: **149**
  - Brand tokens, WCAG AA/AAA contrast, theme switching, v2→v3 migration, help, tutorials, icons: **85** (`tests/V3Tests.cs`)
  - Aggregate vs drive-specific warnings, scheduler reuse/duplicate/disable planning, demo isolation, allowlist validation, ineligibility reasons, everyday help search synonyms, 12-term glossary, `F1` routing, expanded sidebar default: **47** (`tests/Rc2Tests.cs`)

## Performance Comparison (RC.1 vs RC.2, isolated portable copy)

| Metric | RC.1 | RC.2 | Change |
| --- | ---: | ---: | ---: |
| Cold startup | 3,354 ms | **3,231 ms** | −123 ms |
| Warm startup | 845 ms | **796 ms** | −49 ms |
| Idle working set | 96.80 MB | **93.34 MB** | −3.46 MB |
| Private memory | 101.70 MB | **91.24 MB** | −10.46 MB |
| Executable size | 572,928 B | 715,776 B | +142,848 B |

Core engine throughput (`benchmarks\run-benchmark.ps1`, 2,352 synthetic files) is unchanged: `Analysis.Run (Detailed)` 80 ms, `Analysis.Run (Fast)` 5 ms, `Scan.walk` 4 ms, `Duplicates.Find` 46 ms.
