@echo off
chcp 65001 > nul
title 进销存管理系统 — 安装程序

setlocal enabledelayedexpansion

echo ===========================================
echo  进销存管理系统 v1.09 — 安装程序
echo ===========================================
echo.

rem ---- 检查是否已编译 ----
set EXE_DIR=%~dp0src\JxcClient\bin\Release\net8.0-windows
set EXE=%EXE_DIR%\进销存管理系统.exe

echo [1/5] 编译发布版本...
cd /d "%~dp0"
dotnet publish src\JxcApi\JxcApi.csproj -c Release -o "%TEMP%\jxc_pub\api" --nologo > nul 2>&1
if %ERRORLEVEL% neq 0 ( echo [错误] API 编译失败! & pause & exit /b 1 )

dotnet publish src\JxcClient\JxcClient.csproj -c Release -o "%TEMP%\jxc_pub\client" --nologo > nul 2>&1
if %ERRORLEVEL% neq 0 ( echo [错误] 客户端编译失败! & pause & exit /b 1 )
echo      编译完成。

echo [2/5] 整合文件...
xcopy "%TEMP%\jxc_pub\api\*" "%TEMP%\jxc_pub\client\" /E /Y /Q > nul
del "%TEMP%\jxc_pub\client\*.pdb" /Q > nul 2>&1
del "%TEMP%\jxc_pub\client\appsettings.Development.json" /Q > nul 2>&1
echo      文件整合完成。

echo [3/5] 选择安装位置...
set INSTALL_DIR=%ProgramFiles%\进销存管理系统
set /p INSTALL_DIR=请按回车安装在 [!INSTALL_DIR!]，或输入其他路径：
if "!INSTALL_DIR!"=="" set INSTALL_DIR=%ProgramFiles%\进销存管理系统

rem 创建安装目录
if not exist "!INSTALL_DIR!" mkdir "!INSTALL_DIR!"
xcopy "%TEMP%\jxc_pub\client\*" "!INSTALL_DIR!\" /E /Y /Q > nul
echo      已安装到: !INSTALL_DIR!

echo [4/5] 创建快捷方式...
rem 桌面快捷方式
set DESKTOP=%USERPROFILE%\Desktop
set SCRIPT=%TEMP%\create_shortcut.vbs
echo Set WshShell = WScript.CreateObject("WScript.Shell") > "%SCRIPT%"
echo Set Shortcut = WshShell.CreateShortcut("%DESKTOP%\进销存管理系统.lnk") >> "%SCRIPT%"
echo Shortcut.TargetPath = "!INSTALL_DIR!\进销存管理系统.exe" >> "%SCRIPT%"
echo Shortcut.WorkingDirectory = "!INSTALL_DIR!" >> "%SCRIPT%"
echo Shortcut.Description = "进销存管理系统" >> "%SCRIPT%"
echo Shortcut.Save() >> "%SCRIPT%"
cscript //nologo "%SCRIPT%" > nul
del "%SCRIPT%"

rem 开始菜单快捷方式
set STARTMENU=%AppData%\Microsoft\Windows\Start Menu\Programs
if not exist "!STARTMENU!\进销存管理系统" mkdir "!STARTMENU!\进销存管理系统"
echo Set WshShell = WScript.CreateObject("WScript.Shell") > "%SCRIPT%"
echo Set Shortcut = WshShell.CreateShortcut("!STARTMENU!\进销存管理系统\进销存管理系统.lnk") >> "%SCRIPT%"
echo Shortcut.TargetPath = "!INSTALL_DIR!\进销存管理系统.exe" >> "%SCRIPT%"
echo Shortcut.WorkingDirectory = "!INSTALL_DIR!" >> "%SCRIPT%"
echo Shortcut.Description = "进销存管理系统" >> "%SCRIPT%"
echo Shortcut.Save() >> "%SCRIPT%"
cscript //nologo "%SCRIPT%" > nul

rem 卸载快捷方式
echo Set WshShell = WScript.CreateObject("WScript.Shell") > "%SCRIPT%"
echo Set Shortcut = WshShell.CreateShortcut("!STARTMENU!\进销存管理系统\卸载进销存管理系统.lnk") >> "%SCRIPT%"
echo Shortcut.TargetPath = "!INSTALL_DIR!\卸载.bat" >> "%SCRIPT%"
echo Shortcut.WorkingDirectory = "!INSTALL_DIR!" >> "%SCRIPT%"
echo Shortcut.Description = "卸载进销存管理系统" >> "%SCRIPT%"
echo Shortcut.Save() >> "%SCRIPT%"
cscript //nologo "%SCRIPT%" > nul
del "%SCRIPT%"

rem 创建卸载脚本
echo @echo off > "!INSTALL_DIR!\卸载.bat"
echo chcp 65001 ^> nul >> "!INSTALL_DIR!\卸载.bat"
echo echo 正在卸载进销存管理系统... >> "!INSTALL_DIR!\卸载.bat"
echo timeout /t 2 /nobreak ^> nul >> "!INSTALL_DIR!\卸载.bat"
echo rmdir /s /q "!INSTALL_DIR!" ^> nul 2^>^&1 >> "!INSTALL_DIR!\卸载.bat"
echo del "%%USERPROFILE%%\Desktop\进销存管理系统.lnk" ^> nul 2^>^&1 >> "!INSTALL_DIR!\卸载.bat"
echo rmdir /s /q "%%AppData%%\Microsoft\Windows\Start Menu\Programs\进销存管理系统" ^> nul 2^>^&1 >> "!INSTALL_DIR!\卸载.bat"
echo echo 卸载完成。 >> "!INSTALL_DIR!\卸载.bat"
echo pause >> "!INSTALL_DIR!\卸载.bat"

rem 创建使用说明
echo 进销存管理系统 v1.09 > "!INSTALL_DIR!\使用说明.txt"
echo 管理员账号: admin / admin123 >> "!INSTALL_DIR!\使用说明.txt"
echo 技术支持: 请联系开发商 >> "!INSTALL_DIR!\使用说明.txt"

echo      快捷方式已创建。

echo [5/5] 清理临时文件...
rmdir /s /q "%TEMP%\jxc_pub" > nul 2>&1
echo      清理完成。

echo.
echo ===========================================
echo  ✅ 安装完成！
echo.
echo  安装位置: !INSTALL_DIR!
echo  桌面上有「进销存管理系统」快捷方式
echo  开始菜单也有快捷方式
echo ===========================================
echo.
pause
