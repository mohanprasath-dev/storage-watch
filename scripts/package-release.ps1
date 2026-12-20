[CmdletBinding()]
param(
	[string]$Version = '3.0.0-rc.1',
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
	if (Test-Path -LiteralPath (Join-Path $repoRoot 'assets\icons\LUCIDE-LICENSE.txt')) {
		Copy-Item -LiteralPath (Join-Path $repoRoot 'assets\icons\LUCIDE-LICENSE.txt') -Destination (Join-Path $stageDir 'LUCIDE-LICENSE.txt') -Force
	}

	# Copy bundled offline Geist & Geist Mono fonts + OFL license
	$stageFonts = Join-Path $stageDir 'fonts'
	New-Item -ItemType Directory -Force -Path $stageFonts | Out-Null
	Copy-Item -Path (Join-Path $repoRoot 'assets\fonts\*') -Destination $stageFonts -Force

	# Copy brand icon resources (taskbar, window, system tray)
	$stageBrand = Join-Path $stageDir 'brand'
	New-Item -ItemType Directory -Force -Path $stageBrand | Out-Null
	foreach ($ico in @('StorageWatch.ico', 'tray-dark.ico', 'tray-light.ico')) {
		$icoSrc = Join-Path $repoRoot (Join-Path 'assets\brand' $ico)
		if (Test-Path -LiteralPath $icoSrc) {
			Copy-Item -LiteralPath $icoSrc -Destination (Join-Path $stageBrand $ico) -Force
		}
	}

	# Safety verification: reject private reports, configs, env files, or leaked local user paths.
	$forbiddenNames = @('cleanup-roots.txt', 'status.txt', 'notice.txt', 'monitored-drives.txt', '.env')
	$forbiddenExts = @('.tsv', '.ini', '.env', '.pem', '.key', '.pfx')
	$allStaged = Get-ChildItem -LiteralPath $stageDir -Recurse -File
	foreach ($f in $allStaged) {
		$lower = $f.Name.ToLowerInvariant()
		if ($forbiddenNames -contains $lower -or $lower.StartsWith('.env')) {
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

## Artifacts

| File | Size | SHA-256 |
| --- | ---: | --- |
| ``$zipName`` | $zipBytes bytes | ``$zipHash`` |
| ``StorageWatch.exe`` | $exeBytes bytes | ``$exeHash`` |

## Code-Signing Notice

This open-source build is **not code-signed**. Windows SmartScreen may display an unrecognized app prompt on first run. Verify the SHA-256 checksum above before running.

## Verify Checksums (PowerShell)

``````powershell
Get-FileHash .\$zipName -Algorithm SHA256
``````

## Portable Mode

Place an empty ``StorageWatch.portable`` file next to ``StorageWatch.exe`` to store all reports, settings, and history in an adjacent ``Reports\`` folder.

## Upgrading from v2.0.0

Existing v2.0.0 configuration, ``folders.tsv``, ``history-free.tsv``, ``cleanup-roots.txt``, and ``monitored-drives.txt`` files are preserved automatically. Close Storage Watch before replacing ``StorageWatch.exe``, and copy the ``fonts\`` and ``brand\`` folders alongside it. Back up your existing ``StorageWatch.exe`` first so you can roll back cleanly at any time.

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
