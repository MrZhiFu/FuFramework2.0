#requires -Version 7.2
[CmdletBinding()]
param(
	[string]$Version,
	[string]$Root,
	[ValidateRange(1024,65535)][int]$MongoPort = 27017,
	[ValidateRange(1024,65535)][int]$AdminPort = 28200,
	[ValidateRange(1024,65535)][int]$HttpPort = 28100,
	[ValidateRange(1024,65535)][int]$TcpPort = 29150,
	[ValidateRange(1024,65283)][int]$PortBase = 31000
)

. "$PSScriptRoot/Common.ps1"
$Root = Get-OpsRoot $Root
$config = "$Root/config"
$adminConfig = "$config/admin.json"
$gatewayConfig = "$config/gateway.json"
$adminUrl = "http://127.0.0.1:$AdminPort"
$state = "$Root/state"

function New-OpsPrivateDirectory([string]$Path) {
	$directory = [IO.Directory]::CreateDirectory($Path)
	if ($IsWindows) {
		$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User
		$acl = [Security.AccessControl.DirectorySecurity]::new()
		$acl.SetAccessRuleProtection($true, $false)
		$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($sid, 'FullControl', 'ContainerInherit, ObjectInherit', 'None', 'Allow'))
		[IO.FileSystemAclExtensions]::SetAccessControl($directory, $acl)
	} else {
		& chmod 700 -- $Path
		if ($LASTEXITCODE) { throw 'Failed to restrict access to private data.' }
	}
}

function New-OpsConfiguration {
	if (Test-Path -LiteralPath $state) { throw 'State already exists. Restore its original config before starting.' }
	$temp = "$Root/config-$([guid]::NewGuid().ToString('N'))"
	New-OpsPrivateDirectory $temp
	Save-OpsJson "$temp/gateway.json" @{
		httpUrl = "http://127.0.0.1:$HttpPort"
		socketUrl = "tcp://127.0.0.1:$TcpPort"
		wsUrl = "ws://127.0.0.1:$HttpPort/ws"
		zones = @()
	}
	Save-OpsJson "$temp/admin.json" @{
		accounts = @(@{
			name = 'admin'
			role = 'admin'
		})
		gatewayConfig = $gatewayConfig
		artifacts = "$Root/artifacts"
		mongoUrl = "mongodb://127.0.0.1:$MongoPort"
		portBase = $PortBase
	}
	[IO.Directory]::Move($temp, $config)
}

function Start-OpsService([string]$Service, [string]$Address, [hashtable]$Settings) {
	$start = [Diagnostics.ProcessStartInfo]::new('dotnet')
	$start.WorkingDirectory = "$run/$($Service.ToLowerInvariant())"
	$start.ArgumentList.Add("FuFramework.$Service.dll")
	$start.UseShellExecute = $false
	$start.CreateNoWindow = $true
	$start.RedirectStandardInput = $true
	$start.Environment.Clear()
	foreach ($name in 'PATH','SystemRoot','HOME','USERPROFILE','TEMP','TMP','TMPDIR','LOCALAPPDATA','DOTNET_ROOT','PATHEXT','ProgramFiles','ProgramFiles(x86)',
	                   'ProgramData','SystemDrive','ComSpec','OS','PROCESSOR_ARCHITECTURE','USERNAME','HOMEDRIVE','HOMEPATH') {
		$value = [Environment]::GetEnvironmentVariable($name)
		if ($value) { $start.Environment[$name] = $value }
	}
	$start.Environment['ASPNETCORE_URLS'] = $Address
	$start.Environment['Logging__LogLevel__Default'] = 'Warning'
	foreach ($entry in $Settings.GetEnumerator()) { $start.Environment[$entry.Key] = $entry.Value }
	return [Diagnostics.Process]::Start($start)
}

