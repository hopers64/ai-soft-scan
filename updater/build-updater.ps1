#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $here
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$dist = Join-Path $project 'dist'
New-Item -ItemType Directory -Force -Path $dist, (Join-Path $project 'obj') | Out-Null
$out = Join-Path $dist 'AISoftScan.Updater.exe'
$files = @((Join-Path $project 'src\UpdateCore.cs'), (Join-Path $here 'UpdaterProgram.cs'), (Join-Path $here 'UpdateProgressWindow.cs'))
$refs = @(
    "/r:$fx\PresentationFramework.dll", "/r:$fx\PresentationCore.dll", "/r:$fx\WindowsBase.dll",
    '/r:System.Xaml.dll', '/r:System.Core.dll', '/r:System.Runtime.Serialization.dll', '/r:System.Security.dll'
)
$argsList = @(
    '/nologo', '/preferreduilang:en-US', '/target:winexe', '/optimize+', '/platform:anycpu', '/codepage:65001',
    "/out:$out", "/win32icon:$(Join-Path $project 'assets\app-2.0.ico')",
    "/resource:$(Join-Path $project 'src\UpdatePublicKey.xml'),AISoftScan.UpdatePublicKey.xml"
) + $refs + $files
& $csc @argsList
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$fi = Get-Item -LiteralPath $out
Write-Host ("OK: {0} ({1:N0} bytes)" -f $fi.FullName, $fi.Length)
exit 0
