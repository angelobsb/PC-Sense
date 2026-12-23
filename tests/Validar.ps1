param([switch]$SomenteBuild, [string]$SaidaTeste, [string]$SaidaPacote, [string]$SaidaLocal)
$ErrorActionPreference = 'Stop'
if ($SaidaPacote -and ($SaidaTeste -or $SomenteBuild)) { throw 'SaidaPacote exige testes completos em build normal.' }
if ($SaidaLocal -and (!$SomenteBuild -or $SaidaTeste -or $SaidaPacote)) { throw 'SaidaLocal exige somente build.' }
$csc = @('Framework64','Framework') | ForEach-Object {
    Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe"
} | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$csc) { throw 'Compilador ausente' }
$temp = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
Push-Location "$PSScriptRoot\..\src"
try {
    # Single version contract: manifest, AssemblyVersion and the compiled PE metadata must agree.
    $manifestVersion = [string]([xml](Get-Content -LiteralPath 'NitroControleLite.manifest' -Raw)).assembly.assemblyIdentity.version
    $sourceText = Get-Content -LiteralPath 'NitroControleLite.cs' -Encoding UTF8 -Raw
    $sourceVersions = [regex]::Matches($sourceText, '(?m)^\s*\[assembly:\s*AssemblyVersion\("([0-9]+(?:\.[0-9]+){3})"\)\s*\]')
    if ($manifestVersion -notmatch '^\d+(\.\d+){3}$' -or $sourceVersions.Count -ne 1 -or $sourceVersions[0].Groups[1].Value -cne $manifestVersion) {
        throw 'Versoes divergentes entre manifesto e codigo C#.'
    }
    $appPath = Join-Path $temp.FullName 'app.exe'
    $testPath = Join-Path $temp.FullName 'test.exe'
    $common = @('/nologo','/warnaserror:4014','/platform:x64','/optimize+','/codepage:65001','/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Management.dll','/r:System.Xml.dll','/r:System.Runtime.Serialization.dll','/r:Microsoft.CSharp.dll')
    $fontAssets = @('fonts/NitroDisplay700.ttf','fonts/NitroSans500.ttf','fonts/NitroSans600.ttf','fonts/NitroMono500.ttf','fonts/NitroMono600.ttf','fonts/redhatdisplay-OFL.txt','fonts/instrumentsans-OFL.txt','fonts/redhatmono-OFL.txt')
    foreach ($asset in $fontAssets) { if (!(Test-Path -LiteralPath $asset -PathType Leaf)) { throw "Fonte ou licenca ausente: $asset" }; $common += ('/resource:'+$asset+','+(Split-Path -Leaf $asset)) }
    # CSC do .NET Framework exige /target e /out antes do primeiro fonte (CS2020).
    $sources = @(Get-ChildItem -LiteralPath . -Filter '*.cs' -File -Recurse | Sort-Object FullName | ForEach-Object { $_.FullName })
    if (!$sources.Count) { throw 'Nenhum arquivo C# encontrado.' }
    foreach ($library in @('LibreHardwareMonitorLib.dll','HidSharp.dll')) {
        $libraryPath = Join-Path (Join-Path (Get-Location).Path 'lib') $library
        if (!(Test-Path -LiteralPath $libraryPath -PathType Leaf)) { throw "Biblioteca ausente: $library" }
        $common += ('/r:' + $libraryPath)
        Copy-Item -LiteralPath $libraryPath -Destination $temp.FullName
    }
    if ($SaidaTeste) {
        if ($SomenteBuild) { throw 'A entrega de teste exige validacao completa.' }
        $common += '/define:DEV_TEST'
        $sources += (Join-Path $PSScriptRoot '..\dev\Sessao.cs')
    }
    & $csc @common /target:winexe /win32manifest:NitroControleLite.manifest /win32icon:NitroControleLite.ico "/out:$appPath" @sources
    if ($LASTEXITCODE) { throw 'Build falhou' }
    $binaryVersion = [Reflection.AssemblyName]::GetAssemblyName($appPath).Version.ToString()
    if ($binaryVersion -cne $manifestVersion) { throw 'Versao do binario diverge do manifesto.' }
    Write-Host "OK: manifesto, fonte e binario confirmam $binaryVersion"
    if ($SomenteBuild) {
        if ($SaidaLocal) { [IO.File]::Copy($appPath, $SaidaLocal, $true) }
        return
    }
    & $csc @common /target:exe /main:PassiveStatusTest "/out:$testPath" @sources (Join-Path $PSScriptRoot 'PassiveStatus.cs') (Join-Path $PSScriptRoot 'FanCurveTest.cs')
    if ($LASTEXITCODE) { throw 'Build dos testes falhou' }
    $process = Start-Process -FilePath $testPath -NoNewWindow -Wait -PassThru
    try {
        if ($process.ExitCode -ne 0) { throw "Teste falhou (codigo $($process.ExitCode))." }
    } finally { $process.Dispose() }
    $selectionTest = Join-Path $temp.FullName 'sensor-selection-test.exe'
    & $csc /nologo /target:exe /codepage:65001 "/out:$selectionTest" 'SensorSelection.cs' 'Reading.cs' (Join-Path $PSScriptRoot 'SensorSelectionTest.cs')
    if ($LASTEXITCODE) { throw 'Build dos testes de sensores falhou' }
    & $selectionTest
    if ($LASTEXITCODE) { throw 'Testes de sensores falharam' }
    $providerTest = Join-Path $temp.FullName 'sensor-provider-test.exe'
    & $csc /nologo /target:exe /codepage:65001 "/out:$providerTest" 'SensorSelection.cs' (Join-Path (Get-Location).Path 'Hardware\Providers\LhmProvider.cs') (Join-Path (Get-Location).Path 'Hardware\Interfaces\Interfaces.cs') (Join-Path $PSScriptRoot 'SensorProviderFakes.cs') (Join-Path $PSScriptRoot 'SensorProviderTest.cs')
    if ($LASTEXITCODE) { throw 'Build dos testes do provedor falhou' }
    & $providerTest
    if ($LASTEXITCODE) { throw 'Testes do provedor falharam' }
    $acerTest = Join-Path $temp.FullName 'acer-fan-test.exe'
    & $csc /nologo /target:exe /codepage:65001 "/out:$acerTest" 'Reading.cs' 'FanIdentity.cs' (Join-Path (Get-Location).Path 'Hardware\Interfaces\Interfaces.cs') (Join-Path (Get-Location).Path 'Hardware\Providers\AcerWmiFanControl.cs') (Join-Path $PSScriptRoot 'AcerFanControlTest.cs') (Join-Path $PSScriptRoot 'dotnet\acer\AcerFanFakes.cs')
    if ($LASTEXITCODE) { throw 'Build dos testes de compatibilidade Acer falhou' }
    & $acerTest
    if ($LASTEXITCODE) { throw 'Testes de compatibilidade Acer falharam' }
    $loginTest = Join-Path $temp.FullName 'login-files-test.exe'
    & $csc /nologo /target:exe /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Runtime.Serialization.dll /r:Microsoft.CSharp.dll "/out:$loginTest" 'LoginTask.cs' (Join-Path $PSScriptRoot 'LoginFilesTest.cs')
    if ($LASTEXITCODE) { throw 'Build dos testes de arquivos de login falhou' }
    & $loginTest
    if ($LASTEXITCODE) { throw 'Testes de arquivos de login falharam' }
    if ($SaidaTeste) { [IO.File]::Copy("$appPath", $SaidaTeste, $false) }
    if ($SaidaPacote) { [IO.File]::Copy("$appPath", $SaidaPacote, $false) }
} finally {
    Pop-Location
    # A limpeza nunca deve substituir o resultado do build ou dos testes.
    for ($attempt = 0; $attempt -lt 6; $attempt++) {
        try {
            Remove-Item -LiteralPath $temp.FullName -Recurse -Force -ErrorAction Stop
            break
        } catch [System.Management.Automation.ItemNotFoundException] {
            break
        } catch {
            if ($attempt -eq 5) {
                Write-Warning "Limpeza pendente em $($temp.FullName): $($_.Exception.Message)"
            } else {
                Start-Sleep -Milliseconds (100 * (1 -shl $attempt))
            }
        }
    }
}
