param([switch]$Detalhado)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Invoke-AI.ps1"
Push-Location (Join-Path $PSScriptRoot '..')
try {
    Invoke-AICheck 'Build e testes C# puros' powershell.exe @('-NoProfile','-NonInteractive','-File','tests/Validar.ps1') -Detalhado:$Detalhado
    Invoke-AICheck 'Atualizador' powershell.exe @('-NoProfile','-NonInteractive','-File','tests/Atualizador.ps1') -Detalhado:$Detalhado
    Invoke-AICheck 'Incremento de versao' powershell.exe @('-NoProfile','-NonInteractive','-File','tests/Versao.ps1') -Detalhado:$Detalhado
    Invoke-AICheck 'Testes Python' python @('-m','unittest','discover','-s','tests','-p','test_*.py') -Detalhado:$Detalhado
    Invoke-AICheck 'Recursos do aplicativo' python @('tests/app_resources.py','--self-test') -Detalhado:$Detalhado
    # DEV_TEST adds a separate conditional source path; compile and validate it too.
    $out=Join-Path ([IO.Path]::GetTempPath()) ("nitro-ai-"+[Guid]::NewGuid().ToString('N')+".exe")
    try { Invoke-AICheck 'Build e testes DEV_TEST' powershell.exe @('-NoProfile','-NonInteractive','-File','tests/Validar.ps1','-SaidaTeste',$out) -Detalhado:$Detalhado }
    finally { if(Test-Path -LiteralPath $out){Remove-Item -LiteralPath $out -Force} }
} finally { Pop-Location }
