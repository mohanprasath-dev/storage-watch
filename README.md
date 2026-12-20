# Storage Watch

**Know where your space goes.**

Storage Watch is a free, open-source, offline-first Windows desktop application for understanding disk usage, tracking folder growth over time, inspecting developer storage artifacts, finding exact duplicate files (opt-in), and sending approved regenerable folders to the Recycle Bin with explicit confirmation.

- **Local & privacy-first:** No accounts, no cloud uploads, no telemetry, no background web server, no internet connection required.
- **Native lightweight desktop app:** Built with C#, WPF, and the inbox .NET Framework 4.8 runtime — compiles offline with zero external NuGet packages.
- **Safe by default:** Scans are strictly read-only. Cleanup requires explicit allowlisting in `cleanup-roots.txt`, manifest verification, per-folder confirmation defaulting to **Cancel**, and uses the Windows Recycle Bin only.

---

## Install on Windows 10 or 11 (x64)

1. Download [StorageWatch-3.0.0-win-x64-portable.zip](https://github.com/mohanprasath-dev/storage-watch/releases/download/v3.0.0/StorageWatch-3.0.0-win-x64-portable.zip). Choose the application ZIP under **Assets**. The source archives are for developers.
2. Right-click the ZIP, choose **Extract All**, and pick a permanent folder you can write to. Keep the whole folder together, including `fonts`, `brand` and `schedule.ps1`.
3. Open the extracted folder and double-click **StorageWatch.exe**. No setup wizard or administrator access is required. The app uses .NET Framework 4.8. The build is unsigned, so Windows may show a warning. Check the ZIP against the published SHA-256 checksum before running it.
4. Choose **Try with sample data** for a walkthrough or **Get started** to choose a theme, drives and alerts. Review privacy, then choose **Start my first scan**. To schedule checks, enable them in **Settings → Monitoring**. Onboarding only saves a preference.

By default, reports and settings live in `%LOCALAPPDATA%\StorageWatch\Reports`. For folder-local storage, create an empty `StorageWatch.portable` file beside the EXE before first launch. Keep the folder in place if you enable monitoring.

## Screenshots

### Overview (Carbon Dark & Porcelain Light)

![Storage Watch v3.0 Overview — Carbon Dark](docs/screenshots/dashboard-dark.png)

![Storage Watch v3.0 Overview — Porcelain Light](docs/screenshots/dashboard-light.png)

### Storage Explorer & Treemap

![Storage Watch v3.0 Storage Explorer](docs/screenshots/explorer-dark.png)

### Analytics, Developer Storage & Safe Cleanup

![Storage Watch v3.0 Analytics](docs/screenshots/analytics-dark.png)

![Storage Watch v3.0 Developer Storage](docs/screenshots/developer-storage-dark.png)

![Storage Watch v3.0 Cleanup Confirmation Dialog](docs/screenshots/cleanup-confirmation-dark.png)

### Onboarding & Appearance Settings

![Storage Watch v3.0 Onboarding Welcome](docs/screenshots/onboarding-welcome-light.png)

![Storage Watch v3.0 Appearance & Theme Selection](docs/screenshots/settings-appearance-dark.png)

---

## Features in v3.0

- **Consistent brand identity:** Custom four-quadrant geometric mark, multi-resolution Windows `.ico` (16–256 px), theme-aware system tray icons, bundled **Geist** & **Geist Mono** typography (SIL OFL 1.1), and 61 local **Lucide** icons (ISC).
- **Light, Dark, and Follow system themes:** Complete Carbon Dark (`#191A1D`) and Porcelain Light (`#F7F8F6`) themes with live Windows system theme sync, High Contrast adaptation, and reduced-motion support.
- **Overview Dashboard:** Capacity, Available, Used, and 7-day Growth cards (using the signature Powder Blue, Soft Sage, Butter Yellow, and Mist Lavender accents), interactive drive selector, low-space alert callout, and sortable largest-folders table.
- **Storage Explorer & Treemap:** Async folder analysis with cancellation, fast vs detailed allocation modes, clickable breadcrumbs, 5 analysis modes (`Folders`, `File types`, `Largest files`, `Recent`, `Dev artifacts`), squarified treemap, details drawer, and CSV export with formula-injection neutralization.
- **Analytics & History:** Historical free-space and used-space charts with dashed forecast extensions, accessible data table toggle, snapshot timeline, and folder diff comparisons (`New`, `Grown`, `Shrunk`, `Removed from report`, `Unchanged`).
- **Developer Storage & Duplicate Finder:** Expandable ecosystem groups (`JavaScript / TypeScript`, `Python`, `Rust`, `Java / Android`, `.NET`, `Docker / Virtualization`), manifest validation badges, and opt-in SHA-256 duplicate review (excluding hard-link savings).
- **Cleanup Center:** Clear artifact classifications, locked mandatory Recycle Bin confirmation, immediate TOCTOU eligibility revalidation, and **Cancel** default keyboard focus.
- **First-launch Onboarding & Upgrade Experience:** 5-step soft pastel gradient setup wizard for new users, plus a compact dismissible welcome banner for v2.0.0 upgraders preserving every existing setting and report.
- **Interactive Guided Tours & Offline Help Center:** 10-step spotlight walkthrough across live controls (including an isolated simulated cleanup preview), 8 contextual mini-tours, 20 searchable offline help articles, and keyboard shortcuts (`Ctrl+K`, `Ctrl+F`, `Ctrl+R`, `Ctrl+,`, `Ctrl+B`, `Alt+Left/Right`, `F1`, `Esc`).

---

## Building from Source

Requires 64-bit Windows 10 or 11 with the inbox .NET Framework 4.8 compiler (`csc.exe`). No extra SDKs or internet access are needed.

```powershell
.\build.ps1 -Test
```

This compiles `bin\StorageWatch.exe`, stages bundled fonts and brand icons alongside it, builds `bin\Tests.exe`, and runs the full automated verification suite (**330 checks**).

To package a portable release:

```powershell
.\scripts\package-release.ps1 -Version 3.0.0
```

---

## Documentation

- [Design System & Brand Guide](docs/design-system/README.md)
- [User Guide](docs/user-guide.md)
- [Architecture](docs/architecture.md)
- [Security Model](docs/security-model.md)
- [Troubleshooting](docs/troubleshooting.md)
- [Changelog](CHANGELOG.md)
- [Contributing](CONTRIBUTING.md)

---

## License

MIT License — see [LICENSE](LICENSE).
Bundled third-party assets:
- **Geist & Geist Mono fonts:** SIL Open Font License 1.1 (`assets/fonts/Geist-OFL-LICENSE.txt`).
- **Lucide Icons:** ISC License (`assets/icons/LUCIDE-LICENSE.txt`).
