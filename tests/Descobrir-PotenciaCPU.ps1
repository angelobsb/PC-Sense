# Manual read-only CPU provider discovery. No stress, driver installs or firmware writes.
param([switch]$Amostras,[string[]]$ContadoresPotencia=@(),[int]$Segundos=10,[string]$Saida)
$ErrorActionPreference='Stop'
if($Segundos -lt 1 -or $Segundos -gt 60){throw 'Segundos deve estar entre 1 e 60.'}
$sets=@(Get-Counter -ListSet * -ErrorAction SilentlyContinue | Where-Object { $_.CounterSetName -match 'Power|Energy|Energia|Potencia|Potência|Processor|Processador|Frequency|Frequência' })
$sets | Select-Object CounterSetName,Description,Paths,PathsWithInstances | Format-List
if(!$Amostras){return}
$rows=@()
for($i=0;$i -lt $Segundos;$i++){
    $stamp=[DateTime]::UtcNow.ToString('o')
    try{
        $items=Get-CimInstance -ClassName Win32_PerfFormattedData_Counters_ProcessorInformation -OperationTimeoutSec 2
        foreach($item in $items){
            $rows+= [pscustomobject]@{Utc=$stamp;Source='ProcessorInformation';Instance=$item.Name;Utility=$item.PercentProcessorUtility;FrequencyMHz=$item.ProcessorFrequency;PercentPerformance=$item.PercentProcessorPerformance;CounterPath='';CounterValue=''}
        }
    }catch{Write-Warning $_.Exception.GetType().Name}
    if($i+1 -lt $Segundos){Start-Sleep -Seconds 1}
}
if($ContadoresPotencia.Count -gt 0){
    # Explicit operator-selected existing paths only. Counter unit and physical identity are not assumed.
    Get-Counter -Counter $ContadoresPotencia -SampleInterval 1 -MaxSamples $Segundos |
        ForEach-Object { foreach($sample in $_.CounterSamples) {
            $rows += [pscustomobject]@{Utc=$sample.Timestamp.ToUniversalTime().ToString('o');Source='Counter';Instance=$sample.InstanceName;Utility='';FrequencyMHz='';PercentPerformance='';CounterPath=$sample.Path;CounterValue=$sample.CookedValue}
        } }
}
$rows | Format-Table -AutoSize
if($Saida){$rows | Export-Csv -LiteralPath $Saida -NoTypeInformation -Encoding UTF8 -NoClobber}
Write-Host 'CPU%/frequência reportada não são frequência efetiva nem watts do pacote. Confirmar unidade, identidade e disponibilidade antes de usar como variável preditiva.'
