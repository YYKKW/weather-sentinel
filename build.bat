@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "ISCC=F:\Inno Setup 7\ISCC.exe"
if not exist "%ISCC%" if exist "%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe"
if not exist "%ISCC%" if exist "%ProgramFiles%\Inno Setup 7\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 7\ISCC.exe"
if not exist "%ISCC%" if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
set "STAGE=%~1"
if "%STAGE%"=="" set "STAGE=all"
if not exist "build" mkdir "build"
if not exist "dist" mkdir "dist"

if /i "%STAGE%"=="test" goto :test
if /i "%STAGE%"=="app" goto :app
if /i "%STAGE%"=="installer" goto :installer
if /i "%STAGE%"=="all" goto :all
echo unknown stage "%STAGE%"
exit /b 2

:test
echo [test] compiling engine tests...
"%CSC%" -nologo -codepage:65001 -target:exe -out:"build\EngineTests.exe" -optimize+ -r:System.dll -r:System.Core.dll "src\Json.cs" "src\Models.cs" "src\Engine.cs" "tools\EngineTests.cs" || exit /b 1
"build\EngineTests.exe" || exit /b 1
echo [test] compiling traffic tests...
"%CSC%" -nologo -codepage:65001 -target:exe -out:"build\TrafficTests.exe" -optimize+ -r:System.dll -r:System.Core.dll "src\Json.cs" "src\Traffic.cs" "tools\TrafficTests.cs" || exit /b 1
"build\TrafficTests.exe" || exit /b 1
exit /b 0

:app
echo [app] compiling WeatherAlert.exe...
"%CSC%" -nologo -codepage:65001 -target:winexe -out:"dist\WeatherAlert.exe" -optimize+ -win32icon:"assets\app.ico" -win32manifest:"src\app.manifest" -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll "src\AssemblyInfo.cs" "src\Theme.cs" "src\Ui.cs" "src\Json.cs" "src\Models.cs" "src\Engine.cs" "src\Traffic.cs" "src\WeatherApi.cs" "src\Program.cs" "src\TrayApp.cs" "src\SideBar.cs" "src\RulesPage.cs" "src\HistoryPage.cs" "src\TrafficPage.cs" "src\SettingsPage.cs" "src\MainForm.cs" "src\RuleEditForm.cs" "src\PopupForm.cs" || exit /b 1
echo [app] ok: dist\WeatherAlert.exe
exit /b 0

:installer
echo [installer] compiling setup with Inno Setup...
"%ISCC%" "installer\WeatherAlert.iss" || exit /b 1
exit /b 0

:all
call "%~f0" test || exit /b 1
call "%~f0" app || exit /b 1
call "%~f0" installer || exit /b 1
exit /b 0
