@echo off
rem ============================================================
rem Local-only export: protos under Protobuf/Proto/LocalData to
rem the Unity hotfix C# namespace Hotfix.Game.LocalData.
rem
rem Local data protos are kept separate from the network protos
rem under Protobuf/Proto. This script exports LOCAL C# only; it
rem does NOT touch the server output, the network AutoGen/Proto
rem output, or the message registry.
rem
rem Usage:
rem   Proto2CsExport-LocalData.bat      interactive run, pauses
rem   Proto2CsExport-LocalData.bat ci   for CI / scripts, no pause
rem
rem NOTE: keep this file ASCII-only. cmd.exe parses .bat in the
rem system ANSI codepage, so non-ASCII text breaks parsing.
rem ============================================================
cd /d "%~dp0"

set "TOOLDIR=%~dp0..\Tools\ProtoExport\bin\Debug\net8.0"

echo [1/1] Exporting local data protos to Unity hotfix C# ...
pushd "%TOOLDIR%"
call dotnet ProtoExport.dll --mode unity --inputPath ./../../../../../Protobuf/Proto/LocalData --outputPath ./../../../../../Unity/Assets/Scripts/Hotfix/Game/AutoGen/Proto/LocalData --namespaceName Hotfix.Game.LocalData --isGenerateErrorCode true
set "ERR=%errorlevel%"
popd
if not "%ERR%"=="0" goto :failed

echo.
echo [DONE] Local data C# is updated.
echo        Commit the generated output, then let Unity reimport so the
echo        AutoGen .cs.meta files are regenerated.
if "%~1"=="" pause
exit /b 0

:failed
echo.
echo [ERROR] Export failed, exit %ERR%.
if "%~1"=="" pause
exit /b %ERR%
