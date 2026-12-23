param([switch]$Voltar, [switch]$Validar, [switch]$Instalar, [switch]$Inteligente, [ValidatePattern('^(develop|main|experiment/v[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?(?:-[A-Za-z0-9._-]+)?)$')][string]$Canal='develop')
$ErrorActionPreference = 'Stop'
# User policy: normal updates install the successfully tested candidate for next Windows login.
# Validation-only and explicit rollback do not change the registered login by default.
if (!$Voltar -and !$Validar) { $Instalar = $true }
$root = Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $root
# Permanent delivery channel. Never repoint this per feature or version.
$branch = git branch --show-current
if ($LASTEXITCODE -or $branch -cnotin @('develop','main','fix/diagnostico-gpu')) { throw 'Checkout do atualizador nao autorizado.' }
$remote = 'https://github.com/angelobsb/PCSense.git'
$homeDev = Join-Path $env:LOCALAPPDATA 'NitroSenseLite\Testes'
$logs = Join-Path $homeDev 'Logs'
$state = Join-Path $homeDev 'versoes.json'
function Invoke-DevGit {
    $result = & git @args
    if ($LASTEXITCODE -ne 0) { throw "Git falhou: $args" }
    return $result
}
function Assert-DevTree {
    if ((Invoke-DevGit remote get-url origin) -cne $remote) { throw 'Origem Git inesperada.' }
    if ((Invoke-DevGit branch --show-current) -cne $branch) { throw "Use a branch $branch. Nenhuma troca automatica." }
    if (Invoke-DevGit status --porcelain --untracked-files=all) { throw 'Existem alteracoes locais. Revise antes de atualizar.' }
    foreach ($op in 'MERGE_HEAD','CHERRY_PICK_HEAD','rebase-merge','rebase-apply','REVERT_HEAD') {
        if (Test-Path -LiteralPath (Invoke-DevGit rev-parse --git-path $op)) { throw "Operacao Git pendente: $op" }
    }
}
function Assert-DevRemoteHead([string]$Commit) {
    $advertised = @(Invoke-DevGit ls-remote --exit-code origin "refs/heads/$branch")
    if ($advertised.Count -ne 1) { throw 'Canal de testes remoto ambiguo.' }
    $parts = $advertised[0] -split '\s+'
    if ($parts.Count -ne 2 -or $parts[1] -cne "refs/heads/$branch" -or $parts[0] -notmatch '^[a-f0-9]{40}$') {
        throw 'Referencia remota invalida.'
    }
    if ($parts[0] -cne $Commit) {
        throw 'Nova candidata publicada durante a atualizacao. Execute o atalho novamente. Nenhum build antigo sera iniciado.'
    }
}
function Update-DevTree {
    Assert-DevTree
    Write-Host "[1/4] Conferindo canal permanente de testes: $branch..."
    Invoke-DevGit fetch --no-tags origin "refs/heads/$branch" | Out-Host
    $target = Invoke-DevGit rev-parse --verify FETCH_HEAD
    $start = Invoke-DevGit rev-parse HEAD
    if ($start -ne $target) {
        Invoke-DevGit merge-base --is-ancestor $start $target | Out-Null
        Invoke-DevGit merge --ff-only $target | Out-Host
    }
    Assert-DevTree
    if ((Invoke-DevGit rev-parse HEAD) -ne $target) { throw 'Commit local divergente.' }
    Assert-DevRemoteHead $target
    Write-Host "Commit remoto confirmado: $target"
    return $target
}
# Candidate selection: keep the permanent updater checkout unchanged.
function Get-DevHeads {
    $lines = @(Invoke-DevGit ls-remote --exit-code --heads origin "refs/heads/$Canal")
    $heads = @()
    foreach ($line in $lines) {
        $parts = $line -split '\s+'
        if ($parts.Count -ne 2 -or $parts[0] -cnotmatch '^[a-f0-9]{40}$') { throw 'Referencia Git invalida.' }
        $ref = $parts[1]
        if ($ref -cne "refs/heads/$Canal") { throw 'Canal divergente.' }
        $heads += [pscustomobject]@{Ref=$ref;Commit=$parts[0]}
    }
    if ($heads.Count -ne 1) { throw 'Canal ausente ou ambiguo.' }
    return $heads
}
function Get-DevHeadSnapshot($Heads) {
    return (($Heads | ForEach-Object { "$($_.Ref)=$($_.Commit)" } | Sort-Object) -join ';')
}
function Select-DevCandidate($Candidates) {
    if (!$Candidates) { throw 'Nenhuma versao candidata encontrada.' }
    return ($Candidates | Sort-Object -Property @{Expression={$_.Version};Descending=$true},@{Expression={$_.Epoch};Descending=$true},@{Expression={$_.Ref};Descending=$false} | Select-Object -First 1)
}
function Get-LatestDevCandidate($Heads) {
    $candidates = foreach ($head in $Heads) {
        $known = & git rev-parse --quiet --verify "$($head.Commit)^{commit}"
        if ($LASTEXITCODE -ne 0 -or $known -cne $head.Commit) {
            Invoke-DevGit fetch --no-tags origin $head.Ref | Out-Host
            if ((Invoke-DevGit rev-parse --verify FETCH_HEAD) -cne $head.Commit) { throw 'Referencia alterada durante a busca. Execute novamente.' }
        }
        [xml]$manifest = (Invoke-DevGit show "$($head.Commit):src/NitroControleLite.manifest") -join [Environment]::NewLine
        $version = [string]$manifest.assembly.assemblyIdentity.version
        if ($version -notmatch '^\d+(\.\d+){3}$') { throw "Versao invalida em $($head.Ref)." }
        $epoch = [long](Invoke-DevGit show -s '--format=%ct' $head.Commit)
        [pscustomobject]@{Ref=$head.Ref;Commit=$head.Commit;Version=[version]$version;Epoch=$epoch}
    }
    return (Select-DevCandidate $candidates)
}
function Assert-LatestDevHeads([string]$Snapshot) {
    if ((Get-DevHeadSnapshot (Get-DevHeads)) -cne $Snapshot) {
        throw 'Uma referencia mudou durante a validacao. Execute novamente. Nenhum build desatualizado sera iniciado.'
    }
}

