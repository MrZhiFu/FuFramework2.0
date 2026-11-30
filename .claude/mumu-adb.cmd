@echo off
rem MuMu adb wrapper: auto-connects the MuMu instance and pins -s (bare adb fails with
rem "more than one device/emulator" because the same VM registers as both 127.0.0.1:16384
rem and emulator-5554). All args are passed through to adb as-is.
rem NOTE: default ADB path/serial follow the reference project (MuMu not installed on
rem this machine yet) - adjust ADB/SERIAL below if your MuMu install differs.
setlocal
set "ADB=C:\Program Files\Netease\MuMu\nx_main\adb.exe"
set "SERIAL=127.0.0.1:16384"

if "%~1"=="" (
    echo Usage: %~nx0 ^<adb args...^>
    echo   enable SDK log: %~nx0 shell setprop debug.logcat.gssdk com.example.game
    echo   clear buffer:   %~nx0 logcat -c
    echo   dump to file:   %~nx0 logcat -v time ^> sdk_log.txt
    exit /b 1
)

"%ADB%" -s %SERIAL% get-state >nul 2>&1
if errorlevel 1 (
    "%ADB%" connect %SERIAL% >nul 2>&1
)

"%ADB%" -s %SERIAL% %*
endlocal
