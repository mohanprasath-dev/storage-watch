# Security Model

Storage Watch is designed as a local, least-privilege disk monitor for Windows. It avoids background services, elevated permissions, network telemetry, and automatic deletion.

## Core principles

### 1. Least privilege

- Run Storage Watch under a **standard Windows user account** from a folder writable only by trusted users.
- The optional scheduled task created by `schedule.ps1` registers with `-LogonType Interactive` and `-RunLevel Limited`. It never requests administrator elevation.
- Because the executable and report directory reside in user-controlled locations, anyone who can modify those files can alter app behavior.

### 2. Read-only by default

- Scanning and comparison collect local metadata only (paths, logical sizes, last write times, and free-space samples).
- The **Recycle selected** action remains disabled until a user explicitly adds a project directory to `%LOCALAPPDATA%\StorageWatch\Reports\cleanup-roots.txt`.
- Scheduled `/check` runs only inspect free space, refresh reports on the configured interval, and display notifications. They **never** initiate cleanup.

### 3. Explicit confirmation with default **No**

- Every cleanup request requires an interactive confirmation dialog displaying the target path.
- The default dialog response is **No** so pressing Enter accidentally does not trigger recycling.
- Storage Watch delegates deletion to the Windows Recycle Bin and never empties it. If Windows offers permanent deletion instead of recycling, cancel that prompt to keep the files.

### 4. Revalidation before recycling

`Policy.Request` evaluates eligibility both **before** showing the confirmation dialog and **again after** confirmation succeeds:

```text
if allowed() and confirm() and allowed():
    recycle()
```

This reduces the chance of acting on stale UI state or a root entry that was revoked while the prompt was open.

### 5. Reparse point protection

- During scanning, reparse points (such as symlinks and junctions) are skipped so traversal cannot escape into unrelated locations or loop infinitely.
- During cleanup eligibility checks (`Policy.Eligible`), the target folder and **every ancestor directory** up to the drive root are verified to exist and not carry `FileAttributes.ReparsePoint`.
- **Important limitation:** Storage Watch does not lock the folder or recursively verify every descendant before Windows recycles it.

### 6. Safe path validation

`Policy.Local` enforces strict path rules for both candidate targets and user-supplied `cleanup-roots.txt` entries:

- Rejects empty paths, paths shorter than 3 characters, or paths longer than 240 characters.
- Requires a standard drive-letter root (`X:\`) matching a currently ready **fixed** drive.
- Rejects UNC/network paths, alternate data stream colons (`:` after index 2), forward slashes (`/`), wildcards (`*`, `?`), invalid path characters, empty segments (such as double backslashes), and segments ending in a dot or space.
- `Policy.Eligible` additionally blocks paths inside Windows system and application data roots (`Windows`, `ProgramFiles`, `ProgramFilesX86`, `CommonApplicationData`, `LocalApplicationData`, and `ApplicationData`), requires a depth of at least two levels below the drive root, and checks exact folder names and required parent manifests:
  - `node_modules` or `.next` -> parent must contain `package.json`
  - `target` -> parent must contain `Cargo.toml`

### 7. Safe CSV / spreadsheet handling

- Reports and exported data are treated strictly as data, never as executable commands.
- When opening or sharing CSV exports in spreadsheet applications, values starting with formula-triggering characters (`=`, `+`, `-`, `@`, tab, or carriage return) should be treated as untrusted text. Avoid enabling dynamic links or macros when inspecting exported files.

### 8. Offline and no-telemetry guarantees

- No account, cloud storage, analytics, crash-reporting endpoint, or AI integration is used.
- No NuGet packages are restored during build; compilation uses the Windows .NET Framework 4.8 compiler directly.
- Reports remain local in `%LOCALAPPDATA%\StorageWatch\Reports`.

## Known limitations

- **No filesystem lock / TOCTOU window:** Storage Watch checks eligibility before and after confirmation, but does not lock the target directory or verify every descendant item during recycling. Only allow cleanup for trusted projects that are not actively changing.
- **Logical size vs. physical disk usage:** Hard links, NTFS compression, and sparse files can make reported folder sizes differ from physical space allocated on disk.
- **Long paths and skipped locations:** Paths beyond the 240-character cleanup/validation limit, inaccessible directories, the Windows component store, and very deep directory trees may be skipped or unavailable for opening/recycling.
- **Report privacy:** Local reports contain full directory paths, sizes, and timestamps. Keep `%LOCALAPPDATA%\StorageWatch\Reports` private and redact personal paths before sharing issues or logs.
- **Unsigned local build:** Builds produced locally with `build.ps1` are unsigned. Verify the source commit and build location before running or scheduling the executable.
