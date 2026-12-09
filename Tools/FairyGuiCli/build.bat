@echo off
REM FairyGUI CLI build script - compile NativeAOT and copy exe to UI project
REM Usage: build.bat [ui_project_path, default ..\..\FairyGUIProject]

setlocal

set UI_PROJECT=%~1
if "%UI_PROJECT%"=="" set UI_PROJECT=..\..\FairyGUIProject

echo ========================================
echo FairyGUI CLI Build
echo ========================================
echo.

echo [1/3] Compiling NativeAOT (win-x64)...
cd /d "%~dp0"
dotnet publish -c Release -r win-x64
if errorlevel 1 (
    echo [ERROR] Build failed
    pause
    exit /b 1
)

set SRC=bin\Release\net8.0\win-x64\publish\fairygui-cli.exe
set DST=%UI_PROJECT%\fairygui-cli.exe

echo.
echo [2/3] Copying exe to %DST% ...
if not exist "%UI_PROJECT%" (
    echo [ERROR] UI project directory not found: %UI_PROJECT%
    pause
    exit /b 1
)
copy /Y "%SRC%" "%DST%" >nul
if errorlevel 1 (
    echo [ERROR] Copy failed
    pause
    exit /b 1
)

echo.
echo [3/3] Verifying ...
"%DST%" --help >nul 2>&1
if errorlevel 1 (
    echo [ERROR] exe runs abnormally
    exit /b 1
)

echo.
echo ========================================
echo Build completed!
echo ========================================
echo exe: %DST%
echo size:
for %%A in ("%DST%") do echo   %%~zA bytes
echo.
pause
