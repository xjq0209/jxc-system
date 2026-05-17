@echo off
echo 正在启动进销存 API 服务...
start "JxcAPI" "%~dp0src\JxcApi\bin\Debug\net8.0\JxcApi.exe"
echo API 已启动: http://localhost:5090/swagger
pause
