@echo off
setlocal
cd /d "%~dp0"
rem Optional: pass the full path to AI Soft Scan.exe as the first argument.
set "APP=%~1"
if not exist "%APP%" set "APP=%ProgramFiles%\AISoftScan\AI Soft Scan.exe"
if not exist "%APP%" set "APP=%LOCALAPPDATA%\Programs\AISoftScan\AI Soft Scan.exe"
if not exist "%APP%" if exist "%~dp0AI Soft Scan\AI Soft Scan.exe" set "APP=%~dp0AI Soft Scan\AI Soft Scan.exe"
if not exist "%APP%" (
    echo AI Soft Scan is not installed in a standard folder.
    echo Install baseline 1.1.0: baseline\AI-Soft-Scan-Setup-1.1.0.exe
    echo Or pass the full path: DemoUpdate.cmd "D:\Apps\AISoftScan\AI Soft Scan.exe"
    pause
    exit /b 1
)
rem Local update feed for this demonstration only: 127.0.0.1:8787/stable -> 1.2.0.
start "" /min "%~dp0Tools\AISoftScan.DemoFeed.exe" "%~dp0demo-feed" 8787 14400
set "AISOFT_SCAN_UPDATE_FEED=http://127.0.0.1:8787/stable/"
start "" "%APP%"
endlocal
