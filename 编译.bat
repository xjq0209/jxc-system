@echo off
echo Killing old processes...
taskkill /f /im 进销存管理系统.exe >nul 2>&1
taskkill /f /im JxcApi.exe >nul 2>&1
timeout /t 2 /nobreak >nul
echo Building...
dotnet build
echo.
echo Done. Press any key...
pause >nul
