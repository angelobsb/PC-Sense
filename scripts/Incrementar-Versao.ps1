param(
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$Descricao,
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)
$ErrorActionPreference = 'Stop'
$Descricao=$Descricao.Trim()
if (!$Descricao -or $Descricao.Length -gt 160 -or $Descricao -match '[\r\n]') { throw 'Informe uma descricao em uma linha, com ate 160 caracteres.' }
$files=@{
    assembly=Join-Path $ProjectRoot 'src/NitroControleLite.cs'
    manifest=Join-Path $ProjectRoot 'src/NitroControleLite.manifest'
    state=Join-Path $ProjectRoot 'PROJECT_STATE.md'
    changelog=Join-Path $ProjectRoot 'CHANGELOG.md'
}
$texts=@{}; $bom=@{}
foreach($key in $files.Keys) {
    $bytes=[IO.File]::ReadAllBytes($files[$key])
    $bom[$key]=$bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $texts[$key]=[IO.File]::ReadAllText($files[$key],[Text.Encoding]::UTF8)
}
function Require-One([string]$Text,[string]$Pattern,[string]$Name) {
    $matches=[regex]::Matches($Text,$Pattern)
    if($matches.Count -ne 1){throw "Declaracao de versao invalida: $Name"}
    return $matches[0]
}
$assembly=Require-One $texts.assembly '(?m)^\s*\[assembly:\s*AssemblyVersion\("(\d+\.\d+\.\d+)\.0"\)\s*\]' 'assembly'
$manifest=Require-One $texts.manifest '<assemblyIdentity\s+version="(\d+\.\d+\.\d+)\.0"' 'manifesto'
$state=Require-One $texts.state '(?m)^version:[ \t]*(\d+\.\d+\.\d+)[ \t]*\r?$' 'estado'
$latest=[regex]::Match($texts.changelog,'(?m)^##[ \t]+(\d+\.\d+\.\d+)(?=\s|$)')
if(!$latest.Success){throw 'Versao atual ausente no changelog.'}
$old=$assembly.Groups[1].Value
if($manifest.Groups[1].Value -cne $old -or $state.Groups[1].Value -cne $old -or $latest.Groups[1].Value -cne $old) {throw 'Versoes divergentes. Corrija antes de incrementar.'}
$version=[version]$old
if($version.Build -ge 65534){throw 'Limite de patch do assembly atingido. Defina uma nova versao menor ou maior.'}
$new='{0}.{1}.{2}' -f $version.Major,$version.Minor,($version.Build+1)
foreach($item in @(@('assembly',$assembly),@('manifest',$manifest),@('state',$state))) {
    $key=$item[0];$group=$item[1].Groups[1]
    $texts[$key]=$texts[$key].Remove($group.Index,$group.Length).Insert($group.Index,$new)
}
$nl=if($texts.changelog.Contains("`r`n")){"`r`n"}else{"`n"}
$header='## '+$new+' - '+$Descricao+$nl+$nl+'- '+$Descricao+'.'+$nl+$nl
$texts.changelog=$texts.changelog.Insert($latest.Index,$header)
foreach($key in $files.Keys){[IO.File]::WriteAllText($files[$key],$texts[$key],(New-Object Text.UTF8Encoding($bom[$key])))}
Write-Host "Versao incrementada: $old -> $new"
