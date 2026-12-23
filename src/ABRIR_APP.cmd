@echo off
setlocal
powershell.exe -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "%~dp0..\tests\Validar.ps1" -SomenteBuild -SaidaLocal "%~dp0PC-Sense.exe"
if errorlevel 1 (
    echo Falha na compilacao.
    exit /b 1
)
start "" "%~dp0PC-Sense.exe"
