@echo off
setlocal
set "EXE=%~dp0dist\weblatez.exe"
if not exist "%EXE%" (
  echo weblatez.exe not found in dist\. Run "npm run publish" first.
  pause
  exit /b 1
)
start "" "%EXE%" %*
