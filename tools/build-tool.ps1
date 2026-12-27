#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $root
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$files = @((Join-Path $project 'src\UpdateCore.cs'), (Join-Path $root 'UpdateTool.cs'))
$out = Join-Path $bin 'UpdateTool.exe'
& $csc /nologo /preferreduilang:en-US /target:exe /optimize+ /platform:anycpu /codepage:65001 "/out:$out" '/r:System.Runtime.Serialization.dll' '/r:System.Security.dll' '/r:System.Core.dll' $files
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("OK: {0}" -f $out)
$feedOut = Join-Path $bin 'AISoftScan.DemoFeed.exe'
& $csc /nologo /preferreduilang:en-US /target:exe /optimize+ /platform:anycpu /codepage:65001 "/out:$feedOut" (Join-Path $root 'FeedServer.cs')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("OK: {0}" -f $feedOut)
exit 0
