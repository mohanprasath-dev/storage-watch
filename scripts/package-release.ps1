<#
.SYNOPSIS
    Builds, verifies, and packages a clean portable release of Storage Watch.
.DESCRIPTION
    Runs build.ps1 -Test, stages only approved release artifacts, verifies that
    no local reports, settings, secrets, or personal paths are present, creates
    a portable ZIP archive, copies the standalone executable, and generates
    SHA256SUMS.txt and RELEASE-NOTES.md.
.PARAMETER Version
    Semantic version string used for the portable ZIP filename and release notes.
.PARAMETER OutputDir
    Destination directory for release artifacts (relative to repository root or absolute).
#>
[CmdletBinding()]
param(
	[ValidateNotNullOrEmpty()]
	[string]$Version = '2.0.0',

	[ValidateNotNullOrEmpty()]
	[string]$OutputDir = 'dist'
)

$ErrorActionPreference = 'Stop'

# Resolve repository root from this script's location (scripts\package-release.ps1).
$RepoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Set-Location -LiteralPath $RepoRoot

if ([System.IO.Path]::IsPathRooted($OutputDir)) {
	$DistDir = $OutputDir
} else {
	$DistDir = Join-Path $RepoRoot $OutputDir
}

$BuildScript = Join-Path $RepoRoot 'build.ps1'
if (-not (Test-Path -LiteralPath $BuildScript)) {
	throw "Build script not found at '$BuildScript'."
}

Write-Host "==> Running build and tests (.\build.ps1 -Test)..." -ForegroundColor Cyan
& $BuildScript -Test
if ($LASTEXITCODE -ne 0) {
	throw "Build or tests failed with exit code $LASTEXITCODE. Aborting release packaging."
}

$BuiltExe = Join-Path $RepoRoot 'bin\StorageWatch.exe'
if (-not (Test-Path -LiteralPath $BuiltExe)) {
	throw "Expected build output missing: '$BuiltExe'."
}

# Exact allowlist of files to include in the portable release package.
$PackageEntries = @(
	@{ Source = 'bin\StorageWatch.exe'; Dest = 'StorageWatch.exe'; IsText = $false },
	@{ Source = 'schedule.ps1'; Dest = 'schedule.ps1'; IsText = $true },
	@{ Source = 'README.md'; Dest = 'README.md'; IsText = $true },
	@{ Source = 'LICENSE'; Dest = 'LICENSE'; IsText = $true },
	@{ Source = 'CHANGELOG.md'; Dest = 'CHANGELOG.md'; IsText = $true },
	@{ Source = 'SECURITY.md'; Dest = 'SECURITY.md'; IsText = $true },
	@{ Source = 'docs\troubleshooting.md'; Dest = 'docs\troubleshooting.md'; IsText = $true },
	@{ Source = 'docs\security-model.md'; Dest = 'docs\security-model.md'; IsText = $true }
)

foreach ($entry in $PackageEntries) {
	$sourcePath = Join-Path $RepoRoot $entry.Source
	if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
		throw "Required release file is missing: '$sourcePath'."
	}
}

