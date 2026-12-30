@echo off
rem Baut ColorHUB.exe mit dem Compiler, der in Windows schon enthalten ist. Ergebnis im Ordner "fertig".
rem Vorher einmal engine.ps1 ausfuehren, das holt OpenRGB in den Ordner "engine".
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist engine\PawnIO_setup.exe echo OpenRGB oder PawnIO fehlt, bitte erst engine.ps1 ausfuehren. & exit /b 1
if not exist fertig mkdir fertig
"%FW%\csc.exe" /nologo /codepage:65001 /optimize /target:winexe /platform:x64 /out:fertig\ColorHUB.exe /win32icon:setup\icon.ico /win32manifest:setup\app.manifest /res:setup\icon.ico,icon.ico /res:setup\detectors.txt,detectors.txt /res:web\app.html,app.html /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.ServiceProcess.dll src\*.cs || exit /b 1
robocopy engine fertig\engine /e /njh /njs /ndl /nfl /np >nul
if errorlevel 8 exit /b 1
exit /b 0
