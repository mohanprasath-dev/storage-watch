# Changelog

All notable changes to Storage Watch are documented in this file.

## [2.0.0] - Unreleased (In Progress)

Engineering upgrade focused on maintainability, diagnostics, safety documentation, and open-source repository standards.

### Added

- Open-source repository templates and policies: bug report and feature request issue templates, pull request template, Dependabot configuration for `github-actions`, and `CODE_OF_CONDUCT.md`.
- Security and operations documentation: [docs/security-model.md](docs/security-model.md) and [docs/troubleshooting.md](docs/troubleshooting.md).
- This changelog.

## [1.0.0] - Initial public release

### Added

- Local, read-only Windows disk monitor built with .NET Framework 4.8 and Windows PowerShell 5.1 (no NuGet packages or background service).
- Fixed-drive scanner reporting top-level folders, recognized project dependency/build folders (`node_modules`, `.next`, `target`), cache entries (review-only), and other subfolders of at least 100 MiB.
- Report comparison showing **Largest increases** and **Newly listed paths** between scans, plus free-space history (up to 90 samples).
- Optional daily check via Windows Task Scheduler (`schedule.ps1`) launching with `/check`, limited privileges, and 7-day scan/notification intervals when free space falls below 15%.
- Opt-in cleanup requiring explicit allow-listing in `%LOCALAPPDATA%\StorageWatch\Reports\cleanup-roots.txt`, manifest verification (`package.json` or `Cargo.toml`), explicit confirmation (default **No**), and post-confirmation revalidation before sending folders to the Windows Recycle Bin.
- Automated build and fixture test suite (`build.ps1 -Test`) and GitHub Actions workflow (`windows-2022`) building with warnings treated as errors.
