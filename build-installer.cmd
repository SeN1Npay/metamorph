@echo off
rem Metamorph: builds a self-contained app and an installer (Inno Setup 6).
rem Result: artifacts\installer\Metamorph-Setup-<version>.exe
setlocal
cd /d "%~dp0"
echo [1/5] Closing Metamorph...
taskkill /IM Metamorph.exe /F >nul 2>&1
echo [2/5] Applying patches...
if exist patch-assistant.ps1 powershell -NoProfile -ExecutionPolicy Bypass -File patch-assistant.ps1
if errorlevel 1 goto fail
echo [3/5] Building self-contained app (target PC does not need .NET)...
if exist artifacts\installer-publish rmdir /S /Q artifacts\installer-publish
dotnet publish src\Metamorph.App\Metamorph.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o artifacts\installer-publish
if errorlevel 1 goto fail
echo [4/5] Copying themes...
xcopy /E /I /Y themes artifacts\installer-publish\themes >nul
echo [5/5] Building installer...
set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%LocalAppData%\Programs\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" goto noinno
"%ISCC%" installer\Metamorph.iss
if errorlevel 1 goto fail
echo.
echo DONE: installer is in artifacts\installer
explorer artifacts\installer
exit /b 0
:noinno
echo.
echo Inno Setup 6 is not installed.
echo Install it with:  winget install --id JRSoftware.InnoSetup -e
echo or download:      https://jrsoftware.org/isdl.php
echo Then run build-installer.cmd again.
pause
exit /b 1
:fail
echo.
echo FAILED - send the text above to the assistant.
pause
exit /b 1
