#requires -Version 5.1
# AI Soft Scan 1.2: the real redesigned release is also the update target.
# Baseline for update demonstration is the preserved 1.1.0 installer in release\legacy.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $here
$utf8 = New-Object System.Text.UTF8Encoding($false)
$ver = [System.IO.File]::ReadAllText((Join-Path $project 'version.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$version = [string]$ver.version
& (Join-Path $project 'build.ps1') | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& (Join-Path $project 'updater\build-updater.ps1') | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& (Join-Path $project 'installer\build-setup.ps1') | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$setup = Join-Path $project ("dist\AI-Soft-Scan-Setup-" + $version + ".exe")
if (-not (Test-Path -LiteralPath $setup)) { throw 'Release setup was not built.' }
$destDir = Join-Path $project ("release\demo-feed\releases\" + $version)
New-Item -ItemType Directory -Force -Path $destDir | Out-Null
Copy-Item -LiteralPath $setup -Destination (Join-Path $destDir ("AI-Soft-Scan-Setup-" + $version + ".exe")) -Force
Write-Host ("Update package ready: " + $version + " -> " + (Join-Path $destDir ("AI-Soft-Scan-Setup-" + $version + ".exe")))
exit 0
