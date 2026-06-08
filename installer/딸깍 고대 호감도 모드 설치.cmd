@echo off
setlocal EnableExtensions
chcp 65001 > nul

set "PYTHONUTF8=1"
set "SCRIPT=%~dp0install_ancient_affection_latest.py"

echo ============================================================
echo AncientAffection Local Installer
echo Runs the installer script bundled next to this CMD file.
echo ============================================================
echo.

if not exist "%SCRIPT%" (
  echo [ERROR] install_ancient_affection_latest.py was not found next to this CMD file.
  pause
  exit /b 1
)

echo [CHECK] uv
where uv > nul 2> nul
if errorlevel 1 (
  echo [MISS]  uv is not installed.
  echo.
  echo [RUN]   installing uv with winget
  echo.
  where winget > nul 2> nul
  if errorlevel 1 (
    echo [ERROR] winget is not available on this PC.
    echo Install uv from the official page, then run this CMD again:
    echo https://docs.astral.sh/uv/getting-started/installation/
    start "" "https://docs.astral.sh/uv/getting-started/installation/"
    pause
    exit /b 1
  )

  winget install --id astral-sh.uv --exact --source winget --accept-package-agreements --accept-source-agreements
  if errorlevel 1 (
    echo [ERROR] uv installation failed.
    echo Install uv from the official page, then run this CMD again:
    echo https://docs.astral.sh/uv/getting-started/installation/
    start "" "https://docs.astral.sh/uv/getting-started/installation/"
    pause
    exit /b 1
  )

  set "PATH=%USERPROFILE%\.local\bin;%LOCALAPPDATA%\Microsoft\WinGet\Links;%PATH%"
  where uv > nul 2> nul
  if errorlevel 1 (
    echo [ERROR] uv was installed, but this CMD session cannot find it yet.
    echo Close this window and run this installer again.
    pause
    exit /b 1
  )
)

echo [OK]    uv found
echo [RUN]   local installer script
echo.
uv run --python 3.13 python "%SCRIPT%" %*
set "RESULT=%ERRORLEVEL%"

pause
exit /b %RESULT%
