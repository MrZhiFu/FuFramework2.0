@echo off
setlocal
if not defined DataBaseUrl (
	echo DataBaseUrl is required. 1>&2
	exit /b 1
)
if not defined DataBaseName (
	echo DataBaseName is required. 1>&2
	exit /b 1
)
set "appDir=%~dp0"
if exist "%~dp0FuFramework.Launcher.csproj" set "appDir=%~dp0..\bin\app_debug"
if not exist "%appDir%\FuFramework.Launcher.dll" (
	echo Build Server.sln in Debug or publish FuFramework.Hotfix first. 1>&2
	exit /b 1
)
pushd "%appDir%" || exit /b 1
if not exist "hotfix\FuFramework.Hotfix.dll" (
	echo Missing hotfix\FuFramework.Hotfix.dll. Publish FuFramework.Hotfix first. 1>&2
	popd
	exit /b 1
)
dotnet FuFramework.Launcher.dll --ServerType=Game --ServerId=9000 --APMPort=29090 --InnerIp=127.0.0.1 --InnerPort=29100 --OuterIp=127.0.0.1 --OuterPort=29010 --MinModuleId=1 --MaxModuleId=9999 --WsPort=29110 --DiscoveryCenterIp=127.0.0.1 --DiscoveryCenterPort=21001
set "status=%errorlevel%"
popd
exit /b %status%
