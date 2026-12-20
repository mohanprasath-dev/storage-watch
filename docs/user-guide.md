# Storage Watch v3.0 User Guide

## Getting Started

1. Extract the portable ZIP to a folder of your choice (no installer required).
2. Double-click `StorageWatch.exe` (keep the `fonts\` and `brand\` folders next to it).
3. On first launch, the 5-step onboarding wizard lets you choose a theme, select which drives to monitor, set notification preferences, and review privacy guarantees.
4. Click **Scan now** on the Overview screen to create your first local storage report.

## Portable Mode

To keep all reports, snapshots, history logs, and settings inside the same folder as the app:
- Create an empty file named `StorageWatch.portable` right next to `StorageWatch.exe`.
- Data will be stored in an adjacent `Reports\` folder instead of `%LOCALAPPDATA%\StorageWatch\Reports`.

## Upgrading from v2.0.0

Close Storage Watch, back up your existing `StorageWatch.exe`, copy the new `StorageWatch.exe`, `fonts\`, and `brand\` folders into place, and relaunch. Your existing `folders.tsv`, `previous.tsv`, `history-free.tsv`, `settings.ini`, `cleanup-roots.txt`, and `monitored-drives.txt` are preserved automatically. A compact welcome banner offers an optional quick tour.

## Rollback

Close Storage Watch and restore your backed-up v2.0.0 `StorageWatch.exe`. Your reports remain readable.

## Keyboard Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+K` | Open global search |
| `Ctrl+F` | Focus search/filter in the current view |
| `Ctrl+R` | Refresh current view data |
| `Ctrl+,` | Open Settings |
| `Ctrl+B` | Collapse or expand the sidebar |
| `Alt+Left` / `Alt+Right` | Navigate back / forward |
| `F1` | Open Help & Tutorials |
| `Escape` | Close overlays or cancel safe dialogs |

## Scheduled Daily Checks

Run `schedule.ps1` from PowerShell (no administrator rights required):

```powershell
# Enable daily free-space check at 10:00
.\schedule.ps1 -Mode Enable -At 10:00

# Disable the scheduled task
.\schedule.ps1 -Mode Disable
```

You can also toggle scheduled monitoring directly in **Settings → Monitoring**.

## Cleanup Safety

Storage Watch never deletes files automatically and never empties the Recycle Bin. To allow a project folder's regenerable dependencies (`node_modules`, `target`, `.next`) to be reviewed for Recycle Bin cleanup, add its parent directory path (one per line) to `cleanup-roots.txt` inside your Reports directory. Every cleanup action revalidates eligibility immediately before running and defaults keyboard focus to **Cancel**.

## Privacy

All reports, snapshots, settings, and tutorial progress stay strictly on your local computer. External links open only when you click them.
