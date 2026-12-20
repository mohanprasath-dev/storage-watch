<#
.SYNOPSIS
    Safely upgrades StorageWatch.exe in an existing installation directory.
.DESCRIPTION
    Defaults to DryRun (preview only). When -Apply is explicitly passed, verifies
    that StorageWatch.exe is not currently running, creates a timestamped backup
    (StorageWatch.exe.bak-YYYYMMDD-HHmmss), and replaces only the executable.
    All existing reports (*.tsv, status.txt, notice.txt, settings.ini,
    cleanup-roots.txt) and Task Scheduler tasks are left completely untouched.
.PARAMETER InstallDir
    Path to the existing Storage Watch installation directory. Required.
.PARAMETER SourceExe
    Optional path to the newly built StorageWatch.exe. Defaults to bin\StorageWatch.exe
    in this repository.
.PARAMETER Apply
    Perform the backup and copy. If omitted, runs in preview-only DryRun mode.
#>
[CmdletBinding()]
param(
	[string]$InstallDir = '',

	[string]$SourceExe = '',

	[switch]$Apply
)

$ErrorActionPreference = 'Stop'

# Refuse to guess a user-specific installation path.
if ([string]::IsNullOrWhiteSpace($InstallDir)) {
	throw "Please specify -InstallDir <path-to-existing-StorageWatch-folder>. No default user path is assumed."
}

$RepoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if ([string]::IsNullOrWhiteSpace($SourceExe)) {
	$SourceExe = Join-Path $RepoRoot 'bin\StorageWatch.exe'
}

if (-not (Test-Path -LiteralPath $SourceExe -PathType Leaf)) {
	throw "Newly built executable not found at '$SourceExe'. Run .\build.ps1 -Test first."
}

if (-not (Test-Path -LiteralPath $InstallDir -PathType Container)) {
	throw "Installation directory does not exist: '$InstallDir'."
}

$ResolvedInstallDir = (Resolve-Path -LiteralPath $InstallDir).Path
$ResolvedSourceExe = (Resolve-Path -LiteralPath $SourceExe).Path
$TargetExe = Join-Path $ResolvedInstallDir 'StorageWatch.exe'

$Timestamp = (Get-Date).ToString('yyyyMMdd-HHmmss')
$BackupExe = Join-Path $ResolvedInstallDir "StorageWatch.exe.bak-$Timestamp"

$SourceItem = Get-Item -LiteralPath $ResolvedSourceExe
$SourceHash = (Get-FileHash -LiteralPath $ResolvedSourceExe -Algorithm SHA256).Hash.ToLowerInvariant()

$TargetExists = Test-Path -LiteralPath $TargetExe -PathType Leaf
$TargetSize = 0
$TargetHash = '(not present)'
if ($TargetExists) {
	$TargetSize = (Get-Item -LiteralPath $TargetExe).Length
	$TargetHash = (Get-FileHash -LiteralPath $TargetExe -Algorithm SHA256).Hash.ToLowerInvariant()
}

# Check for running StorageWatch processes.
$RunningProcesses = @(Get-Process -Name 'StorageWatch' -ErrorAction SilentlyContinue)
$IsRunning = $RunningProcesses.Count -gt 0

# Enumerate existing user data files in the install folder (if any) only to report they are preserved.
$PreservedNames = @('status.txt', 'notice.txt', 'settings.ini', 'cleanup-roots.txt')
$FoundDataFiles = @()
Get-ChildItem -LiteralPath $ResolvedInstallDir -File -ErrorAction SilentlyContinue | ForEach-Object {
	if ($_.Extension -eq '.tsv' -or $PreservedNames -contains $_.Name.ToLowerInvariant()) {
		$FoundDataFiles += $_.Name
	}
}

$ModeLabel = if ($Apply) { 'APPLY' } else { 'DRY RUN (preview only)' }
Write-Host "==> Storage Watch Safe Upgrade [$ModeLabel]" -ForegroundColor Cyan
Write-Host "  Install directory : $ResolvedInstallDir"
Write-Host "  Source executable : $ResolvedSourceExe"
Write-Host ("    Size / SHA-256  : {0:N0} bytes / {1}" -f $SourceItem.Length, $SourceHash)
Write-Host "  Target executable : $TargetExe"
if ($TargetExists) {
	Write-Host ("    Size / SHA-256  : {0:N0} bytes / {1}" -f $TargetSize, $TargetHash)
	Write-Host "  Backup path       : $BackupExe"
} else {
	Write-Host "    Status          : Not currently present (no backup file needed)"
}
Write-Host "  Running processes : $($RunningProcesses.Count)"
Write-Host "  Preserved files   : All *.tsv, status.txt, notice.txt, settings.ini, cleanup-roots.txt, and Task Scheduler tasks remain untouched."
if ($FoundDataFiles.Count -gt 0) {
	Write-Host "    Found in folder : $($FoundDataFiles -join ', ')"
}

if (-not $Apply) {
	Write-Host ""
	Write-Host "DryRun complete. No files were modified." -ForegroundColor Yellow
	Write-Host "To perform this upgrade, close Storage Watch and re-run with -Apply:" -ForegroundColor Yellow
	Write-Host "  .\scripts\upgrade-local.ps1 -InstallDir `"$ResolvedInstallDir`" -Apply"
	return
}

# Safety check: refuse to overwrite while StorageWatch.exe is running.
if ($IsRunning) {
	$Pids = ($RunningProcesses | ForEach-Object { $_.Id }) -join ', '
	throw "StorageWatch.exe is currently running (PID: $Pids). Close it before running with -Apply."
}

# Create timestamped backup before replacing the existing executable.
if ($TargetExists) {
	Write-Host "==> Creating backup: $BackupExe" -ForegroundColor Cyan
	Copy-Item -LiteralPath $TargetExe -Destination $BackupExe -Force
}

Write-Host "==> Installing updated StorageWatch.exe..." -ForegroundColor Cyan
Copy-Item -LiteralPath $ResolvedSourceExe -Destination $TargetExe -Force

$InstalledHash = (Get-FileHash -LiteralPath $TargetExe -Algorithm SHA256).Hash.ToLowerInvariant()
if ($InstalledHash -ne $SourceHash) {
	throw "Verification failed after copy! Target SHA-256 ($InstalledHash) does not match source ($SourceHash)."
}

Write-Host ""
Write-Host "Upgrade complete and verified." -ForegroundColor Green
Write-Host "  Installed SHA-256 : $InstalledHash"
Write-Host "  Existing reports, settings, allowlists, and Task Scheduler tasks were left untouched."

if ($TargetExists) {
	Write-Host ""
	Write-Host "Rollback instructions:" -ForegroundColor Yellow
	Write-Host "  1. Close Storage Watch if it is running."
	Write-Host "  2. Restore the previous executable:"
	Write-Host "     Copy-Item -LiteralPath `"$BackupExe`" -Destination `"$TargetExe`" -Force"
}
