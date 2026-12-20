<#
.SYNOPSIS
    Generates a synthetic, privacy-safe sample Storage Watch report directory.
.DESCRIPTION
    Creates %TEMP%\StorageWatchDemo (or a custom -OutputDir) populated with
    entirely fictional folders, sizes, snapshots, free-space history, and status
    files matching Storage Watch's real formats. Safe for screenshots and demos
    without exposing any real user paths or personal filenames.
.PARAMETER OutputDir
    Target directory for the synthetic dataset. Defaults to %TEMP%\StorageWatchDemo.
.PARAMETER Force
    Overwrite existing synthetic files if the directory already exists.
#>
[CmdletBinding()]
param(
	[string]$OutputDir = '',

	[switch]$Force
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
	$OutputDir = Join-Path $env:TEMP 'StorageWatchDemo'
}

if ((Test-Path -LiteralPath $OutputDir) -and $Force) {
	Remove-Item -LiteralPath $OutputDir -Recurse -Force
}

$SnapshotsDir = Join-Path $OutputDir 'snapshots'
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
New-Item -ItemType Directory -Force -Path $SnapshotsDir | Out-Null

$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$GiB = [int64]1073741824
$MiB = [int64]1048576

function ConvertTo-FileTime([datetime]$UtcTime) {
	return $UtcTime.ToUniversalTime().ToFileTimeUtc()
}

$NowUtc = [datetime]::UtcNow
$FtRecent = ConvertTo-FileTime $NowUtc.AddHours(-6)
$FtWeekAgo = ConvertTo-FileTime $NowUtc.AddDays(-7)
$FtMonthAgo = ConvertTo-FileTime $NowUtc.AddDays(-35)
$FtQuarterAgo = ConvertTo-FileTime $NowUtc.AddDays(-110)

# Synthetic current scan report (folders.tsv): Kind<TAB>Bytes<TAB>ModifiedFileTime<TAB>Path
$CurrentRows = @(
	"Folder`t$([int64](48.2 * $GiB))`t$FtRecent`tC:\DemoWorkspace",
	"Node`t$([int64](2.4 * $GiB))`t$FtRecent`tC:\DemoWorkspace\web-portal\node_modules",
	"Next.js`t$([int64](1.3 * $GiB))`t$FtRecent`tC:\DemoWorkspace\web-portal\.next",
	"Rust`t$([int64](8.9 * $GiB))`t$FtWeekAgo`tC:\DemoWorkspace\cli-tool\target",
	"Node`t$([int64](1.1 * $GiB))`t$FtQuarterAgo`tC:\DemoWorkspace\legacy-dashboard\node_modules",
	"Review`t$([int64](12.6 * $GiB))`t$FtRecent`tC:\DemoWorkspace\cache\npm-cache",
	"Review`t$([int64](19.4 * $GiB))`t$FtWeekAgo`tC:\DemoWorkspace\cache\docker",
	"Folder`t$([int64](14.7 * $GiB))`t$FtMonthAgo`tC:\DemoMedia\renders",
	"Folder`t$([int64](6.5 * $GiB))`t$FtMonthAgo`tC:\DemoArchives\releases",
	"Folder`t$([int64](310 * $MiB))`t$FtWeekAgo`tC:\DemoWorkspace\docs-site\assets",
	"Drive`t$([int64](194.6 * $GiB))`t$FtRecent`tC:",
	"Drive`t$([int64](86.2 * $GiB))`t$FtMonthAgo`tD:",
	"Skipped`t14`t0`t-"
)

# Synthetic previous scan report (previous.tsv) for delta comparison.
$PreviousRows = @(
	"Folder`t$([int64](39.8 * $GiB))`t$FtWeekAgo`tC:\DemoWorkspace",
	"Node`t$([int64](1.8 * $GiB))`t$FtWeekAgo`tC:\DemoWorkspace\web-portal\node_modules",
	"Rust`t$([int64](6.2 * $GiB))`t$FtMonthAgo`tC:\DemoWorkspace\cli-tool\target",
	"Node`t$([int64](1.1 * $GiB))`t$FtQuarterAgo`tC:\DemoWorkspace\legacy-dashboard\node_modules",
	"Review`t$([int64](10.9 * $GiB))`t$FtWeekAgo`tC:\DemoWorkspace\cache\npm-cache",
	"Review`t$([int64](16.0 * $GiB))`t$FtMonthAgo`tC:\DemoWorkspace\cache\docker",
	"Folder`t$([int64](14.7 * $GiB))`t$FtMonthAgo`tC:\DemoMedia\renders",
	"Folder`t$([int64](6.9 * $GiB))`t$FtMonthAgo`tC:\DemoArchives\releases",
	"Drive`t$([int64](181.2 * $GiB))`t$FtWeekAgo`tC:",
	"Drive`t$([int64](84.5 * $GiB))`t$FtMonthAgo`tD:",
	"Skipped`t12`t0`t-"
)

