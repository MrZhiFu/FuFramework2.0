#requires -Version 7.2
param([string]$Root)

. "$PSScriptRoot/Common.ps1"
$Root = Get-OpsRoot $Root
$path = "$Root/ops.lock"
if (![IO.File]::Exists($path)) { throw 'Unknown Root.' }

function Read-OpsStatus {
	$state = "$Root/ops.status.json"
	if (![IO.File]::Exists($state)) { return }
	# The supervisor replaces its status atomically, including under Windows.
	$file = [IO.File]::Open($state, 'Open', 'Read', [IO.FileShare]::Read -bor [IO.FileShare]::Delete)
	try {
		$reader = [IO.StreamReader]::new($file)
		try { return $reader.ReadToEnd() | ConvertFrom-Json }
		finally { $reader.Dispose() }
	} finally { $file.Dispose() }
}

$session = $null
while ($true) {
	try {
		$lock = [IO.File]::Open($path, 'Open', 'ReadWrite', 'None')
		try { $result = Read-OpsStatus }
		finally { $lock.Dispose() }
		break
	} catch [IO.IOException] {
		$current = Read-OpsStatus
		if ($current -and $current.status -eq 'running') {
			if ($session -and $session -ne $current.session) { throw 'Supervisor replaced. Previous shutdown unconfirmed.' }
			if (!$session) {
				$session = $current.session
				if ($session -cnotmatch '^[a-f0-9]{32}$') { throw 'Invalid supervisor session.' }
				$signal = "$Root/stop-$session.request"
				[IO.File]::Open($signal, 'OpenOrCreate', 'Write', 'ReadWrite').Dispose()
				Write-Host 'Waiting for the supervisor and game saves...'
			}
		}
		Start-Sleep -Milliseconds 250
	}
}
if (!$result -or $result.status -eq 'running') { throw 'Supervisor exited without a result. Check game saves.' }
if ($session -and $session -ne $result.session) { throw 'Supervisor replaced. Previous shutdown unconfirmed.' }
if (!$session) { throw "Supervisor is not running. Last status: $($result.status). $($result.message)" }
if ($result.status -ne 'stopped') { throw "Shutdown failed. $($result.message)" }
Write-Host 'Supervisor stopped.'
