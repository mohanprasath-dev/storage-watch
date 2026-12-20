# Storage Watch

A local disk monitor for Windows. Find out which folders grew since your last scan, see how much free space remains, and review old project dependencies before you recycle anything.

**Read-only by default.** No account, background service, cloud storage, or AI integration. Scheduled checks never initiate cleanup.

## Run it

Use a standard account on 64-bit Windows with .NET Framework 4.8 and Windows PowerShell 5.1. Download and extract the source or clone the repository into a folder you control. From that folder, run the following commands in PowerShell.

~~~powershell
.\build.ps1 -Test
.\bin\StorageWatch.exe
~~~

The build uses the Windows .NET Framework compiler. There are no NuGet packages to restore. If your organization restricts PowerShell scripts, follow its software installation process.

1. Select **Scan fixed drives**. The first scan can take several minutes or longer on large drives.
2. Browse **Top-level folders** or **Project dependencies & builds**. Sizes are in GiB.
3. After a second scan, open **Largest increases** for paths present in both reports. **Newly listed paths** also includes folders that crossed the size threshold.
4. Use **Open folder** to inspect the contents. A folder's latest write date alone cannot tell you whether a project is abandoned.

## Optional daily checks

Keep the build folder in a stable location writable only by trusted users. Run one of these commands from the repository root.

~~~powershell
# Enable a daily check at 10 AM local time
.\schedule.ps1

# Change the daily check time
.\schedule.ps1 -At '18:30'

# Pause scheduled checks
.\schedule.ps1 -Mode Disable
~~~

Windows Task Scheduler launches the app with `/check` under your signed-in account. The task uses limited privileges and requests catch-up for missed starts. Running the setup script again replaces the current user's StorageWatch task.

| What happens | When |
| --- | --- |
| Check free space on ready fixed drives | Each scheduled start |
| Refresh the folder report | No previous report, or seven calendar days since the last scan |
| Offer to open the report | After a scheduled scan, or when free space is below 15% and the last notice was at least seven days ago |

Manual scans also update the comparison baseline. You can change the warning threshold and scan interval in [Policy.cs](src/Policy.cs) and rebuild.

## Optional cleanup

The recycle button stays disabled until you explicitly allow a project location. After running the app, enter the following in a PowerShell window **from the project directory you want to allow**. Review the current directory first.

~~~powershell
$reportFolder = Join-Path $env:LOCALAPPDATA 'StorageWatch\Reports'
$allowed = Join-Path $reportFolder 'cleanup-roots.txt'
(Get-Location).Path | Add-Content -LiteralPath $allowed -Encoding UTF8
~~~

Use one absolute project directory per line, without quotes or a trailing slash. Do not use a drive root or a shared folder. Remove the line to revoke access. Reopen the app or reselect the row after editing.

| Folder | Required file in the parent directory |
| --- | --- |
| node_modules or .next | package.json |
| target | Cargo.toml |

Inspect the full path and close the project before selecting **Recycle selected**. Each request applies to the entire folder as it exists at confirmation time. The default answer is **No**. Windows may offer permanent deletion if the folder cannot be recycled. **Cancel that prompt to keep the files.** The app never empties the Recycle Bin. Rebuilding or reinstalling dependencies can require network access.

## Data and limitations

Reports live in `%LOCALAPPDATA%\StorageWatch\Reports`. They include local paths, sizes and write times. Keep them private. The app keeps the current and previous folder reports, up to 90 free-space samples, the last notification summary and your optional cleanup settings.

- The scanner counts logical file sizes. Parent totals include children. Hard links, compression and sparse files can make estimates differ from physical usage.
- It reports top-level folders, recognized project and cache folders, and other subfolders of at least 100 MiB outside recognized groups. Docker and cache entries are review-only.
- Reparse points, inaccessible entries, the Windows component store and very deep directory trees are skipped. Some long paths can be reported but cannot be opened or recycled from the app.
- Free-space measurements come from Windows. They include space used outside the folder report.

To uninstall, remove the task named `StorageWatch-<your Windows SID>` in Task Scheduler, close the app, then remove the build folder and any local reports you no longer need.

[Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [MIT license](LICENSE)
