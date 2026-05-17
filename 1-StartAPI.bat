@echo off
echo Starting Jxc API Server...
start "JxcAPI" "%~dp0src\JxcApi\bin\Debug\net8.0\JxcApi.exe"
echo API running at http://localhost:5090/swagger
pause