function Install-DevShortcut {
    $desktop = [Environment]::GetFolderPath('DesktopDirectory')
    if (!$desktop) { throw 'Area de trabalho indisponivel.' }
    $link = Join-Path $desktop 'PC Sense - Atualizar e testar.lnk'
    $target = Join-Path $root 'ATUALIZAR_E_TESTAR.cmd'
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
    if ((Test-Path -LiteralPath $link) -and $shortcut.TargetPath -ne $target) {
        Write-Warning 'Atalho existente aponta para outro local e foi preservado.'
        return
    }
    $shortcut.TargetPath = $target
    $shortcut.WorkingDirectory = $root
    $shortcut.IconLocation = (Join-Path $root 'src\NitroControleLite.ico') + ',0'
    $shortcut.Save()
}
function Test-DevReplay([string]$SourceRoot) {
    $sample = Join-Path $SourceRoot 'logs\NitroSense_Lite_v3.4_20261214_195322_443.txt'
    if (!(Test-Path -LiteralPath $sample)) { Write-Host 'Replay opcional ignorado: log historico ausente.'; return }
    $python = Get-Command python.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$python -or $python.Source -like '*\WindowsApps\*') { Write-Host 'Replay opcional ignorado: Python indisponivel.'; return }
    & $python.Source -I "$SourceRoot\tests\replay.py" $sample
    if ($LASTEXITCODE) { throw 'Replay falhou.' }
}
# Only retire exact duplicate launchers of this checkout, after the native task was verified.
function Test-DevLauncher([string]$Path, [string]$Arguments) {
    if (!$Path) { return $false }
    $Path = [Environment]::ExpandEnvironmentVariables($Path.Trim().Trim('"'))
    $Arguments = ([string]$Arguments).Trim()
    if ($Path -notmatch '^(?i:(?:[A-Z]:\\.*|[^\\/]+))$') {return $false}
    $update = Join-Path $root 'ATUALIZAR_E_TESTAR.cmd'
    $open = Join-Path $root 'src\ABRIR_APP.cmd'
    $script = Join-Path $root 'dev\Testar.ps1'
    if ($Path -in @($update,$open)) { return !$Arguments }
    if ([IO.Path]::GetFileName($Path) -in @('powershell.exe','pwsh.exe','powershell','pwsh')) {
        $pattern = '^(?:(?:-NoProfile|-NonInteractive|-NoLogo|-ExecutionPolicy\s+RemoteSigned)\s+)*-File\s+"?' + [regex]::Escape($script) + '"?$'
        return $Arguments -match $pattern
    }
    if ([IO.Path]::GetFileName($Path) -in @('cmd.exe','cmd')) {
        return $Arguments -match ('^(?:/d\s+)?/c\s+"{0,2}(?:'+[regex]::Escape($update)+'|'+[regex]::Escape($open)+')"{0,2}$')
    }
    return $false
}
function Repair-DevLogin {
    $startup = [Environment]::GetFolderPath('Startup')
    $archive = Join-Path $homeDev ('LoginAnterior\'+[guid]::NewGuid().ToString('N'))
    $shell = New-Object -ComObject WScript.Shell
    foreach ($file in (Get-ChildItem -LiteralPath $startup -Filter '*.lnk' -File)) {
        $shortcut = $shell.CreateShortcut($file.FullName)
        if (Test-DevLauncher $shortcut.TargetPath $shortcut.Arguments) {
            [IO.Directory]::CreateDirectory($archive) | Out-Null
            Move-Item -LiteralPath $file.FullName -Destination $archive
            Write-Host "Atalho de login duplicado guardado em $archive"
        } elseif ($shortcut.TargetPath -match '(?i)(powershell|pwsh|cmd)\.exe$') {
            Write-Warning "Outro atalho de console no login (preservado): $($file.Name)"
        }
    }
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    if (Test-Path -LiteralPath $key) {
        $runKey = Get-Item -LiteralPath $key
        foreach ($valueName in $runKey.GetValueNames()) {
            if (!$valueName) {continue}
            $command = [string]$runKey.GetValue($valueName)
            if ($command -notmatch '^\s*(?:"([^"]+)"|([^"\s]+))\s*(.*)$') {continue}
            $exe = $Matches[1]
            if (!$exe) { $exe = $Matches[2] }
            $params = $Matches[3]
            if (Test-DevLauncher $exe $params) {
                [IO.Directory]::CreateDirectory($archive) | Out-Null
                $saved = Join-Path $archive ([guid]::NewGuid().ToString()+'.clixml')
                [pscustomobject]@{Name=$valueName;Value=$runKey.GetValue($valueName,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames);Kind=$runKey.GetValueKind($valueName).ToString()} | Export-Clixml -LiteralPath $saved
                if ($runKey.GetValue($valueName) -eq $command) {
                    $writeKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Run',$true)
                    try { if ($writeKey.GetValue($valueName) -eq $command) { $writeKey.DeleteValue($valueName) } }
                    finally { $writeKey.Close() }
                    Write-Host "Entrada duplicada de login guardada em $saved"
                }
            } elseif ($exe -match '(?i)(powershell|pwsh|cmd)(\.exe)?$') {
                Write-Warning "Outra entrada de console no login (preservada): $valueName"
            }
        }
    }
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $self = @($identity.User.Value,$identity.Name)
    $own = 'NitroSense Lite - '+$identity.User.Value
    $tasks = Get-ScheduledTask -ErrorAction Stop
    foreach ($task in $tasks) {
        if ($task.State -eq 'Disabled' -or $task.TaskName -eq $own) {continue}
        $login = @($task.Triggers | Where-Object { $_.CimClass.CimClassName -eq 'MSFT_TaskLogonTrigger' })
        if (!$login.Count) {continue}
        foreach ($action in $task.Actions) {
            if (($task.Principal.UserId -in $self) -and $task.Actions.Count -eq 1 -and
                $task.Triggers.Count -eq 1 -and (!$login[0].UserId -or $login[0].UserId -in $self) -and
                (Test-DevLauncher $action.Execute $action.Arguments)) {
                Disable-ScheduledTask -TaskName $task.TaskName -TaskPath $task.TaskPath -ErrorAction Stop | Out-Null
                Write-Host "Tarefa duplicada do atualizador desativada: $($task.TaskName)"
            } elseif ($action.Execute -match '(?i)(powershell|pwsh|cmd)(\.exe)?$' -and $task.Principal.UserId -in $self) {
                Write-Warning "Outra tarefa de console no login (preservada): $($task.TaskName)"
            }
        }
    }
}
function Start-DevBuild($entry) {
    if ($entry.name -notmatch '^NitroSenseLite_v\d+(\.\d+){2,3}_[a-f0-9]{12}_[a-f0-9]{8}\.exe$') { throw 'Nome de build invalido.' }
    $buildDir = Get-DevBuildDirectory $entry
    $exe = Join-Path $buildDir $entry.name
    Assert-DevBuildFiles $entry $buildDir
    $session = (Get-Process -Id $PID).SessionId
    $running = @(Get-Process -Name 'NitroSenseLite_*' -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session })
    if ($running.Count -gt 1) { throw 'Mais de uma instancia encontrada. Confira a bandeja.' }
    $launch = @{ FilePath=$exe; WorkingDirectory=$buildDir; Verb='RunAs'; PassThru=$true }
    if ($running.Count -eq 1) { $launch.ArgumentList = @('--replace', [string]$running[0].Id) }
    if ($Instalar) {
        if ($running.Count -eq 1) { $launch.ArgumentList += '--install-login' }
        else { $launch.ArgumentList = @('--install-login') }
        if ($Inteligente) { $launch.ArgumentList += '--prefer-smart' }
    }
    $prefix = [IO.Path]::GetFileNameWithoutExtension($exe)
    $seen = @(Get-ChildItem -LiteralPath $logs -Filter "${prefix}_*.txt" | Select-Object -ExpandProperty Name)
    Write-Host '[4/4] Confirme a elevacao do aplicativo. Se solicitado, use Sair na bandeja.'
    $proc = Start-Process @launch
    $until = [DateTime]::UtcNow.AddSeconds(100)
    do {
        Start-Sleep -Milliseconds 500
        if ($proc.HasExited) { throw 'A troca nao foi concluida. Confira a instancia anterior e os avisos na bandeja.' }
        $log = Get-ChildItem -LiteralPath $logs -Filter "${prefix}_*.txt" | Where-Object { $_.Name -notin $seen } | Select-Object -First 1
        if ($log) {
            $content = Get-Content -LiteralPath $log.FullName -Encoding UTF8 -Raw
            if ($content -match '\| (START_ERROR|FATAL) \|') { throw "Falha na inicializacao. Consulte $($log.FullName)" }
            if ($Instalar -and $content -match '\| LOGIN_ERROR \|') { throw "Falha ao ativar o login. Consulte $($log.FullName)" }
            if ($content -match '\| DEV_READY \|') {
                if ($Instalar) {
                    if ($content -notmatch '\| LOGIN_TASK \| ENABLED') { throw 'Tarefa nao confirmada.' }
                    Write-Host 'Inicio automatico no login confirmado.' -ForegroundColor Green
                }
                Write-Host "Log: $($log.FullName)"; return
            }
        }
    } while ([DateTime]::UtcNow -lt $until)
    throw 'Inicio nao confirmado. Verifique a bandeja e os logs. Nenhum processo foi forcado a fechar.'
}
function Get-DevBuildDirectory($Entry) {
    if (!$Entry.directory -or $Entry.directory -cnotmatch '^Build-[a-f0-9]{32}$') {
        throw 'A versao anterior nao possui bibliotecas verificadas. Valide uma nova versao antes de voltar.'
    }
    return (Join-Path $homeDev $Entry.directory)
}
function Assert-DevBuildFiles($Entry, [string]$BuildDir) {
    if (!(Test-Path -LiteralPath $BuildDir -PathType Container) -or
        ((Get-Item -LiteralPath $BuildDir -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Pasta do build ausente ou invalida.' }
    foreach ($spec in @(@($Entry.name,$Entry.hash),@('LibreHardwareMonitorLib.dll',$Entry.lhmHash),@('HidSharp.dll',$Entry.hidHash))) {
        $path = Join-Path $BuildDir $spec[0]
        if (!$spec[1] -or !(Test-Path -LiteralPath $path -PathType Leaf) -or
            ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -cne $spec[1]) { throw "Arquivo do build ausente ou alterado: $($spec[0])" }
    }
}
$lock = $null
$worktree = $null
try {
    [IO.Directory]::CreateDirectory($logs) | Out-Null
    $lock = [IO.File]::Open((Join-Path $homeDev 'execucao.lock'),'OpenOrCreate','ReadWrite','None')
    $history = $null
    if (Test-Path -LiteralPath $state) { $history = Get-Content -LiteralPath $state -Raw | ConvertFrom-Json }
    if ($Voltar) {
        if (!$history.previous -and $history.current) {
            Write-Host 'Somente um build confirmado. Reabrindo esse build.'
            $entry = $history.current
        } elseif (!$history.previous) { throw 'Ainda nao ha duas versoes distintas iniciadas por este gerenciador.' }
        else { $entry = $history.previous }
    } else {
        $before = Invoke-DevGit rev-parse HEAD
        $commit = Update-DevTree
        if ($before -ne $commit) {
            # Reload the scripts from the new revision before compiling.
            $lock.Dispose()
            $lock = $null
            $opts = @('-Canal',$Canal)
            if ($Instalar) { $opts += '-Instalar' }
            if ($Inteligente) { $opts += '-Inteligente' }
            if ($Validar) { $opts += '-Validar' }
            & "$PSHOME\powershell.exe" -NoProfile -ExecutionPolicy RemoteSigned -File $PSCommandPath @opts
            exit $LASTEXITCODE
        }
        # Build the newest remote version in a separate worktree when needed.
        $heads = @(Get-DevHeads)
        $snapshot = Get-DevHeadSnapshot $heads
        $candidate = Get-LatestDevCandidate $heads
        $commit = $candidate.Commit
        Write-Host "Ultima candidata GitHub: $($candidate.Version) | $($candidate.Ref) | $commit"
        $buildRoot = $root
        if ((Invoke-DevGit rev-parse HEAD) -cne $commit) {
            $worktree = Join-Path $homeDev ('Candidata-'+[guid]::NewGuid().ToString('N'))
            Invoke-DevGit worktree add --detach $worktree $commit | Out-Host
            $buildRoot = $worktree
        }
        Assert-LatestDevHeads $snapshot
        $assemblyVersion = [string]([xml](Get-Content -LiteralPath "$buildRoot\src\NitroControleLite.manifest" -Raw)).assembly.assemblyIdentity.version
        if ($assemblyVersion -notmatch '^\d+(\.\d+){3}$') { throw 'Manifesto sem versao valida.' }
        if ([version]$assemblyVersion -ne $candidate.Version) { throw 'Versao do checkout diverge da candidata selecionada.' }
        $version = $assemblyVersion -replace '\.0$',''
        $name = 'NitroSenseLite_v{0}_{1}_{2}.exe' -f $version,$commit.Substring(0,12),[guid]::NewGuid().ToString('N').Substring(0,8)
        $directory = 'Build-'+[guid]::NewGuid().ToString('N')
        $buildDir = Join-Path $homeDev $directory
        [IO.Directory]::CreateDirectory($buildDir) | Out-Null
        $file = Join-Path $buildDir $name
        Write-Host "[2/4] Compilando $version ($commit) e testando o diagnostico..."
        & "$buildRoot\tests\Validar.ps1" -SaidaTeste $file
        foreach ($library in @('LibreHardwareMonitorLib.dll','HidSharp.dll')) {
            Copy-Item -LiteralPath (Join-Path $buildRoot "src\lib\$library") -Destination (Join-Path $buildDir $library)
        }
        $actualVersion = [Reflection.AssemblyName]::GetAssemblyName($file).Version.ToString()
        if ($actualVersion -cne $assemblyVersion) { throw "Binario $actualVersion diverge do manifesto $assemblyVersion." }
        Write-Host "Versao real do EXE confirmada: $actualVersion" -ForegroundColor Green
        Write-Host '[3/4] Conferindo testes adicionais e arquivos...'
        Test-DevReplay $buildRoot
        Assert-DevTree
        if ((Invoke-DevGit -C $buildRoot rev-parse HEAD) -cne $commit -or
            (Invoke-DevGit -C $buildRoot status --porcelain --untracked-files=all)) { throw 'Codigo alterado durante a compilacao.' }
        $entry = [pscustomobject]@{name=$name;directory=$directory;commit=$commit;hash=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash;lhmHash=(Get-FileHash -LiteralPath (Join-Path $buildDir 'LibreHardwareMonitorLib.dll') -Algorithm SHA256).Hash;hidHash=(Get-FileHash -LiteralPath (Join-Path $buildDir 'HidSharp.dll') -Algorithm SHA256).Hash}
        Assert-DevBuildFiles $entry $buildDir
        Assert-LatestDevHeads $snapshot
        Install-DevShortcut
        if ($Validar) { Remove-Item -LiteralPath $buildDir -Recurse -Force; Write-Host 'Validacao concluida sem abrir o aplicativo.'; exit 0 }
    }
    if (!$Voltar) { Assert-LatestDevHeads $snapshot }
    Start-DevBuild $entry
    $previous = $history.current
    if ($previous.commit -eq $entry.commit) { $previous = $history.previous }
    $temp = "$state.tmp"
    @{current=$entry;previous=$previous} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $temp -Encoding UTF8
    if (Test-Path -LiteralPath $state) { [IO.File]::Replace($temp,$state,"$state.bak") }
    else { [IO.File]::Move($temp,$state) }
    # Retire only binaries created by this manager, after successful promotion.
    foreach ($old in @($history.current, $history.previous)) {
        if ($old -and $old.name -ne $entry.name -and $old.name -ne $previous.name -and
            $old.name -match '^NitroSenseLite_v\d+(\.\d+){2,3}_[a-f0-9]{12}_[a-f0-9]{8}\.exe$') {
            $unused = Join-Path $homeDev $old.name
            try {
                if ((Test-Path -LiteralPath $unused) -and (Get-FileHash -LiteralPath $unused).Hash -eq $old.hash) {
                    Remove-Item -LiteralPath $unused
                }
            } catch { Write-Warning 'Build antigo mantido em disco.' }
        }
    }
    if ($Instalar) {
        try { Repair-DevLogin }
        catch { Write-Warning "Confira as entradas de login: $($_.Exception.Message)" }
    }
    Write-Host "Inicializacao confirmada: $($entry.name)" -ForegroundColor Green
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
} finally {
    if ($worktree -and (Test-Path -LiteralPath $worktree)) {
        try { Invoke-DevGit worktree remove $worktree | Out-Host }
        catch { Write-Warning 'Checkout de teste preservado; limpeza pendente.' }
    }
    if ($lock) { $lock.Dispose() }
}
