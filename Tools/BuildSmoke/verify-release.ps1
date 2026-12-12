<#
.SYNOPSIS
发布冒烟校验：按客户端真实链路检查 RemoteUpdateConfig → 版本指针 → 清单与哈希是否一致。

.DESCRIPTION
只做 HTTP GET，不修改远端。会计算清单 CRC32 与 .hash 比对；任何一步失败返回非 0 退出码，适合 Jenkins 发布后置步骤。

.EXAMPLE
powershell -ExecutionPolicy Bypass -File Tools/BuildSmoke/verify-release.ps1 `
  -ConfigUrl "http://127.0.0.1:8080/CDN/Android/RemoteUpdateConfig.json" -AppVersion "1.0.3"
#>
param(
    [Parameter(Mandatory = $true)] [string] $ConfigUrl,
    [Parameter(Mandatory = $true)] [string] $AppVersion,
    [string] $PackageName = "DefaultPackage",
    [int] $TimeoutSec = 20
)

$ErrorActionPreference = "Stop"

function Fail([string] $message) {
    Write-Error $message
    exit 1
}

function Get-Text([string] $url) {
    try {
        $content = (Invoke-WebRequest -Uri $url -TimeoutSec $TimeoutSec -UseBasicParsing).Content
        if ($content -is [byte[]]) { return [System.Text.Encoding]::UTF8.GetString($content).Trim() }
        return ([string] $content).Trim()
    }
    catch {
        Fail "请求失败：$url（$($_.Exception.Message)）"
    }
}

function Get-Bytes([string] $url) {
    try {
        $client = New-Object System.Net.WebClient
        try {
            return $client.DownloadData($url)
        }
        finally {
            $client.Dispose()
        }
    }
    catch {
        Fail "请求失败：$url（$($_.Exception.Message)）"
    }
}

function Assert-Exists([string] $url) {
    try {
        $response = Invoke-WebRequest -Uri $url -TimeoutSec $TimeoutSec -UseBasicParsing
        if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 300) {
            Fail "HTTP $($response.StatusCode)：$url"
        }
    }
    catch {
        Fail "资源不存在或不可访问：$url（$($_.Exception.Message)）"
    }
}

function Get-Crc32Hex([byte[]] $bytes) {
    $table = New-Object 'uint32[]' 256
    for ($i = 0; $i -lt 256; $i++) {
        [uint32] $c = [uint32] $i
        for ($j = 0; $j -lt 8; $j++) {
            if (($c -band [uint32] 1) -ne 0) {
                $c = [uint32] ([uint32] 3988292384 -bxor ($c -shr 1))
            }
            else {
                $c = [uint32] ($c -shr 1)
            }
        }
        $table[$i] = $c
    }

    [uint32] $crc = [uint32]::MaxValue
    foreach ($b in $bytes) {
        $index = [int] (($crc -bxor [uint32] $b) -band [uint32] 0xFF)
        $crc = [uint32] ($table[$index] -bxor ($crc -shr 8))
    }

    $crc = [uint32] ($crc -bxor [uint32]::MaxValue)
    return ('{0:x8}' -f $crc)
}

function Format-ResUrl([string] $template, [string] $version) {
    if ([string]::IsNullOrWhiteSpace($template)) { Fail "ResDownloadUrl 为空。" }
    return $template.Replace("{0}", "v$version")
}

Write-Host "1/5 读取更新配置：$ConfigUrl"
$configRaw = Get-Text $ConfigUrl
try {
    $config = $configRaw | ConvertFrom-Json
}
catch {
    Fail "RemoteUpdateConfig.json 不是合法 JSON：$($_.Exception.Message)"
}

$majorMinor = $AppVersion
$parts = $AppVersion.Split('.')
if ($parts.Length -ge 2) { $majorMinor = "$($parts[0]).$($parts[1])" }

$resUrl = Format-ResUrl $config.ResDownloadUrl $majorMinor
Write-Host "2/5 资源根地址：$resUrl"

$versionUrl = "${resUrl}${PackageName}.version"
$version = Get-Text $versionUrl
if ([string]::IsNullOrWhiteSpace($version)) { Fail "版本指针为空：$versionUrl" }
Write-Host "3/5 线上资源版本：$version"

$hashUrl     = "${resUrl}${PackageName}_${version}.hash"
$manifestUrl = "${resUrl}${PackageName}_${version}.bytes"
$hash = Get-Text $hashUrl
if ([string]::IsNullOrWhiteSpace($hash)) { Fail "清单哈希为空：$hashUrl" }

Write-Host "4/5 校验清单与哈希"
$manifestBytes = Get-Bytes $manifestUrl
if ($manifestBytes.Length -eq 0) { Fail "清单为空：$manifestUrl" }
$actualHash = Get-Crc32Hex $manifestBytes
if (-not [string]::Equals($actualHash, $hash.Trim().ToLowerInvariant(), [System.StringComparison]::Ordinal)) {
    Fail "清单哈希不一致：清单 CRC32=$actualHash，.hash=$hash（$manifestUrl）"
}

if (-not [string]::IsNullOrWhiteSpace($config.GrayResVersion)) {
    $grayHashUrl     = "${resUrl}${PackageName}_$($config.GrayResVersion).hash"
    $grayManifestUrl = "${resUrl}${PackageName}_$($config.GrayResVersion).bytes"
    $grayHash        = Get-Text $grayHashUrl
    $grayBytes       = Get-Bytes $grayManifestUrl
    $grayActualHash  = Get-Crc32Hex $grayBytes
    if (-not [string]::Equals($grayActualHash, $grayHash.Trim().ToLowerInvariant(), [System.StringComparison]::Ordinal)) {
        Fail "灰度清单哈希不一致：清单 CRC32=$grayActualHash，.hash=$grayHash（$grayManifestUrl）"
    }
    Write-Host "灰度清单校验通过：$($config.GrayResVersion)"
}

if (-not [string]::IsNullOrWhiteSpace($config.ResDownloadBackupUrl) -and $config.ResDownloadBackupUrl -ne $config.ResDownloadUrl) {
    $backupUrl = Format-ResUrl $config.ResDownloadBackupUrl $majorMinor
    Write-Host "5/5 校验备用地址：$backupUrl"
    Assert-Exists "${backupUrl}${PackageName}.version"
}
else {
    Write-Host "5/5 备用地址未单独配置（与主地址相同或为空），跳过"
}

Write-Host "发布冒烟通过：版本 $version，清单哈希 $hash"
exit 0
