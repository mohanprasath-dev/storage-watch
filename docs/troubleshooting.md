# Troubleshooting

Common setup, scanning, and maintenance issues for Storage Watch on Windows.

## PowerShell execution policy

If running `.\build.ps1 -Test` or `.\schedule.ps1` fails because scripts are disabled:

- Check your effective policy with `Get-ExecutionPolicy -List`.
- If your organization enforces a policy via Group Policy, follow your IT software installation process rather than overriding it.
- On a personal machine where you trust the source, you can run a single script in a temporary process scope without changing system settings:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

## SmartScreen and unsigned binary warnings

Because Storage Watch is compiled locally from source with `build.ps1`, the resulting `bin\StorageWatch.exe` is unsigned.

- Windows Defender SmartScreen may display an "unrecognized app" prompt on downloaded archives or freshly built binaries.
- Only proceed if you cloned or downloaded the repository from the official source and built the executable yourself.
- If you downloaded a ZIP archive, inspect its contents before unblocking individual files.

## Long paths

- Storage Watch's path validator (`Policy.Local`) limits handled paths to 240 characters to maintain compatibility with .NET Framework 4.8 and Windows shell recycling.
- Folders deeper than this limit may appear in scan summaries or be skipped during scanning, and **Open folder** or **Recycle selected** will refuse paths that exceed the limit.
- Move deeply nested projects closer to a short root (or use a project directory outside long nested folders) if you need full support.

## Inaccessible directories

- When run as a standard user (recommended), system-protected folders and directories owned by other accounts return access-denied errors.
- Storage Watch skips inaccessible entries safely and continues scanning instead of failing the entire run.
- Expect reported folder totals to be lower than Windows' total used space on drives that contain system restore data, page/hibernation files, or restricted directories.

## Cloud placeholders (OneDrive / sync folders)

- Cloud-synced folders can contain placeholder or reparse-point entries whose logical file size differs from the bytes stored locally on disk.
- Reparse points are skipped during scanning and blocked during cleanup eligibility checks so sync roots and cloud-only files are not unexpectedly traversed or recycled.
- Do not add cloud-synced roots to `cleanup-roots.txt`.

## Task Scheduler setup and removal

`schedule.ps1` creates a task named `StorageWatch-<your Windows SID>` running under your current user with limited privileges.

- **Enable or update the daily check time:**

```powershell
.\schedule.ps1 -At '18:30'
```

- **Pause scheduled checks:**

```powershell
.\schedule.ps1 -Mode Disable
```

- **Check task status:**

```powershell
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
Get-ScheduledTask -TaskName "StorageWatch-$sid"
```

- **Remove the task completely:**

```powershell
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
Unregister-ScheduledTask -TaskName "StorageWatch-$sid" -Confirm:$false
```

You can also open **Task Scheduler**, locate `StorageWatch-<your Windows SID>`, and disable or delete it from the UI. Note that moving the repository/build folder after scheduling requires re-running `.\schedule.ps1` so the task points to the updated `bin\StorageWatch.exe` path.

## Resetting corrupt or stale reports

Reports and local settings are stored in `%LOCALAPPDATA%\StorageWatch\Reports`.

1. Close Storage Watch if it is open.
2. Open the reports folder in File Explorer or PowerShell:

```powershell
$reports = Join-Path $env:LOCALAPPDATA 'StorageWatch\Reports'
Invoke-Item -LiteralPath $reports
```

3. Move or back up the existing report files if you want to keep a copy, then remove the corrupt report files (keep `cleanup-roots.txt` if you want to preserve your allow-listed project roots).
4. Reopen Storage Watch and run **Scan fixed drives** to create a fresh baseline report.

To uninstall completely, remove the scheduled task, close the app, delete the build folder, and delete `%LOCALAPPDATA%\StorageWatch\Reports` if you no longer need local history.
