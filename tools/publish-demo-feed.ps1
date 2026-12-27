#requires -Version 5.1
# Publishes the signed stable channel for the current version (1.2.0).
# The baseline 1.1.0 installer is kept in release\legacy for the update demonstration.
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $here
$utf8 = New-Object System.Text.UTF8Encoding($false)
$ver = [System.IO.File]::ReadAllText((Join-Path $project 'version.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$meta = [System.IO.File]::ReadAllText((Join-Path $here 'demo-update.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$version = [string]$ver.version
$feed = Join-Path $project 'release\demo-feed'
$setup = Join-Path $feed ("releases\" + $version + "\AI-Soft-Scan-Setup-" + $version + ".exe")
if (-not (Test-Path -LiteralPath $setup)) { throw "Release installer not found in feed: $setup (run build-demo-update.ps1 first)." }
$fi = Get-Item -LiteralPath $setup
$sha = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
$manifest = [ordered]@{
    schemaVersion = 1
    channel = 'stable'
    version = $version
    publishedAt = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    mandatory = $false
    minSupportedVersion = [string]$meta.baseVersion
    installer = [ordered]@{
        url = "../releases/$version/AI-Soft-Scan-Setup-$version.exe"
        sha256 = $sha
        size = [long]$fi.Length
    }
    releaseNotes = @($ver.notes | ForEach-Object { [string]$_ })
}
$stable = Join-Path $feed 'stable'
New-Item -ItemType Directory -Force -Path $stable | Out-Null
$manifestPath = Join-Path $stable 'channel.json'
$sigPath = Join-Path $stable 'channel.json.sig'
$json = $manifest | ConvertTo-Json -Depth 8
[System.IO.File]::WriteAllText($manifestPath, $json, $utf8)
if (Test-Path -LiteralPath $sigPath) { Remove-Item -LiteralPath $sigPath -Force }
$tool = Join-Path $here 'bin\UpdateTool.exe'
if (-not (Test-Path -LiteralPath $tool)) { throw 'Build tools first: tools\build-tool.ps1' }
if (-not $env:AISOFT_UPDATE_SIGNING_KEY_XML -and -not $env:AISOFT_UPDATE_KEY_FILE) {
    $localKey = Join-Path $project '.signing\update-signing-key.dpapi'
    if (Test-Path -LiteralPath $localKey) { $env:AISOFT_UPDATE_KEY_FILE = $localKey }
}
& $tool sign $manifestPath $sigPath | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& $tool verify $manifestPath $sigPath (Join-Path $project 'src\UpdatePublicKey.xml') | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host ("Published signed feed: version=$version min=$($meta.baseVersion) sha256=$sha size=$($fi.Length)")
exit 0
