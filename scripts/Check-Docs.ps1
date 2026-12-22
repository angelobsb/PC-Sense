$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
function Read-ProjectText($path){ [IO.File]::ReadAllText((Join-Path $root $path)) }
foreach($page in @(Get-ChildItem -LiteralPath $root -Filter '*.md' -File)+@(Get-ChildItem -LiteralPath (Join-Path $root docs) -Filter '*.md' -File -Recurse)){
    foreach($link in [regex]::Matches([IO.File]::ReadAllText($page.FullName),'\]\(([^)#\s:]+)(?:#[^)]*)?\)')){
        $target=Join-Path $page.DirectoryName ([uri]::UnescapeDataString($link.Groups[1].Value))
        if(!(Test-Path -LiteralPath $target)){throw "Broken link in $($page.Name): $target"}
    }
}
$version=([version]([xml](Read-ProjectText 'src/NitroControleLite.manifest')).assembly.assemblyIdentity.version).ToString(3)
$fields=[regex]::Matches((Read-ProjectText 'PROJECT_STATE.md'),'(?m)^version:[ \t]*(\d+\.\d+\.\d+)[ \t]*\r?$')
if($fields.Count -ne 1 -or $fields[0].Groups[1].Value -ne $version){throw 'State version mismatch'}
$latest=[regex]::Match((Read-ProjectText 'CHANGELOG.md'),'(?m)^##[ \t]+(\d+\.\d+\.\d+)(?=\s|$)').Groups[1].Value
if(!$version -or $version -ne $latest){throw "Version mismatch: $version / $latest"}
Write-Host "Documentation OK ($version)"