# Prepare output and clean staging directories.
$StageDir = Join-Path $DistDir "stage-$Version"
if (Test-Path -LiteralPath $StageDir) {
	Remove-Item -LiteralPath $StageDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null
New-Item -ItemType Directory -Force -Path $StageDir | Out-Null

try {
	Write-Host "==> Staging portable package..." -ForegroundColor Cyan
	foreach ($entry in $PackageEntries) {
		$sourcePath = Join-Path $RepoRoot $entry.Source
		$destPath = Join-Path $StageDir $entry.Dest
		$destParent = Split-Path -Parent $destPath
		if (-not (Test-Path -LiteralPath $destParent)) {
			New-Item -ItemType Directory -Force -Path $destParent | Out-Null
		}
		Copy-Item -LiteralPath $sourcePath -Destination $destPath -Force
	}

	# Verify staged files strictly match the allowlist and contain no forbidden artifacts.
	Write-Host "==> Verifying staged package contents..." -ForegroundColor Cyan
	$ForbiddenNames = @('cleanup-roots.txt', 'status.txt', 'notice.txt', '.env')
	$ForbiddenExtensions = @('.tsv', '.ini', '.env')
	$ExpectedRelativePaths = @($PackageEntries | ForEach-Object { $_.Dest.ToLowerInvariant() })

	$StagedFiles = Get-ChildItem -LiteralPath $StageDir -Recurse -File
	foreach ($file in $StagedFiles) {
		$relPath = $file.FullName.Substring($StageDir.Length).TrimStart('\')
		$nameLower = $file.Name.ToLowerInvariant()
		$extLower = $file.Extension.ToLowerInvariant()

		if ($ForbiddenExtensions -contains $extLower) {
			throw "Forbidden file extension staged: '$relPath'."
		}
		if ($ForbiddenNames -contains $nameLower -or $nameLower.StartsWith('.env')) {
			throw "Forbidden file staged: '$relPath'."
		}
		if ($ExpectedRelativePaths -notcontains $relPath.ToLowerInvariant()) {
			throw "Unexpected file in staging folder: '$relPath'."
		}
	}

	if ($StagedFiles.Count -ne $PackageEntries.Count) {
		throw "Staged file count mismatch. Expected $($PackageEntries.Count), found $($StagedFiles.Count)."
	}

	# Scan staged text files for accidental leakage of local user profile paths.
	$CurrentUserName = $env:USERNAME
	$UserProfilePath = $env:USERPROFILE
	$PersonalPathPatterns = @()
	if (-not [string]::IsNullOrWhiteSpace($UserProfilePath)) {
		$PersonalPathPatterns += [regex]::Escape($UserProfilePath)
	}
	if (-not [string]::IsNullOrWhiteSpace($CurrentUserName) -and $CurrentUserName.Length -ge 3) {
		$PersonalPathPatterns += ('(?i)[A-Z]:\\Users\\' + [regex]::Escape($CurrentUserName) + '(\\|$|\s|[''"])')
	}

	foreach ($entry in $PackageEntries) {
		if (-not $entry.IsText) { continue }
		$destPath = Join-Path $StageDir $entry.Dest
		$content = Get-Content -LiteralPath $destPath -Raw -Encoding UTF8
		foreach ($pattern in $PersonalPathPatterns) {
			if ($content -match $pattern) {
				throw "Personal user path detected in staged file '$($entry.Dest)'."
			}
		}
		if ($content -match '(?i)LOCALAPPDATA\\StorageWatch\\Reports\\[^\\]*\.tsv') {
			throw "Concrete local report path detected in staged file '$($entry.Dest)'."
		}
	}

	$ZipName = "StorageWatch-$Version-win-x64-portable.zip"
	$ZipPath = Join-Path $DistDir $ZipName
	$StandaloneExeName = 'StorageWatch.exe'
	$StandaloneExePath = Join-Path $DistDir $StandaloneExeName

	if (Test-Path -LiteralPath $ZipPath) {
		Remove-Item -LiteralPath $ZipPath -Force
	}
	if (Test-Path -LiteralPath $StandaloneExePath) {
		Remove-Item -LiteralPath $StandaloneExePath -Force
	}

	Write-Host "==> Compressing portable archive: $ZipName" -ForegroundColor Cyan
	Compress-Archive -Path (Join-Path $StageDir '*') -DestinationPath $ZipPath -Force

	Write-Host "==> Copying standalone executable: $StandaloneExeName" -ForegroundColor Cyan
	Copy-Item -LiteralPath $BuiltExe -Destination $StandaloneExePath -Force

	# Compute real SHA-256 hashes for both release artifacts.
	$ZipHash = (Get-FileHash -LiteralPath $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
	$ExeHash = (Get-FileHash -LiteralPath $StandaloneExePath -Algorithm SHA256).Hash.ToLowerInvariant()
	$ZipSize = (Get-Item -LiteralPath $ZipPath).Length
	$ExeSize = (Get-Item -LiteralPath $StandaloneExePath).Length

	$ChecksumsPath = Join-Path $DistDir 'SHA256SUMS.txt'
	$ChecksumsLines = @(
		"$ZipHash  $ZipName",
		"$ExeHash  $StandaloneExeName"
	)
	[System.IO.File]::WriteAllLines($ChecksumsPath, $ChecksumsLines, (New-Object System.Text.UTF8Encoding($false)))

	$ReleaseDate = (Get-Date).ToString('yyyy-MM-dd')
	$ReleaseNotesPath = Join-Path $DistDir 'RELEASE-NOTES.md'
	$ReleaseNotesContent = @"
# Storage Watch v$Version

Release date: $ReleaseDate
Platform: 64-bit Windows with .NET Framework 4.8 and Windows PowerShell 5.1

## Artifacts

| File | Size (bytes) | SHA-256 |
| --- | ---: | --- |
| ``$ZipName`` | $ZipSize | ``$ZipHash`` |
| ``$StandaloneExeName`` | $ExeSize | ``$ExeHash`` |

## Code Signing Status

> **Note:** These binaries are **unsigned**. No trusted code-signing certificate is configured for this build.
> Windows SmartScreen may display an "Unknown publisher" prompt when launching ``StorageWatch.exe``.
> Verify the SHA-256 checksum below before running, or build from source using ``.\build.ps1 -Test``.

## Verify SHA-256 Checksums

Run the following command in PowerShell from the folder containing your downloaded files:

~~~powershell
Get-FileHash -Algorithm SHA256 .\$ZipName, .\$StandaloneExeName | Format-Table -AutoSize
~~~

Compare the output against ``SHA256SUMS.txt``:

~~~text
$ZipHash  $ZipName
$ExeHash  $StandaloneExeName
~~~

## Portable Package Contents

- ``StorageWatch.exe``
- ``schedule.ps1``
- ``README.md``
- ``LICENSE``
- ``CHANGELOG.md``
- ``SECURITY.md``
- ``docs\troubleshooting.md``
- ``docs\security-model.md``

No local reports (``.tsv``), settings (``.ini``), cleanup allowlists, status/notice files, or ``.env`` files are included.
"@
	[System.IO.File]::WriteAllText($ReleaseNotesPath, $ReleaseNotesContent, (New-Object System.Text.UTF8Encoding($false)))

	Write-Host ""
	Write-Host "Release v$Version packaged successfully in: $DistDir" -ForegroundColor Green
	Write-Host ("  {0,-44} {1,12:N0} bytes  SHA256: {2}" -f $ZipName, $ZipSize, $ZipHash)
	Write-Host ("  {0,-44} {1,12:N0} bytes  SHA256: {2}" -f $StandaloneExeName, $ExeSize, $ExeHash)
	Write-Host "  Checksums:     $ChecksumsPath"
	Write-Host "  Release notes: $ReleaseNotesPath"
} finally {
	# Clean up temporary staging folder regardless of success or failure.
	if (Test-Path -LiteralPath $StageDir) {
		Remove-Item -LiteralPath $StageDir -Recurse -Force
	}
}
