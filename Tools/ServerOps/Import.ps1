#requires -Version 7.2
[CmdletBinding()]
param(
	[Parameter(Mandatory)][string]$SourceRoot,
	[Parameter(Mandatory)][string]$Version,
	[Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$Commit,
	[string]$Root,
	[switch]$GameOnly
)

. "$PSScriptRoot/Common.ps1"
Assert-OpsVersion $Version
$Root = Get-OpsRoot $Root
$SourceRoot = (Resolve-Path -LiteralPath $SourceRoot).ProviderPath
$work = "$Root/import-$([guid]::NewGuid().ToString('N'))"
[void][IO.Directory]::CreateDirectory($work)
$packages = @{artifacts = 'game'}
if (!$GameOnly) { $packages.releases = 'release' }
foreach ($folder in $packages.Keys) {
	$source = "$SourceRoot/$folder/$Version"
	$destination = "$work/$($packages[$folder])"
	Assert-OpsPackage $source $Version $Commit
	Copy-Item -LiteralPath $source -Destination $destination -Recurse -Force
	Assert-OpsPackage $destination $Version $Commit
}
Publish-OpsVersion $Root $Version $work $GameOnly
