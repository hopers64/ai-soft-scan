#requires -Version 5.1
<#
    Builds tools, main app 1.2.0, updater, installer, signed release feed (1.1.0 -> 1.2.0),
    the portable/complete release bundle and its ZIP. No network or NuGet required.
#>
param(
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location -LiteralPath $project
$release = Join-Path $project 'release'
New-Item -ItemType Directory -Force -Path $release, (Join-Path $release 'legacy') | Out-Null

# Keep the published 1.1.0 installer as the baseline for the update demonstration.
$baselineSetup = Join-Path $release 'legacy\AI-Soft-Scan-Setup-1.1.0.exe'
$oldRootSetup = Join-Path $release 'AI-Soft-Scan-Setup-1.1.0.exe'
if (Test-Path -LiteralPath $oldRootSetup) {
    if (-not (Test-Path -LiteralPath $baselineSetup)) { Copy-Item -LiteralPath $oldRootSetup -Destination $baselineSetup }
    Remove-Item -LiteralPath $oldRootSetup -Force
}
$oldPortable = Join-Path $release 'AI-Soft-Scan-1.1.0-portable.zip'
if (Test-Path -LiteralPath $oldPortable) { Remove-Item -LiteralPath $oldPortable -Force }
if (-not (Test-Path -LiteralPath $baselineSetup)) { throw 'Missing baseline installer: release\legacy\AI-Soft-Scan-Setup-1.1.0.exe' }

# Preserve the previous portable release once.
$oldZip = Join-Path $release 'AI-Soft-Scan-1.0.0-portable.zip'
if (Test-Path -LiteralPath $oldZip) {
    $legacyZip = Join-Path $release 'legacy\AI-Soft-Scan-1.0.0-portable.zip'
    if (-not (Test-Path -LiteralPath $legacyZip)) { Copy-Item -LiteralPath $oldZip -Destination $legacyZip }
    Remove-Item -LiteralPath $oldZip -Force
}
function Invoke-Step([string]$script) {
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $script
    if ($LASTEXITCODE -ne 0) { throw "Step failed ($LASTEXITCODE): $script" }
}

Write-Host '=== 1/5 Tools, redesigned release 1.2.0 and signed update feed ==='
if (-not $SkipBuild) {
    $feedDir = Join-Path $release 'demo-feed'
    if (Test-Path -LiteralPath $feedDir) { Remove-Item -LiteralPath $feedDir -Recurse -Force }
    Invoke-Step (Join-Path $project 'tools\build-tool.ps1')
    Invoke-Step (Join-Path $project 'tools\build-demo-update.ps1')
    Invoke-Step (Join-Path $project 'tools\publish-demo-feed.ps1')
} else {
    Write-Host 'SkipBuild: using existing base installer, demo update and signed feed.'
}

$ver = Get-Content -LiteralPath (Join-Path $project 'version.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$version = [string]$ver.version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Invalid release version in version.json: $version" }
$baseSetup = Join-Path $project ("dist\AI-Soft-Scan-Setup-" + $version + ".exe")
if (-not (Test-Path -LiteralPath $baseSetup)) { throw 'Base installer not found.' }

Write-Host '=== 2/5 Release root ==='
Copy-Item -LiteralPath $baseSetup -Destination (Join-Path $release ("AI-Soft-Scan-Setup-" + $version + ".exe")) -Force

Write-Host '=== 3/5 Complete bundle ==='
$bundleName = 'AI Soft Scan ' + $version
$bundleParent = Join-Path $release 'bundle'
$bundle = Join-Path $bundleParent $bundleName
if (Test-Path -LiteralPath $bundle) { Remove-Item -LiteralPath $bundle -Recurse -Force }
New-Item -ItemType Directory -Force -Path $bundle, (Join-Path $bundle 'Tools'), (Join-Path $bundle 'demo'), (Join-Path $bundle 'screenshots'), (Join-Path $bundle 'reports'), (Join-Path $bundle 'baseline') | Out-Null
Copy-Item -LiteralPath (Join-Path $project 'dist\AISoftScan.exe') -Destination (Join-Path $bundle 'AI Soft Scan.exe')
Copy-Item -LiteralPath $baseSetup -Destination (Join-Path $bundle ("AI-Soft-Scan-Setup-" + $version + ".exe"))
Copy-Item -LiteralPath $baselineSetup -Destination (Join-Path $bundle 'baseline\AI-Soft-Scan-Setup-1.1.0.exe')
Copy-Item -LiteralPath (Join-Path $project 'release-notes\README.txt') -Destination (Join-Path $bundle 'README.txt')
Copy-Item -LiteralPath (Join-Path $project 'README.md') -Destination (Join-Path $bundle 'README.md')
Get-ChildItem -LiteralPath (Join-Path $project 'report') -Filter 'REPORT-*.md' -ErrorAction SilentlyContinue | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $bundle $_.Name) -Force }
Copy-Item -LiteralPath (Join-Path $project 'release-notes\DemoUpdate.cmd') -Destination (Join-Path $bundle 'DemoUpdate.cmd')
Copy-Item -LiteralPath (Join-Path $project 'tools\bin\AISoftScan.DemoFeed.exe') -Destination (Join-Path $bundle 'Tools\AISoftScan.DemoFeed.exe')
Copy-Item -Path (Join-Path $project 'demo\*') -Destination (Join-Path $bundle 'demo')
Copy-Item -Path (Join-Path $project 'release\demo-feed') -Destination (Join-Path $bundle 'demo-feed') -Recurse
foreach ($shot in @('01-empty-scanner.png','02-document.png','03-preview-crop.png','04-saved-toast.png','05-save-dialog.png','06-diagnostics-real.png','07-diagnostics-ready.png','08-about.png','09-min-window.png','10-scanning-progress.png','11-export-progress.png','12-update-banner.png','13-update-downloading.png','14-update-dialog.png','15-update-ready.png','16-update-dialog-ready.png','17-installer.png','18-installer-success.png')) {
    $src = Join-Path $project ("artifacts\" + $shot)
    if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $bundle ("screenshots\" + $shot)) }
}
foreach ($rep in @('test-report.txt','pdf-validation.txt','update-integration.txt')) {
    $src = Join-Path $project ("artifacts\" + $rep)
    if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $bundle ("reports\" + $rep)) }
}
foreach ($evidence in @('update.log','update-result.json','result-summary.txt','install-base.log','uninstall.log')) {
    $relative = if ($evidence -eq 'update.log' -or $evidence -eq 'update-result.json') { "localdata\updates\" + $evidence } else { $evidence }
    $src = Join-Path $project ("artifacts\update-e2e\" + $relative)
    if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination (Join-Path $bundle ("reports\update-e2e-" + $evidence)) }
}

Write-Host '=== 4/5 ZIP ==='
$zip = Join-Path $release ("AI-Soft-Scan-" + $version + "-portable.zip")
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path $bundle -DestinationPath $zip -CompressionLevel Optimal

Write-Host '=== 5/5 Verify ==='
$verify = Join-Path $project 'obj\package-verify'
if (Test-Path -LiteralPath $verify) { Remove-Item -LiteralPath $verify -Recurse -Force }
Expand-Archive -LiteralPath $zip -DestinationPath $verify -Force
$packedDir = Join-Path $verify $bundleName
$checks = @(
    @((Join-Path $packedDir 'AI Soft Scan.exe'), (Join-Path $project 'dist\AISoftScan.exe')),
    @((Join-Path $packedDir ("AI-Soft-Scan-Setup-" + $version + ".exe")), $baseSetup),
    @((Join-Path $packedDir 'baseline\AI-Soft-Scan-Setup-1.1.0.exe'), $baselineSetup),
    @((Join-Path $packedDir 'demo-feed\stable\channel.json'), (Join-Path $project 'release\demo-feed\stable\channel.json'))
)
foreach ($pair in $checks) {
    if (-not (Test-Path -LiteralPath $pair[0])) { throw "Missing in ZIP: $($pair[0])" }
    $h1 = (Get-FileHash -LiteralPath $pair[0] -Algorithm SHA256).Hash
    $h2 = (Get-FileHash -LiteralPath $pair[1] -Algorithm SHA256).Hash
    if ($h1 -ne $h2) { throw "ZIP hash mismatch: $($pair[0])" }
}
$shaSetup = (Get-FileHash -LiteralPath $baseSetup -Algorithm SHA256).Hash.ToLowerInvariant()
$shaZip = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$info = @(
    ("AI Soft Scan " + $version + " release"),
    ("base installer: AI-Soft-Scan-Setup-" + $version + ".exe"),
    ("installer sha256: " + $shaSetup),
    ("bundle zip: AI-Soft-Scan-" + $version + "-portable.zip"),
    ("zip sha256: " + $shaZip),
    "baseline installer: baseline\AI-Soft-Scan-Setup-1.1.0.exe",
    "update feed: 1.1.0 -> 1.2.0",
    "signing key fingerprint: 0508d8fb89c6d74d3c52642b454d83b06d8e3a02d97c463221c51be76fd2dfd5"
)
[System.IO.File]::WriteAllLines((Join-Path $release 'release-info.txt'), $info, (New-Object System.Text.UTF8Encoding($false)))
$info | ForEach-Object { Write-Host $_ }
Write-Host ("OK: " + (Get-Item -LiteralPath $zip).FullName + " (" + (Get-Item -LiteralPath $zip).Length + " bytes)")
exit 0
