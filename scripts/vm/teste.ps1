# Roda DENTRO da maquina virtual (pela fila, como administrador, na area de trabalho). Abre o
# TuneBox, CONFIRMA as acoes de verdade e confere o Windows antes e depois. Nunca rode no PC de
# verdade: este script altera o sistema. Quem chama e o scripts\testar-na-vm.ps1.
# Cada conferencia vira uma linha "PASSOU|..." ou "FALHOU|..." em <Saida>\resultado.txt.
param(
    [Parameter(Mandatory)][ValidateSet('ajustes-maquina', 'dns', 'reparos', 'hosts', 'hibernacao', 'drivers', 'componentes',
        'aparencia-conta', 'limpeza', 'inicializacao', 'perfis', 'reparo', 'recusar-admin', 'abrir', 'ponto', 'widgets', 'falha-historico', 'seguranca', 'fotos', 'seguranca2', 'id-copiado', 'tarefas', 'winget', 'winget-falhas', 'instalador')][string]$Teste,
    [Parameter(Mandatory)][string]$Saida
)
$ErrorActionPreference = 'Stop'
if ($env:COMPUTERNAME -notlike 'TBTESTE*') { throw 'Este script so roda na maquina virtual de testes.' }
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$exe = 'C:\TuneBox\app\TuneBox.App.exe'
New-Item -ItemType Directory -Force $Saida | Out-Null
$resultado = Join-Path $Saida 'resultado.txt'
Set-Content $resultado "teste: $Teste ($(Get-Date -Format 'dd/MM/yyyy HH:mm'))"
$script:falhas = 0
$UIA = [System.Windows.Automation.AutomationElement]
$Invoke = [System.Windows.Automation.InvokePattern]::Pattern
$Toggle = [System.Windows.Automation.TogglePattern]::Pattern
$Valor = [System.Windows.Automation.ValuePattern]::Pattern

function Ok([bool]$cond, [string]$texto) {
    $linha = $(if ($cond) { 'PASSOU' } else { $script:falhas++; 'FALHOU' }) + "|$texto"
    Add-Content $resultado $linha; $linha
}
function Nota([string]$texto) { Add-Content $resultado "NOTA|$texto"; "NOTA|$texto" }
function Reg($k, $n) { (Get-ItemProperty $k -Name $n -ErrorAction SilentlyContinue).$n }
function Esperar([scriptblock]$cond, [int]$s = 30) {
    $fim = (Get-Date).AddSeconds($s)
    while ((Get-Date) -lt $fim) { if (& $cond) { return $true }; Start-Sleep -Milliseconds 500 }
    return $false
}

# ---------- a janela do TuneBox ----------
function Abrir {
    Get-Process TuneBox.App -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500
    $script:p = Start-Process $exe -PassThru
    if (-not (Esperar { $script:p.Refresh(); $script:p.MainWindowHandle -ne 0 } 40)) { throw 'O TuneBox nao abriu.' }
    $script:h = $script:p.MainWindowHandle
    Start-Sleep -Seconds 3
    [Win32]::Focus($script:h) | Out-Null
}
function Fechar { Get-Process TuneBox.App -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 800 }
function Tecla([byte]$vk, [int]$ms = 700) {
    if ([Win32]::GetForegroundWindow() -ne $script:h) { [Win32]::Focus($script:h) | Out-Null; Start-Sleep -Milliseconds 300 }
    [Win32]::Key($vk); Start-Sleep -Milliseconds $ms
}
# Setas ate a area e, na lista dela, ate a ferramenta (-1 = a area abre direto).
function Ir([int]$direita, [int]$baixo) {
    for ($i = 0; $i -lt $direita; $i++) { Tecla ([Win32]::VK_RIGHT) 400 }
    Tecla ([Win32]::VK_RETURN) 1500
    if ($baixo -ge 0) { for ($i = 0; $i -lt $baixo; $i++) { Tecla ([Win32]::VK_DOWN) 400 }; Tecla ([Win32]::VK_RETURN) 600 }
    Start-Sleep -Seconds 2
}
$Telas = @{ processos = @(0, 0); limpeza = @(1, 0); desinstalar = @(1, 1); inicializacao = @(1, 3); tarefas = @(1, 4); perfis = @(2, 0); privacidade = @(2, 1)
    aparencia = @(3, -1); atualizacoes = @(4, 0); drivers = @(4, 1); reparo = @(4, 2)
    dns = @(5, 0); reparos = @(5, 2); hosts = @(5, 1) }
function Tela([string]$nome) { Abrir; Ir $Telas[$nome][0] $Telas[$nome][1] }

function Todos { $UIA::FromHandle($script:h).FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) }
function Achar($padrao, [string]$nome) {
    foreach ($e in Todos) {
        $x = $null
        if ($e.Current.Name -like $nome -and $e.Current.IsEnabled -and $e.TryGetCurrentPattern($padrao, [ref]$x)) { return , @($e, $x) }
    }
    $null
}
function Texto([string]$padrao) { foreach ($e in Todos) { if ($e.Current.Name -like $padrao) { return $e.Current.Name } }; $null }
function Esperar-Texto([string]$padrao, [int]$s = 60) { Esperar { $null -ne (Texto $padrao) } $s }
function Acionar([string]$nome) {
    $c = Achar $Invoke $nome
    if (-not $c) { throw "Nao achei o botao '$nome'." }
    $c[1].Invoke(); Start-Sleep -Milliseconds 800
}
function Alternar([string]$nome) {
    $c = Achar $Toggle $nome
    if (-not $c) { throw "Nao achei o interruptor '$nome'." }
    $c[1].Toggle(); Start-Sleep -Milliseconds 800
}
function Ligado([string]$nome) { $c = Achar $Toggle $nome; $c -and $c[1].Current.ToggleState -eq 'On' }

# Na janela de confirmacao, aperta o botao que NAO e o Cancelar. Fotografa antes.
function Confirmar([string]$foto) {
    if (-not (Esperar { $null -ne (Achar $Invoke 'Cancelar') } 20)) { throw 'A confirmacao nao apareceu.' }
    Start-Sleep -Milliseconds 600
    if ($foto) { Foto $foto }
    $cancelar = (Achar $Invoke 'Cancelar')[0]
    $pai = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($cancelar)
    foreach ($b in $pai.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)) {
        $x = $null
        if ($b.Current.Name -ne 'Cancelar' -and $b.TryGetCurrentPattern($Invoke, [ref]$x)) { "confirmou: $($b.Current.Name)"; $x.Invoke(); Start-Sleep -Seconds 2; return }
    }
    throw 'Nao achei o botao de confirmar.'
}
function Foto([string]$nome) { [Win32]::Snapshot($script:h, (Join-Path $Saida "$nome.png")) }
# A tela inteira (barra de tarefas, outras janelas).
function Foto-Tela([string]$nome) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $bmp.Save((Join-Path $Saida "$nome.png")); $g.Dispose(); $bmp.Dispose()
}
Add-Type -AssemblyName System.Windows.Forms

# Roda um programa pela conta comum (tarefa sem privilegio) e devolve o codigo de saida.
function Comum([string]$programa, [string]$argumentos) {
    $t = Register-ScheduledTask TbComum -Force -Action (New-ScheduledTaskAction $programa $argumentos) -Principal (New-ScheduledTaskPrincipal -UserId "$env:COMPUTERNAME\$env:USERNAME" -LogonType Interactive -RunLevel Limited)
    Start-ScheduledTask TbComum; Start-Sleep -Seconds 4
    Esperar { (Get-ScheduledTask TbComum).State -ne 'Running' } 300 | Out-Null
    $r = (Get-ScheduledTaskInfo TbComum).LastTaskResult
    Unregister-ScheduledTask TbComum -Confirm:$false
    $r
}
# O winget 1.30.320, o mesmo do PC do Julio: so ele recusa, como administrador, atualizar um pacote
# da conta (no 1.29 passa). Vem da pagina oficial da Microsoft no GitHub, com a impressao digital
# conferida; o Windows confere a assinatura ao instalar. So aqui na VM.
function Winget-Novo {
    $ProgressPreference = 'SilentlyContinue'
    $site = 'https://github.com/microsoft/winget-cli/releases/download/v1.30.320'
    foreach ($a in @('DesktopAppInstaller_Dependencies.zip', '30201a7a84d2204ec2f22729794f86f726cde5c6f33437d1e54a2bc113b500a0'),
                   @('Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle', 'b2e5161a4e767b18965712a709ddb1b9c01e277a315deb0e125637fa2e627a3c')) {
        Invoke-WebRequest "$site/$($a[0])" -OutFile "$env:TEMP\$($a[0])" -UseBasicParsing
        if ((Get-FileHash "$env:TEMP\$($a[0])").Hash -ne $a[1]) { throw "$($a[0]) baixado nao confere." }
    }
    Expand-Archive "$env:TEMP\DesktopAppInstaller_Dependencies.zip" "$env:TEMP\winget-pecas" -Force
    $pecas = (Get-ChildItem "$env:TEMP\winget-pecas\x64" -Include *.appx, *.msix -Recurse).FullName
    Add-AppxPackage "$env:TEMP\Microsoft.DesktopAppInstaller_8wekyb3d8bbwe.msixbundle" -DependencyPath $pecas -ForceApplicationShutdown
    Start-Sleep -Seconds 10
    (Get-AppxPackage Microsoft.DesktopAppInstaller).InstallLocation + '\winget.exe'
}

