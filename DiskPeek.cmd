@echo off
rem Windows Disk Peek - double-click to scan your drives and open the report.
rem Runs scan.ps1 with execution policy bypassed for this one process only.
title Windows Disk Peek
echo.
echo  Windows Disk Peek
echo  Scanning your drives. This usually takes 1-3 minutes...
echo  Tip: right-click this file and choose "Run as administrator" to include protected folders.
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scan.ps1" -Open
if errorlevel 1 (
  echo.
  echo  Something went wrong. See the message above.
  pause
)
