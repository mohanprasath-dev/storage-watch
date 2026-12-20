[CmdletBinding()]
param(
	[string]$Version = '3.0.0',
	[string]$OutputDir = 'dist'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $repoRoot

Write-Host "Building and testing Storage Watch v$Version..."
& .\build.ps1 -Test
if ($LASTEXITCODE -ne 0) {
	throw "Build or tests failed with exit code $LASTEXITCODE"
}

$exeSource = Join-Path $repoRoot 'bin\StorageWatch.exe'
if (-not (Test-Path -LiteralPath $exeSource)) {
	throw "Expected executable not found: $exeSource"
}

$resolvedOut = if ([System.IO.Path]::IsPathRooted($OutputDir)) {
	$OutputDir
} else {
	Join-Path $repoRoot $OutputDir
}
New-Item -ItemType Directory -Force -Path $resolvedOut | Out-Null

$stageDir = Join-Path $resolvedOut "stage-$Version"
if (Test-Path -LiteralPath $stageDir) {
	Remove-Item -LiteralPath $stageDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

try {
	# Copy strict allowlist of runtime and documentation files.
	Copy-Item -LiteralPath $exeSource -Destination (Join-Path $stageDir 'StorageWatch.exe') -Force
	Copy-Item -LiteralPath (Join-Path $repoRoot 'schedule.ps1') -Destination (Join-Path $stageDir 'schedule.ps1') -Force
	Copy-Item -LiteralPath (Join-Path $repoRoot 'README.md') -Destination (Join-Path $stageDir 'README.md') -Force
	Copy-Item -LiteralPath (Join-Path $repoRoot 'LICENSE') -Destination (Join-Path $stageDir 'LICENSE') -Force
	Copy-Item -LiteralPath (Join-Path $repoRoot 'CHANGELOG.md') -Destination (Join-Path $stageDir 'CHANGELOG.md') -Force
	Copy-Item -LiteralPath (Join-Path $repoRoot 'SECURITY.md') -Destination (Join-Path $stageDir 'SECURITY.md') -Force
	Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\troubleshooting.md') -Destination (Join-Path $stageDir 'troubleshooting.md') -Force
	Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\security-model.md') -Destination (Join-Path $stageDir 'security-model.md') -Force
	if (Test-Path -LiteralPath (Join-Path $repoRoot 'docs\user-guide.md')) {
		Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\user-guide.md') -Destination (Join-Path $stageDir 'user-guide.md') -Force
	}
	$lucideSrc = Join-Path $repoRoot 'assets\icons\LUCIDE-LICENSE.txt'
	if (-not (Test-Path -LiteralPath $lucideSrc -PathType Leaf)) {
		throw "Required manifest file missing: $lucideSrc"
	}
	Copy-Item -LiteralPath $lucideSrc -Destination (Join-Path $stageDir 'LUCIDE-LICENSE.txt') -Force

	# Copy bundled offline Geist & Geist Mono fonts + OFL license
	$stageFonts = Join-Path $stageDir 'fonts'
	New-Item -ItemType Directory -Force -Path $stageFonts | Out-Null
	Copy-Item -Path (Join-Path $repoRoot 'assets\fonts\*') -Destination $stageFonts -Force

	# Copy brand icon resources (taskbar, window, system tray)
	$stageBrand = Join-Path $stageDir 'brand'
	New-Item -ItemType Directory -Force -Path $stageBrand | Out-Null
	foreach ($ico in @('StorageWatch.ico', 'tray-dark.ico', 'tray-light.ico')) {
		$icoSrc = Join-Path $repoRoot (Join-Path 'assets\brand' $ico)
		if (-not (Test-Path -LiteralPath $icoSrc -PathType Leaf)) {
			throw "Required manifest file missing: $icoSrc"
		}
		Copy-Item -LiteralPath $icoSrc -Destination (Join-Path $stageBrand $ico) -Force
	}

	# Verify all required manifest files are present in stage.
	$requiredManifestFiles = @(
		'StorageWatch.exe',
		'schedule.ps1',
		'fonts\Geist-OFL-LICENSE.txt',
		'brand\StorageWatch.ico',
		'brand\tray-dark.ico',
		'brand\tray-light.ico',
		'LUCIDE-LICENSE.txt'
	)
	foreach ($reqRel in $requiredManifestFiles) {
		$reqPath = Join-Path $stageDir $reqRel
		if (-not (Test-Path -LiteralPath $reqPath -PathType Leaf)) {
			throw "Required manifest file missing in stage: $reqRel"
		}
	}
	$stagedTtfFiles = @(Get-ChildItem -LiteralPath $stageFonts -Filter '*.ttf' -File -ErrorAction SilentlyContinue)
	if ($stagedTtfFiles.Count -eq 0) {
		throw "Required manifest files missing in stage: no fonts\*.ttf files found."
	}

	# Safety verification: reject private reports, configs, portable markers, backup folders, env files, or leaked local user paths.
	$forbiddenNames = @('cleanup-roots.txt', 'status.txt', 'notice.txt', 'monitored-drives.txt', 'storagewatch.portable', '.env')
	$forbiddenExts = @('.tsv', '.ini', '.env', '.pem', '.key', '.pfx')
	$allStaged = Get-ChildItem -LiteralPath $stageDir -Recurse -File
	foreach ($f in $allStaged) {
		$lower = $f.Name.ToLowerInvariant()
		$relLower = $f.FullName.Substring($stageDir.Length).TrimStart('\', '/').ToLowerInvariant()
		$segments = $relLower.Split([char[]]@('\', '/'))
		$hasBackupSegment = $false
		foreach ($seg in $segments) {
			if ($seg.StartsWith('backup-')) {
				$hasBackupSegment = $true
				break
			}
		}
		if ($forbiddenNames -contains $lower -or $lower.StartsWith('.env') -or $lower.StartsWith('backup-') -or $hasBackupSegment) {
			throw "Forbidden file detected in stage: $($f.FullName)"
		}
		if ($forbiddenExts -contains $f.Extension.ToLowerInvariant()) {
			throw "Forbidden extension detected in stage: $($f.FullName)"
		}
		if ($f.Extension -in @('.md', '.txt', '.ps1')) {
			$text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
			if ($env:USERPROFILE -and $text.IndexOf($env:USERPROFILE, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
				throw "Personal user profile path leaked in $($f.Name)"
			}
			if ($env:USERNAME -and $text -match ([regex]::Escape(":\Users\$env:USERNAME"))) {
				throw "Personal username path leaked in $($f.Name)"
			}
		}
	}

	$zipName = "StorageWatch-$Version-win-x64-portable.zip"
	$zipPath = Join-Path $resolvedOut $zipName
	if (Test-Path -LiteralPath $zipPath) {
		Remove-Item -LiteralPath $zipPath -Force
	}
	Compress-Archive -Path (Join-Path $stageDir '*') -DestinationPath $zipPath -CompressionLevel Optimal

	$standaloneExe = Join-Path $resolvedOut 'StorageWatch.exe'
	Copy-Item -LiteralPath $exeSource -Destination $standaloneExe -Force

	$zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
	$exeHash = (Get-FileHash -LiteralPath $standaloneExe -Algorithm SHA256).Hash.ToLowerInvariant()
	$zipBytes = (Get-Item -LiteralPath $zipPath).Length
	$exeBytes = (Get-Item -LiteralPath $standaloneExe).Length

	$sums = "$zipHash  $zipName`n$exeHash  StorageWatch.exe`n"
	[System.IO.File]::WriteAllText((Join-Path $resolvedOut 'SHA256SUMS.txt'), $sums, (New-Object System.Text.UTF8Encoding($false)))

	$releaseNotes = @"
# Storage Watch v$Version

Release date: $(Get-Date -Format 'yyyy-MM-dd')
Platform: Windows 10 / 11 (x64, .NET Framework 4.8 inbox runtime)

## Install on Windows 10 or 11 (x64)

1. Download [StorageWatch-$Version-win-x64-portable.zip](https://github.com/mohanprasath-dev/storage-watch/releases/download/v$Version/StorageWatch-$Version-win-x64-portable.zip). Choose the application ZIP under **Assets**. The source archives are for developers.
2. Right-click the ZIP, choose **Extract All**, and pick a permanent folder you can write to. Keep the whole folder together, including ``fonts``, ``brand`` and ``schedule.ps1``.
3. Open the extracted folder and double-click **StorageWatch.exe**. No setup wizard or administrator access is required. The app uses .NET Framework 4.8. The build is unsigned, so Windows may show a warning. Check the ZIP against the published SHA-256 checksum before running it.
4. Choose **Try with sample data** for a walkthrough or **Get started** to choose a theme, drives and alerts. Review privacy, then choose **Start my first scan**. To schedule checks, enable them in **Settings > Monitoring**. Onboarding only saves a preference.

By default, reports and settings live in ``%LOCALAPPDATA%\StorageWatch\Reports``. For folder-local storage, create an empty ``StorageWatch.portable`` file beside the EXE before first launch. Keep the folder in place if you enable monitoring.

## Download and extracted executable

| File | Size | SHA-256 |
| --- | ---: | --- |
| ``$zipName`` | $zipBytes bytes | ``$zipHash`` |
| ``StorageWatch.exe`` (inside ZIP) | $exeBytes bytes | ``$exeHash`` |

## Code-Signing Notice

This open-source build is **not code-signed**. Windows SmartScreen may display an unrecognized app prompt on first run. Verify the SHA-256 checksum above before running.

## Verify Checksums (PowerShell)

``````powershell
Get-FileHash .\$zipName -Algorithm SHA256
``````

## Upgrading from v2.0.0

Existing v2.0.0 configuration, ``folders.tsv``, ``history-free.tsv``, ``cleanup-roots.txt``, and ``monitored-drives.txt`` files are preserved automatically. Close Storage Watch before replacing ``StorageWatch.exe``, and copy ``schedule.ps1`` plus the ``fonts\`` and ``brand\`` folders alongside it. Back up your existing ``StorageWatch.exe`` first (or use ``scripts\upgrade-local.ps1``) so you can roll back cleanly at any time.

## Rollback

Close Storage Watch, then restore your backed-up ``StorageWatch.exe``. Existing reports remain compatible.
"@
	[System.IO.File]::WriteAllText((Join-Path $resolvedOut 'RELEASE-NOTES.md'), $releaseNotes, (New-Object System.Text.UTF8Encoding($false)))

	Write-Host "Packaged successfully:"
	Write-Host "  ZIP: $zipPath ($zipBytes bytes) SHA-256=$zipHash"
	Write-Host "  EXE: $standaloneExe ($exeBytes bytes) SHA-256=$exeHash"
}
finally {
	if (Test-Path -LiteralPath $stageDir) {
		Remove-Item -LiteralPath $stageDir -Recurse -Force
	}
}