$FoldersPath = Join-Path $OutputDir 'folders.tsv'
$PreviousPath = Join-Path $OutputDir 'previous.tsv'
[System.IO.File]::WriteAllLines($FoldersPath, $CurrentRows, $Utf8NoBom)
[System.IO.File]::WriteAllLines($PreviousPath, $PreviousRows, $Utf8NoBom)

# Archive two synthetic snapshots with Storage Watch's yyyyMMdd-HHmmss.tsv naming.
$PrevSnapName = $NowUtc.AddDays(-7).ToLocalTime().ToString('yyyyMMdd-HHmmss') + '.tsv'
$CurrSnapName = $NowUtc.ToLocalTime().ToString('yyyyMMdd-HHmmss') + '.tsv'
[System.IO.File]::WriteAllLines((Join-Path $SnapshotsDir $PrevSnapName), $PreviousRows, $Utf8NoBom)
[System.IO.File]::WriteAllLines((Join-Path $SnapshotsDir $CurrSnapName), $CurrentRows, $Utf8NoBom)

# Synthetic 30-day free-space trend history (history-free.tsv): ISO8601<TAB>Drive<TAB>FreeBytes<TAB>TotalBytes
$TotalC = [int64](500 * $GiB)
$TotalD = [int64](1000 * $GiB)
$HistoryLines = New-Object System.Collections.Generic.List[string]
for ($daysAgo = 29; $daysAgo -ge 0; $daysAgo--) {
	$ts = $NowUtc.AddDays(-$daysAgo).ToString('o')
	# Deterministic gradual drop on C: with a small dip on the last day.
	$freeC = [int64]((112.0 - ((29 - $daysAgo) * 1.45)) * $GiB)
	if ($daysAgo -eq 0) {
		$freeC -= [int64](5.8 * $GiB)
	}
	$freeD = [int64]((640.0 - ((29 - $daysAgo) * 0.35)) * $GiB)
	$HistoryLines.Add("$ts`tC:`t$freeC`t$TotalC")
	$HistoryLines.Add("$ts`tD:`t$freeD`t$TotalD")
}
$HistoryPath = Join-Path $OutputDir 'history-free.tsv'
[System.IO.File]::WriteAllLines($HistoryPath, $HistoryLines.ToArray(), $Utf8NoBom)

# Synthetic status and notice summaries.
$StatusContent = @"
Last check (UTC): $($NowUtc.ToString('u'))
Mode: Synthetic demo dataset (no real user data)
C:  64.1 GiB free of 500.0 GiB (12.8%) - LOW SPACE
D:  629.9 GiB free of 1000.0 GiB (63.0%) - OK
"@
[System.IO.File]::WriteAllText((Join-Path $OutputDir 'status.txt'), $StatusContent, $Utf8NoBom)

$NoticeContent = @"
Date (UTC): $($NowUtc.ToString('u'))
Summary: Synthetic low-space alert for C: (12.8% free). Demo data only.
"@
[System.IO.File]::WriteAllText((Join-Path $OutputDir 'notice.txt'), $NoticeContent, $Utf8NoBom)

# Synthetic settings.ini matching src\Settings.cs keys.
$SettingsContent = @"
# Storage Watch settings (UTF-8 key=value) - synthetic demo configuration
LowSpacePercent=15
ScanIntervalDays=7
SnapshotRetention=12
FreeSpaceLogDays=365
NotificationCooldownDays=7
QuietHoursStart=22
QuietHoursEnd=7
QuietHoursEnabled=false
SuddenDropGiB=5
MaxLargestFiles=100
DarkMode=false
FastScanDefault=false
EnableTrayIcon=false
ExcludedPaths=C:\DemoWorkspace\temp-cache
"@
[System.IO.File]::WriteAllText((Join-Path $OutputDir 'settings.ini'), $SettingsContent, $Utf8NoBom)

Write-Host "Synthetic Storage Watch demo report generated in: $OutputDir" -ForegroundColor Green
Write-Host "All paths and values are fictional and safe for screenshots/demos."
Get-ChildItem -LiteralPath $OutputDir -Recurse -File | ForEach-Object {
	$rel = $_.FullName.Substring($OutputDir.Length).TrimStart('\')
	Write-Host ("  {0,-34} {1,8:N0} bytes" -f $rel, $_.Length)
}
