#requires -Version 5.1
[CmdletBinding()]
param([string]$Root, [switch]$Install, [switch]$ShowErrors)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repository = [IO.Path]::GetFullPath("$PSScriptRoot/../..")
try {
	if ([Environment]::OSVersion.Platform -ne 'Win32NT') { throw 'The desktop launcher requires Windows and Microsoft Edge.' }
	$binding = "$repository/Unity/.unity/admin-launcher.json"
	if (!$Root -and (Test-Path -LiteralPath $binding)) {
		$Root = (Get-Content -LiteralPath $binding -Raw -Encoding UTF8 | ConvertFrom-Json).root
	}
	if (!$Root) { $Root = "$repository/Unity/.unity/FuServerOps" }
	$Root = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Root)
	$state = "$Root/state"
	$status = Get-Content -LiteralPath "$Root/ops.status.json" -Raw -Encoding UTF8 | ConvertFrom-Json
	if ($status.status -ne 'running') { throw 'Start the local development services first.' }
	$launcher = Get-Content -LiteralPath "$state/launcher.json" -Raw -Encoding UTF8 | ConvertFrom-Json
	$port = [int]$launcher.port
	if ($launcher.session -cne $status.session -or $port -lt 1024 -or $port -gt 65535) {
		throw 'Local services are not ready. Please retry after startup.'
	}
	$process = Get-Process -Id $launcher.pid
	if ($process.ProcessName -ne 'dotnet') { throw 'The local service has stopped.' }
	$edge = "${env:ProgramFiles(x86)}/Microsoft/Edge/Application/msedge.exe"
	if (![IO.File]::Exists($edge)) { $edge = "$env:ProgramFiles/Microsoft/Edge/Application/msedge.exe" }
	if (![IO.File]::Exists($edge)) { throw 'Microsoft Edge is required.' }

	if ($Install) {
		$path = Join-Path ([Environment]::GetFolderPath('Desktop')) ([regex]::Unescape('FuFramework \u7ba1\u7406\u540e\u53f0.lnk'))
		$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
		$shortcut.TargetPath = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
		$shortcut.Arguments = "-NoProfile -WindowStyle Hidden -File `"$PSCommandPath`" -ShowErrors"
		$shortcut.WorkingDirectory = $repository
		$shortcut.IconLocation = "$edge,0"
		$shortcut.Save()
		[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($binding))
		[IO.File]::WriteAllText($binding, (ConvertTo-Json @{root = $Root}))
		return
	}

	# Only the owner of the private state directory can issue a login.
	foreach ($file in Get-ChildItem -LiteralPath $state -Filter 'launch-*' -File) {
		if ($file.Name -cmatch '^launch-[A-F0-9]{64}$' -and $file.LastWriteTimeUtc -lt [DateTime]::UtcNow.AddMinutes(-1)) {
			Remove-Item -LiteralPath $file.FullName
		}
	}
	$bytes = New-Object byte[] 32
	$random = [Security.Cryptography.RandomNumberGenerator]::Create()
	$hash = [Security.Cryptography.SHA256]::Create()
	try {
		$random.GetBytes($bytes)
		$ticket = [BitConverter]::ToString($bytes).Replace('-', '')
		$digest = [BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes($ticket))).Replace('-', '')
	} finally {
		$random.Dispose()
		$hash.Dispose()
	}
	[IO.File]::Open("$state/launch-$digest", 'CreateNew').Dispose()
	# The page immediately removes the fragment before consuming the one-time ticket.
	Start-Process -FilePath $edge -WindowStyle Normal -ArgumentList "--app=http://127.0.0.1:$port/#launch=$ticket"
} catch {
	if (!$ShowErrors) { throw }
	Add-Type -AssemblyName System.Windows.Forms
	$message = [regex]::Unescape('\u8bf7\u5148\u542f\u52a8\u7814\u53d1\u670d\u52a1\u3002\n')
	[void][Windows.Forms.MessageBox]::Show($message + $_.Exception.Message, 'FuFramework')
	exit 1
}
