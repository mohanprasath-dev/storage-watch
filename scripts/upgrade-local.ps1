<#
.SYNOPSIS
    Performs a complete, manifest-driven Storage Watch upgrade with backup and automatic rollback.
.DESCRIPTION
    Defaults to DryRun (preview only). When -Apply is passed, validates the runtime manifest,
    refuses to touch user data files or running instances inside the target directory, creates a
    timestamped backup of previous application files (excluding Reports\ and user data), stages
    all new files with SHA-256 verification, applies them cleanly, verifies post-upgrade hashes,
    and automatically rolls back from backup on any failure.
.PARAMETER InstallDir
    Path to the Storage Watch installation directory. Required; no user path is ever assumed.
.PARAMETER SourceDir
    Optional path to an extracted release package directory (or .zip archive) or repository root.
    When omitted, auto-resolves dist\stage*, repository bin\ + assets\, or the latest portable ZIP.
.PARAMETER SourceZip
    Optional path to a release .zip package to extract to a temporary directory and validate.
.PARAMETER Apply
    Perform backup, staging, installation, and verification. Without -Apply, runs in DryRun mode.
.PARAMETER SimulateFailure
    Internal test switch that injects a failure after applying files to exercise automatic rollback.
#>
[CmdletBinding()]
param(
	[string]$InstallDir = '',

	[string]$SourceDir = '',

	[string]$SourceZip = '',

	[switch]$Apply,

	[switch]$SimulateFailure
)

$ErrorActionPreference = 'Stop'

# Refuse to guess a user-specific installation path.
if ([string]::IsNullOrWhiteSpace($InstallDir)) {
	throw "Please specify -InstallDir <path-to-StorageWatch-folder>. No default user path is assumed."
}

$RepoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path

$RequiredExactFiles = @(
	'StorageWatch.exe',
	'fonts\Geist-OFL-LICENSE.txt',
	'brand\StorageWatch.ico',
	'brand\tray-dark.ico',
	'brand\tray-light.ico',
	'schedule.ps1',
	'LUCIDE-LICENSE.txt'
)

$OptionalDocs = @(
	'user-guide.md',
	'troubleshooting.md',
	'security-model.md',
	'README.md',
	'LICENSE',
	'CHANGELOG.md',
	'SECURITY.md'
)

$ForbiddenExactNames = @(
	'status.txt',
	'notice.txt',
	'settings.ini',
	'cleanup-roots.txt',
	'monitored-drives.txt',
	'storagewatch.portable'
)

