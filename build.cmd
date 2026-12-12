@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 2
if not exist bin mkdir bin
set "COMMON=/nologo /noconfig /platform:x64 /optimize+ /warnaserror+ /utf8output /codepage:65001 /win32icon:Pad.ico /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll App.cs Engine.cs Effects.cs Profiles.cs WindowsHid.cs Widgets.cs Layout.cs"
"%CSC%" /target:winexe /out:bin\TriggerMint.exe %COMMON%
if errorlevel 1 exit /b 1
if /I not "%~1"=="test" exit /b 0
"%CSC%" /target:exe /main:TriggerMint.Verification /out:bin\Verify.exe %COMMON% Checks.cs Verification.cs
if errorlevel 1 exit /b 1
bin\Verify.exe %2
exit /b %errorlevel%
