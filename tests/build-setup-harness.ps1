#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$testsRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $testsRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$bin = Join-Path $testsRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$files = @(
    (Join-Path $project 'src\BuildInfo.g.cs'), (Join-Path $project 'src\UpdateCore.cs'), (Join-Path $project 'src\Theme.cs'),
    (Join-Path $project 'installer\InstallerCore.cs'), (Join-Path $project 'installer\SetupWindow.cs'),
    (Join-Path $testsRoot 'SetupHarness.cs')
)
$refs = @(
    "/r:$fx\PresentationFramework.dll", "/r:$fx\PresentationCore.dll", "/r:$fx\WindowsBase.dll",
    '/r:System.Xaml.dll', '/r:System.Core.dll', '/r:System.Runtime.Serialization.dll', '/r:System.Security.dll', '/r:Microsoft.CSharp.dll', '/r:System.Windows.Forms.dll'
)
$out = Join-Path $bin 'SetupHarness.exe'
& $csc /nologo /preferreduilang:en-US /target:exe /main:AISoftScan.Tests.SetupHarness /optimize+ /platform:anycpu /codepage:65001 "/out:$out" "/resource:$(Join-Path $project 'src\Theme.xaml'),AISoftScan.Theme.xaml" "/resource:$(Join-Path $project 'assets\app-icon-512.png'),AISoftScan.Setup.Logo.png" @refs @files
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("OK: {0} ({1:N0} bytes)" -f $out, (Get-Item -LiteralPath $out).Length)
exit 0
