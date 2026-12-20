[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $fw 'csc.exe'
$wpfDir = Join-Path $fw 'WPF'
if (!(Test-Path $compiler)) { throw 'Requires 64-bit Windows with .NET Framework 4.8.' }
if (!(Test-Path (Join-Path $wpfDir 'PresentationFramework.dll'))) { throw 'Requires WPF assemblies in .NET Framework 4.8.' }

New-Item -ItemType Directory -Force bin | Out-Null

# Core engine files (preserved from v2.0.0) + v3.0 WPF Presentation layer
$coreFiles = @(
    'src\Analysis.cs',
    'src\DevIntel.cs',
    'src\Duplicates.cs',
    'src\History.cs',
    'src\Policy.cs',
    'src\Scan.cs',
    'src\Settings.cs'
) | ForEach-Object { (Resolve-Path $_).Path }

$presentationFiles = @()
if (Test-Path 'src\Presentation') {
    $presentationFiles = (Get-ChildItem -Path 'src\Presentation' -Recurse -Filter '*.cs' | Sort-Object FullName).FullName
}

$allAppFiles = @($coreFiles) + @($presentationFiles)

$refs = @(
    '/reference:Microsoft.VisualBasic.dll',
    '/reference:System.Xaml.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Drawing.dll',
    ('/reference:' + (Join-Path $wpfDir 'UIAutomationProvider.dll')),
    ('/reference:' + (Join-Path $wpfDir 'UIAutomationTypes.dll')),
    ('/reference:' + (Join-Path $wpfDir 'WindowsBase.dll')),
    ('/reference:' + (Join-Path $wpfDir 'PresentationCore.dll')),
    ('/reference:' + (Join-Path $wpfDir 'PresentationFramework.dll')),
    ('/reference:' + (Join-Path $wpfDir 'WindowsFormsIntegration.dll'))
)

$icoPath = Join-Path $PSScriptRoot 'assets\brand\StorageWatch.ico'
$icoArgs = @()
if (Test-Path $icoPath) {
    $icoArgs = @('/win32icon:' + $icoPath)
}

& $compiler /nologo /warnaserror /optimize+ /target:winexe /main:StorageWatchApp @refs @icoArgs /out:bin\StorageWatch.exe $allAppFiles
if ($LASTEXITCODE) { throw 'Compilation failed.' }

# Stage bundled Geist fonts and brand tray icons alongside the executable for offline rendering.
if (Test-Path 'assets\fonts') {
    New-Item -ItemType Directory -Force 'bin\fonts' | Out-Null
    Copy-Item -Path 'assets\fonts\*' -Destination 'bin\fonts' -Force
}
if (Test-Path 'assets\brand') {
    New-Item -ItemType Directory -Force 'bin\brand' | Out-Null
    foreach ($asset in @('StorageWatch.ico', 'tray-dark.ico', 'tray-light.ico')) {
        $srcAsset = Join-Path 'assets\brand' $asset
        if (Test-Path $srcAsset) {
            Copy-Item -Path $srcAsset -Destination 'bin\brand' -Force
        }
    }
}

if ($Test) {
    $testFiles = (Get-ChildItem -Path 'tests' -Filter '*.cs' | Where-Object { $_.Name -ne 'VisualQARunner.cs' } | Sort-Object FullName).FullName
    & $compiler /nologo /warnaserror /main:Tests @refs /out:bin\Tests.exe $allAppFiles $testFiles
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    & .\bin\Tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}
