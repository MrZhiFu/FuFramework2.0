[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ResourceDir,

    [string]$Platform = 'Android',

    [string]$AppVersion = '',

    [string]$CdnRoot = '',

    # Automation switch: generate RemoteUpdateConfig.json with ShowUpdateTips=false
    # so the first launch does not wait for a manual "update" tap.
    [switch]$NoUpdateTips
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if ([string]::IsNullOrEmpty($CdnRoot)) {
    $CdnRoot = Join-Path $PSScriptRoot 'CDN'
}

if (-not (Test-Path -LiteralPath $ResourceDir)) {
    throw "ResourceDir not found: $ResourceDir"
}

if ([string]::IsNullOrEmpty($AppVersion)) {
    $projectSettings = Join-Path $repoRoot 'Unity/ProjectSettings/ProjectSettings.asset'
    $match = Select-String -Path $projectSettings -Pattern '^\s*bundleVersion:\s*(\S+)\s*$' | Select-Object -First 1
    if ($null -eq $match) { throw "Cannot read bundleVersion from $projectSettings" }
    $AppVersion = $match.Matches[0].Groups[1].Value
}

$parts = $AppVersion.Split('.')
if ($parts.Length -lt 2) { throw "AppVersion must have at least major.minor: $AppVersion" }
$majorMinor = "$($parts[0]).$($parts[1])"

$targetDir = Join-Path $CdnRoot (Join-Path $Platform "v$majorMinor")
if (Test-Path -LiteralPath $targetDir) {
    Remove-Item -LiteralPath $targetDir -Recurse -Force
}
New-Item -ItemType Directory -Path $targetDir -Force | Out-Null

$files = Get-ChildItem -LiteralPath $ResourceDir -File
if ($files.Count -eq 0) { throw "ResourceDir has no files: $ResourceDir" }
foreach ($file in $files) {
    Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $targetDir $file.Name) -Force
}

$configDir = Join-Path $CdnRoot $Platform
New-Item -ItemType Directory -Path $configDir -Force | Out-Null
$config = @'
{
  "ForceUpdate": false,
  "ShowUpdateTips": true,
  "UpdateAnnouncement": "A new version is available.",
  "AppDownloadUrl": "http://127.0.0.1:8080",
  "ResDownloadUrl": "http://127.0.0.1:8080/CDN/Android/{0}/",
  "ResDownloadBackupUrl": "http://127.0.0.1:8080/CDN/Android/{0}/"
}
'@
$config = $config.Replace('/Android/', "/$Platform/")
$showUpdateTips = if ($NoUpdateTips) { 'false' } else { 'true' }
$config = $config.Replace('"ShowUpdateTips": true', ('"ShowUpdateTips": ' + $showUpdateTips))
$configPath = Join-Path $configDir 'RemoteUpdateConfig.json'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($configPath, $config, $utf8NoBom)

Write-Host "Staged $($files.Count) files to $targetDir"
Write-Host "Wrote $configPath"
