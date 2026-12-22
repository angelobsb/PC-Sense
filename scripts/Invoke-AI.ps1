# Execute native checks without opening the app. Preserve exit codes and warnings.
function Invoke-AICheck {
    param([string]$Nome, [string]$Exe, [string[]]$Argumentos, [switch]$Detalhado)
    if (!(Get-Command $Exe -CommandType Application -ErrorAction SilentlyContinue)) { throw "Executavel ausente: $Exe" }
    $previous = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $result = @(& $Exe @Argumentos 2>&1)
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $previous }
    if ($Detalhado -or $code -ne 0) { $result | ForEach-Object { Write-Host $_ } }
    else { $result | Where-Object { "$_" -match '(?i)warning|aviso|error|erro|fail|falha' } | ForEach-Object { Write-Host $_ } }
    if ($code -ne 0) { throw "$Nome falhou (exit $code)." }
    Write-Host "OK: $Nome"
}
