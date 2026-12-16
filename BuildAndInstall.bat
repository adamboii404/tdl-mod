@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
if errorlevel 1 (
  echo.
  echo Build/install failed. Read the error above and check README.md.
  pause
  exit /b 1
)
echo.
echo Survival Farming build complete.
pause