function Test-IsForbiddenRelativePath {
	param([string]$RelPath)
	if ([string]::IsNullOrWhiteSpace($RelPath)) {
		return $false
	}
	$norm = $RelPath.Replace('/', '\').TrimStart('\')
	$segments = $norm.Split('\')
	if ($segments.Length -gt 0) {
		$top = $segments[0].ToLowerInvariant()
		if ($top -eq 'reports' -or $top.StartsWith('backup-')) {
			return $true
		}
	}
	$fileName = [System.IO.Path]::GetFileName($norm).ToLowerInvariant()
	$ext = [System.IO.Path]::GetExtension($fileName).ToLowerInvariant()
	if ($ext -eq '.tsv') {
		return $true
	}
	if ($ForbiddenExactNames -contains $fileName) {
		return $true
	}
	return $false
}

function Get-Sha256Hex {
	param([string]$Path)
	return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-ExeVersionText {
	param([string]$ExePath)
	if (-not (Test-Path -LiteralPath $ExePath -PathType Leaf)) {
		return 'none'
	}
	$hashShort = (Get-Sha256Hex -Path $ExePath).Substring(0, 12)
	try {
		$vi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($ExePath)
		if (-not [string]::IsNullOrWhiteSpace($vi.ProductVersion)) {
			return "$($vi.ProductVersion) (sha256:$hashShort)"
		}
		if (-not [string]::IsNullOrWhiteSpace($vi.FileVersion)) {
			return "$($vi.FileVersion) (sha256:$hashShort)"
		}
	} catch {
		# Fall back to hash prefix when version resource is absent.
	}
	return "unknown (sha256:$hashShort)"
}

function Get-RunningTargetProcesses {
	param([string]$TargetExePath)
	$blocking = @()
	$others = @()
	$procs = @(Get-Process -Name 'StorageWatch' -ErrorAction SilentlyContinue)
	foreach ($p in $procs) {
		$procPath = $null
		try {
			$procPath = $p.Path
		} catch {
			$procPath = $null
		}
		if ([string]::IsNullOrWhiteSpace($procPath)) {
			# Cannot inspect path (for example elevated process); treat conservatively as blocking.
			$blocking += $p
		} elseif ([string]::Equals([System.IO.Path]::GetFullPath($procPath), [System.IO.Path]::GetFullPath($TargetExePath), [System.StringComparison]::OrdinalIgnoreCase)) {
			$blocking += $p
		} else {
			$others += $p
		}
	}
	return [pscustomobject]@{
		Blocking = @($blocking)
		Others = @($others)
	}
}

function Build-SourceManifest {
	param([string]$RootDir)
	$resolvedRoot = (Resolve-Path -LiteralPath $RootDir).Path
	$isRepoLayout = (-not (Test-Path -LiteralPath (Join-Path $resolvedRoot 'StorageWatch.exe') -PathType Leaf)) -and (Test-Path -LiteralPath (Join-Path $resolvedRoot 'bin\StorageWatch.exe') -PathType Leaf)

	$entries = @()
	$seenRel = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

	$resolveCandidate = {
		param([string]$RelPath)
		if ($isRepoLayout) {
			switch ($RelPath.ToLowerInvariant()) {
				'storagewatch.exe' { return (Join-Path $resolvedRoot 'bin\StorageWatch.exe') }
				'fonts\geist-ofl-license.txt' { return (Join-Path $resolvedRoot 'assets\fonts\Geist-OFL-LICENSE.txt') }
				'brand\storagewatch.ico' { return (Join-Path $resolvedRoot 'assets\brand\StorageWatch.ico') }
				'brand\tray-dark.ico' { return (Join-Path $resolvedRoot 'assets\brand\tray-dark.ico') }
				'brand\tray-light.ico' { return (Join-Path $resolvedRoot 'assets\brand\tray-light.ico') }
				'lucide-license.txt' { return (Join-Path $resolvedRoot 'assets\icons\LUCIDE-LICENSE.txt') }
				'user-guide.md' { return (Join-Path $resolvedRoot 'docs\user-guide.md') }
				'troubleshooting.md' { return (Join-Path $resolvedRoot 'docs\troubleshooting.md') }
				'security-model.md' { return (Join-Path $resolvedRoot 'docs\security-model.md') }
				default { return (Join-Path $resolvedRoot $RelPath) }
			}
		}
		return (Join-Path $resolvedRoot $RelPath)
	}

	# Required exact files
	foreach ($rel in $RequiredExactFiles) {
		$srcPath = & $resolveCandidate $rel
		if (-not (Test-Path -LiteralPath $srcPath -PathType Leaf)) {
			throw "Package manifest validation failed: required file missing '$rel' (expected at '$srcPath')."
		}
		if (Test-IsForbiddenRelativePath -RelPath $rel) {
			throw "Package manifest validation failed: forbidden user-data path '$rel'."
		}
		$entries += [pscustomobject]@{
			RelativePath = $rel
			SourcePath = (Resolve-Path -LiteralPath $srcPath).Path
			Required = $true
			SizeBytes = (Get-Item -LiteralPath $srcPath).Length
			Sha256 = (Get-Sha256Hex -Path $srcPath)
		}
		[void]$seenRel.Add($rel)
	}

	# Required dynamic font files (fonts\*.ttf)
	$fontsDir = if ($isRepoLayout) { Join-Path $resolvedRoot 'assets\fonts' } else { Join-Path $resolvedRoot 'fonts' }
	if (-not (Test-Path -LiteralPath $fontsDir -PathType Container)) {
		throw "Package manifest validation failed: required fonts directory missing at '$fontsDir'."
	}
	$ttfFiles = @(Get-ChildItem -LiteralPath $fontsDir -Filter '*.ttf' -File | Sort-Object Name)
	if ($ttfFiles.Count -eq 0) {
		throw "Package manifest validation failed: no .ttf font files found in '$fontsDir'."
	}
	foreach ($ttf in $ttfFiles) {
		$rel = "fonts\$($ttf.Name)"
		if (-not $seenRel.Contains($rel)) {
			$entries += [pscustomobject]@{
				RelativePath = $rel
				SourcePath = $ttf.FullName
				Required = $true
				SizeBytes = $ttf.Length
				Sha256 = (Get-Sha256Hex -Path $ttf.FullName)
			}
			[void]$seenRel.Add($rel)
		}
	}

	# Optional docs
	foreach ($doc in $OptionalDocs) {
		$srcPath = & $resolveCandidate $doc
		if (Test-Path -LiteralPath $srcPath -PathType Leaf) {
			if (Test-IsForbiddenRelativePath -RelPath $doc) {
				throw "Package manifest validation failed: forbidden user-data path '$doc'."
			}
			$entries += [pscustomobject]@{
				RelativePath = $doc
				SourcePath = (Resolve-Path -LiteralPath $srcPath).Path
				Required = $false
				SizeBytes = (Get-Item -LiteralPath $srcPath).Length
				Sha256 = (Get-Sha256Hex -Path $srcPath)
			}
			[void]$seenRel.Add($doc)
		}
	}

	# Safety check for flat package sources: refuse if package itself carries user-data files.
	if (-not $isRepoLayout) {
		$allSourceFiles = @(Get-ChildItem -LiteralPath $resolvedRoot -Recurse -File)
		foreach ($sf in $allSourceFiles) {
			$relFromRoot = $sf.FullName.Substring($resolvedRoot.Length).TrimStart('\', '/')
			if (Test-IsForbiddenRelativePath -RelPath $relFromRoot) {
				throw "Package manifest validation failed: source package contains forbidden user-data file '$relFromRoot'."
			}
		}
	}

	return [pscustomobject]@{
		SourceRoot = $resolvedRoot
		Layout = if ($isRepoLayout) { 'repository' } else { 'package' }
		Entries = @($entries)
	}
}

function Restore-FromBackup {
	param(
		[string]$BackupDir,
		[string]$TargetDir,
		[object]$BackupManifest
	)
	$restoredCount = 0
	$removedNewCount = 0
	$restoreErrors = @()

	foreach ($item in @($BackupManifest.backedUpFiles)) {
		$rel = [string]$item.relativePath
		if (Test-IsForbiddenRelativePath -RelPath $rel) {
			continue
		}
		$bakFile = Join-Path $BackupDir $rel
		$destFile = Join-Path $TargetDir $rel
		try {
			if (-not (Test-Path -LiteralPath $bakFile -PathType Leaf)) {
				$restoreErrors += "Backup file missing: $rel"
				continue
			}
			$destParent = Split-Path -Parent $destFile
			if (-not (Test-Path -LiteralPath $destParent -PathType Container)) {
				New-Item -ItemType Directory -Force -Path $destParent | Out-Null
			}
			Copy-Item -LiteralPath $bakFile -Destination $destFile -Force
			$actualHash = Get-Sha256Hex -Path $destFile
			if ($actualHash -ne ([string]$item.sha256)) {
				$restoreErrors += "Hash mismatch after restoring: $rel"
			} else {
				$restoredCount++
			}
		} catch {
			$restoreErrors += "Failed to restore '$rel': $($_.Exception.Message)"
		}
	}

	foreach ($rel in @($BackupManifest.newlyAddedFiles)) {
		$relStr = [string]$rel
		if (Test-IsForbiddenRelativePath -RelPath $relStr) {
			continue
		}
		$destFile = Join-Path $TargetDir $relStr
		try {
			if (Test-Path -LiteralPath $destFile -PathType Leaf) {
				Remove-Item -LiteralPath $destFile -Force
				$removedNewCount++
			}
		} catch {
			$restoreErrors += "Failed to remove newly added file '$relStr': $($_.Exception.Message)"
		}
	}

	# Remove fonts\ or brand\ only if created by upgrade and now completely empty.
	foreach ($sub in @('fonts', 'brand')) {
		$subDir = Join-Path $TargetDir $sub
		if ((Test-Path -LiteralPath $subDir -PathType Container) -and (@(Get-ChildItem -LiteralPath $subDir -Force).Count -eq 0)) {
			if (-not (@($BackupManifest.existingDirs) -contains $sub)) {
				try { Remove-Item -LiteralPath $subDir -Force } catch { }
			}
		}
	}

	return [pscustomobject]@{
		Success = ($restoreErrors.Count -eq 0)
		RestoredCount = $restoredCount
		RemovedNewCount = $removedNewCount
		Errors = @($restoreErrors)
	}
}

$tempExtractDir = $null
$stageDir = $null
$createdInstallDir = $false
$createdBackupDir = $null
$backedUpFileCount = 0
$cleanInstallRollbackSucceeded = $false
$resolvedInstallDir = $null

try {
	# Resolve source package / directory
	$effectiveSourceDir = ''
	$effectiveZip = ''

	if (-not [string]::IsNullOrWhiteSpace($SourceZip)) {
		if (-not (Test-Path -LiteralPath $SourceZip -PathType Leaf)) {
			throw "Source ZIP archive not found: '$SourceZip'."
		}
		$effectiveZip = (Resolve-Path -LiteralPath $SourceZip).Path
	} elseif (-not [string]::IsNullOrWhiteSpace($SourceDir)) {
		if (-not (Test-Path -LiteralPath $SourceDir)) {
			throw "Source path not found: '$SourceDir'."
		}
		$resolvedInput = (Resolve-Path -LiteralPath $SourceDir).Path
		if ((Test-Path -LiteralPath $resolvedInput -PathType Leaf) -and ([System.IO.Path]::GetExtension($resolvedInput).Equals('.zip', [System.StringComparison]::OrdinalIgnoreCase))) {
			$effectiveZip = $resolvedInput
		} elseif (Test-Path -LiteralPath $resolvedInput -PathType Container) {
			$effectiveSourceDir = $resolvedInput
		} else {
			throw "SourceDir must be a directory or .zip archive: '$SourceDir'."
		}
	} else {
		# Auto-resolve: dist\stage, latest dist\stage-*, repo bin\ + assets\, or latest portable ZIP.
		$distStage = Join-Path $RepoRoot 'dist\stage'
		$distDir = Join-Path $RepoRoot 'dist'
		if (Test-Path -LiteralPath $distStage -PathType Container) {
			$effectiveSourceDir = $distStage
		} elseif (Test-Path -LiteralPath $distDir -PathType Container) {
			$stagedDirs = @(Get-ChildItem -LiteralPath $distDir -Directory -Filter 'stage*' | Sort-Object LastWriteTimeUtc -Descending)
			if ($stagedDirs.Count -gt 0) {
				$effectiveSourceDir = $stagedDirs[0].FullName
			}
		}
		if ([string]::IsNullOrWhiteSpace($effectiveSourceDir)) {
			$repoExe = Join-Path $RepoRoot 'bin\StorageWatch.exe'
			if (Test-Path -LiteralPath $repoExe -PathType Leaf) {
				$effectiveSourceDir = $RepoRoot
			} elseif (Test-Path -LiteralPath $distDir -PathType Container) {
				$zips = @(Get-ChildItem -LiteralPath $distDir -File -Filter 'StorageWatch-*-win-x64-portable.zip' | Sort-Object LastWriteTimeUtc -Descending)
				if ($zips.Count -gt 0) {
					$effectiveZip = $zips[0].FullName
				}
			}
		}
	}

	if (-not [string]::IsNullOrWhiteSpace($effectiveZip)) {
		$tempExtractDir = Join-Path ([System.IO.Path]::GetTempPath()) ("storagewatch-upgrade-src-" + [Guid]::NewGuid().ToString('N'))
		New-Item -ItemType Directory -Force -Path $tempExtractDir | Out-Null
		Expand-Archive -LiteralPath $effectiveZip -DestinationPath $tempExtractDir -Force
		$effectiveSourceDir = $tempExtractDir
	}

	if ([string]::IsNullOrWhiteSpace($effectiveSourceDir)) {
		throw "Could not resolve an upgrade source. Pass -SourceDir or -SourceZip, or build with .\build.ps1 first."
	}

	$manifest = Build-SourceManifest -RootDir $effectiveSourceDir
	$sourceExeEntry = $manifest.Entries | Where-Object { $_.RelativePath -eq 'StorageWatch.exe' } | Select-Object -First 1
	$sourceVersion = Get-ExeVersionText -ExePath $sourceExeEntry.SourcePath

	$installDirExistsAsFile = Test-Path -LiteralPath $InstallDir -PathType Leaf
	if ($installDirExistsAsFile) {
		throw "InstallDir '$InstallDir' points to an existing regular file, not a directory."
	}
	$installDirExists = Test-Path -LiteralPath $InstallDir -PathType Container
	$resolvedInstallDir = if ($installDirExists) {
		(Resolve-Path -LiteralPath $InstallDir).Path
	} else {
		[System.IO.Path]::GetFullPath($InstallDir)
	}
	$targetExe = Join-Path $resolvedInstallDir 'StorageWatch.exe'
	$targetExeExists = Test-Path -LiteralPath $targetExe -PathType Leaf
	$existingVersion = Get-ExeVersionText -ExePath $targetExe

	$procStatus = Get-RunningTargetProcesses -TargetExePath $targetExe
	$timestamp = (Get-Date).ToString('yyyyMMdd-HHmmss-fff')
	$uniqueSuffix = [Guid]::NewGuid().ToString('N').Substring(0, 6)
	$backupDir = Join-Path $resolvedInstallDir "backup-before-upgrade-$timestamp-$uniqueSuffix"

	# Report existing user data items that will never be touched.
	$foundDataItems = @()
	if ($installDirExists) {
		foreach ($item in @(Get-ChildItem -LiteralPath $resolvedInstallDir -Force -ErrorAction SilentlyContinue)) {
			if (Test-IsForbiddenRelativePath -RelPath $item.Name) {
				if (-not $item.Name.ToLowerInvariant().StartsWith('backup-')) {
					$foundDataItems += $item.Name
				}
			}
		}
	}

	$modeLabel = if ($Apply) { 'APPLY' } else { 'DRY RUN (preview only)' }
	Write-Host "==> Storage Watch Manifest-Driven Upgrade [$modeLabel]" -ForegroundColor Cyan
	Write-Host "  Install directory : $resolvedInstallDir $(if (-not $installDirExists) { '(will be created)' } else { '' })"
	Write-Host "  Source origin     : $(if ($effectiveZip) { $effectiveZip } else { $manifest.SourceRoot }) ($($manifest.Layout) layout)"
	Write-Host "  Source version    : $sourceVersion"
	Write-Host "  Existing version  : $existingVersion"
	Write-Host "  Manifest files    : $($manifest.Entries.Count) ($(@($manifest.Entries | Where-Object { $_.Required }).Count) required, $(@($manifest.Entries | Where-Object { -not $_.Required }).Count) optional docs)"
	if ($targetExeExists -or $installDirExists) {
		Write-Host "  Backup directory  : $backupDir"
	}
	Write-Host "  Target running    : $($procStatus.Blocking.Count)"
	if ($procStatus.Others.Count -gt 0) {
		Write-Host "  Other instances   : $($procStatus.Others.Count) running from a different directory (untouched)" -ForegroundColor Yellow
	}
	Write-Host "  Protected data    : *.tsv, status.txt, notice.txt, settings.ini, cleanup-roots.txt, monitored-drives.txt, StorageWatch.portable, Reports\, backup-*"
	if ($foundDataItems.Count -gt 0) {
		Write-Host "    Found in folder : $($foundDataItems -join ', ')"
	}
	foreach ($entry in $manifest.Entries) {
		$kindTag = if ($entry.Required) { 'REQ' } else { 'OPT' }
		Write-Host ("    [{0}] {1} ({2:N0} B) sha256={3}" -f $kindTag, $entry.RelativePath, $entry.SizeBytes, $entry.Sha256.Substring(0, 12))
	}

	if (-not $Apply) {
		Write-Host ""
		Write-Host "DryRun complete. No files were modified." -ForegroundColor Yellow
		Write-Host "To apply this upgrade, run with -Apply:" -ForegroundColor Yellow
		Write-Host "  .\scripts\upgrade-local.ps1 -InstallDir `"$resolvedInstallDir`" -Apply"
		return
	}

	# Refuse to overwrite while StorageWatch.exe is running from target directory (or inaccessible path).
	if ($procStatus.Blocking.Count -gt 0) {
		$pids = ($procStatus.Blocking | ForEach-Object { $_.Id }) -join ', '
		throw "StorageWatch.exe is currently running (PID: $pids). Close it before running with -Apply."
	}

	$isCleanInstall = (-not $installDirExists) -or (-not $targetExeExists)
	if (-not $installDirExists) {
		New-Item -ItemType Directory -Force -Path $resolvedInstallDir | Out-Null
		$resolvedInstallDir = (Resolve-Path -LiteralPath $resolvedInstallDir).Path
		$createdInstallDir = $true
	}

	# Step 1: Create timestamped backup directory of previous application files (excluding Reports\ and user data).
	$existingDirs = @()
	foreach ($sub in @('fonts', 'brand')) {
		if (Test-Path -LiteralPath (Join-Path $resolvedInstallDir $sub) -PathType Container) {
			$existingDirs += $sub
		}
	}

	$backedUpFiles = @()
	$newlyAddedFiles = @()

	New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
	$createdBackupDir = $backupDir
	foreach ($entry in $manifest.Entries) {
		$rel = $entry.RelativePath
		$destPath = Join-Path $resolvedInstallDir $rel
		if (Test-Path -LiteralPath $destPath -PathType Leaf) {
			$bakDest = Join-Path $backupDir $rel
			$bakParent = Split-Path -Parent $bakDest
			if (-not (Test-Path -LiteralPath $bakParent -PathType Container)) {
				New-Item -ItemType Directory -Force -Path $bakParent | Out-Null
			}
			Copy-Item -LiteralPath $destPath -Destination $bakDest -Force
			$bakHash = Get-Sha256Hex -Path $bakDest
			$backedUpFiles += [pscustomobject]@{
				relativePath = $rel
				sha256 = $bakHash
			}
		} else {
			$newlyAddedFiles += $rel
		}
	}

	# Also back up any extra existing .ttf files inside fonts\ that are not in the new manifest.
	$destFontsDir = Join-Path $resolvedInstallDir 'fonts'
	if (Test-Path -LiteralPath $destFontsDir -PathType Container) {
		$manifestSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
		foreach ($e in $manifest.Entries) { [void]$manifestSet.Add($e.RelativePath) }
		foreach ($oldFont in @(Get-ChildItem -LiteralPath $destFontsDir -Filter '*.ttf' -File)) {
			$relOld = "fonts\$($oldFont.Name)"
			if (-not $manifestSet.Contains($relOld)) {
				$bakDest = Join-Path $backupDir $relOld
				$bakParent = Split-Path -Parent $bakDest
				if (-not (Test-Path -LiteralPath $bakParent -PathType Container)) {
					New-Item -ItemType Directory -Force -Path $bakParent | Out-Null
				}
				Copy-Item -LiteralPath $oldFont.FullName -Destination $bakDest -Force
				$backedUpFiles += [pscustomobject]@{
					relativePath = $relOld
					sha256 = (Get-Sha256Hex -Path $bakDest)
				}
			}
		}
	}

	$backupManifest = [pscustomobject]@{
		createdUtc = (Get-Date).ToUniversalTime().ToString('o')
		installDir = $resolvedInstallDir
		previousVersion = $existingVersion
		targetVersion = $sourceVersion
		isCleanInstall = $isCleanInstall
		existingDirs = @($existingDirs)
		backedUpFiles = @($backedUpFiles)
		newlyAddedFiles = @($newlyAddedFiles)
	}
	$backedUpFileCount = $backedUpFiles.Count
	$backupManifestJson = $backupManifest | ConvertTo-Json -Depth 5
	[System.IO.File]::WriteAllText((Join-Path $backupDir 'backup-manifest.json'), $backupManifestJson, (New-Object System.Text.UTF8Encoding($false)))
	Write-Host "==> Backup created: $backupDir ($($backedUpFiles.Count) file(s) backed up)" -ForegroundColor Cyan

	# Step 2: Stage all new files beside target and verify SHA-256 before modifying target.
	$stageDir = Join-Path $resolvedInstallDir (".upgrade-stage-$timestamp-$uniqueSuffix-$PID")
	New-Item -ItemType Directory -Force -Path $stageDir | Out-Null
	foreach ($entry in $manifest.Entries) {
		$stagePath = Join-Path $stageDir $entry.RelativePath
		$stageParent = Split-Path -Parent $stagePath
		if (-not (Test-Path -LiteralPath $stageParent -PathType Container)) {
			New-Item -ItemType Directory -Force -Path $stageParent | Out-Null
		}
		Copy-Item -LiteralPath $entry.SourcePath -Destination $stagePath -Force
		$stagedHash = Get-Sha256Hex -Path $stagePath
		if ($stagedHash -ne $entry.Sha256) {
			throw "Staging hash verification failed for '$($entry.RelativePath)': expected $($entry.Sha256), got $stagedHash."
		}
	}
	Write-Host "==> Staged and verified $($manifest.Entries.Count) file(s) in $stageDir" -ForegroundColor Cyan

	# Step 3: Move staged files into place cleanly, with automatic rollback on ANY failure.
	try {
		foreach ($entry in $manifest.Entries) {
			if (Test-IsForbiddenRelativePath -RelPath $entry.RelativePath) {
				throw "Safety abort: refusing to write forbidden user-data path '$($entry.RelativePath)'."
			}
			$stagePath = Join-Path $stageDir $entry.RelativePath
			$destPath = Join-Path $resolvedInstallDir $entry.RelativePath
			$destParent = Split-Path -Parent $destPath
			if (-not (Test-Path -LiteralPath $destParent -PathType Container)) {
				New-Item -ItemType Directory -Force -Path $destParent | Out-Null
			}
			Move-Item -LiteralPath $stagePath -Destination $destPath -Force
		}

		if ($SimulateFailure) {
			throw "Simulated upgrade failure requested via -SimulateFailure."
		}

		# Step 4: Post-upgrade verification of every manifest entry.
		foreach ($entry in $manifest.Entries) {
			$destPath = Join-Path $resolvedInstallDir $entry.RelativePath
			if (-not (Test-Path -LiteralPath $destPath -PathType Leaf)) {
				throw "Post-upgrade verification failed: missing '$($entry.RelativePath)'."
			}
			$installedHash = Get-Sha256Hex -Path $destPath
			if ($installedHash -ne $entry.Sha256) {
				throw "Post-upgrade verification failed: SHA-256 mismatch for '$($entry.RelativePath)' (expected $($entry.Sha256), got $installedHash)."
			}
		}
	} catch {
		$originalError = $_.Exception.Message
		Write-Host ""
		Write-Host "==> Upgrade failed: $originalError" -ForegroundColor Red
		Write-Host "==> Starting automatic rollback from $backupDir..." -ForegroundColor Yellow
		$rollback = Restore-FromBackup -BackupDir $backupDir -TargetDir $resolvedInstallDir -BackupManifest $backupManifest
		if ($rollback.Success) {
			if ($backupManifest.isCleanInstall) {
				$cleanInstallRollbackSucceeded = $true
			}
			Write-Host "Rollback SUCCEEDED: restored $($rollback.RestoredCount) file(s), removed $($rollback.RemovedNewCount) newly added file(s). User data untouched." -ForegroundColor Green
		} else {
			Write-Host "Rollback COMPLETED WITH ERRORS: $($rollback.Errors -join '; ')" -ForegroundColor Red
			Write-Host "Manual backup remains intact at: $backupDir" -ForegroundColor Yellow
		}
		throw "Upgrade failed and automatic rollback completed (success=$($rollback.Success)). Cause: $originalError"
	}

	Write-Host ""
	Write-Host "Upgrade complete and verified." -ForegroundColor Green
	Write-Host "  Previous version  : $existingVersion"
	Write-Host "  Installed version : $sourceVersion"
	Write-Host "  Files verified    : $($manifest.Entries.Count) / $($manifest.Entries.Count) SHA-256 match"
	Write-Host "  User data status  : Untouched (reports, settings, allowlists, monitored drives, portable marker)"
	Write-Host ""
	Write-Host "Rollback instructions:" -ForegroundColor Yellow
	Write-Host "  1. Close Storage Watch if it is running."
	Write-Host "  2. Restore backed-up files from:"
	Write-Host "     $backupDir"
	Write-Host "  3. Example (PowerShell):"
	Write-Host "     Get-ChildItem -LiteralPath `"$backupDir`" -Recurse -File | Where-Object { `$_.Name -ne 'backup-manifest.json' } | ForEach-Object { `$rel = `$_.FullName.Substring(`"$backupDir`".Length).TrimStart('\'); `$dst = Join-Path `"$resolvedInstallDir`" `$rel; New-Item -ItemType Directory -Force -Path (Split-Path -Parent `$dst) | Out-Null; Copy-Item -LiteralPath `$_.FullName -Destination `$dst -Force }"
} finally {
	if ($stageDir -and (Test-Path -LiteralPath $stageDir -PathType Container)) {
		try { Remove-Item -LiteralPath $stageDir -Recurse -Force } catch { }
	}
	if ($cleanInstallRollbackSucceeded) {
		if ($createdBackupDir -and $backedUpFileCount -eq 0 -and (Test-Path -LiteralPath $createdBackupDir -PathType Container)) {
			try {
				$bakItems = @(Get-ChildItem -LiteralPath $createdBackupDir -Force -ErrorAction SilentlyContinue)
				$onlyManifestOrEmpty = ($bakItems.Count -eq 0) -or ($bakItems.Count -eq 1 -and -not $bakItems[0].PSIsContainer -and $bakItems[0].Name -eq 'backup-manifest.json')
				if ($onlyManifestOrEmpty) {
					Remove-Item -LiteralPath $createdBackupDir -Recurse -Force
				}
			} catch { }
		}
		if ($createdInstallDir -and $resolvedInstallDir -and (Test-Path -LiteralPath $resolvedInstallDir -PathType Container)) {
			try {
				if (@(Get-ChildItem -LiteralPath $resolvedInstallDir -Force -ErrorAction SilentlyContinue).Count -eq 0) {
					Remove-Item -LiteralPath $resolvedInstallDir -Force
				}
			} catch { }
		}
	}
	if ($tempExtractDir -and (Test-Path -LiteralPath $tempExtractDir -PathType Container)) {
		try { Remove-Item -LiteralPath $tempExtractDir -Recurse -Force } catch { }
	}
}
