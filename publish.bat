@echo off
REM ==============================================================
REM 进销存管理系统 — 一键发布脚本
REM 双击运行，输出到 dist\ 目录
REM ==============================================================

setlocal enabledelayedexpansion
set ROOT=%~dp0
set DIST=%ROOT%dist

echo ===========================================
echo  进销存管理系统 — 发布打包
echo ===========================================
echo.

echo [1/4] 清理旧发布...
if exist "%DIST%" rmdir /s /q "%DIST%"
mkdir "%DIST%"
mkdir "%DIST%\logs"

echo [2/4] 还原 NuGet...
cd /d "%ROOT%"
dotnet restore --nologo > nul 2>&1
if %ERRORLEVEL% neq 0 ( echo [错误] 还原失败! & exit /b 1 )

echo [3/4] 编译 API...
dotnet publish src\JxcApi\JxcApi.csproj -c Release -o "%DIST%\api" --nologo
if %ERRORLEVEL% neq 0 ( echo [错误] API 编译失败! & exit /b 1 )

echo [4/4] 编译客户端...
dotnet publish src\JxcClient\JxcClient.csproj -c Release -o "%DIST%\client" --nologo
if %ERRORLEVEL% neq 0 ( echo [错误] 客户端编译失败! & exit /b 1 )

echo.
echo 整合发布包...
xcopy "%DIST%\api\*" "%DIST%\client\" /E /Y /Q > nul
del "%DIST%\client\*.pdb" /Q > nul 2>&1
del "%DIST%\client\appsettings.Development.json" /Q > nul 2>&1

echo 创建说明文件...
echo 进销存管理系统 v1.09 > "%DIST%\使用说明.txt"
echo 发布日期: %DATE% %TIME% >> "%DIST%\使用说明.txt"
echo. >> "%DIST%\使用说明.txt"
echo 使用方法: >> "%DIST%\使用说明.txt"
echo 1. 双击 client\进销存管理系统.exe >> "%DIST%\使用说明.txt"
echo 2. 首次启动自动创建数据库和初始数据 >> "%DIST%\使用说明.txt"
echo 3. 默认管理员: admin / admin123 >> "%DIST%\使用说明.txt"
echo 4. 首次登录后请修改密码 >> "%DIST%\使用说明.txt"
echo. >> "%DIST%\使用说明.txt"
echo 技术支持: 请联系开发商 >> "%DIST%\使用说明.txt"

echo.
echo ===========================================
echo  发布完成！发布包位置: %DIST%
dir /s "%DIST%" 2>nul | find "字节"
echo ===========================================
pause
