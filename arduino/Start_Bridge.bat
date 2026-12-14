@echo off
chcp 65001 >nul
setlocal enabledelayedexpansion

set "PY_EXE="
set "USE_PY_LAUNCHER=0"

REM 1. 優先使用 Windows 官方 py launcher（不受 Microsoft Store 假捷徑影響）
where py >nul 2>&1
if !errorlevel! equ 0 (
    py -3 -c "import sys" >nul 2>&1
    if !errorlevel! equ 0 set "USE_PY_LAUNCHER=1"
)

REM 2. 自動搜尋目前使用者的 Python 安裝目錄（相容任意帳號名稱與 Python 版本）
if "!USE_PY_LAUNCHER!"=="0" (
    for /d %%D in ("%LOCALAPPDATA%\Programs\Python\Python*") do (
        if exist "%%~D\python.exe" set "PY_EXE=%%~D\python.exe"
    )
)

REM 3. 備援：檢查系統 PATH 裡的 python（排除 Microsoft Store WindowsApps 假捷徑）
if "!USE_PY_LAUNCHER!"=="0" if not defined PY_EXE (
    for /f "delims=" %%P in ('where python 2^>nul') do (
        echo %%P | findstr /i "WindowsApps" >nul
        if errorlevel 1 (
            if not defined PY_EXE set "PY_EXE=%%P"
        )
    )
)

if "!USE_PY_LAUNCHER!"=="1" (
    echo [Start_Bridge] 使用 Python: py -3
    py -3 "%~dp0arduino_udp_bridge.py"
) else if defined PY_EXE (
    echo [Start_Bridge] 使用 Python: "!PY_EXE!"
    "!PY_EXE!" "%~dp0arduino_udp_bridge.py"
) else (
    echo [Error] 找不到可用的 Python 3，請先安裝 Python 並執行 pip install pyserial
)

pause
