# Generate test channel SDK: huawei-test.aar (unique permission com.fustudio.channel.HUAWEI_SDK_TEST) + huawei-test.zip (contains the aar)
# Usage (from repo root): powershell -ExecutionPolicy Bypass -File Tools/ChannelSdk/TestSdk/Generate-TestSdk.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$aarPath   = Join-Path $scriptDir 'huawei-test.aar'
$zipPath   = Join-Path $scriptDir 'huawei-test.zip'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

$manifest = @'
<?xml version="1.0" encoding="utf-8"?>
<manifest xmlns:android="http://schemas.android.com/apk/res/android"
    package="com.fustudio.channel.testsdk">
    <uses-permission android:name="com.fustudio.channel.HUAWEI_SDK_TEST" />
</manifest>
'@

# 1) Assemble AAR directory: AndroidManifest.xml + empty classes.jar (some Unity versions require classes.jar)
$tempAarDir = Join-Path ([System.IO.Path]::GetTempPath()) ('fu-sdk-aar-' + [guid]::NewGuid().ToString('N'))
$tempJarDir = Join-Path ([System.IO.Path]::GetTempPath()) ('fu-sdk-jar-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempAarDir | Out-Null
New-Item -ItemType Directory -Path (Join-Path $tempJarDir 'META-INF') | Out-Null
try {
    [System.IO.File]::WriteAllText((Join-Path $tempAarDir 'AndroidManifest.xml'), $manifest, $utf8NoBom)
    [System.IO.File]::WriteAllText((Join-Path $tempJarDir 'META-INF\MANIFEST.MF'), "Manifest-Version: 1.0`r`n", $utf8NoBom)
    [System.IO.Compression.ZipFile]::CreateFromDirectory($tempJarDir, (Join-Path $tempAarDir 'classes.jar'))
    if (Test-Path $aarPath) { Remove-Item $aarPath -Force }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($tempAarDir, $aarPath)
}
finally {
    Remove-Item $tempAarDir -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $tempJarDir -Recurse -Force -ErrorAction SilentlyContinue
}

# 2) Build outer zip: zip root -> aar (entry name must be huawei-test.aar)
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $aarPath, 'huawei-test.aar') | Out-Null
}
finally {
    $zip.Dispose()
}

Write-Host "Generated: $aarPath"
Write-Host "Generated: $zipPath"
