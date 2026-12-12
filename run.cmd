@echo off
rem Launch JqbClipboard. The exe lives outside the source tree on purpose:
rem launching it from a folder controlled by security software (e.g. 360 folder
rem protection, such as E:\deepseek) silently drops the process to normal
rem integrity, and then Ctrl+V cannot be injected into admin-level windows.
set "APP=%LOCALAPPDATA%\JqbClipboard\app\JqbClipboard.exe"
if not exist "%APP%" (
    echo JqbClipboard.exe not found at "%APP%"
    echo Run: powershell -ExecutionPolicy Bypass -File "%~dp0build.ps1"
    pause
    exit /b 1
)
start "" "%APP%"
