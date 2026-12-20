$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$tempExe = Join-Path $env:TEMP ('StorageWatchBench-' + [Guid]::NewGuid().ToString('N') + '.exe')

$sources = @(
	(Join-Path $repoRoot 'benchmarks\Benchmark.cs'),
	(Join-Path $repoRoot 'src\Policy.cs'),
	(Join-Path $repoRoot 'src\Settings.cs'),
	(Join-Path $repoRoot 'src\Analysis.cs'),
	(Join-Path $repoRoot 'src\Scan.cs'),
	(Join-Path $repoRoot 'src\Duplicates.cs')
)

try {
	& $csc /nologo /warnaserror /target:exe /optimize+ `
		/r:System.dll `
		/r:System.Core.dll `
		/r:System.Drawing.dll `
		/r:System.Windows.Forms.dll `
		"/out:$tempExe" `
		$sources

	if ($LASTEXITCODE -ne 0) {
		throw "Benchmark compilation failed with exit code $LASTEXITCODE"
	}

	& $tempExe
	if ($LASTEXITCODE -ne 0) {
		throw "Benchmark execution failed with exit code $LASTEXITCODE"
	}
}
finally {
	if (Test-Path $tempExe) {
		Remove-Item -Force $tempExe -ErrorAction SilentlyContinue
	}
}
