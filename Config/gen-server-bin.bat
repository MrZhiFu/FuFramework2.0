@echo off
setlocal
pushd "%~dp0" || exit /b 1
call :generate
set "result=%errorlevel%"
popd
if "%~1"=="" pause
exit /b %result%

:generate

rem ============================================================
rem  Server config generation script (.bytes data, cs-dotnet-bin target)
rem
rem  What it does:
rem    1. Builds Luban automatically if Luban.dll is missing (fresh clone / new machine)
rem    2. Generates config data & code (see passes below)
rem  Usage: pass ci to skip the final pause
rem  Note: rebuild Tools/Luban/build-luban.bat manually after changing Luban source
rem ============================================================

rem Luban.dll is built automatically if missing (fresh clone / other machine).
if not exist "..\Tools\Luban\bin\Luban.dll" (
    echo [Luban] bin/Luban.dll not found, building first ...
    cmd /d /c ..\Tools\Luban\build-luban.bat ci || exit /b 1
)

dotnet ../Tools/Luban/bin/Luban.dll ^
    -t server ^
    -d bin ^
    -c cs-dotnet-bin ^
    -x outputDataDir=../Server/FuFramework.Config/Data ^
    -x cs-dotnet-bin.outputCodeDir=../Server/FuFramework.Config/Config ^
    -x tableImporter.name=fuframework ^
    -x tableImporter.target=server ^
    -x l10n.provider=fuframework ^
    -x l10n.textFile.keyFieldName=key ^
    -x l10n.textFile.path=./Excels/Local/ ^
    --conf ./luban.conf || exit /b 1
exit /b 0
