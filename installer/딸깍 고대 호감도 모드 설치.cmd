@echo off
setlocal EnableExtensions EnableDelayedExpansion
chcp 65001 > nul

set "PYTHONUTF8=1"
set "SCRIPT=%~dp0install_ancient_affection_latest.py"
set "PYTHON_EXE="

echo ============================================================
echo AncientAffection Local Installer
echo Runs the installer script bundled next to this CMD file.
echo ============================================================
echo.

if not exist "%SCRIPT%" (
  echo [ERROR] install_ancient_affection_latest.py was not found next to this CMD file.
  echo.
  echo If you opened this CMD directly inside a ZIP file, extract the ZIP first.
  echo Then run this CMD from the extracted folder.
  pause
  exit /b 1
)

echo [CHECK] uv
where uv > nul 2> nul
if errorlevel 1 (
  echo [MISS]  uv is not installed.
  echo.
  echo [CHECK] existing Python 3.10+
  for %%P in (3.13 3.12 3.11 3.10) do (
    if not defined PYTHON_EXE (
      py -%%P -c "import sys; raise SystemExit(0 if sys.version_info >= (3, 10) else 1)" > nul 2> nul
      if not errorlevel 1 set "PYTHON_EXE=py -%%P"
    )
  )
  if not defined PYTHON_EXE (
    for %%P in (python python3) do (
      if not defined PYTHON_EXE (
        %%P -c "import sys; raise SystemExit(0 if sys.version_info >= (3, 10) else 1)" > nul 2> nul
        if not errorlevel 1 set "PYTHON_EXE=%%P"
      )
    )
  )

  if defined PYTHON_EXE (
    echo [OK]    Python found: !PYTHON_EXE!
    echo [RUN]   local installer script
    echo.
    !PYTHON_EXE! "%SCRIPT%" %*
    set "RESULT=!ERRORLEVEL!"
    pause
    exit /b !RESULT!
  )

  echo [MISS]  Python 3.10+ was not found.
  echo.
  echo [RUN]   installing uv with winget
  echo.
  where winget > nul 2> nul
  if errorlevel 1 (
    echo [ERROR] winget is not available on this PC and Python 3.10+ was not found.
    echo Install uv or Python 3.10+, then run this CMD again:
    echo https://docs.astral.sh/uv/getting-started/installation/
    echo https://www.python.org/downloads/
    start "" "https://docs.astral.sh/uv/getting-started/installation/"
    pause
    exit /b 1
  )

  winget install --id astral-sh.uv --exact --source winget --accept-package-agreements --accept-source-agreements
  if errorlevel 1 (
    echo [ERROR] uv installation failed.
    echo Install uv or Python 3.10+ from the official page, then run this CMD again:
    echo https://docs.astral.sh/uv/getting-started/installation/
    echo https://www.python.org/downloads/
    start "" "https://docs.astral.sh/uv/getting-started/installation/"
    pause
    exit /b 1
  )

  set "PATH=%USERPROFILE%\.local\bin;%LOCALAPPDATA%\Microsoft\WinGet\Links;%LOCALAPPDATA%\Programs\uv;%PATH%"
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
if "%RESULT%"=="0" (
  pause
  exit /b 0
)

echo.
echo [WARN]  uv run failed. Trying existing Python 3.10+ as fallback.
echo.
for %%P in (3.13 3.12 3.11 3.10) do (
  if not defined PYTHON_EXE (
    py -%%P -c "import sys; raise SystemExit(0 if sys.version_info >= (3, 10) else 1)" > nul 2> nul
    if not errorlevel 1 set "PYTHON_EXE=py -%%P"
  )
)
if not defined PYTHON_EXE (
  for %%P in (python python3) do (
    if not defined PYTHON_EXE (
      %%P -c "import sys; raise SystemExit(0 if sys.version_info >= (3, 10) else 1)" > nul 2> nul
      if not errorlevel 1 set "PYTHON_EXE=%%P"
    )
  )
)

if defined PYTHON_EXE (
  echo [OK]    Python found: !PYTHON_EXE!
  echo [RUN]   local installer script
  echo.
  !PYTHON_EXE! "%SCRIPT%" %*
  set "RESULT=!ERRORLEVEL!"
)

pause
exit /b !RESULT!
