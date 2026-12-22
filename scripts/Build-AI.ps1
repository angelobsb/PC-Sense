param([switch]$Detalhado)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Invoke-AI.ps1"
Push-Location (Join-Path $PSScriptRoot '..')
try {
    Invoke-AICheck 'Build Windows' powershell.exe @('-NoProfile','-NonInteractive','-File','tests/Validar.ps1','-SomenteBuild') -Detalhado:$Detalhado
} finally { Pop-Location }
