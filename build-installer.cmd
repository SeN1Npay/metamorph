@echo off
rem Metamorph: self-contained build + installer (Inno Setup 6 or 7).
rem
rem   build-installer.cmd full     - for me: ALL features incl. Remote Help (MCP bridge for AI, tunnels, install_build)
rem   build-installer.cmd public   - for other users: Remote Help code is NOT compiled in at all
rem   build-installer.cmd all      - both
rem   build-installer.cmd          - asks
rem
rem Result: artifacts\installer\Metamorph-Setup-<version>-Full.exe and/or Metamorph-Setup-<version>.exe
rem Version is read from <Version> in src\Metamorph.App\Metamorph.App.csproj.
rem The running Metamorph is NOT closed here (it may be hosting Remote Help); the installer closes it itself.
setlocal EnableExtensions
cd /d "%~dp0"

set "EDITION=%~1"
if not "%EDITION%"=="" goto haveedition
echo Which installer to build?
echo   1 - Full    (for me: all features incl. Remote Help)
echo   2 - Public  (for other users: no Remote Help)
echo   3 - Both
set /p "CHOICE=Choice [1/2/3]: "
if "%CHOICE%"=="1" set "EDITION=full"
if "%CHOICE%"=="2" set "EDITION=public"
if "%CHOICE%"=="3" set "EDITION=all"
:haveedition
if /I "%EDITION%"=="full" goto editionok
if /I "%EDITION%"=="public" goto editionok
if /I "%EDITION%"=="all" goto editionok
echo Unknown edition "%EDITION%". Use: build-installer.cmd full / public / all
goto fail
:editionok

set "VERSION="
for /f "tokens=2 delims=<> " %%V in ('findstr /C:"<Version>" src\Metamorph.App\Metamorph.App.csproj') do if not defined VERSION set "VERSION=%%V"
if not defined VERSION set "VERSION=1.6.1"

set "ISCC="
for %%P in ("%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" "%ProgramFiles%\Inno Setup 6\ISCC.exe" "%LocalAppData%\Programs\Inno Setup 6\ISCC.exe" "%ProgramFiles%\Inno Setup 7\ISCC.exe" "%ProgramFiles(x86)%\Inno Setup 7\ISCC.exe" "%LocalAppData%\Programs\Inno Setup 7\ISCC.exe") do if not defined ISCC if exist "%%~P" set "ISCC=%%~P"
if not defined ISCC goto noinno
echo Metamorph %VERSION%, edition: %EDITION%, Inno: %ISCC%

echo [patches] Applying patches...
if exist patch-assistant.ps1 powershell -NoProfile -ExecutionPolicy Bypass -File patch-assistant.ps1
if errorlevel 1 goto fail

if /I "%EDITION%"=="public" goto dopublic
call :build Full
if errorlevel 1 goto fail
if /I "%EDITION%"=="full" goto done
:dopublic
call :build Public
if errorlevel 1 goto fail

:done
echo.
echo DONE: installers are in artifacts\installer
dir /B artifacts\installer\Metamorph-Setup-%VERSION%*.exe
if not defined MM_NO_EXPLORER explorer artifacts\installer
exit /b 0

rem ---------- build one edition: call :build Full|Public ----------
:build
set "ED=%~1"
set "OUT=artifacts\publish-%ED%"
echo.
echo ===== [%ED%] publish (self-contained, target PC does not need .NET) =====
if exist "%OUT%" rmdir /S /Q "%OUT%"
dotnet publish src\Metamorph.App\Metamorph.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:Edition=%ED% -o "%OUT%" -nologo
if errorlevel 1 exit /b 1
xcopy /E /I /Y themes "%OUT%\themes" >nul
if /I not "%ED%"=="Public" goto skipcheck
echo ===== [%ED%] checking that Remote Help is not inside =====
findstr /M /C:"Metamorph.App.Remote" "%OUT%\*.dll" >nul 2>&1
if not errorlevel 1 goto leak
findstr /M /C:"Metamorph.Core.Remote" "%OUT%\*.dll" >nul 2>&1
if not errorlevel 1 goto leak
echo OK: no Remote Help code.
:skipcheck
echo ===== [%ED%] installer =====
"%ISCC%" /Q /DEdition=%ED% /DAppVersion=%VERSION% installer\Metamorph.iss
if errorlevel 1 exit /b 1
exit /b 0
:leak
echo ERROR: Remote Help code found in the Public build - installer NOT created.
exit /b 1

:noinno
echo.
echo Inno Setup 6/7 is not installed.
echo Install it with:  winget install --id JRSoftware.InnoSetup -e
echo or download:      https://jrsoftware.org/isdl.php
echo Then run build-installer.cmd again.
if not defined MM_NO_PAUSE pause
exit /b 1
:fail
echo.
echo FAILED - send the text above to the assistant.
if not defined MM_NO_PAUSE pause
exit /b 1