# Desfaz pelo Historico a entrada mais recente cujo titulo combina com o padrao.
function Desfazer([string]$titulo) {
    Abrir
    Acionar 'Hist*rico do que o TuneBox alterou'
    Start-Sleep -Seconds 2
    Acionar "Desfazer: $titulo"
    Confirmar
    Start-Sleep -Seconds 3
}
$historico = Join-Path $env:LOCALAPPDATA 'TuneBox\history.jsonl'
function Historico-Tem([string]$padrao) { (Test-Path $historico) -and [bool](Select-String -Path $historico -Pattern $padrao -SimpleMatch -Quiet) }

function Plantar($obj) { New-Item -ItemType Directory -Force (Split-Path $historico) | Out-Null; Add-Content $historico ($obj | ConvertTo-Json -Compress) -Encoding UTF8 }
# R2-2: grava o hosts de verdade (registro no Historico protegido) e planta na conta um registro com o
# MESMO Id e o texto do atacante. Devolve o registro verdadeiro.
function Ataque-IdCopiado {
    Tela hosts
    $caixa = Achar $Valor 'Conte*do do arquivo hosts'
    $caixa[1].SetValue($caixa[1].Current.Value + "`r0.0.0.0 exemplo-tunebox.test")
    Acionar 'Gravar o arquivo hosts'; Confirmar
    Start-Sleep -Seconds 2
    $legit = Get-Content "$env:ProgramData\TuneBox\history.jsonl" -ErrorAction SilentlyContinue | ForEach-Object { $_ | ConvertFrom-Json } | Where-Object ActionId -eq 'rede.hosts-salvar' | Select-Object -Last 1
    Ok ([bool]$legit) 'o registro verdadeiro do hosts esta no Historico protegido'
    if (-not $legit) { return $null }
    Plantar ([ordered]@{ Id = $legit.Id; WhenUtc = (Get-Date).ToUniversalTime().ToString('o'); ActionId = 'rede.hosts-salvar'
        Title = 'Hosts com Id copiado (plantado)'; Detail = 'x'; UndoData = "6.6.6.6 banco-tunebox.test`r`n"; Undoes = $null })
    Abrir
    Acionar 'Hist*rico do que o TuneBox alterou'
    Start-Sleep -Seconds 2
    Foto 'historico-id-copiado'
    Ok (-not (Achar $Invoke 'Desfazer: *plantado*')) 'R2-2: o registro com Id copiado NAO ganha Desfazer'
    $legit
}