function Wait-OpsService($Child, [string]$Address, [int]$Seconds) {
	$deadline = [DateTime]::UtcNow.AddSeconds($Seconds)
	while ([DateTime]::UtcNow -lt $deadline) {
		if ([IO.File]::Exists($signal)) { return }
		if ($Child.HasExited) { throw "Service exited while starting $Address" }
		try {
			$response = Invoke-WebRequest "$Address/health" -NoProxy -TimeoutSec 2 -MaximumRedirection 0
			if ($response.StatusCode -eq 200 -and !$Child.HasExited) { return }
		} catch [Net.Http.HttpRequestException], [OperationCanceledException] { }
		Start-Sleep -Milliseconds 250
	}
	throw "Service did not become ready at $Address"
}

function Stop-OpsService($Child, [string]$Name) {
	if (!$Child) { return }
	try {
		$early = $Child.HasExited
		if (!$early) {
			try { $Child.StandardInput.Close() }
			catch [IO.IOException] { $early = $true }
		}
		# Closing stdin requests graceful shutdown. Admin may still be saving players.
		$Child.WaitForExit()
		if ($early -or $Child.ExitCode -ne 0) {
			return "$Name exited unexpectedly (code $($Child.ExitCode))."
		}
	} catch {
		return "Could not confirm $Name shutdown."
	} finally {
		$Child.Dispose()
	}
}

function Set-OpsStatus([string]$Status, [string]$Message) {
	$temp = "$Root/ops-$session.tmp"
	Save-OpsJson $temp @{session = $session; status = $Status; message = $Message}
	[IO.File]::Move($temp, "$Root/ops.status.json", $true)
}

