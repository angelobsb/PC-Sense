param([switch]$Detalhado)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Invoke-AI.ps1"
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & "$PSScriptRoot/Check-Docs.ps1"
    Invoke-AICheck 'Inventario, manifesto e sintaxe Python' python @('tests/check_repository.py') -Detalhado:$Detalhado
    Invoke-AICheck 'Diff sem erros de whitespace' git @('-c','core.whitespace=cr-at-eol','diff','--check','HEAD') -Detalhado:$Detalhado
    Get-ChildItem scripts,tests,dev -Filter *.ps1 -File | ForEach-Object {
        $tokens=$null; $errors=$null
        [void][System.Management.Automation.Language.Parser]::ParseFile($_.FullName,[ref]$tokens,[ref]$errors)
        if($errors){throw ("Sintaxe PowerShell: "+$_.Name+": "+($errors -join '; '))}
    }
    Write-Host 'OK: sintaxe PowerShell'
} finally { Pop-Location }
