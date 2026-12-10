#Requires -Version 7
<#
.SYNOPSIS
Writes the winget manifests (microsoft/winget-pkgs) for one GitHub release.

.DESCRIPTION
Fills winget/templates with the release's tag, date and the SHA-256 of
YouTubeDownloader-win-x64.exe and -win-arm64.exe, and writes them to
<OutputDirectory>/manifests/b/bauerpawel/YouTubeDownloader/<PackageVersion>,
the layout of winget-pkgs. Prints that folder.

PackageVersion is <Major>.<Minor>.<run number> from the tag v<Version>-<run>
(v2.0.091026-49 -> 2.0.49): <Version> itself (2.0.ddMMyy) does not grow over
time, and winget picks the highest version for `winget upgrade`.

Sends GITHUB_TOKEN to api.github.com when set (CI); works anonymously too.

.EXAMPLE
pwsh winget/New-WingetManifests.ps1 -Tag v2.0.091026-49
#>
param(
    # Release tag, e.g. v2.0.091026-49. Default: the latest release.
    [string]$Tag,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'out')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = 'bauerpawel/YouTube-Downloader'
$packageId = 'bauerpawel.YouTubeDownloader'
$headers = @{ 'User-Agent' = 'YouTubeDownloader-winget'; 'Accept' = 'application/vnd.github+json' }
if ($env:GITHUB_TOKEN) { $headers['Authorization'] = "Bearer $env:GITHUB_TOKEN" }

$releaseUrl = if ($Tag) { "https://api.github.com/repos/$repo/releases/tags/$Tag" }
              else { "https://api.github.com/repos/$repo/releases/latest" }
$release = Invoke-RestMethod -Uri $releaseUrl -Headers $headers

if ($release.tag_name -notmatch '^v(\d+)\.(\d+)\.\d+-(\d+)$') {
    throw "Unexpected release tag '$($release.tag_name)', expected v<Major>.<Minor>.<ddMMyy>-<run number>."
}
$packageVersion = "$($Matches[1]).$($Matches[2]).$($Matches[3])"

function Get-AssetSha256([string]$name) {
    $asset = @($release.assets | Where-Object { $_.name -eq $name })
    if ($asset.Count -ne 1) {
        throw "Release $($release.tag_name) has no asset $name (still being published?)."
    }

    # GitHub computes the digest on upload; older assets have none.
    $digest = $asset[0].PSObject.Properties['digest']
    if ($digest -and $digest.Value -match '^sha256:([0-9a-fA-F]{64})$') {
        return $Matches[1].ToUpperInvariant()
    }

    $file = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
    try {
        Invoke-WebRequest -Uri $asset[0].browser_download_url -OutFile $file -Headers @{ 'User-Agent' = $headers['User-Agent'] }
        return (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash.ToUpperInvariant()
    }
    finally {
        Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue
    }
}

$values = [ordered]@{
    '{{PackageVersion}}'        = $packageVersion
    '{{ReleaseTag}}'            = $release.tag_name
    '{{ReleaseDate}}'           = ([DateTimeOffset]$release.published_at).UtcDateTime.ToString('yyyy-MM-dd')
    '{{InstallerSha256_x64}}'   = Get-AssetSha256 'YouTubeDownloader-win-x64.exe'
    '{{InstallerSha256_arm64}}' = Get-AssetSha256 'YouTubeDownloader-win-arm64.exe'
}

$destination = Join-Path $OutputDirectory "manifests/b/bauerpawel/YouTubeDownloader/$packageVersion"
New-Item -ItemType Directory -Force -Path $destination | Out-Null

$utf8NoBom = [Text.UTF8Encoding]::new($false)
foreach ($template in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'templates') -Filter "$packageId*.yaml") {
    $content = [IO.File]::ReadAllText($template.FullName, $utf8NoBom)
    foreach ($key in $values.Keys) {
        $content = $content.Replace($key, $values[$key])
    }
    if ($content -match '\{\{\w+\}\}') {
        throw "Unfilled placeholder $($Matches[0]) in $($template.Name)."
    }
    [IO.File]::WriteAllText((Join-Path $destination $template.Name), $content.ReplaceLineEndings("`n"), $utf8NoBom)
}

Write-Output (Resolve-Path -LiteralPath $destination).Path
