#requires -Version 7.2
[CmdletBinding()]
param(
	[Parameter(Mandatory)][string]$Version,
	[string]$Root,
	[switch]$GameOnly,
	[ValidatePattern('^[0-9a-fA-F]{40}$')][string]$Commit,
	[string]$ClientVersion,
	[string]$GitReference
)

. "$PSScriptRoot/Common.ps1"
Assert-OpsVersion $Version
$Root = Get-OpsRoot $Root
$artifact = "$Root/artifacts/$Version"
$services = "$Root/releases/$Version"
if ((Test-Path -LiteralPath $artifact) -or (Test-Path -LiteralPath $services)) {
	throw "Version already exists: $Version"
}

function Invoke-OpsGit {
	$output = & git -C $repository -c core.quotePath=false @args
	if ($LASTEXITCODE) { throw 'Git command failed.' }
	return $output
}

function Invoke-OpsDotnet {
	# Identical hosts must hash equally across staging directories for hotfix safety checks.
	& dotnet @args "-p:PathMap=$([IO.Path]::GetFullPath($src))=/_"
	if ($LASTEXITCODE) { throw "dotnet $($args[0]) failed." }
}

# Project output paths point into Server/bin. Always build a separate source snapshot.
$work = "$Root/build-$([guid]::NewGuid().ToString('N'))"
$src = "$work/src"
$game = "$work/game"
$release = "$work/release"
if ($GitReference) {
	if (!$Commit -or !$GameOnly) { throw 'Git builds require a pinned game commit.' }
	$head = $Commit
	$branch = $GitReference
	$dirty = $false
	& python -B "$PSScriptRoot/Source.py" snapshot $src $branch $head
	if ($LASTEXITCODE) { throw 'Pinned snapshot or Luban generation failed.' }
} else {
	$clientPaths = @('Unity/Assets/Bundles/Config/Data', 'Unity/Assets/Scripts/Hotfix/Game/AutoGen/Tables/Generate')
	$head = Invoke-OpsGit rev-parse HEAD
	$branch = Invoke-OpsGit rev-parse --abbrev-ref HEAD
	$dirty = [bool](Invoke-OpsGit status --porcelain --untracked-files=all -- Server Admin Tools/ServerOps Config @clientPaths)
	if ($Commit -and ($Commit -ne $head -or $dirty)) {
		throw 'Pinned builds require the exact HEAD and a clean server and configuration inputs.'
	}

	$paths = @('Server') + $clientPaths
	if (!$GameOnly) { $paths += 'Admin' }
	$inputFiles = Invoke-OpsGit ls-files --cached --others --exclude-standard -- @paths
	foreach ($name in $inputFiles) {
		if ($name -notmatch '^(Unity/Assets/(Bundles/Config/Data/[^/]+\.bytes|Scripts/Hotfix/Game/AutoGen/Tables/Generate/.+\.cs)|Server/.+\.(sln|csproj|cs|bat)|Server/FuFramework.Config/Data/[^/]+\.(bytes|json)|Server/FuFramework.Launcher/Configs/app_log.config|Admin/Server/.+\.(csproj|cs)|Admin/Web/.+\.(html|css|js|svg|png|webp|woff2))$') { continue }
		if ($name -match '/(obj|bin|node_modules|running)/|/app_config\.json$') { continue }
		$file = "$repository/$name"
		if (![IO.File]::Exists($file)) { continue }
		if ([IO.File]::GetAttributes($file) -band [IO.FileAttributes]::ReparsePoint) { throw "Linked input: $name" }
		[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$src/$name"))
		[IO.File]::Copy($file, "$src/$name")
	}
	if ($Commit -and ($head -ne (Invoke-OpsGit rev-parse HEAD) -or
		(Invoke-OpsGit status --porcelain --untracked-files=all -- Server Admin Tools/ServerOps Config @clientPaths))) {
		throw 'Source changed during snapshot.'
	}
}

Push-Location -LiteralPath $src
try {
	Invoke-OpsDotnet test Server/FuFramework.Tests/FuFramework.Tests.csproj -c Release --nologo
	Invoke-OpsDotnet publish Server/FuFramework.Hotfix/FuFramework.Hotfix.csproj -c Release -o $game '-p:UseAppHost=false'
	if (!$GameOnly) {
		Invoke-OpsDotnet publish Server/FuFramework.Gateway/FuFramework.Gateway.csproj -c Release -o "$release/gateway" '-p:UseAppHost=false'
		Invoke-OpsDotnet publish Admin/Server/FuFramework.Admin.csproj -c Release -o "$release/admin" '-p:UseAppHost=false'
		foreach ($file in 'admin/FuFramework.Admin.dll','admin/wwwroot/index.html','gateway/FuFramework.Gateway.dll') {
			if (!(Test-Path -LiteralPath "$release/$file" -PathType Leaf)) { throw "Missing $file" }
		}
	}
} finally {
	Pop-Location
}
if (Test-Path -LiteralPath "$game/Configs/app_config.json") { throw 'A packaged instance config is not allowed.' }
& python -B "$PSScriptRoot/Source.py" pack $src $game
if ($LASTEXITCODE) { throw 'Game configuration metadata failed.' }
$metadata = [ordered]@{
	version = $Version
	branch = $branch
	commit = $head
	dirty = $dirty
	builtUtc = [DateTime]::UtcNow.ToString('o')
	clientVersion = $ClientVersion
	configSha256 = Get-OpsHashes "$game/Data"
}
foreach ($directory in $game, $release) {
	if ($GameOnly -and $directory -eq $release) { continue }
	$metadata.files = Get-OpsHashes $directory
	Save-OpsJson "$directory/manifest.json" $metadata
	Assert-OpsPackage $directory $Version
}
Publish-OpsVersion $Root $Version $work $GameOnly
