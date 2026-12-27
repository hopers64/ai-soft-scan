#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$testsRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $testsRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$bin = Join-Path $testsRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$src = Join-Path $project 'src'
$files = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
$files += Join-Path $testsRoot 'EntryProbe.cs'
$refs = @(
    "/r:$fx\PresentationFramework.dll", "/r:$fx\PresentationCore.dll", "/r:$fx\WindowsBase.dll",
    '/r:System.Xaml.dll', '/r:System.Xml.dll', '/r:System.Management.dll', '/r:System.ServiceProcess.dll',
    '/r:Microsoft.CSharp.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Runtime.Serialization.dll'
)
$out = Join-Path $bin 'EntryProbe.exe'
$argsList = @(
    '/nologo', '/preferreduilang:en-US', '/target:exe', '/main:AISoftScan.Tests.EntryProbe', '/optimize+', '/platform:anycpu', '/codepage:65001',
    "/out:$out",
    "/resource:$(Join-Path $src 'Theme.xaml'),AISoftScan.Theme.xaml",
    "/resource:$(Join-Path $src 'UpdatePublicKey.xml'),AISoftScan.UpdatePublicKey.xml",
    "/resource:$(Join-Path $project '..\fix-kyocera-ma2001w-scanner.ps1'),AISoftScan.Resources.FixScanner.ps1"
) + $refs + $files
& $csc @argsList
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("OK: {0} ({1:N0} bytes)" -f $out, (Get-Item -LiteralPath $out).Length)
exit 0
