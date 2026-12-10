# Confere a janela de confirmacao SEM alterar nada: abre uma tela, pede uma alteracao (como um
# leitor de tela faria), fotografa a pergunta, CANCELA com Esc e prova que o Windows ficou
# identico e que nada foi para o historico.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-confirmacao.ps1 -Pasta C:\algum\lugar [-Tela perfis]
param(
    [Parameter(Mandatory)][string]$Pasta,
    [ValidateSet('inicializacao', 'perfis', 'personalizado', 'reparo', 'processos', 'desinstalar', 'tarefas', 'privacidade', 'pre-instalados', 'aparencia', 'dns', 'reparos-rede', 'hosts', 'hibernacao', 'drivers', 'componentes')][string]$Tela = 'inicializacao'
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$historicos = (Join-Path $env:LOCALAPPDATA 'TuneBox\history.jsonl'), (Join-Path $env:ProgramData 'TuneBox\history.jsonl')
New-Item -ItemType Directory -Force $Pasta | Out-Null
# A tela do perfil personalizado guarda a escolha nas preferencias do TuneBox: no fim, voltam as de antes.
$prefs = Join-Path $env:LOCALAPPDATA 'TuneBox\settings.json'
$prefsAntes = if (Test-Path $prefs) { Get-Content $prefs -Raw } else { $null }

# O caminho ate cada tela: quantas setas para a direita ate a area e, na lista da area, quantas
# para baixo ate a ferramenta. -1 = a area nao tem lista (Perfis abre direto).
$caminho = @{ inicializacao = @(1, 3); perfis = @(2, 0); personalizado = @(2, 0); reparo = @(4, 2); aparencia = @(3, -1)
    dns = @(5, 0); 'reparos-rede' = @(5, 2); hosts = @(5, 1); hibernacao = @(1, 0); drivers = @(4, 1); componentes = @(4, 0)
    processos = @(0, 0); desinstalar = @(1, 1); 'pre-instalados' = @(1, 2); tarefas = @(1, 4); privacidade = @(2, 1) }

# Tudo o que estas telas poderiam mudar, como texto, para comparar antes e depois.
function Estado {
    $linhas = foreach ($sub in 'Run', 'StartupFolder') {
        $k = Get-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\$sub" -ErrorAction SilentlyContinue
        if ($k) { foreach ($n in ($k.GetValueNames() | Sort-Object)) { "$sub|$n|" + (($k.GetValue($n) | ForEach-Object { $_.ToString('X2') }) -join '') } }
    }
    $valores = @(
        @('HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize', 'EnableTransparency'),
        @('HKCU:\Software\Microsoft\GameBar', 'AutoGameModeEnabled'),
        @('HKCU:\Control Panel\Desktop\WindowMetrics', 'MinAnimate'),
        @('HKCU:\Control Panel\Desktop', 'UserPreferencesMask')
    )
    $linhas += foreach ($v in $valores) { "$($v[1])|" + ((Get-ItemProperty $v[0] -Name $v[1] -ErrorAction SilentlyContinue).($v[1]) -join ' ') }
    # Os ajustes de privacidade da conta.
    $cv = 'HKCU:\Software\Microsoft\Windows\CurrentVersion'
    $privacidade = @(@("$cv\AdvertisingInfo", 'Enabled'), @("$cv\Privacy", 'TailoredExperiencesWithDiagnosticDataEnabled'),
        @("$cv\ContentDeliveryManager", 'SubscribedContent-338389Enabled'), @("$cv\Explorer\Advanced", 'Start_IrisRecommendations'),
        @("$cv\Search", 'BingSearchEnabled'), @("$cv\Explorer\Advanced", 'ShowCopilotButton'))
    $linhas += foreach ($v in $privacidade) { "$($v[1])|" + (Get-ItemProperty $v[0] -Name $v[1] -ErrorAction SilentlyContinue).($v[1]) }
    # 2.0: os ajustes de Aparencia e uso e os novos da Privacidade (da conta e do PC).
    $adv = "$cv\Explorer\Advanced"; $cdm = "$cv\ContentDeliveryManager"
    $ajustes = @(@($adv, 'TaskbarAl'), @($adv, 'ShowTaskViewButton'), @("$cv\Search", 'SearchboxTaskbarMode'),
        @('HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32', '(default)'),
        @($adv, 'ShowSecondsInSystemClock'), @("$adv\TaskbarDeveloperSettings", 'TaskbarEndTask'),
        @('HKCU:\Control Panel\Desktop', 'MenuShowDelay'), @('HKCU:\Control Panel\Mouse', 'MouseSpeed'),
        @('HKCU:\Control Panel\Mouse', 'MouseThreshold1'), @('HKCU:\Control Panel\Mouse', 'MouseThreshold2'),
        @('HKLM:\SOFTWARE\Policies\Microsoft\Dsh', 'AllowNewsAndInterests'),
        @('HKLM:\SYSTEM\CurrentControlSet\Control\CrashControl', 'DisplayParameters'),
        @('HKLM:\SYSTEM\CurrentControlSet\Control\CrashControl', 'DisableEmoticon'),
        @($cdm, 'RotatingLockScreenOverlayEnabled'), @($cdm, 'SubscribedContent-338387Enabled'),
        @($cdm, 'SilentInstalledAppsEnabled'), @($cdm, 'PreInstalledAppsEnabled'), @($cdm, 'OemPreInstalledAppsEnabled'),
        @("$cv\CapabilityAccessManager\ConsentStore\location", 'Value'),
        @('HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI', 'DisableAIDataAnalysis'),
        @('HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization', 'DODownloadMode'))
    $linhas += foreach ($v in $ajustes) { "$($v[0])|$($v[1])|" + (Get-ItemProperty $v[0] -Name $v[1] -ErrorAction SilentlyContinue).($v[1]) }
    $linhas += "menu-classico|$(Test-Path 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}')"
    # 2.0, Rede e reparos: o DNS de cada placa, o arquivo hosts e a pasta de downloads do Update.
    $linhas += foreach ($k in Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces', 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces') {
        "dns|$($k.PSChildName)|" + $k.GetValue('NameServer') }
    $linhas += 'hibernacao|' + (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Power' -Name HibernateEnabled -ErrorAction SilentlyContinue).HibernateEnabled + '|' + (Test-Path "$env:SystemDrive\hiberfil.sys")
    $linhas += 'drivers|' + (Test-Path "$env:ProgramData\TuneBox\drivers-exportados")
    $linhas += 'hosts|' + (Get-FileHash "$env:SystemRoot\System32\drivers\etc\hosts").Hash
    $linhas += 'update|' + (Test-Path "$env:SystemRoot\SoftwareDistribution\Download") + '|' + (Test-Path "$env:SystemRoot\SoftwareDistribution\Download.bak")
    # Os pacotes de aplicativos da conta (o que a tela Apps pre-instalados poderia remover).
    $linhas += 'pacotes|' + ((Get-AppxPackage | ForEach-Object { $_.PackageFullName } | Sort-Object) -join ',')
    $linhas += & "$env:SystemRoot\System32\powercfg.exe" /getactivescheme     # o plano de energia ativo
    # As tarefas agendadas de fora da pasta do Windows: caminho e se estao ligadas.
    $agendador = New-Object -ComObject Schedule.Service; $agendador.Connect()
    function Tarefas($pasta) {
        foreach ($t in $pasta.GetTasks(1)) { if ($t.Path -notlike '\Microsoft\*') { "tarefa|$($t.Path)|$($t.Enabled)" } }
        foreach ($sub in $pasta.GetFolders(0)) { Tarefas $sub }
    }
    $linhas += Tarefas $agendador.GetFolder('\')
    $linhas += foreach ($f in $historicos) { if (Test-Path $f) { "$f|" + (Get-Item $f).Length } else { "$f|nao existe" } }
    $linhas -join "`n"
}
$antes = Estado

$anterior = [Win32]::GetForegroundWindow()
$p = Start-Process $exe -ArgumentList '--sem-admin' -PassThru
Start-Sleep -Seconds 3
$p.Refresh(); $h = $p.MainWindowHandle

function Tecla([byte]$vk, [int]$esperaMs = 900) {
    if ([Win32]::GetForegroundWindow() -ne $h) { [Win32]::Focus($h) | Out-Null; Start-Sleep -Milliseconds 300 }
    if ([Win32]::GetForegroundWindow() -ne $h) { throw 'O TuneBox perdeu o foco; teste interrompido.' }
    [Win32]::Key($vk); Start-Sleep -Milliseconds $esperaMs
}
function Foto([string]$nome) { [Win32]::Snapshot($h, (Join-Path $Pasta "$nome.png")); "foto: $nome" }

# Todos os controles da janela que tem o "padrao" pedido (jeito de acionar) e passam no filtro.
function Controles($padrao, [scriptblock]$filtro) {
    $janela = [System.Windows.Automation.AutomationElement]::FromHandle($h)
    $todos = $janela.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($e in $todos) {
        $p2 = $null
        if ((& $filtro $e) -and $e.Current.IsEnabled -and $e.TryGetCurrentPattern($padrao, [ref]$p2)) { , @($e, $p2) }
    }
}
$Invoke = [System.Windows.Automation.InvokePattern]::Pattern

try {
    [Win32]::Focus($h) | Out-Null; Start-Sleep -Seconds 2
    $direita, $baixo = $caminho[$Tela]
    for ($i = 0; $i -lt $direita; $i++) { Tecla ([Win32]::VK_RIGHT) 400 }
    Tecla ([Win32]::VK_RETURN) 1500                    # abre a area
    if ($baixo -ge 0) {
        for ($i = 0; $i -lt $baixo; $i++) { Tecla ([Win32]::VK_DOWN) 400 }
        Tecla ([Win32]::VK_RETURN) 600                 # abre a ferramenta, na lista
    }
    Start-Sleep -Milliseconds 2000

    if ($Tela -eq 'inicializacao') {
        $alvo = @(Controles ([System.Windows.Automation.TogglePattern]::Pattern) { param($e) $e.Current.Name -like 'Abrir * junto com o Windows' })[0]
        if (-not $alvo) { throw 'Nao achei nenhum interruptor que possa ser mexido.' }
        "interruptor: $($alvo[0].Current.Name)"
        $alvo[1].Toggle()
    }
    elseif ($Tela -eq 'perfis') {
        # Escolhe o primeiro perfil que mudaria alguma coisa (so entao o botao Aplicar fica ligado).
        $botao = $null
        $opcoes = Controles ([System.Windows.Automation.SelectionItemPattern]::Pattern) { param($e) $e.Current.ControlType -eq [System.Windows.Automation.ControlType]::RadioButton }
        foreach ($opcao in $opcoes) {
            $opcao[1].Select(); Start-Sleep -Milliseconds 600
            $botao = @(Controles $Invoke { param($e) $e.Current.Name -eq 'Aplicar este perfil' })[0]
            if ($botao) { "perfil: $($opcao[0].Current.Name)"; break }
        }
        if (-not $botao) { throw 'Nenhum perfil mudaria alguma coisa neste PC.' }
        Foto 'previa'
        $botao[1].Invoke()
    }
    elseif ($Tela -eq 'personalizado') {
        # Marca "Personalizado"; se os ajustes dele forem iguais aos do PC (botao Aplicar desligado),
        # troca um deles. Isso so mexe na preferencia do TuneBox, nao no Windows.
        $opcao = @(Controles ([System.Windows.Automation.SelectionItemPattern]::Pattern) { param($e) $e.Current.Name -like 'Personalizado.*' })[0]
        if (-not $opcao) { throw 'Nao achei a opcao Personalizado.' }
        $opcao[1].Select(); Start-Sleep -Milliseconds 800
        $botao = @(Controles $Invoke { param($e) $e.Current.Name -eq 'Aplicar este perfil' })[0]
        if (-not $botao) {
            $caixa = @(Controles ([System.Windows.Automation.TogglePattern]::Pattern) { param($e) $e.Current.Name -eq 'Modo de Jogo' })[0]
            if (-not $caixa) { throw 'Nao achei a caixa Modo de Jogo.' }
            $caixa[1].Toggle(); Start-Sleep -Milliseconds 800
            $botao = @(Controles $Invoke { param($e) $e.Current.Name -eq 'Aplicar este perfil' })[0]
        }
        if (-not $botao) { throw 'O botao Aplicar nao ligou depois de mudar um ajuste.' }
        Foto 'previa'
        $botao[1].Invoke()
    }
    elseif ($Tela -eq 'privacidade') {
        $alvo = @(Controles ([System.Windows.Automation.TogglePattern]::Pattern) { param($e) $e.Current.Name -like 'Identificador de an*' })[0]
        if (-not $alvo) { throw 'Nao achei o interruptor do identificador de anuncios.' }
        "interruptor: $($alvo[0].Current.Name)"
        $alvo[1].Toggle()
    }
    elseif ($Tela -eq 'aparencia') {
        $alvo = @(Controles ([System.Windows.Automation.TogglePattern]::Pattern) { param($e) $e.Current.Name -like 'Segundos no rel*' })[0]
        if (-not $alvo) { throw 'Nao achei o interruptor dos segundos no relogio.' }
        "interruptor: $($alvo[0].Current.Name)"
        $alvo[1].Toggle()
    }
    elseif ($Tela -in 'dns', 'reparos-rede', 'hibernacao', 'drivers') {
        $nome = @{ dns = 'Usar Cloudflare'; 'reparos-rede' = 'Redefinir o Windows Update'; hibernacao = '*a hiberna*o'; drivers = 'Copiar os drivers' }[$Tela]
        $botao = @(Controles $Invoke { param($e) $e.Current.Name -like $nome })[0]
        if (-not $botao) { throw "Nao achei o botao $nome." }
        "botao: $($botao[0].Current.Name)"
        $botao[1].Invoke()
    }
    elseif ($Tela -eq 'componentes') {
        # Marca o DirectX (so na tela) e pede para instalar; a confirmacao e cancelada.
        $caixa = @(Controles ([System.Windows.Automation.TogglePattern]::Pattern) { param($e) $e.Current.Name -like 'DirectX*' })[0]
        if (-not $caixa) { throw 'Nao achei a caixa do DirectX.' }
        $caixa[1].Toggle()
        Start-Sleep -Milliseconds 300
        $botao = @(Controles $Invoke { param($e) $e.Current.Name -eq 'Instalar os marcados' })[0]
        "botao: $($botao[0].Current.Name)"
        $botao[1].Invoke()
    }
    elseif ($Tela -eq 'hosts') {
        # Acrescenta um comentario so na caixa de texto (o arquivo nao e tocado) para o Gravar ter o que gravar.
        $caixa = @(Controles ([System.Windows.Automation.ValuePattern]::Pattern) { param($e) $e.Current.Name -eq 'Conteúdo do arquivo hosts' -or $e.Current.Name -like 'Conte*do do arquivo hosts' })[0]
        if (-not $caixa) { throw 'Nao achei a caixa do hosts.' }
        $caixa[1].SetValue($caixa[1].Current.Value + "`r# teste do conferir-confirmacao")
        $botao = @(Controles $Invoke { param($e) $e.Current.Name -eq 'Gravar o arquivo hosts' })[0]
        "botao: $($botao[0].Current.Name)"
        $botao[1].Invoke()
    }
    elseif ($Tela -eq 'pre-instalados') {
        $botao = @(Controles $Invoke { param($e) $e.Current.Name -like 'Remover: *' })[0]
        if (-not $botao) { throw 'Nenhum aplicativo da lista esta instalado nesta conta.' }
        "botao: $($botao[0].Current.Name)"
        $botao[1].Invoke()
    }
    elseif ($Tela -eq 'tarefas') {
        $alvo = @(Controles ([System.Windows.Automation.TogglePattern]::Pattern) { param($e) $e.Current.Name -like 'Tarefa *' })[0]
        if (-not $alvo) { throw 'Nao achei nenhuma tarefa que possa ser mexida.' }
        "interruptor: $($alvo[0].Current.Name)"
        $alvo[1].Toggle()
    }
    elseif ($Tela -in 'processos', 'desinstalar') {
        # O primeiro botao da lista: "Encerrar: programa" ou "Desinstalar: aplicativo".
        $prefixo = if ($Tela -eq 'processos') { 'Encerrar: *' } else { 'Desinstalar: *' }
        if ($Tela -eq 'desinstalar') { Start-Sleep -Seconds 10 }   # o winget demora a responder
        $botao = @(Controles $Invoke { param($e) $e.Current.Name -like $prefixo })[0]
        if (-not $botao) { throw "Nao achei nenhum botao '$prefixo'." }
        "botao: $($botao[0].Current.Name)"
        $alvoNome = $botao[0].Current.Name -replace '^[^:]+: ', ''
        $botao[1].Invoke()
    }
    else {
        $botao = @(Controles $Invoke { param($e) $e.Current.Name -like 'Rodar: *sfc*' })[0]
        if (-not $botao) { throw 'Nao achei o botao Rodar do sfc.' }
        "botao: $($botao[0].Current.Name)"
        $botao[1].Invoke()
    }

    Start-Sleep -Milliseconds 1500
    Foto 'confirmacao'
    Tecla ([Win32]::VK_ESCAPE) 1500      # Esc = Cancelar
    Foto 'depois-de-cancelar'
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue
    [Win32]::Focus($anterior) | Out-Null
    Start-Sleep -Milliseconds 500
    if ($null -ne $prefsAntes) { Set-Content $prefs $prefsAntes -NoNewline -Encoding utf8 } else { Remove-Item $prefs -ErrorAction SilentlyContinue }
}

"Windows e historico identicos depois de cancelar: $($antes -eq (Estado))"
# O programa que a tela ofereceu encerrar tem de continuar aberto.
if ($Tela -eq 'processos') { "O programa '$alvoNome' continua aberto: $([bool](Get-Process -Name $alvoNome -ErrorAction SilentlyContinue))" }
