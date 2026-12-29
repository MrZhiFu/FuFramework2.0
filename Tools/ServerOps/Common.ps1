#requires -Version 7.2
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath("$PSScriptRoot/../..")

function Get-OpsRoot([string]$Path) {
	if (!$Path) { $Path = "$repository/Unity/.unity/FuServerOps" }
	$resolved = [IO.Path]::TrimEndingDirectorySeparator($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path))
	$local = [IO.Path]::GetRelativePath($repository, $resolved).Replace('\','/')
	if ($local -cnotmatch '^(\.\./|Unity/\.unity/|[A-Za-z]:/)') {
		throw 'Use a dedicated directory under Unity/.unity/ or outside the repository.'
	}
	if ([IO.Path]::GetPathRoot($resolved) -eq $resolved) { throw 'A volume root cannot be used.' }
	return $resolved
}

function Assert-OpsVersion([string]$Version) {
	if ($Version -cnotmatch '\A[A-Za-z0-9][A-Za-z0-9_.-]{0,63}\z' -or $Version.Contains('..') -or $Version.EndsWith('.') -or
		$Version -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)') {
		throw 'Use a safe version name of up to 64 letters, numbers, dots, dashes or underscores.'
	}
}

function Save-OpsJson([string]$Path, $Data) {
	$json = ConvertTo-Json -InputObject $Data -Depth 8
	$stream = [IO.File]::Open($Path, [IO.FileMode]::CreateNew)
	try {
		$stream.Write([Text.Encoding]::UTF8.GetBytes($json))
	} finally {
		$stream.Dispose()
	}
}

function Get-OpsHashes([string]$Directory) {
	$files = [ordered]@{}
	if ([IO.File]::GetAttributes($Directory) -band [IO.FileAttributes]::ReparsePoint) { throw "Linked package: $Directory" }
	foreach ($item in Get-ChildItem -Force -Recurse -LiteralPath $Directory | Sort-Object FullName) {
		if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked entry: $($item.Name)" }
		if ($item.PSIsContainer) { continue }
		$path = $item.FullName
		$name = [IO.Path]::GetRelativePath($Directory, $path).Replace('\','/')
		if ($name -ceq 'manifest.json') { continue }
		$files[$name] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
	}
	return $files
}

function Assert-OpsPackage([string]$Directory, [string]$Version, [string]$Commit) {
	$actual = Get-OpsHashes $Directory
	$manifest = Get-Content -Raw -LiteralPath "$Directory/manifest.json" | ConvertFrom-Json -AsHashtable
	if ($manifest.version -cne $Version) { throw "Version mismatch in $Directory" }
	if ($Commit -and ($manifest.dirty -ne $false -or $manifest.commit -ne $Commit)) {
		throw "Package did not come from the requested clean commit: $Directory"
	}
	if ($actual.Count -ne $manifest.files.Count) { throw "File count mismatch in $Directory" }
	foreach ($path in $actual.Keys) {
		if ($actual[$path] -cne $manifest.files[$path]) { throw "Hash mismatch: $Directory/$path" }
	}
}

function Publish-OpsVersion([string]$Root, [string]$Version, [string]$Work, [bool]$GameOnly) {
	$lock = [IO.File]::Open("$Root/publish.lock", 'OpenOrCreate', 'ReadWrite', 'None')
	try {
		$artifact = "$Root/artifacts/$Version"
		$services = "$Root/releases/$Version"
		if ((Test-Path -LiteralPath $artifact) -or (Test-Path -LiteralPath $services)) {
			throw "Version already exists: $Version"
		}
		[void][IO.Directory]::CreateDirectory("$Root/artifacts")
		if (!$GameOnly) {
			[void][IO.Directory]::CreateDirectory("$Root/releases")
			[IO.Directory]::Move("$Work/release", $services)
		}
		# The Admin catalog must see only a complete Game version.
		try { [IO.Directory]::Move("$Work/game", $artifact) }
		catch {
			if (!$GameOnly) { [IO.Directory]::Move($services, "$Work/release") }
			throw
		}
	} finally {
		$lock.Dispose()
	}
	if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($Work)) -eq $Root -and
		[IO.Path]::GetFileName($Work) -cmatch '^(build|import)-[a-f0-9]{32}$') {
		Remove-Item -LiteralPath $Work -Recurse -Force
	}
	Write-Host "Game artifact: $artifact"
	if (!$GameOnly) { Write-Host "Admin and Gateway: $services" }
}
