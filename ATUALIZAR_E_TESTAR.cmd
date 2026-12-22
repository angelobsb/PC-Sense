@echo off
setlocal DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1
set "modo="
if /i "%~1"=="/instalar" set "modo=-Instalar"
if /i "%~1"=="/inteligente" set "modo=-Instalar -Inteligente"
if /i "%~1"=="/voltar" set "modo=-Voltar"
if /i "%~1"=="/validar" set "modo=-Validar"
(
  "%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0dev\Testar.ps1" %modo%
  if errorlevel 1 (
    echo Operacao interrompida. Confira a mensagem acima.
    pause
    exit /b 1
  )
  exit /b 0
)
