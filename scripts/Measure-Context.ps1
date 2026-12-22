[CmdletBinding()]
param([string]$BaselineRef,[string]$Ref='HEAD')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
function Measure-Revision([string]$Revision){
    $sha=git -C $root rev-parse --verify --end-of-options "$Revision^{commit}"
    if($LASTEXITCODE -ne 0 -or $sha -notmatch '^[0-9a-f]{40}$'){throw 'Revisao Git invalida.'}
    $tree=git -C $root ls-tree -r -l $sha -- src tests dev
    if($LASTEXITCODE -ne 0){throw 'Falha no inventario Git.'}
    $files=@(foreach($line in $tree){
        if($line -match '^\d+ blob [0-9a-f]+\s+(\d+)\t(.+\.cs)$'){
            [pscustomobject]@{Bytes=[long]$Matches[1];Path=$Matches[2]}
        }
    })
    if($files.Count -eq 0){throw 'Fontes C# ausentes.'}
    $sorted=@($files | Sort-Object Bytes -Descending)
    [pscustomobject]@{
        SHA=$sha
        Files=$files.Count
        TotalBytes=($files | Measure-Object Bytes -Sum).Sum
        LargestBytes=$sorted[0].Bytes
        Top5Bytes=($sorted | Select-Object -First 5 | Measure-Object Bytes -Sum).Sum
        Over50KB=@($files | Where-Object {$_.Bytes -gt 50000}).Count
    }
}
if($BaselineRef){Measure-Revision $BaselineRef}
Measure-Revision $Ref
