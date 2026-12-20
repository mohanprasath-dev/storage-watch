[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw 'Requires 64-bit Windows with .NET Framework 4.8.' }
New-Item -ItemType Directory -Force bin | Out-Null
$files = (Get-ChildItem src -Filter '*.cs').FullName
& $compiler /nologo /warnaserror /optimize+ /target:winexe /reference:Microsoft.VisualBasic.dll /out:bin\StorageWatch.exe $files
if ($LASTEXITCODE) { throw 'Compilation failed.' }
if ($Test) {
    & $compiler /nologo /warnaserror /main:Tests /reference:Microsoft.VisualBasic.dll /out:bin\Tests.exe $files tests\Tests.cs tests\AnalysisTests.cs tests\FeatureTests.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    & .\bin\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}

