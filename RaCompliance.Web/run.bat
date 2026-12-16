@echo off
rem Build -> DB check (no changes) -> run site (http://localhost:5005)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\dev.ps1" -Mode run
pause