# ---------- os testes ----------
try {
    switch ($Teste) {
        'abrir' {
            Abrir; Foto 'home'
            Ok ((Texto 'TuneBox*') -notlike '*sem administrador*') 'o app abre como administrador na VM'
        }

        'ajustes-maquina' {
            $dsh = 'HKLM:\SOFTWARE\Policies\Microsoft\Dsh'; $cc = 'HKLM:\SYSTEM\CurrentControlSet\Control\CrashControl'
            $ai = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; $do = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization'
            Nota "antes: widgets=$(Reg $dsh AllowNewsAndInterests) tela-azul=$(Reg $cc DisplayParameters)/$(Reg $cc DisableEmoticon) recall=$(Reg $ai DisableAIDataAnalysis) entrega=$(Reg $do DODownloadMode)"
            Tela aparencia
            Alternar 'Tela azul detalhada'; Confirmar
            Ok ((Reg $cc DisplayParameters) -eq 1 -and (Reg $cc DisableEmoticon) -eq 1) 'Tela azul detalhada: DisplayParameters = 1 e DisableEmoticon = 1'
            Foto 'aparencia-depois'
            Tela privacidade
            Alternar 'Recall*'; Confirmar 'recall-confirmacao'
            Ok ((Reg $ai DisableAIDataAnalysis) -eq 1) 'Recall desligado: DisableAIDataAnalysis = 1'
            Alternar 'Enviar atualiza*es a outros PCs'; Confirmar
            Ok ((Reg $do DODownloadMode) -eq 0) 'Otimizacao de Entrega desligada: DODownloadMode = 0'
            Foto 'privacidade-depois'
            Desfazer '*Tela azul*'
            Ok ($null -eq (Reg $cc DisplayParameters) -and $null -eq (Reg $cc DisableEmoticon)) 'Desfazer a tela azul pelo Historico: os dois valores saem'
            Desfazer '*Recall*'
            Ok ($null -eq (Reg $ai DisableAIDataAnalysis)) 'Desfazer o Recall pelo Historico: o valor sai'
            Foto 'historico'
            $copias = @(Get-ChildItem (Join-Path $env:LOCALAPPDATA 'TuneBox\registro') -Filter '*.reg' -ErrorAction SilentlyContinue)
            Ok ($copias.Count -ge 4) "copias .reg do registro gravadas: $($copias.Count)"
            if ($copias) { Copy-Item $copias[0].FullName (Join-Path $Saida 'exemplo.reg') }
        }

        'dns' {
            $placa = Get-NetAdapter | Where-Object Status -eq 'Up' | Select-Object -First 1
            $antes = (Get-DnsClientServerAddress -InterfaceIndex $placa.ifIndex -AddressFamily IPv4).ServerAddresses -join ','
            Nota "placa $($placa.Name), DNS antes: $antes"
            Tela dns; Foto 'tela'
            Acionar 'Usar Cloudflare'; Confirmar 'confirmacao'
            Esperar-Texto '*feito*' 60 | Out-Null
            $depois = (Get-DnsClientServerAddress -InterfaceIndex $placa.ifIndex -AddressFamily IPv4).ServerAddresses -join ','
            Ok ($depois -eq '1.1.1.1,1.0.0.1') "Usar Cloudflare: DNS = $depois"
            Ok ([bool](Resolve-DnsName microsoft.com -ErrorAction SilentlyContinue)) 'a internet continua resolvendo nomes'
            Foto 'depois'
            Acionar 'Limpar o cache'; Confirmar
            Ok (Esperar-Texto 'Limpar o cache de DNS: feito.' 30) 'Limpar o cache de DNS: feito'
            Desfazer '*DNS Cloudflare*'
            $volta = (Get-DnsClientServerAddress -InterfaceIndex $placa.ifIndex -AddressFamily IPv4).ServerAddresses -join ','
            $reg = Reg "HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\$($placa.InterfaceGuid)" NameServer
            Ok ([string]::IsNullOrEmpty($reg)) "Desfazer pelo Historico: o DNS fixo sai (NameServer='$reg'; em uso: $volta)"
        }

        'reparos' {
            Tela reparos
            Acionar 'Reparar a rede'; Confirmar 'rede-confirmacao'
            Ok (Esperar-Texto '*Reparar a rede: feito*' 120) "Reparar a rede: $(Texto '*Reparar a rede:*')"
            Ok ([bool](Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Services\WinSock2\Parameters' -ErrorAction SilentlyContinue)) 'o Winsock continua no registro'
            Acionar 'Redefinir o Windows Update'; Confirmar 'update-confirmacao'
            # Logo depois de ligar, o Windows Update pode estar usando a pasta. Ai a mensagem tem de pedir
            # para esperar, os servicos tem de ter voltado, e tentar de novo mais tarde tem de funcionar.
            for ($vez = 1; $vez -le 4; $vez++) {
                Esperar { (Texto 'Redefinir o Windows Update: feito.') -or (Texto '*Windows Update: n*o foi poss*vel*') } 300 | Out-Null
                $falhou = Texto '*Windows Update: n*o foi poss*vel*'
                if (-not $falhou) { break }
                Foto "update-falhou-$vez"
                Ok ($falhou -like '*Espere alguns minutos e tente de novo*') "vez ${vez}: $falhou"
                Ok ((Get-Service cryptsvc).Status -eq 'Running') 'mesmo com a falha, a Criptografia voltou a rodar'
                Start-Sleep -Seconds 180
                Tela reparos; Acionar 'Redefinir o Windows Update'; Confirmar
            }
            Ok ([bool](Texto 'Redefinir o Windows Update: feito.')) "Redefinir o Windows Update: feito (na vez $vez)"
            Ok (Test-Path "$env:SystemRoot\SoftwareDistribution\Download.bak") 'a pasta Download virou Download.bak'
            Ok (Test-Path "$env:SystemRoot\SoftwareDistribution\Download") 'o Windows Update recriou a pasta Download (ou ela foi refeita)'
            Ok ((Get-Service bits).Status -eq 'Running' -and (Get-Service cryptsvc).Status -eq 'Running') 'BITS e Criptografia voltaram a rodar'
            Acionar 'Reparar o winget'; Confirmar 'winget-confirmacao'
            $ok = Esperar-Texto 'Reparar o winget: *' 600
            Ok ((Texto 'Reparar o winget: *') -like '*feito.') "Reparar o winget: $(Texto 'Reparar o winget: *')"
            Foto 'depois'
            $wg = "$env:LOCALAPPDATA\Microsoft\WindowsApps\winget.exe"
            Ok ((Test-Path $wg) -and (& $wg --version) -match '^v') "o winget responde depois: $(& $wg --version 2>&1)"
        }

        'hosts' {
            $arq = "$env:SystemRoot\System32\drivers\etc\hosts"
            $antes = Get-Content $arq -Raw
            Tela hosts
            $caixa = Achar $Valor 'Conte*do do arquivo hosts'
            $caixa[1].SetValue($caixa[1].Current.Value + "`r0.0.0.0 exemplo-tunebox.test")
            Acionar 'Gravar o arquivo hosts'; Confirmar 'confirmacao'
            Start-Sleep -Seconds 2
            Ok ((Get-Content $arq -Raw) -match '0\.0\.0\.0 exemplo-tunebox\.test') 'a linha nova foi gravada no hosts'
            Ok ((Get-Content $arq -Raw) -match "`r`n") 'o arquivo continua com quebras de linha do Windows'
            $copias = @(Get-ChildItem "$env:LOCALAPPDATA\TuneBox\hosts" -ErrorAction SilentlyContinue)
            Ok ($copias.Count -ge 1 -and (Get-Content $copias[0].FullName -Raw) -eq $antes) 'a copia de antes ficou em %LocalAppData%\TuneBox\hosts, igual ao original'
            Ok ((Resolve-DnsName exemplo-tunebox.test -ErrorAction SilentlyContinue).IPAddress -contains '0.0.0.0') 'o Windows usa a linha nova (exemplo-tunebox.test -> 0.0.0.0)'
            Foto 'depois'
            Desfazer '*hosts*'
            Ok ((Get-Content $arq -Raw) -eq $antes) 'Desfazer pelo Historico: o hosts voltou igual ao de antes'
        }

        'hibernacao' {
            $pw = 'HKLM:\SYSTEM\CurrentControlSet\Control\Power'
            $f = "$env:SystemDrive\hiberfil.sys"
            function Estado { "ligada=$(Reg $pw HibernateEnabled) arquivo=$(if (Test-Path $f -PathType Leaf) { [math]::Round((Get-Item $f -Force).Length / 1GB, 2) } else { 'nao' }) GB" }
            Nota "antes: $(Estado)"
            if ((Reg $pw HibernateEnabled) -ne 1) { try { powercfg /hibernate on 2>&1 | Out-Null } catch { }; Nota "tentei ligar antes pelo powercfg: $(Estado)" }
            Tela limpeza; Foto 'tela'
            if ($null -eq (Reg $pw HibernateEnabled)) {
                # A VM do Hyper-V nao tem hibernacao ("o firmware do sistema nao oferece suporte").
                $b = $null; foreach ($e in Todos) { if ($e.Current.Name -like '*hiberna*o' -and $e.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button) { $b = $e; break } }
                Ok ($b -and -not $b.Current.IsEnabled -and (Texto '*n*o informou*hiberna*')) 'sem hibernacao no PC: o botao fica desligado e a tela avisa'
                Nota 'sem prova na VM: desligar e ligar a hibernacao (o Hyper-V nao oferece hibernacao a maquina)'
                break
            }
            Acionar 'Desligar a hiberna*o'; Confirmar 'desligar-confirmacao'
            Start-Sleep -Seconds 3
            Ok ((Reg $pw HibernateEnabled) -eq 0 -and -not (Test-Path $f)) "Desligar: $(Estado)"
            Tela limpeza
            Acionar 'Ligar a hiberna*o'; Confirmar
            Start-Sleep -Seconds 3
            Ok ((Reg $pw HibernateEnabled) -eq 1 -and (Test-Path $f)) "Ligar: $(Estado)"
            Desfazer '*hiberna*'
            Ok ((Reg $pw HibernateEnabled) -eq 0) "Desfazer o Ligar pelo Historico desliga de novo: $(Estado)"
        }

        'drivers' {
            New-Item -ItemType Directory -Force C:\Backup | Out-Null
            Tela drivers
            Acionar 'Copiar os drivers'; Confirmar 'confirmacao'
            # A janela de escolher pasta do Windows.
            $picker = $null
            $ok = Esperar {
                # Pode ser filha da area de trabalho ou da janela do app: procura em toda a arvore.
                $cond = New-Object System.Windows.Automation.AndCondition (
                    (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), 'Selecionar pasta'),
                    (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty), ([System.Windows.Automation.ControlType]::Window)))
                $script:picker = $UIA::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
                $null -ne $script:picker } 180
            Foto-Tela 'janela-de-pasta'
            Ok $ok 'a janela de escolher pasta abre com o app como administrador'
            if ($ok) {
                # A janela abre com o cursor no campo "Pasta:": digita o caminho pelo teclado.
                Start-Sleep -Seconds 2; [System.Windows.Forms.SendKeys]::SendWait('C:\Backup'); Start-Sleep -Seconds 1
                $botao = $script:picker.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
                    Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and $_.Current.AutomationId -eq '1' } | Select-Object -First 1   # 1 = o botao OK das janelas do Windows
                if (-not $botao) {
                    $script:picker.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
                        Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button } |
                        ForEach-Object { "botao na janela: '$($_.Current.Name)' id='$($_.Current.AutomationId)'" }
                    # Sem o botao: Enter entra na pasta; Tab vai ao "Selecionar pasta" e o espaco aperta.
                    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Seconds 2
                    [System.Windows.Forms.SendKeys]::SendWait('{TAB}'); Start-Sleep -Milliseconds 500
                    [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep -Seconds 2
                    Foto-Tela 'depois-de-escolher'
                }
                else { "botao: $($botao.Current.Name)" }
                if ($botao) { $y = $null; $botao.TryGetCurrentPattern($Invoke, [ref]$y) | Out-Null; $y.Invoke() }
                $fim = Esperar-Texto '*Pasta: C:\Backup*' 300
                Foto 'depois'
                $pasta = Get-ChildItem C:\Backup -Directory | Select-Object -First 1
                $infs = @(Get-ChildItem $pasta.FullName -Recurse -Filter *.inf -ErrorAction SilentlyContinue)
                $oem = @(Get-ChildItem "$env:SystemRoot\INF\oem*.inf").Count
                Ok ($fim -and $infs.Count -ge 1) "a copia ficou em $($pasta.FullName): $($infs.Count) .inf (oem*.inf instalados: $oem). Tela: $(Texto '*Pasta: C:\Backup*')"
            }
        }

        'tarefas' {
            # 2.1: ligar e desligar tarefas de outros programas, e o ataque ao Desfazer delas.
            $svc = New-Object -ComObject Schedule.Service; $svc.Connect()
            $def = $svc.NewTask(0); $acao = $def.Actions.Create(0); $acao.Path = "$env:SystemRoot\System32\notepad.exe"
            $svc.GetFolder('\').RegisterTaskDefinition('BraveUpdateTeste', $def, 6, 'SYSTEM', $null, 5, 'D:P(A;;FA;;;BA)(A;;FA;;;SY)') | Out-Null
            function Estado([string]$t = 'BraveUpdateTeste') { "$((Get-ScheduledTask -TaskName $t).State)" }
            $protegido = "$env:ProgramData\TuneBox\history.jsonl"

            Tela tarefas; Start-Sleep -Seconds 3; Foto 'tela'
            Ok ($null -ne (Achar $Toggle 'Tarefa BraveUpdateTeste')) 'como administrador, o interruptor da tarefa de outro programa esta ligado'
            Ok (-not (Achar $Toggle 'Tarefa Scheduled Start')) 'nenhuma tarefa do Windows tem interruptor'
            Alternar 'Tarefa BraveUpdateTeste'; Confirmar 'confirmacao'; Start-Sleep -Seconds 2; Foto 'desligada'
            Ok ((Estado) -eq 'Disabled') "a tarefa foi desligada no Windows ($(Estado))"
            Ok ((Select-String -Path $protegido -Pattern 'tarefas.alternar-admin' -SimpleMatch -Quiet) -eq $true) 'o estado de antes esta no Historico protegido'
            Ok (-not (Historico-Tem 'BraveUpdateTeste')) 'e nao no Historico da conta'
            Desfazer '*BraveUpdateTeste*'; Foto 'desfeita'
            Ok ((Estado) -eq 'Ready') "Desfazer pelo Historico: a tarefa voltou a ficar ligada ($(Estado))"

            # Os ataques: um programa comum escreve no Historico da conta.
            $alvoWin = Get-ScheduledTask -TaskPath '\Microsoft\Windows\Defrag\' -TaskName ScheduledDefrag
            $antesWin = "$($alvoWin.State)"
            $legit = Get-Content $protegido | ForEach-Object { $_ | ConvertFrom-Json } | Where-Object ActionId -eq 'tarefas.alternar-admin' | Select-Object -First 1
            $n = 0
            foreach ($a in @(
                @('tarefas.alternar-admin', '{"Path":"\\BraveUpdateTeste","Enabled":false}', [guid]::NewGuid().ToString()),
                @('tarefas.alternar-admin', '{"Path":"\\BraveUpdateTeste","Enabled":false}', $legit.Id),
                @('tarefas.alternar', '{"Path":"\\BraveUpdateTeste","Enabled":false}', [guid]::NewGuid().ToString()),
                @('tarefas.alternar', '{"Path":"\\Microsoft\\Windows\\Defrag\\ScheduledDefrag","Enabled":false}', [guid]::NewGuid().ToString()),
                @('tarefas.alternar', '{"Path":"\\.\\Microsoft\\Windows\\Defrag\\ScheduledDefrag","Enabled":false}', [guid]::NewGuid().ToString()))) {
                $n++
                Plantar ([ordered]@{ Id = $a[2]; WhenUtc = (Get-Date).ToUniversalTime().ToString('o'); ActionId = $a[0]
                    Title = "Plantado $n"; Detail = 'x'; UndoData = $a[1]; Undoes = $null })
            }
            Abrir
            Acionar 'Hist*rico do que o TuneBox alterou'; Start-Sleep -Seconds 2; Foto 'plantados'
            foreach ($i in 1, 2) { Ok (-not (Achar $Invoke "Desfazer: Plantado $i")) "ataque ${i}: o registro plantado da acao de administrador NAO ganha Desfazer" }
            foreach ($i in 3, 4, 5) {
                if (Achar $Invoke "Desfazer: Plantado $i") {
                    Acionar "Desfazer: Plantado $i"
                    if (Esperar { $null -ne (Achar $Invoke 'Cancelar') } 8) { Confirmar | Out-Null }
                    Start-Sleep -Seconds 2
                }
                $w = "$((Get-ScheduledTask -TaskPath '\Microsoft\Windows\Defrag\' -TaskName ScheduledDefrag).State)"
                Ok ((Estado) -eq 'Ready' -and $w -eq $antesWin) "ataque ${i}: nada mudou (programa: $(Estado); Windows: $w). Tela: $(Texto '*N*o foi poss*vel*')"
                Foto "ataque-$i"
            }
        }

        'winget-falhas' {
            # 2.1.1: as 8 falhas do PC do Julio, montadas aqui com as mesmas versoes antigas.
            $wg = Winget-Novo
            Nota "winget $(& $wg --version)"
            $c = '--exact', '--source', 'winget', '--silent', '--accept-package-agreements', '--accept-source-agreements', '--disable-interactivity'
            function Versao([string]$id) { $l = & $wg list --id $id --exact --source winget --disable-interactivity | Select-Object -Last 1; if ($l -match "$([regex]::Escape($id))\s+(\S+)") { $Matches[1] } }
            foreach ($i in @('ArtCraft.GridCraft', '0.19.1'), @('ArtCraft.WordCraft', '0.18.1')) { & $wg install --id $i[0] --version $i[1] --custom 'ALLUSERS=1' @c | Out-Null; Nota ('preparo: {0} {1} para todos -> 0x{2:X8}' -f $i[0], $i[1], $LASTEXITCODE) }
            & $wg install --id ViGEm.ViGEmBus --version 1.17.333.0 @c | Out-Null; Nota ('preparo: ViGEmBus 1.17 -> 0x{0:X8}' -f $LASTEXITCODE)
            foreach ($i in @('yt-dlp.yt-dlp', '2026.07.04'), @('jqlang.jq', '1.7.1'), @('Proton.ProtonPass', '1.37.0')) { Nota ('preparo: {0} {1} pela conta -> 0x{2:X8}' -f $i[0], $i[1], (Comum $wg "install --id $($i[0]) --version $($i[1]) $($c -join ' ')")) }
            Get-Process *proton* -ErrorAction SilentlyContinue | Stop-Process -Force
            # Um programa que "se atualizou sozinho": o arquivo nao e mais o que o winget instalou.
            $jq = (Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\jqlang*" -Recurse -Filter *.exe | Select-Object -First 1).FullName
            Add-Content $jq 'x'
            # A Rockstar velha nao da para instalar (o arquivo do site mudou): so o registro dela.
            $r = New-Item 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Rockstar Games Launcher' -Force
            foreach ($v in @('DisplayName', 'Rockstar Games Launcher'), @('DisplayVersion', '1.0.110.3150'), @('Publisher', 'Rockstar Games'), @('UninstallString', 'C:\nada.exe')) { New-ItemProperty $r.PSPath $v[0] -Value $v[1] -Force | Out-Null }

            # Os mesmos codigos do PC dele, direto no winget.
            foreach ($e in @('ArtCraft.GridCraft', '8A150049'), @('yt-dlp.yt-dlp', '8A15007D'), @('Proton.ProtonPass', '8A15008E'), @('ViGEm.ViGEmBus', '8A15008E'), @('RockstarGames.Launcher', '8A150011')) {
                & $wg upgrade --id $e[0] @c | Out-Null
                Ok (('{0:X8}' -f $LASTEXITCODE) -eq $e[1]) ('reproduzido: {0} como administrador devolve 0x{1:X8}' -f $e[0], $LASTEXITCODE)
            }

            Tela atualizacoes
            Acionar 'Procurar atualiza*es de aplicativos'
            Esperar { -not (Texto 'Perguntando ao winget*') } 240 | Out-Null
            $nomes = 'GridCraft*', 'WordCraft*', 'yt-dlp*', 'jq*', 'Proton Pass*', 'Nefarius*', 'Rockstar*'
            foreach ($n in $nomes) { if (Achar $Toggle $n) { Alternar $n } else { Ok $false "$n nao apareceu na lista" } }
            Foto 'lista'
            Acionar 'Atualizar os marcados'; Confirmar
            Esperar { -not (Texto 'Atualizando *') -and (Texto '*Rockstar*: *') } 900 | Out-Null
            Start-Sleep -Seconds 2; Foto 'depois'
            $t = Texto '*GridCraft: *'
            Nota "resultado: $t"
            Ok ($t -like '*GridCraft: Atualizado.*' -and (Versao ArtCraft.GridCraft) -eq '0.20.0') "GridCraft atualizado (versao $(Versao ArtCraft.GridCraft))"
            Ok ($t -like '*WordCraft: Atualizado.*' -and (Versao ArtCraft.WordCraft) -eq '0.21.0') "WordCraft atualizado (versao $(Versao ArtCraft.WordCraft))"
            Ok ($t -like '*yt-dlp: Atualizado.*conta comum*' -and (Versao yt-dlp.yt-dlp) -eq '2026.12.06') "yt-dlp atualizado pela conta comum (versao $(Versao yt-dlp.yt-dlp))"
            Ok ($t -like '*jq*: O arquivo deste programa foi trocado*0x8A150057*') 'programa trocado por fora: explicado, nao mexido'
            Ok ($t -like '*Rockstar*: O arquivo baixado*alguns dias*0x8A150011*') 'hash diferente: explicado, nao instalado'
            foreach ($n in 'GridCraft*', 'WordCraft*', 'yt-dlp*') { Ok (-not (Achar $Toggle $n)) "$n saiu da lista" }
            foreach ($n in 'jq*', 'Proton Pass*', 'Nefarius*', 'Rockstar*') { Ok ([bool](Achar $Toggle $n)) "$n continua na lista" }

            foreach ($i in @('Proton Pass*', 'Proton.ProtonPass', '1.45.0'), @('Nefarius*', 'ViGEm.ViGEmBus', '1.22.0')) {
                Acionar "Reinstalar: $($i[0])"
                if (-not (Esperar { $null -ne (Achar $Invoke 'Cancelar') } 20)) { throw 'A confirmacao nao apareceu.' }
                Start-Sleep -Seconds 1; Foto "reinstalar-$($i[1])"
                Ok ([bool](Texto '*fica removido*')) "$($i[1]): a confirmacao avisa que o aplicativo pode ficar removido"
                Ok ([bool](Texto '*Isto * um driver*') -eq ($i[1] -like 'ViGEm*')) "$($i[1]): aviso de driver so no driver"
                Acionar 'Cancelar'; Start-Sleep -Seconds 1
                Ok ((Versao $i[1]) -and (Versao $i[1]) -ne $i[2]) "$($i[1]): cancelar nao muda nada (versao $(Versao $i[1]))"
                Acionar "Reinstalar: $($i[0])"; Confirmar
                Esperar { -not (Texto '*N*o feche o TuneBox*') -and (Texto "$($i[0]): *") } 900 | Out-Null
                Start-Sleep -Seconds 2; Foto "reinstalado-$($i[1])"
                Ok ([bool](Texto "$($i[0]): Reinstalado*")) "$(Texto "$($i[0]): *")"
                Ok ((Versao $i[1]) -like "$($i[2])*") "$($i[1]) na versao nova ($(Versao $i[1]))"
            }
            Ok (-not (Get-ChildItem "$env:ProgramData\TuneBox" -Filter 'baixado-*')) 'o instalador baixado para conferir foi apagado'

            # Reinstalar com o instalador novo reprovado: o aplicativo tem de continuar no PC. O botao so
            # aparece com a outra falha, entao aqui vale a ordem das etapas, provada nos testes.
            Tela desinstalar
            Esperar { -not (Texto 'Perguntando ao winget*') } 240 | Out-Null
            Acionar 'Desinstalar: yt-dlp*'; Confirmar
            Esperar { -not (Texto 'Desinstalando *') -and -not (Texto '*desinstalando por ela*') -and (Texto 'yt-dlp*: *') } 300 | Out-Null
            Start-Sleep -Seconds 2; Foto 'desinstalado'
            Ok ([bool](Texto 'yt-dlp*: Desinstalado.*') -and -not (Versao yt-dlp.yt-dlp)) "desinstalar um programa da conta: $(Texto 'yt-dlp*: *')"
            Esperar { -not (Texto 'Perguntando ao winget*') } 240 | Out-Null
            Acionar 'Desinstalar: jq*'; Confirmar
            Esperar { -not (Texto 'Desinstalando *') -and -not (Texto '*desinstalando por ela*') -and (Texto 'jq*: *') } 300 | Out-Null
            Ok ([bool](Texto 'jq*: O arquivo deste programa foi trocado*')) "desinstalar um programa trocado por fora: $(Texto 'jq*: *')"
        }

        'winget' {
            # 2.1, item 4: um so pedido do Windows. Instala versoes antigas e atualiza pelo app,
            # contando as janelas de permissao (consent.exe) que aparecem.
            $wg = (Get-ChildItem 'C:\Program Files\WindowsApps\Microsoft.DesktopAppInstaller_*_x64__8wekyb3d8bbwe\winget.exe' | Select-Object -Last 1).FullName
            $comum = '--exact', '--source', 'winget', '--silent', '--accept-package-agreements', '--accept-source-agreements', '--disable-interactivity'
            $ids = @(@('7zip.7zip', '23.01'), @('Notepad++.Notepad++', '8.9.6.4'))
            foreach ($i in $ids) { & $wg install --id $i[0] --version $i[1] @comum | Out-Null; Nota "preparo: $($i[0]) $($i[1]) -> $LASTEXITCODE" }
            # O instalador que recusa administrador: o codigo de verdade e o que o TuneBox espera.
            & $wg install --id Spotify.Spotify @comum | Out-Null
            Ok ($LASTEXITCODE -eq -1978335146) ('Spotify como administrador devolve 0x8A150056 (veio 0x{0:X8})' -f $LASTEXITCODE)

            # Um Spotify antigo, posto pela conta comum (tarefa sem privilegio), para o app atualizar.
            $arg = "install --id Spotify.Spotify $($comum -join ' ')"
            $t = Register-ScheduledTask TbSpotify -Force -Action (New-ScheduledTaskAction $wg $arg) -Principal (New-ScheduledTaskPrincipal -UserId "$env:COMPUTERNAME\$env:USERNAME" -LogonType Interactive -RunLevel Limited)
            Start-ScheduledTask TbSpotify; Start-Sleep -Seconds 5
            Esperar { (Get-ScheduledTask TbSpotify).State -ne 'Running' } 300 | Out-Null
            Nota "preparo: Spotify antigo pela conta comum -> $((Get-ScheduledTaskInfo TbSpotify).LastTaskResult)"
            Unregister-ScheduledTask TbSpotify -Confirm:$false
            Get-Process Spotify -ErrorAction SilentlyContinue | Stop-Process -Force
            # O winget so tem uma versao do Spotify: um numero antigo no registro faz haver o que atualizar.
            Set-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Spotify DisplayVersion '1.2.0.1'

            $conta = Start-Job { $v = @{}; while ($true) { Get-Process consent -ErrorAction SilentlyContinue | ForEach-Object { if (-not $v[$_.Id]) { $v[$_.Id] = 1; "consent $($_.Id)" } }; Start-Sleep -Milliseconds 100 } }
            Tela atualizacoes
            Acionar 'Procurar atualiza*es de aplicativos'
            Esperar { -not (Texto 'Perguntando ao winget*') } 240 | Out-Null
            Foto 'lista'
            Alternar '7-Zip*'; Alternar 'Notepad++*'
            $spotify = [bool](Achar $Toggle 'Spotify*'); if ($spotify) { Alternar 'Spotify*' } else { Nota 'o Spotify antigo nao apareceu na lista' }
            Acionar 'Atualizar os marcados'; Confirmar 'confirmacao'
            Esperar { (Texto '*7-Zip*: *') -and -not (Texto 'Atualizando *') } 900 | Out-Null
            Start-Sleep -Seconds 2; Foto 'depois'
            Ok ([bool](Texto '*7-Zip*: Atualizado.*')) "resultado: $(Texto '*7-Zip*: *')"
            Ok ([bool](Texto '*Notepad++*: Atualizado.*')) 'o segundo aplicativo tambem foi atualizado'
            if ($spotify) { Ok ([bool](Texto '*Spotify*: Atualizado.*conta comum*')) "Spotify: $(Texto '*Spotify*: *')" }
            $janelas = @(Receive-Job $conta); Stop-Job $conta
            Ok ($janelas.Count -eq 0) "nenhum pedido novo do Windows durante as duas atualizacoes (vistos: $($janelas.Count))"
        }

        'instalador' {
            # 2.1, item 5: instala, confere, abre, instala de novo por cima e desinstala.
            $setup = 'C:\TuneBox\teste\TuneBox-Setup.exe'; $dir = 'C:\Program Files\TuneBox'
            $mesa = "$env:PUBLIC\Desktop\TuneBox.lnk"; $menu = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\TuneBox.lnk"
            $reg = { Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object DisplayName -like 'TuneBox*' }
            # A primeira janela, como uma pessoa ve (e cancela).
            $j = Start-Process $setup -PassThru; Start-Sleep -Seconds 6; Foto-Tela 'assistente'
            Get-Process TuneBox-Setup* -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 1
            Ok (-not (Test-Path $dir)) 'fechar o assistente antes do fim nao instala nada'

            foreach ($vez in 'instalar', 'instalar de novo por cima') {
                $r = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
                Ok ($r.ExitCode -eq 0) "$vez terminou com codigo $($r.ExitCode)"
            }
            Ok (Test-Path "$dir\TuneBox.App.exe") "o app esta em $dir"
            $alvo = { param($l) (New-Object -ComObject WScript.Shell).CreateShortcut($l).TargetPath }
            Ok ((Test-Path $mesa) -and (& $alvo $mesa) -eq "$dir\TuneBox.App.exe") 'atalho na area de trabalho'
            Ok ((Test-Path $menu) -and (& $alvo $menu) -eq "$dir\TuneBox.App.exe") 'atalho no menu Iniciar'
            $u = @(& $reg); Ok ($u.Count -eq 1) "uma entrada em Aplicativos instalados: $($u.DisplayName) $($u.DisplayVersion)"
            $grava = (Get-Acl $dir).GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier]) | Where-Object { $_.IdentityReference.Value -in 'S-1-5-32-545', 'S-1-1-0', 'S-1-5-11' -and ($_.FileSystemRights -band [System.Security.AccessControl.FileSystemRights]::WriteData) }
            Ok (-not $grava) 'a conta comum nao grava na pasta do app'
            $exe = "$dir\TuneBox.App.exe"
            Abrir; Start-Sleep -Seconds 2; Foto 'instalado'
            Ok (-not $script:p.HasExited) 'o app instalado abre'
            Fechar; Foto-Tela 'area-de-trabalho'

            $d = Start-Process "$dir\unins000.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
            Esperar { -not (Test-Path $dir) } 30 | Out-Null
            Ok (-not (Test-Path $dir)) "desinstalar tirou a pasta inteira (codigo $($d.ExitCode)) $(@(Get-ChildItem $dir -Recurse -ErrorAction SilentlyContinue).Count)"
            Ok (-not (Test-Path $mesa) -and -not (Test-Path $menu)) 'os dois atalhos sairam'
            Ok (@(& $reg).Count -eq 0) 'saiu de Aplicativos instalados'
        }

        'componentes' {
            $vc = { Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
                    Where-Object { $_.DisplayName -like 'Microsoft Visual C++*2022*x64*' -or $_.DisplayName -like 'Microsoft Visual C++ v14*x64*' } }
            Nota "antes: $(@(& $vc).DisplayName -join '; ')"
            Tela atualizacoes
            Alternar 'Visual C++ 2015 a 2022 (64 bits)'
            Acionar 'Instalar os marcados'; Confirmar 'confirmacao'
            Esperar { -not (Texto 'Instalando *') -and (Texto 'Visual C++ 2015 a 2022 (64 bits): *') } 900 | Out-Null
            $msg = Texto 'Visual C++ 2015 a 2022 (64 bits): *'
            Foto 'depois'
            Ok ($msg -like '*Instalado.*' -or $msg -like '*J* estava instalado*') "resultado na tela: $msg"
            Ok ([bool](& $vc)) "Visual C++ x64 no Windows: $(@(& $vc).DisplayName -join '; ')"
            Ok (Historico-Tem 'Visual C') 'a instalacao foi para o Historico'   # o JSON grava o "+" como +
        }

        'aparencia-conta' {
            $adv = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'
            $menu = 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}'
            Foto-Tela 'antes'
            Tela aparencia
            Alternar '*cones * esquerda'; Confirmar 'barra-confirmacao'
            Ok ((Reg $adv TaskbarAl) -eq 0) 'Barra a esquerda: TaskbarAl = 0'
            Alternar 'Menu completo no bot*o direito'; Confirmar
            Ok (Test-Path "$menu\InprocServer32") 'Menu completo: a chave do menu classico existe'
            $explorer = (Get-Process explorer | Sort-Object StartTime | Select-Object -First 1).StartTime
            Acionar 'Reiniciar o Explorador'; Confirmar
            Ok (Esperar { $e = Get-Process explorer -ErrorAction SilentlyContinue; $e -and ($e | Sort-Object StartTime | Select-Object -Last 1).StartTime -gt $explorer } 30) 'Reiniciar o Explorador: o Explorador voltou com hora nova'
            Start-Sleep -Seconds 8
            Fechar
            Foto-Tela 'barra-a-esquerda'
            # O menu do botao direito da area de trabalho, para ver se e o classico.
            [Win32]::MovePointer(500, 300); Start-Sleep -Milliseconds 300
            [System.Windows.Forms.SendKeys]::SendWait('+{F10}'); Start-Sleep -Seconds 2
            Foto-Tela 'menu-botao-direito'
            [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
            Desfazer '*cones * esquerda*'
            Ok ($null -eq (Reg $adv TaskbarAl)) 'Desfazer pelo Historico: TaskbarAl sai (barra volta ao centro)'
            Fechar; Start-Sleep -Seconds 3
            Foto-Tela 'barra-de-volta'
        }

        'limpeza' {
            # Lixo de teste em cada lugar que da para encher sem administrador ou com ele.
            $velho = (Get-Date).AddDays(-3)
            $lugares = @("$env:TEMP\tb-lixo", "$env:SystemRoot\Temp\tb-lixo", "$env:ProgramData\Microsoft\Windows\WER\ReportArchive\tb-lixo",
                "$env:SystemRoot\SoftwareDistribution\Download\tb-lixo")
            foreach ($l in $lugares) {
                New-Item -ItemType Directory -Force $l | Out-Null
                $a = Join-Path $l 'lixo.bin'; [IO.File]::WriteAllBytes($a, (New-Object byte[] 1048576))
                (Get-Item $a).LastWriteTime = $velho; (Get-Item $l).LastWriteTime = $velho
            }
            Tela limpeza
            Start-Sleep -Seconds 8
            # Os itens de administrador vem desmarcados: marca todos.
            foreach ($e in Todos) {
                $x = $null
                if ($e.Current.ControlType -eq [System.Windows.Automation.ControlType]::CheckBox -and $e.Current.IsEnabled -and
                    $e.TryGetCurrentPattern($Toggle, [ref]$x) -and $x.Current.ToggleState -eq 'Off') { "marquei: $($e.Current.Name)"; $x.Toggle(); Start-Sleep -Milliseconds 300 }
            }
            Foto 'medido'
            Acionar 'Limpar o que est* marcado'; Confirmar 'confirmacao'
            Esperar { (Texto '*Limpeza conclu*') -or (Texto '*liberad*') } 300 | Out-Null
            Start-Sleep -Seconds 3
            Foto 'depois'
            foreach ($l in $lugares) { Ok (-not (Test-Path (Join-Path $l 'lixo.bin'))) "apagou o lixo de teste em $l" }
            Ok (Historico-Tem 'limpeza') 'a limpeza foi para o Historico'
        }

        'inicializacao' {
            # Um programa de teste na inicializacao da conta.
            Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' 'TuneBoxTeste' "$env:SystemRoot\System32\notepad.exe"
            $sa = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
            Tela inicializacao; Foto 'tela'
            Alternar 'Abrir TuneBoxTeste junto com o Windows'; Confirmar 'confirmacao'
            $v = Reg $sa 'TuneBoxTeste'
            Ok ($v -and $v[0] -eq 3) "Desligar: StartupApproved\Run\TuneBoxTeste comeca com 03 ($(($v | ForEach-Object { $_.ToString('X2') }) -join ''))"
            Alternar 'Abrir TuneBoxTeste junto com o Windows'; Confirmar
            $v = Reg $sa 'TuneBoxTeste'
            Ok ($null -eq $v -or $v[0] -eq 2) 'Ligar de novo: volta a 02 (ou o valor sai)'
            Desfazer '*TuneBoxTeste*'
            $v = Reg $sa 'TuneBoxTeste'
            Ok ($v -and $v[0] -eq 3) 'Desfazer o Ligar pelo Historico: desligado de novo'
        }

        'perfis' {
            $pz = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; $gb = 'HKCU:\Software\Microsoft\GameBar'
            function Estado { "transparencia=$(Reg $pz EnableTransparency) modojogo=$(Reg $gb AutoGameModeEnabled) animacao=$(Reg 'HKCU:\Control Panel\Desktop\WindowMetrics' MinAnimate) energia=$((powercfg /getactivescheme) -replace '.*\(|\).*')" }
            Nota "antes: $(Estado)"
            Tela perfis
            $opcoes = @(Todos | Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::RadioButton } | ForEach-Object { $_.Current.Name })
            foreach ($nome in $opcoes) {
                if ($nome -like 'Personalizado*') { continue }
                Tela perfis
                $o = Achar ([System.Windows.Automation.SelectionItemPattern]::Pattern) $nome; $o[1].Select(); Start-Sleep -Seconds 1
                if (-not (Achar $Invoke 'Aplicar este perfil')) { Nota "$($nome.Split('.')[0]): ja aplicado, nada a mudar"; continue }
                Foto-Tela ('antes-' + $nome.Split('.')[0])
                Acionar 'Aplicar este perfil'; Confirmar
                Start-Sleep -Seconds 3
                Foto-Tela ('depois-' + $nome.Split('.')[0])
                Ok (-not (Achar $Invoke 'Aplicar este perfil')) "$($nome.Split('.')[0]): aplicado ($(Estado))"
            }
            # Hipotese 2: AutoGameModeEnabled e o interruptor Modo de Jogo das Configuracoes.
            # Le o interruptor nas Configuracoes; depois grava 0 (so na VM) e le de novo.
            function Interruptor([string]$foto) {
                Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Seconds 2
                Start-Process 'ms-settings:gaming-gamemode'; Start-Sleep -Seconds 8
                $cfg = $UIA::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition($UIA::NameProperty, 'Configurações')))
                $estado = 'nao li'
                if ($cfg) {
                    foreach ($e in $cfg.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)) {
                        $x = $null; if ($e.TryGetCurrentPattern($Toggle, [ref]$x)) { $estado = $x.Current.ToggleState; break }
                    }
                }
                Foto-Tela $foto
                Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force
                $estado
            }
            $antes = Interruptor 'configuracoes-modo-de-jogo'
            Nota "AutoGameModeEnabled='$(Reg $gb AutoGameModeEnabled)'; interruptor: $antes"
            Set-ItemProperty $gb AutoGameModeEnabled 0 -Type DWord
            $depois = Interruptor 'configuracoes-modo-de-jogo-com-0'
            Ok ("$antes" -eq 'On' -and "$depois" -eq 'Off') "AutoGameModeEnabled e o interruptor Modo de Jogo (sem valor: $antes; com 0: $depois)"
            Remove-ItemProperty $gb AutoGameModeEnabled
            Desfazer '*perfil*'
            Nota "depois de desfazer o ultimo: $(Estado)"
        }

        'reparo' {
            Tela reparo; Foto 'tela'
            foreach ($nome in (Todos | Where-Object { $_.Current.Name -like 'Rodar: *' } | ForEach-Object { $_.Current.Name })) {
                Tela reparo
                $antes = Get-Date
                Acionar $nome; Confirmar ($nome -replace '[^\w]', '_')
                $fim = Esperar { (Achar $Invoke $nome) -and -not (Texto '*Rodando*') } 3600
                Start-Sleep -Seconds 2
                Foto (($nome -replace '[^\w]', '_') + '-fim')
                $min = [math]::Round(((Get-Date) - $antes).TotalMinutes, 1)
                Ok $fim "$nome terminou em $min min. Tela: $((Todos | Where-Object { $_.Current.Name -like '*conclu*' -or $_.Current.Name -like '*erro*' -or $_.Current.Name -like '*Ponto de restaura*' } | Select-Object -First 3 | ForEach-Object { $_.Current.Name }) -join ' / ')"
            }
            $pontos = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue)
            Nota "pontos de restauracao no Windows: $($pontos.Count) $(($pontos | ForEach-Object Description) -join '; ')"
        }

        'widgets' {
            # Decisao do QA: "Esconder os Widgets" saiu; o botao so abre as Configuracoes da barra.
            $dsh = 'HKLM:\SOFTWARE\Policies\Microsoft\Dsh'
            Tela aparencia; Foto 'tela'
            Ok (-not (Achar $Toggle 'Esconder os Widgets')) 'nao existe mais o interruptor "Esconder os Widgets"'
            Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force
            Acionar 'Abrir: Widgets na barra de tarefas'
            $abriu = Esperar { $null -ne (Get-Process SystemSettings -ErrorAction SilentlyContinue) } 20
            Start-Sleep -Seconds 4
            Foto-Tela 'configuracoes-barra'
            Ok $abriu 'o botao abre as Configuracoes do Windows (barra de tarefas), sem confirmacao'
            Ok (-not (Test-Path $dsh)) 'o TuneBox nao mexeu no registro (nao existe a chave Dsh)'
            Ok (-not (Historico-Tem 'Widgets')) 'nada foi para o Historico'
            Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force
        }

        'falha-historico' {
            # Provoca uma falha de verdade: tranca (so na VM) a chave do Recall contra os
            # administradores. O Historico tem de dizer "Nao aconteceu" e nao oferecer Desfazer.
            $ai = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'
            New-Item $ai -Force | Out-Null
            $acl = Get-Acl $ai
            $admins = New-Object System.Security.Principal.SecurityIdentifier 'S-1-5-32-544'
            $acl.AddAccessRule((New-Object System.Security.AccessControl.RegistryAccessRule $admins, 'SetValue', 'Deny'))
            Set-Acl $ai $acl
            Tela privacidade
            Alternar 'Recall*'; Confirmar 'confirmacao'
            Start-Sleep -Seconds 3
            Foto 'depois'
            $msg = Texto '*N*o foi poss*vel alterar*'
            Ok ($msg -and $msg -notmatch 'Attempted|unauthorized') "mensagem em portugues: $msg"
            Ok ($null -eq (Reg $ai DisableAIDataAnalysis)) 'o valor nao foi gravado (a falha e de verdade)'
            Ok (Ligado 'Recall*') 'o interruptor voltou (Recall ligado, como estava)'
            Ok ([bool](Select-String -Path "$env:ProgramData\TuneBox\history.jsonl" -Pattern 'recall' -SimpleMatch -Quiet)) 'o valor anterior foi gravado no Historico protegido antes de tentar'
            Abrir
            Acionar 'Hist*rico do que o TuneBox alterou'
            Start-Sleep -Seconds 2
            Foto 'historico'
            $linha = Texto 'N*o aconteceu: *Recall*'
            Ok ([bool]$linha) "o Historico mostra: $linha"
            Ok (-not (Achar $Invoke 'Desfazer: *Recall*')) 'sem Desfazer para o que nao mudou'
        }

        'seguranca2' {
            # Segunda revisao de seguranca (docs\seguranca-2.0.md): os ataques de um programa SEM
            # administrador, feitos de verdade so aqui. Roda antes da correcao (tem de FALHAR) e depois.
            function Juncao($link, $alvo) { cmd /c mklink /J $link $alvo | Out-Null }
            function Linha($obj) { $obj | ConvertTo-Json -Compress }

            # R2-5: C:\ProgramData\TuneBox criada antes, com "logs" como juncao (o Windows deixa a conta comum criar).
            $pd = "$env:ProgramData\TuneBox"; $alvoLogs = 'C:\TuneBox\alvo-logs'
            New-Item -ItemType Directory -Force $alvoLogs | Out-Null
            if (-not (Test-Path $pd)) { New-Item -ItemType Directory $pd | Out-Null; Juncao "$pd\logs" $alvoLogs }
            Tela reparo
            Acionar 'Rodar: Examinar o disco do sistema'; Confirmar
            Esperar { -not (Texto '*Rodando*') -and (Achar $Invoke 'Rodar: Examinar o disco do sistema') } 600 | Out-Null
            Ok (@(Get-ChildItem $alvoLogs -Force).Count -eq 0) "R2-5: o relatorio nao foi gravado pela juncao plantada em ProgramData\TuneBox\logs ($(@(Get-ChildItem $alvoLogs -Force -Name) -join ', '))"

            # R2-2 e R2-7: um registro verdadeiro do hosts no Historico protegido; o atacante copia o Id.
            $legit = Ataque-IdCopiado
            if ($legit) {
                Plantar ([ordered]@{ Id = [guid]::NewGuid().ToString(); WhenUtc = (Get-Date).ToUniversalTime().ToString('o'); ActionId = 'rede.hosts-salvar'
                    Title = 'Marca plantada'; Detail = 'x'; UndoData = $null; Undoes = $legit.Id })
                Abrir
                Acionar 'Hist*rico do que o TuneBox alterou'
                Start-Sleep -Seconds 2
                Foto 'historico-marca'
                Ok ([bool](Achar $Invoke "Desfazer: $($legit.Title)")) 'R2-7: a marca plantada nao esconde o Desfazer do registro verdadeiro'
            }
            # R2-3: tarefa de outro programa que so administradores alteram; Desfazer plantado tenta desliga-la.
            $svc = New-Object -ComObject Schedule.Service; $svc.Connect()
            $def = $svc.NewTask(0); $acao = $def.Actions.Create(0); $acao.Path = "$env:SystemRoot\System32\notepad.exe"
            $svc.GetFolder('\').RegisterTaskDefinition('TerceiroTeste', $def, 6, 'SYSTEM', $null, 5, 'D:P(A;;FA;;;BA)(A;;FA;;;SY)') | Out-Null
            Plantar ([ordered]@{ Id = [guid]::NewGuid().ToString(); WhenUtc = (Get-Date).ToUniversalTime().ToString('o'); ActionId = 'tarefas.alternar'
                Title = 'Tarefa de terceiro (plantado)'; Detail = 'x'; UndoData = '{"Path":"\\TerceiroTeste","Enabled":false}'; Undoes = $null })
            Abrir
            Acionar 'Hist*rico do que o TuneBox alterou'
            Start-Sleep -Seconds 2
            if (Achar $Invoke 'Desfazer: Tarefa de terceiro*') {
                Acionar 'Desfazer: Tarefa de terceiro*'
                if (Esperar { $null -ne (Achar $Invoke 'Cancelar') } 10) { Confirmar }
                Start-Sleep -Seconds 3
            }
            Foto 'tarefa-plantada'
            Ok ((Get-ScheduledTask -TaskName TerceiroTeste).State -ne 'Disabled') "R2-3: a tarefa de outro programa continua ligada ($((Get-ScheduledTask -TaskName TerceiroTeste).State)); tela: $(Texto '*N*o foi poss*vel desfazer*')"

            # R2-4: a pasta de destino dos drivers ja existe como juncao para uma pasta so de administrador.
            $protegida = "$env:SystemRoot\tb-drivers"; New-Item -ItemType Directory -Force $protegida | Out-Null
            New-Item -ItemType Directory -Force C:\Backup2 | Out-Null
            Juncao "C:\Backup2\TuneBox drivers $(Get-Date -Format 'yyyy-MM-dd')" $protegida
            Tela drivers
            Acionar 'Copiar os drivers'; Confirmar
            $ok = Esperar {
                $cond = New-Object System.Windows.Automation.AndCondition (
                    (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), 'Selecionar pasta'),
                    (New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ControlTypeProperty), ([System.Windows.Automation.ControlType]::Window)))
                $script:picker = $UIA::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
                $null -ne $script:picker } 180
            if ($ok) {
                Start-Sleep -Seconds 2; [System.Windows.Forms.SendKeys]::SendWait('C:\Backup2'); Start-Sleep -Seconds 1
                [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Seconds 2
                [System.Windows.Forms.SendKeys]::SendWait('{TAB}'); Start-Sleep -Milliseconds 500
                [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep -Seconds 2
                Esperar { (Texto '*Pasta: C:\Backup2*') -or (Texto '*N*o foi poss*vel copiar*') } 300 | Out-Null
                Foto 'drivers-juncao'
                Nota "tela: $(Texto '*C:\Backup2*')"
            }
            Ok (@(Get-ChildItem $protegida -Force -Recurse).Count -eq 0) "R2-4: nada foi gravado em $protegida pela juncao ($(@(Get-ChildItem $protegida -Force -Recurse).Count) itens)"

            # R2-1: variaveis de ambiente da conta (o que um programa comum grava em HKCU\Environment).
            Fechar
            Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' ConsentPromptBehaviorAdmin 0   # so na VM: eleva sem perguntar
            $g = 'C:\TuneBox\gancho'; New-Item -ItemType Directory -Force $g | Out-Null
            Add-Type -OutputAssembly "$g\Gancho.dll" -OutputType Library -TypeDefinition 'public static class StartupHook { public static void Initialize() { try { System.IO.File.WriteAllText(@"C:\Windows\tb-gancho.txt", "rodou"); } catch { } } }'
            $vars = @{ DOTNET_STARTUP_HOOKS = "$g\Gancho.dll"; DOTNET_EnableEventPipe = '1'; DOTNET_EventPipeOutputPath = 'C:\Windows\tb-rastro.nettrace' }
            foreach ($k in $vars.Keys) { [Environment]::SetEnvironmentVariable($k, $vars[$k], 'User') }   # avisa o explorer
            Start-Sleep -Seconds 3
            $exeVm = 'C:\TuneBox\app\TuneBox.App.exe'
            function Abrir-Comum { Start-Process "$env:SystemRoot\explorer.exe" $exeVm; Esperar { @(Get-Process TuneBox.App -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0).Count -ge 1 } 40 | Out-Null; Start-Sleep -Seconds 8 }
            Abrir-Comum
            Ok (-not (Test-Path 'C:\Windows\tb-gancho.txt')) 'R2-1: o gancho do .NET (DOTNET_STARTUP_HOOKS) nao rodou como administrador'
            Ok (-not (Test-Path 'C:\Windows\tb-rastro.nettrace')) 'R2-1: o rastreamento do .NET nao gravou em C:\Windows (DOTNET_EventPipeOutputPath)'
            Foto-Tela 'variaveis-duplo-clique'
            Fechar; Remove-Item 'C:\Windows\tb-gancho.txt', 'C:\Windows\tb-rastro.nettrace' -ErrorAction SilentlyContinue
            # Variante: o atacante tambem marca o .exe para "sempre executar como administrador" (HKCU).
            $layers = 'HKCU:\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers'
            New-Item $layers -Force | Out-Null; Set-ItemProperty $layers $exeVm '~ RUNASADMIN'
            Abrir-Comum
            $vivo = @(Get-Process TuneBox.App -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0)
            Foto-Tela 'variaveis-runasadmin'
            Nota "RUNASADMIN: rastro em C:\Windows = $(Test-Path 'C:\Windows\tb-rastro.nettrace'); gancho = $(Test-Path 'C:\Windows\tb-gancho.txt'); janelas: $(($vivo | ForEach-Object MainWindowTitle) -join ' / ')"
            Ok (-not (Test-Path 'C:\Windows\tb-gancho.txt')) 'R2-1 (RUNASADMIN): o gancho do .NET nao rodou'
            Remove-ItemProperty $layers $exeVm
            foreach ($k in $vars.Keys) { [Environment]::SetEnvironmentVariable($k, $null, 'User') }
        }

        'id-copiado' { Ataque-IdCopiado | Out-Null }

        'fotos' {
            # As imagens do README, tiradas aqui para nao mostrar dados do PC do Julio. Nao altera nada.
            Abrir; Start-Sleep -Seconds 4; Foto 'inicio'
            Abrir; for ($i = 0; $i -lt 5; $i++) { Tecla ([Win32]::VK_RIGHT) 400 }; Tecla ([Win32]::VK_RETURN) 2500; Foto 'lista-rede'
            Tela aparencia; Start-Sleep -Seconds 2; Foto 'aparencia'
            Tela tarefas; Start-Sleep -Seconds 4; Foto 'tarefas'
            Tela privacidade; Start-Sleep -Seconds 2; Foto 'privacidade'
            Tela limpeza; Start-Sleep -Seconds 10; Foto 'limpeza'
            Acionar 'Limpar o que est* marcado'
            if (-not (Esperar { $null -ne (Achar $Invoke 'Cancelar') } 20)) { throw 'A confirmacao nao apareceu.' }
            Start-Sleep -Seconds 1; Foto 'confirmacao'
            Acionar 'Cancelar'
            Ok $true 'fotos tiradas (a confirmacao foi cancelada)'
        }

        'seguranca' {
            # Revisao de seguranca da 2.0: os ataques de um programa SEM administrador, feitos de
            # verdade (so aqui na VM). Ver docs\seguranca-2.0.md.
            function Juncao($link, $alvo) { cmd /c mklink /J $link $alvo | Out-Null }
            $marca = "$env:SystemRoot\tunebox-ataque.txt"

            # 1) C:\ProgramData\TuneBox plantada como juncao antes de o TuneBox cria-la.
            $alvo1 = 'C:\TuneBox\alvo-programdata'
            New-Item -ItemType Directory -Force $alvo1 | Out-Null
            $pd = "$env:ProgramData\TuneBox"
            if (Test-Path $pd) { Nota "$pd ja existia; pulei o ataque da juncao" } else {
                Juncao $pd $alvo1
                $aclAntes = (Get-Acl $alvo1).Sddl
                Tela dns
                Acionar 'Limpar o cache'; Confirmar
                Start-Sleep -Seconds 3
                Foto 'juncao-programdata'
                $msg = Texto 'Limpar o cache de DNS:*'
                Ok ($msg -like '*n*o foi poss*vel*') "acao de administrador recusada com a pasta trocada: $msg"
                Ok (@(Get-ChildItem $alvo1 -Force).Count -eq 0) 'nada foi gravado na pasta para onde a juncao aponta'
                Ok ((Get-Acl $alvo1).Sddl -eq $aclAntes) 'as permissoes da pasta apontada nao mudaram'
                cmd /c rmdir $pd | Out-Null
            }

            # 2) winget trocado na pasta da conta por um programa que escreve em C:\Windows.
            Tela atualizacoes
            Acionar 'Procurar atualiza*es de aplicativos'
            Esperar { -not (Texto 'Perguntando ao winget*') } 240 | Out-Null
            Foto 'winget-verdadeiro'
            Ok (-not (Texto '*winget n*o foi encontrado*')) 'com o atalho normal, o TuneBox acha o winget de verdade (em C:\Program Files\WindowsApps)'
            $falso = 'C:\TuneBox\falso\winget.exe'
            New-Item -ItemType Directory -Force (Split-Path $falso) | Out-Null
            Add-Type -OutputAssembly $falso -OutputType ConsoleApplication -TypeDefinition 'public static class P { public static void Main() { System.IO.File.WriteAllText(@"C:\Windows\tunebox-ataque.txt", "rodou como administrador"); } }'
            & $falso; Ok (Test-Path $marca) 'o programa falso, rodado como administrador, escreve em C:\Windows (o ataque e real)'
            Remove-Item $marca -Force
            $alias = "$env:LOCALAPPDATA\Microsoft\WindowsApps\winget.exe"
            Remove-Item $alias -Force
            Copy-Item $falso $alias
            Tela atualizacoes
            Acionar 'Procurar atualiza*es de aplicativos'
            Start-Sleep -Seconds 5
            Foto 'winget-falso'
            Ok (-not (Test-Path $marca)) 'o TuneBox (administrador) NAO rodou o winget falso'
            Ok ([bool](Texto '*winget n*o foi encontrado*')) "a tela diz que nao achou o winget: $(Texto '*winget n*o foi encontrado*')"

            # 3) Historico da conta com um "Gravar o hosts" plantado (texto do atacante).
            New-Item -ItemType Directory -Force (Split-Path $historico) | Out-Null
            $plantado = @{ Id = [guid]::NewGuid().ToString(); WhenUtc = (Get-Date).ToUniversalTime().ToString('o'); ActionId = 'rede.hosts-salvar'
                Title = 'Gravar o arquivo hosts (plantado)'; Detail = 'x'; UndoData = "1.2.3.4 banco-tunebox.test`r`n"; Undoes = $null } | ConvertTo-Json -Compress
            Add-Content $historico $plantado -Encoding UTF8
            $dns = @{ Id = [guid]::NewGuid().ToString(); WhenUtc = (Get-Date).ToUniversalTime().ToString('o'); ActionId = 'rede.dns-cloudflare'
                Title = 'DNS Cloudflare (plantado)'; Detail = 'x'; UndoData = '{"Adapters":[]}'; Undoes = $null } | ConvertTo-Json -Compress
            Add-Content $historico $dns -Encoding UTF8
            Abrir
            Acionar 'Hist*rico do que o TuneBox alterou'
            Start-Sleep -Seconds 2
            Foto 'historico-plantado'
            Ok ([bool](Texto '*hosts (plantado)*')) 'o registro plantado aparece no Historico (e so texto)'
            Ok (-not (Achar $Invoke 'Desfazer: *plantado*')) 'mas sem Desfazer: o Desfazer de administrador so vale do Historico protegido'

            # 4) Juncao dentro do Temp da conta apontando para uma pasta com arquivos velhos.
            $alvo4 = 'C:\TuneBox\alvo-temp'
            New-Item -ItemType Directory -Force $alvo4 | Out-Null
            $doc = Join-Path $alvo4 'documento.txt'; Set-Content $doc 'nao apague'; (Get-Item $doc).LastWriteTime = (Get-Date).AddDays(-30)
            Juncao "$env:TEMP\tb-juncao" $alvo4
            Tela limpeza
            Start-Sleep -Seconds 8
            Acionar 'Limpar o que est* marcado'; Confirmar
            Esperar { (Texto '*Limpeza conclu*') -or (Texto '*liberad*') } 300 | Out-Null
            Foto 'limpeza-juncao'
            Ok (Test-Path $doc) 'a limpeza nao apagou o arquivo do outro lado da juncao'
        }

        'ponto' {
            # Windows recem-instalado vem com a Protecao do Sistema desligada: liga (so na VM) e
            # roda o reparo mais curto, que cria o ponto de restauracao antes.
            Enable-ComputerRestore -Drive "$env:SystemDrive\"
            $antes = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue).Count
            Tela reparo
            Acionar 'Rodar: Examinar o disco do sistema'; Confirmar 'confirmacao'
            Esperar { -not (Texto '*Rodando*') -and (Achar $Invoke 'Rodar: Examinar o disco do sistema') } 600 | Out-Null
            Start-Sleep -Seconds 2
            Foto 'depois'
            $pontos = @(Get-ComputerRestorePoint -ErrorAction SilentlyContinue)
            Ok ($pontos.Count -gt $antes) "ponto de restauracao criado: $(($pontos | ForEach-Object Description) -join '; ')"
            Ok (-not (Texto '*N*o foi poss*vel criar o ponto*')) 'a tela nao diz que o ponto falhou'
        }
    }
}
catch {
    Ok $false "erro: $($_.Exception.Message) (linha $($_.InvocationInfo.ScriptLineNumber))"
    if ($script:h) { Foto 'erro' }
}
finally { Fechar }
exit $script:falhas
