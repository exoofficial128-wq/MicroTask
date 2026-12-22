@echo off
cd /d "%~dp0"
where dotnet >nul 2>&1 || (echo ERROR: dotnet not found. Install the .NET 10 SDK. & goto fail)
dotnet --list-sdks | findstr /b "10." >nul || (echo ERROR: .NET 10 SDK not found. & goto fail)
dotnet restore MicroTask.csproj || (echo ERROR: restore failed. & goto fail)
dotnet publish MicroTask.csproj -c Release --no-restore -o publish || (echo ERROR: publish failed. Close MicroTask if it is running. & goto fail)
if not exist publish\MicroTask.exe (echo ERROR: publish\MicroTask.exe missing. & goto fail)
echo Done: %~dp0publish\MicroTask.exe
pause
exit /b 0
:fail
pause
exit /b 1
