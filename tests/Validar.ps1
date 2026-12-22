param([switch]$SomenteBuild, [string]$SaidaTeste, [string]$SaidaPacote)
$ErrorActionPreference = 'Stop'
if ($SaidaPacote -and ($SaidaTeste -or $SomenteBuild)) { throw 'SaidaPacote exige testes completos em build normal.' }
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
    $sources = @('NitroControleLite.cs','Diagnostics.cs','FanCurve.cs','Hardware.cs','GpuCpuTelemetry.cs','ProcessContext.cs','PredictiveModels.cs','TemperatureSensors.cs','SensorAcquisition.cs','KeyboardControl.cs','FanControl.cs','ThermalObservers.cs','SmartFanPolicy.cs','UiControls.cs','SensorCharts.cs','DashboardMetrics.cs','Polling.cs','ThemeAndKeys.cs','MainForm.cs','MainForm.Layout.cs','MainForm.Lifecycle.cs','MainForm.Prediction.cs','MainForm.FanControl.cs','MainForm.HardwareStatus.cs','MainForm.Monitoring.cs','Preferencias.cs','ThermalProfileStore.cs','PreferenceStore.cs','LoginTask.cs','MainForm.Preferences.cs','MainForm.SettingsDialog.cs','MainForm.Settings.cs')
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
    if ($SomenteBuild) { return }
    & $csc @common /target:exe /main:PassiveStatusTest "/out:$testPath" @sources (Join-Path $PSScriptRoot 'PassiveStatus.cs')
    if ($LASTEXITCODE) { throw 'Build dos testes falhou' }
    $process = Start-Process -FilePath $testPath -NoNewWindow -Wait -PassThru
    try {
        if ($process.ExitCode -ne 0) { throw "Teste falhou (codigo $($process.ExitCode))." }
    } finally { $process.Dispose() }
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
