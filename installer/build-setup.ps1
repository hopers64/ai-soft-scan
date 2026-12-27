#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $here
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$dist = Join-Path $project 'dist'
$obj = Join-Path $project 'obj'
New-Item -ItemType Directory -Force -Path $dist, $obj | Out-Null
$ver = Get-Content -LiteralPath (Join-Path $project 'version.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$version = [string]$ver.version
$app = Join-Path $dist 'AISoftScan.exe'
$updater = Join-Path $dist 'AISoftScan.Updater.exe'
$readme = Join-Path $project 'release-notes\README.txt'
foreach ($f in @($app, $updater, $readme, (Join-Path $project 'src\BuildInfo.g.cs'))) { if (-not (Test-Path -LiteralPath $f)) { throw "Missing prerequisite: $f" } }
$out = Join-Path $dist ('AI-Soft-Scan-Setup-' + $version + '.exe')
$legacy = Join-Path $obj 'AISoftScan.LegacyLauncher.exe'
& $csc /nologo /preferreduilang:en-US /target:winexe /optimize+ /platform:anycpu /codepage:65001 "/out:$legacy" "/win32icon:$(Join-Path $project 'assets\app-3.0.ico')" (Join-Path $here 'LegacyLauncher.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$files = @(
    (Join-Path $project 'src\BuildInfo.g.cs'), (Join-Path $project 'src\UpdateCore.cs'),
    (Join-Path $here 'InstallerCore.cs'), (Join-Path $here 'SetupWindow.cs'), (Join-Path $here 'SetupProgram.cs')
)
$refs = @(
    "/r:$fx\PresentationFramework.dll", "/r:$fx\PresentationCore.dll", "/r:$fx\WindowsBase.dll",
    '/r:System.Xaml.dll', '/r:System.Core.dll', '/r:System.Runtime.Serialization.dll', '/r:System.Security.dll',
    '/r:Microsoft.CSharp.dll', '/r:System.Windows.Forms.dll'
)
$argsList = @(
    '/nologo', '/preferreduilang:en-US', '/target:winexe', '/optimize+', '/platform:anycpu', '/codepage:65001',
    "/out:$out", "/win32icon:$(Join-Path $project 'assets\app-3.0.ico')",
    "/win32manifest:$(Join-Path $project 'src\app.manifest')",
    "/resource:$(Join-Path $project 'src\Theme.xaml'),AISoftScan.Setup.Theme.xaml",
    "/resource:$(Join-Path $project 'assets\app-3.0.png'),AISoftScan.Setup.Logo.png",
    "/resource:$(Join-Path $project 'assets\app-3.0.ico'),AISoftScan.Setup.Payload.Icon.ico",
    "/resource:$app,AISoftScan.Setup.Payload.App.exe",
    "/resource:$updater,AISoftScan.Setup.Payload.Updater.exe",
    "/resource:$legacy,AISoftScan.Setup.Payload.Legacy.exe",
    "/resource:$readme,AISoftScan.Setup.Payload.Readme.txt"
) + $refs + $files
& $csc @argsList
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$fi = Get-Item -LiteralPath $out
Write-Host ("OK: {0} ({1:N0} bytes)" -f $fi.FullName, $fi.Length)
exit 0
