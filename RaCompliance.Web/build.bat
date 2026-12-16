@echo off
rem Build only (errors are saved to logs\build.log)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\dev.ps1" -Mode build
