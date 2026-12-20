@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0run-tests.ps1" -OpenDashboard
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo Tests failed with exit code %ERRORLEVEL%.
    pause
)
