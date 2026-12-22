param([string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot))
$src = Join-Path $ProjectRoot "src"
$diag = Join-Path $src "Diagnostics.cs"
$text = [System.IO.File]::ReadAllText($diag, [System.Text.Encoding]::UTF8)
$m = [regex]::Match($text, 'AppVersion\s*=\s*"(\d+)\.(\d+)\.(\d+)"')
if (-not $m.Success) { Write-Error "AppVersion nao encontrado"; exit 1 }
$maj = [int]$m.Groups[1].Value
$min = [int]$m.Groups[2].Value
$pat = [int]$m.Groups[3].Value + 1
$old = "$maj.$min.$($m.Groups[3].Value)"
$new = "$maj.$min.$pat"
Get-ChildItem -Path $src -Recurse -Filter *.cs | ForEach-Object {
    $t = [System.IO.File]::ReadAllText($_.FullName, [System.Text.Encoding]::UTF8)
    if ($t.Contains($old)) {
        $t = $t.Replace($old, $new)
        [System.IO.File]::WriteAllText($_.FullName, $t, (New-Object System.Text.UTF8Encoding($true)))
    }
}
Write-Host "Versao incrementada: $old -> $new"