$ErrorActionPreference = 'Stop'
$tokens=$null; $errors=$null
$ast=[System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot '..\dev\Testar.ps1'),[ref]$tokens,[ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
foreach ($name in 'Invoke-DevGit','Get-DevHeads','Get-DevHeadSnapshot','Select-DevCandidate','Get-LatestDevCandidate','Assert-LatestDevHeads') {
    $fn=$ast.Find({param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name},$true)
    if (!$fn) {throw "Funcao ausente: $name"}
    . ([scriptblock]::Create($fn.Extent.Text))
}
function Require($condition,[string]$message) { if (!$condition) {throw $message} }
$branch='fix/diagnostico-gpu'
$base=Join-Path ([IO.Path]::GetTempPath()) ('NitroUpdaterTest-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($base) | Out-Null
Push-Location $base
try {
    Invoke-DevGit init --bare remote.git | Out-Null
    Invoke-DevGit init -b $branch source | Out-Null
    Set-Location source
    Invoke-DevGit config user.name Fixture
    Invoke-DevGit config user.email fixture@example.invalid
    [IO.Directory]::CreateDirectory((Join-Path (Get-Location) 'src')) | Out-Null
    function Set-FixtureVersion([string]$version) {
        Set-Content -LiteralPath 'src/NitroControleLite.manifest' -Value ('<assembly><assemblyIdentity version="'+$version+'"/></assembly>') -Encoding UTF8
        Invoke-DevGit add src
        Invoke-DevGit commit -m $version | Out-Null
    }
    Set-FixtureVersion '3.7.9.0'
    Invoke-DevGit remote add origin (Join-Path $base 'remote.git')
    Invoke-DevGit push origin $branch HEAD:refs/heads/develop HEAD:refs/heads/main | Out-Host
    Invoke-DevGit checkout -b 'experiment/v3.7.22-statistical-diagnostics' | Out-Host
    Set-FixtureVersion '3.7.22.0'
    Invoke-DevGit push origin HEAD | Out-Host
    Invoke-DevGit checkout -b 'archive/old' | Out-Host
    Set-FixtureVersion '99.0.0.0'
    Invoke-DevGit push origin HEAD | Out-Host
    Set-Location $base
    Invoke-DevGit clone --single-branch --branch $branch (Join-Path $base 'remote.git') client | Out-Host
    Set-Location client
    foreach ($Canal in 'develop','main') {
        $safe = Get-LatestDevCandidate @(Get-DevHeads)
        Require ($safe.Version -eq [version]'3.7.9.0' -and $safe.Ref -ceq "refs/heads/$Canal") 'Canal incorreto.'
    }
    $Canal='experiment/v3.7.22-statistical-diagnostics'
    $heads=@(Get-DevHeads); $snapshot=Get-DevHeadSnapshot $heads
    Require ($heads.Count -eq 1) 'Arquivo e branches nao autorizadas devem ser excluidos.'
    $candidate=Get-LatestDevCandidate $heads
    Require ($candidate.Version -eq [version]'3.7.22.0') 'Selecao numerica ou fetch candidato falhou.'
    Require ($candidate.Ref -eq 'refs/heads/experiment/v3.7.22-statistical-diagnostics') 'Referencia da candidata incorreta.'
    Require ((Invoke-DevGit branch --show-current) -eq $branch) 'Canal permanente foi alterado.'
    Assert-LatestDevHeads $snapshot
    $other=[pscustomobject]@{Version=[version]'3.7.22.0';Epoch=($candidate.Epoch+1);Ref='refs/heads/develop'}
    Require ((Select-DevCandidate @($candidate,$other)).Ref -eq $other.Ref) 'Desempate por data falhou.'
    Set-Location (Join-Path $base 'source')
    Invoke-DevGit checkout 'experiment/v3.7.22-statistical-diagnostics' | Out-Host
    Set-FixtureVersion '3.7.23.0'
    Invoke-DevGit push origin HEAD | Out-Host
    Set-Location (Join-Path $base 'client')
    $rejected=$false
    try { Assert-LatestDevHeads $snapshot } catch { $rejected=$true }
    Require $rejected 'Mudanca remota durante validacao deveria interromper.'
    Require ((Get-LatestDevCandidate @(Get-DevHeads)).Version -eq [version]'3.7.23.0') 'Nova candidata nao detectada.'
    Write-Host 'OK: selecao por versao, fetch, desempate, isolamento e deteccao de atualizacao concorrente.'
} finally {
    Pop-Location
    Remove-Item -LiteralPath $base -Recurse -Force
}
