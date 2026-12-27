#requires -Version 5.1
# Test-only signed feed for UiHarness. The shipped stable feed offers 2.6.0 to 1.1.0 clients;
# the UI harness itself runs 2.6.0, so it needs a newer synthetic target to render the banner.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $here
$utf8 = New-Object System.Text.UTF8Encoding($false)
$feed = Join-Path $project 'obj\ui-test-feed'
if (Test-Path -LiteralPath $feed) { Remove-Item -LiteralPath $feed -Recurse -Force }
$stable = Join-Path $feed 'stable'
$relDir = Join-Path $feed 'releases\2.6.1'
New-Item -ItemType Directory -Force -Path $stable, $relDir | Out-Null
$source = Join-Path $project 'dist\AI-Soft-Scan-Setup-2.6.0.exe'
if (-not (Test-Path -LiteralPath $source)) { throw "Missing $source (run tools\\build-demo-update.ps1 first)." }
$ver = [System.IO.File]::ReadAllText((Join-Path $project 'version.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$payload = Join-Path $relDir 'AI-Soft-Scan-Setup-2.6.1.exe'
Copy-Item -LiteralPath $source -Destination $payload -Force
$fi = Get-Item -LiteralPath $payload
$sha = (Get-FileHash -LiteralPath $payload -Algorithm SHA256).Hash.ToLowerInvariant()
$manifest = [ordered]@{
    schemaVersion = 1
    channel = 'stable'
    version = '2.6.1'
    publishedAt = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    mandatory = $false
    minSupportedVersion = '2.6.0'
    installer = [ordered]@{
        url = '../releases/2.6.1/AI-Soft-Scan-Setup-2.6.1.exe'
        sha256 = $sha
        size = [long]$fi.Length
    }
    releaseNotes = @($ver.notes | ForEach-Object { [string]$_ })
}
$manifestPath = Join-Path $stable 'channel.json'
$sigPath = Join-Path $stable 'channel.json.sig'
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 8), $utf8)
$tool = Join-Path $here 'bin\UpdateTool.exe'
if (-not (Test-Path -LiteralPath $tool)) { throw 'Build tools first: tools\build-tool.ps1' }
if (-not $env:AISOFT_UPDATE_SIGNING_KEY_XML -and -not $env:AISOFT_UPDATE_KEY_FILE) {
    $localKey = Join-Path $project '.signing\update-signing-key.dpapi'
    if (Test-Path -LiteralPath $localKey) { $env:AISOFT_UPDATE_KEY_FILE = $localKey }
}
& $tool sign $manifestPath $sigPath | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("UI test feed ready: 2.6.1 (test-only, payload copy of 2.6.0), sha256=$sha")
exit 0