[void][IO.Directory]::CreateDirectory($Root)
$lock = [IO.File]::Open("$Root/ops.lock", 'OpenOrCreate', 'ReadWrite', 'None')
$session = [guid]::NewGuid().ToString('N')
$signal = "$Root/stop-$session.request"
$run = "$Root/run-$session"
$gateway = $admin = $null
$failed = $false
try {
	Set-OpsStatus running
	if (Test-Path -LiteralPath $config) {
		try {
			$settings = Get-Content -LiteralPath $adminConfig -Raw | ConvertFrom-Json
			$directory = Get-Content -LiteralPath $gatewayConfig -Raw | ConvertFrom-Json
			$saved = @{
				MongoPort = ([uri]$settings.mongoUrl).Port
				HttpPort = ([uri]$directory.httpUrl).Port
				TcpPort = ([uri]$directory.socketUrl).Port
				PortBase = $settings.portBase
			}
		} catch { throw "Invalid configuration in $config. Existing files were not replaced." }
		if (([uri]$settings.mongoUrl).Host -ne '127.0.0.1' -or $settings.gatewayConfig -ne $gatewayConfig -or
			$settings.artifacts -ne "$Root/artifacts") { throw 'Use the original local Root and loopback MongoDB.' }
		if ($settings.PSObject.Properties['production'] -and $settings.production) {
			throw 'Production Admin requires a separate HTTPS host. The development launcher is disabled.'
		}
		foreach ($name in $saved.Keys) {
			if ($PSBoundParameters.ContainsKey($name) -and $PSBoundParameters[$name] -ne $saved[$name]) {
				throw "Existing $name differs. Use the original settings or a new Root."
			}
			Set-Variable -Name $name -Value $saved[$name]
		}
	}
	$ports = @($MongoPort, $AdminPort, $HttpPort, $TcpPort)
	if (@($ports | Sort-Object -Unique).Count -ne $ports.Count) { throw 'Duplicate port.' }
	foreach ($port in $ports) {
		if ($port -ge $PortBase -and $port -lt $PortBase + 252) { throw "Port $port overlaps the Game range." }
		if ($port -eq $MongoPort) { continue }
		$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $port)
		try { $listener.Start() }
		catch { throw "Port $port is busy." }
		finally { $listener.Stop() }
	}
	$mongo = [Net.Sockets.TcpClient]::new()
	try { $mongo.Connect('127.0.0.1', $MongoPort) }
	catch { throw "Start a local development MongoDB on 127.0.0.1:$MongoPort first." }
	finally { $mongo.Dispose() }
	if (!$Version) {
		$Version = 'local-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
		& "$PSScriptRoot/Build.ps1" -Root $Root -Version $Version
	}
	Assert-OpsVersion $Version
	Copy-Item -LiteralPath "$Root/releases/$Version" -Destination $run -Recurse
	Assert-OpsPackage $run $Version
	Assert-OpsPackage "$Root/artifacts/$Version" $Version
	if (!(Test-Path -LiteralPath $config)) { New-OpsConfiguration }
	if (!(Test-Path -LiteralPath $state)) { New-OpsPrivateDirectory $state }
	if ([IO.File]::Exists($signal)) { return }
	$gatewayUrl = "http://127.0.0.1:$HttpPort"
	$gateway = Start-OpsService Gateway $gatewayUrl @{
		FU_GATEWAY_SUPERVISED = '1'
		FU_CLIENT_ROOT = "$state/client"
		FU_GATEWAY_CONFIG = $gatewayConfig
		FU_GATEWAY_TCP = "127.0.0.1:$TcpPort"
	}
	Wait-OpsService $gateway $gatewayUrl 30
	if ([IO.File]::Exists($signal)) { return }
	$admin = Start-OpsService Admin $adminUrl @{
		FU_ADMIN_SUPERVISED = '1'
		FU_ADMIN_LOCAL = '1'
		FU_OPS_TOOLS = $PSScriptRoot
		FU_OPS_PWSH = (Get-Process -Id $PID).Path
		FU_SOURCE_REPO = $(if ($env:FU_SOURCE_REPO) { $env:FU_SOURCE_REPO } else { $repository })
		GIT_TERMINAL_PROMPT = '0'
		PYTHONIOENCODING = 'utf-8'
		APPDATA = [string]$env:APPDATA
		FU_ADMIN_CONFIG = $adminConfig
		FU_ADMIN_ROOT = $state
	}
	# Admin may recover all 63 instances serially before it binds HTTP.
	Wait-OpsService $admin $adminUrl 1500
	if ([IO.File]::Exists($signal)) { return }
	$marker = "$state/launcher.json"
	Save-OpsJson "$marker.$session" @{port = $AdminPort; pid = $admin.Id; session = $session}
	[IO.File]::Move("$marker.$session", $marker, $true)
	Write-Host "Ready: $Version | Admin: $adminUrl | Gateway: $gatewayUrl/directory"
	Write-Host "Use OpenAdmin.ps1 -Root $Root to sign in locally. Use Stop.ps1 to shut down."
	# Interactive first launch only. Supervisors and redirected sessions must not open a browser.
	if ($IsWindows -and [Environment]::UserInteractive -and ![Console]::IsOutputRedirected) {
		try {
			$options = Invoke-RestMethod "$adminUrl/api/auth/options" -NoProxy -TimeoutSec 3 -MaximumRedirection 0
			if ($options.PSObject.Properties['needsSetup'] -and $options.needsSetup) {
				& "$PSScriptRoot/OpenAdmin.ps1" -Root $Root
			}
		} catch {
			Write-Warning 'Automatic setup unavailable. Use OpenAdmin.ps1 from your desktop session.'
		}
	}
	while (![IO.File]::Exists($signal)) {
		if ($gateway.HasExited -or $admin.HasExited) { throw 'A supervised service exited unexpectedly.' }
		Start-Sleep -Milliseconds 250
	}
} catch {
	$failed = $true
	throw
} finally {
	try {
		$errors = @(
			Stop-OpsService $gateway Gateway
			Stop-OpsService $admin Admin
		)
		if ($errors.Count) {
			$message = "$($errors -join ' ') Check game saves before restarting or stopping MongoDB."
			Set-OpsStatus failed $message
			throw $message
		}
		if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($run)) -eq $Root -and
			[IO.Path]::GetFileName($run) -cmatch '^run-[a-f0-9]{32}$' -and [IO.Directory]::Exists($run)) {
			Remove-Item -LiteralPath $run -Recurse -Force
		}
		if ($failed) { Set-OpsStatus failed 'Supervisor failed. Check its console and game saves.' }
		elseif ([IO.File]::Exists($signal)) {
			[IO.File]::Delete($signal)
			Set-OpsStatus stopped
		} else { Set-OpsStatus interrupted 'Supervisor interrupted without a stop request.' }
	} finally {
		$lock.Dispose()
	}
}
