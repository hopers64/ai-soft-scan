#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$testsRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $testsRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$bin = Join-Path $testsRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$src = Join-Path $project 'src'
& $csc /nologo /preferreduilang:en-US /target:exe /optimize+ /platform:anycpu /codepage:65001 "/out:$(Join-Path $bin 'FakeInstaller.exe')" (Join-Path $testsRoot 'FakeInstaller.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$files = @(
    (Join-Path $src 'BuildInfo.g.cs'), (Join-Path $src 'Models.cs'), (Join-Path $src 'AppSettings.cs'), (Join-Path $src 'UpdateCore.cs'),
    (Join-Path $src 'UpdateService.cs'), (Join-Path $testsRoot 'UpdateIntegration.cs')
)
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\WPF'
$refs = @("/r:$fx\PresentationFramework.dll", "/r:$fx\PresentationCore.dll", "/r:$fx\WindowsBase.dll", '/r:System.Xaml.dll', '/r:System.Core.dll', '/r:System.Xml.dll', '/r:System.Runtime.Serialization.dll')
$out = Join-Path $bin 'UpdateIntegration.exe'
& $csc /nologo /preferreduilang:en-US /target:exe /optimize+ /platform:anycpu /codepage:65001 "/out:$out" "/resource:$(Join-Path $src 'UpdatePublicKey.xml'),AISoftScan.UpdatePublicKey.xml" @refs @files
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("OK: {0} ({1:N0} bytes)" -f $out, (Get-Item -LiteralPath $out).Length)
exit 0
