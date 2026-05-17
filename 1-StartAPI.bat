@echo off
echo Starting Jxc API Server...
echo API: http://localhost:5090/swagger
echo.
"%~dp0src\JxcApi\bin\Debug\net8.0\JxcApi.exe"
echo.
echo API exited with code: %ERRORLEVEL%
pause
