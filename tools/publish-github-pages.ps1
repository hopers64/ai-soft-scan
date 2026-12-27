#requires -Version 5.1
<#
    Builds the static GitHub Pages update site for one already-created GitHub Release.
    The installer stays in GitHub Releases (asset URL is absolute); Pages hosts only the
    signed channel manifest and a small status page. Requires AISOFT_UPDATE_SIGNING_KEY_XML
    in CI or the local DPAPI key for a dry run.
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$InstallerPath,
    [Parameter(Mandatory = $true)][string]$ReleaseAssetUrl,
    [Parameter(Mandatory = $true)][string]$SiteDir,
    [string]$BaseVersion = '1.1.0',
    [string]$Mandatory = 'false',
    [string]$Channel = 'stable'
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Split-Path -Parent $here
$utf8 = New-Object System.Text.UTF8Encoding($false)
$ver = [System.IO.File]::ReadAllText((Join-Path $project 'version.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
if ([string]$ver.version -ne $Version) { throw "version.json is $($ver.version), requested $Version" }
if ($ReleaseAssetUrl -notmatch '^https://') { throw 'ReleaseAssetUrl must be https://' }
if ($Channel -notmatch '^[a-z0-9-]+$') { throw 'Invalid channel name' }
if (-not (Test-Path -LiteralPath $InstallerPath)) { throw "Installer not found: $InstallerPath" }
$installer = Get-Item -LiteralPath $InstallerPath
$sha = (Get-FileHash -LiteralPath $InstallerPath -Algorithm SHA256).Hash.ToLowerInvariant()
$isMandatory = $Mandatory -match '^(?i:true|1|yes)$'
$manifest = [ordered]@{
    schemaVersion = 1
    channel = $Channel
    version = $Version
    publishedAt = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    mandatory = $isMandatory
    minSupportedVersion = $BaseVersion
    installer = [ordered]@{
        url = $ReleaseAssetUrl
        sha256 = $sha
        size = [long]$installer.Length
    }
    releaseNotes = @($ver.notes | ForEach-Object { [string]$_ })
}
$site = [System.IO.Path]::GetFullPath($SiteDir)
if (Test-Path -LiteralPath $site) { Remove-Item -LiteralPath $site -Recurse -Force }
$channelDir = Join-Path $site $Channel
New-Item -ItemType Directory -Force -Path $channelDir | Out-Null
$manifestPath = Join-Path $channelDir 'channel.json'
$sigPath = Join-Path $channelDir 'channel.json.sig'
# Sign exactly the LF bytes that git stores and GitHub Pages serves.
# Without this, a CRLF working copy on Windows can be normalized to LF in the git blob and break the signature.
$manifestJson = ($manifest | ConvertTo-Json -Depth 8) -replace "`r`n", "`n"
[System.IO.File]::WriteAllText($manifestPath, $manifestJson, $utf8)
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
$notesHtml = ($ver.notes | ForEach-Object { '<li>' + [System.Net.WebUtility]::HtmlEncode([string]$_) + '</li>' }) -join ''
$templatePath = Join-Path $here 'github-pages-template.html'
if (-not (Test-Path -LiteralPath $templatePath)) { throw "Missing Pages template: $templatePath" }
$html = [System.IO.File]::ReadAllText($templatePath, [System.Text.Encoding]::UTF8)
$html = $html.Replace('{{VERSION}}', [System.Net.WebUtility]::HtmlEncode($Version))
$html = $html.Replace('{{CHANNEL}}', [System.Net.WebUtility]::HtmlEncode($Channel))
$html = $html.Replace('{{NOTES}}', $notesHtml)
$html = $html.Replace('{{ASSET_URL}}', [System.Net.WebUtility]::HtmlEncode($ReleaseAssetUrl))
$html = $html.Replace('{{SHA}}', $sha)
[System.IO.File]::WriteAllText((Join-Path $site 'index.html'), $html, $utf8)
Write-Host ("GitHub Pages site ready: " + $site + " version=" + $Version + " sha256=" + $sha + " size=" + $installer.Length)
exit 0
