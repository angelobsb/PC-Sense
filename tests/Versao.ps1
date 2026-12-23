$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dir=Join-Path ([IO.Path]::GetTempPath()) ('pcsense-version-'+[guid]::NewGuid().ToString('N'))
function Require($condition,[string]$message){if(!$condition){throw $message}}
try {
    [IO.Directory]::CreateDirectory((Join-Path $dir 'src')) | Out-Null
    foreach($file in @('src/NitroControleLite.cs','src/NitroControleLite.manifest','PROJECT_STATE.md','CHANGELOG.md')) {
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination (Join-Path $dir $file)
    }
    $manifest=Join-Path $dir 'src/NitroControleLite.manifest'
    $state=Join-Path $dir 'PROJECT_STATE.md'
    $old=[version]([xml](Get-Content -LiteralPath $manifest -Raw)).assembly.assemblyIdentity.version
    & (Join-Path $root 'scripts/Incrementar-Versao.ps1') -ProjectRoot $dir -Descricao 'Teste de incremento'
    $next=[version]([xml](Get-Content -LiteralPath $manifest -Raw)).assembly.assemblyIdentity.version
    Require ($next.Major -eq $old.Major -and $next.Minor -eq $old.Minor -and $next.Build -eq ($old.Build+1)) 'Patch nao incrementado.'
    $short=$next.ToString(3)
    Require ((Get-Content -LiteralPath (Join-Path $dir 'src/NitroControleLite.cs') -Raw).Contains('AssemblyVersion("'+$next+'")')) 'Assembly divergente.'
    Require ((Get-Content -LiteralPath $state -Raw) -match ('(?m)^version: '+[regex]::Escape($short)+'\r?$')) 'Estado divergente.'
    Require ((Get-Content -LiteralPath (Join-Path $dir 'CHANGELOG.md') -Raw) -match ('(?m)^## '+[regex]::Escape($short)+' ')) 'Changelog divergente.'
    [IO.File]::WriteAllText($state,"version: 9.9.9`n")
    $before=[IO.File]::ReadAllText($manifest)
    $rejected=$false
    try { & (Join-Path $root 'scripts/Incrementar-Versao.ps1') -ProjectRoot $dir -Descricao 'Erro' } catch { $rejected=$true }
    Require ($rejected -and [IO.File]::ReadAllText($manifest) -ceq $before) 'Divergencia deve falhar sem alterar o manifesto.'
    Write-Host 'OK: incremento sincronizado e recusa de versoes divergentes.'
} finally { if(Test-Path -LiteralPath $dir){Remove-Item -LiteralPath $dir -Recurse -Force} }
