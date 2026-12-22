[CmdletBinding(DefaultParameterSetName='All')]
param([Parameter(ParameterSetName='Build')][switch]$Build,
      [Parameter(ParameterSetName='Test')][switch]$Test,
      [Parameter(ParameterSetName='Lint')][switch]$Lint,
      [Parameter(ParameterSetName='All')][switch]$All,
      [switch]$Detailed)
$ErrorActionPreference='Stop'
if($Lint -or $PSCmdlet.ParameterSetName -eq 'All'){ & "$PSScriptRoot/Check-AI.ps1" -Detalhado:$Detailed }
if($Build){ & "$PSScriptRoot/Build-AI.ps1" -Detalhado:$Detailed }
if($Test -or $PSCmdlet.ParameterSetName -eq 'All'){ & "$PSScriptRoot/Test-AI.ps1" -Detalhado:$Detailed }
