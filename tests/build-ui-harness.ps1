#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$testsRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $testsRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$bin = Join-Path $testsRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$src = Join-Path $project 'src'
$files = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' | Where-Object { $_.Name -ne 'Program.cs' } | Sort-Object Name | ForEach-Object { $_.FullName })
$files += @((Join-Path $testsRoot 'TestSupport.cs'), (Join-Path $testsRoot 'UiHarness.cs'))
$refs = @(
    "/r:$fx\PresentationFramework.dll", "/r:$fx\PresentationCore.dll", "/r:$fx\WindowsBase.dll", "/r:$fx\ReachFramework.dll", "/r:$fx\System.Printing.dll",
    '/r:System.Xaml.dll', '/r:System.Xml.dll', '/r:System.Management.dll', '/r:System.ServiceProcess.dll',
    '/r:Microsoft.CSharp.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Runtime.Serialization.dll'
)
$out = Join-Path $bin 'UiHarness.exe'
$argsList = @(
    '/nologo', '/preferreduilang:en-US', '/target:exe', '/optimize+', '/platform:anycpu', '/codepage:65001',
    "/out:$out", "/resource:$(Join-Path $src 'Theme.xaml'),AISoftScan.Theme.xaml",
    "/resource:$(Join-Path $src 'UpdatePublicKey.xml'),AISoftScan.UpdatePublicKey.xml"
) + $refs + $files
foreach ($wikiName in @('Home','Installation','Scanning','Saving-and-Printing','Settings','Diagnostics-and-Devices','FAQ')) {
    $argsList += "/resource:$(Join-Path $project ('docs\wiki\' + $wikiName + '.md')),AISoftScan.Help.$wikiName.md"
}
& $csc @argsList
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("OK: {0} ({1:N0} bytes)" -f $out, (Get-Item -LiteralPath $out).Length)
exit 0
