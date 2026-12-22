@echo off
setlocal
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Compilador C# do .NET Framework nao encontrado.
    exit /b 1
)
set "LIB=%~dp0lib"
set "OUT=%~dp0PC-Sense.exe"
set "FILES="
for /r "%~dp0" %%f in (*.cs) do call set "FILES=%%FILES%% "%%f""
copy /y "%LIB%\*.dll" "%~dp0" >nul 2>&1
"%CSC%" /nologo /target:winexe /out:"%OUT%" /win32manifest:"%~dp0app.manifest" /r:"%LIB%\LibreHardwareMonitorLib.dll" /r:"%LIB%\HidSharp.dll" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:System.Xml.dll %FILES%
if errorlevel 1 (
    echo Falha na compilacao.
    exit /b 1
)
start "" "%OUT%"
