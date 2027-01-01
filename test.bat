@echo off
cd /d "%~dp0"
if not exist publish\MicroTask.exe (echo Run build.bat first. & pause & exit /b 1)
start /wait "" publish\MicroTask.exe --selftest
type publish\selftest-results.txt
pause
