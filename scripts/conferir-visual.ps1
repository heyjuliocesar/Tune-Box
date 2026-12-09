# Percorre o TuneBox SEM tomar o foco de quem esta usando o PC: aciona os botoes do jeito que
# um leitor de tela faria e fotografa a janela mesmo coberta por outras. Serve para conferir o
# desenho das telas, as cores do fundo por area, a troca de tela e as Configuracoes.
# Desde a 1.5 o fundo anima mesmo sem foco (so para minimizado ou com Movimento reduzido).
# So muda a preferencia do proprio TuneBox, e no fim devolve a que estava antes. Leva uns 2 minutos.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-visual.ps1 -Pasta C:\algum\lugar
param([Parameter(Mandatory)][string]$Pasta)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$UIA = [System.Windows.Automation.AutomationElement]
$Tipo = [System.Windows.Automation.ControlType]

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$prefs = Join-Path $env:LOCALAPPDATA 'TuneBox\settings.json'
$log = Join-Path $env:TEMP 'tunebox-conferir.log'
New-Item -ItemType Directory -Force $Pasta | Out-Null
$antes = if (Test-Path $prefs) { Get-Content $prefs -Raw } else { $null }
$anterior = [Win32]::GetForegroundWindow()

Remove-Item $log -ErrorAction SilentlyContinue
$env:TUNEBOX_MEDIR = $log
$p = Start-Process $exe -ArgumentList '--sem-admin' -PassThru
$env:TUNEBOX_MEDIR = $null
Start-Sleep -Seconds 3
$p.Refresh(); $h = $p.MainWindowHandle
# Abrir um programa traz a janela dele para a frente: devolve o foco a quem estava com ele.
if ([Win32]::GetForegroundWindow() -eq $h) { [Win32]::Focus($anterior) | Out-Null }
Start-Sleep -Seconds 2
$tomouFoco = 0

function Foto([string]$nome) { [Win32]::Snapshot($h, (Join-Path $Pasta "$nome.png")); "foto: $nome" }
# Procura um controle da janela pelo nome e pelo tipo, ou pelo identificador do XAML (x:Name).
function Achar([string]$nome, $tipo) {
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($UIA::NameProperty, $nome)),
        (New-Object System.Windows.Automation.PropertyCondition($UIA::ControlTypeProperty, $tipo)))
    $e = $UIA::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if (-not $e) { throw "Nao achei '$nome'." }
    $e
}
function AcharId([string]$id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($UIA::AutomationIdProperty, $id)
    $e = $UIA::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if (-not $e) { throw "Nao achei o controle $id." }
    $e
}
# Acionar um controle assim pode trazer a janela do TuneBox para a frente: se trouxe, devolve
# o foco na hora a quem estava com ele (e conta, para o resultado dizer quantas vezes foi).
function Devolver {
    if ([Win32]::GetForegroundWindow() -eq $h) { $script:tomouFoco++; [Win32]::Focus($anterior) | Out-Null }
}
function Apertar($e) { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Devolver }
function Marcar([string]$opcao) {
    (Achar $opcao $Tipo::RadioButton).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Devolver
}
# Poe o foco do teclado num icone da home: e isso que escolhe a area.
function Focar([string]$area) { (Achar $area $Tipo::Button).SetFocus(); Devolver }
function Voltar([int]$esperaMs = 900) { Apertar (AcharId 'BackButton'); Start-Sleep -Milliseconds $esperaMs }

# Os acentos sao montados com [char] porque o PowerShell 5.1 le este arquivo sem acentos.
$cedilha = [char]0xE7; $aTil = [char]0xE3; $oTil = [char]0xF5
$areas = @(
    @{ nome = 'Meu PC'; foto = 'meupc'; telas = @(@('Processos', 'processos', 3500), @('Disco', 'disco', 2500), @("Espa${cedilha}o", 'espaco', 6000), @("Seguran${cedilha}a", 'seguranca', 2500)) },
    @{ nome = 'Limpeza'; foto = 'limpeza'; telas = @(@('Limpeza', 'limpeza', 8000), @("Inicializa${cedilha}${aTil}o", 'inicializacao', 2000), @('Desinstalar', 'desinstalar', 12000), @("Apps pr$([char]0xE9)-instalados", 'pre-instalados', 4000), @('Tarefas agendadas', 'tarefas', 3500)) },
    @{ nome = 'Perfis'; foto = 'perfis'; telas = @(@('Perfis', 'perfis', 2300), @('Privacidade', 'privacidade', 1500)) },
    @{ nome = "Apar$([char]0xEA)ncia e uso"; foto = 'aparencia'; telas = @() },   # area de uma tela so: abre direto nela
    @{ nome = "Manuten${cedilha}${aTil}o"; foto = 'manutencao'; telas = @(@("Atualiza${cedilha}${oTil}es", 'atualizacoes', 1500), @('Drivers', 'drivers', 7000), @('Reparo', 'reparo', 1500)) },
    @{ nome = 'Rede e reparos'; foto = 'rede'; telas = @(@('DNS', 'dns', 2000), @('Reparos', 'reparos-rede', 1500), @('Arquivo hosts', 'hosts', 1500), @('Atalhos do Windows', 'atalhos', 1500)) }
)

try {
    # 1) As areas: home antes e depois da explicacao, a troca de tela, a lista e as ferramentas.
    $n = 1
    foreach ($area in $areas) {
        Focar $area.nome; Start-Sleep -Milliseconds 250; Foto "$n-home-$($area.foto)-antes-da-explicacao"
        Start-Sleep -Milliseconds 2000; Foto "$n-home-$($area.foto)"
        Apertar (Achar $area.nome $Tipo::Button)
        Start-Sleep -Milliseconds 120; Foto "$n-abrindo-$($area.foto)"   # no meio dos 450 ms da troca
        Start-Sleep -Milliseconds 1500
        Foto "$n-lista-$($area.foto)"
        foreach ($tela in $area.telas) {
            Apertar (Achar $tela[0] $Tipo::Button); Start-Sleep -Milliseconds $tela[2]; Foto "$n-$($tela[1])"
            if ($tela[1] -eq 'perfis') {
                # Perfis: marca a opcao "Personalizado" (so marcar nao muda nada) para ver os ajustes dela.
                Marcar "Personalizado. Voc$([char]0xEA) escolhe cada ajuste. O TuneBox guarda a sua escolha."
                Start-Sleep -Milliseconds 800; Foto "$n-perfis-personalizado"
            }
            Voltar
        }
        Apertar (AcharId 'BackButton'); Start-Sleep -Milliseconds 60; Foto "$n-voltando-$($area.foto)"   # no meio dos 250 ms
        Start-Sleep -Milliseconds 900
        $n++
    }

    # 2) Os botoes do canto.
    Apertar (AcharId 'HistoryButton'); Start-Sleep -Milliseconds 1500; Foto "$n-historico"; Voltar
    Apertar (AcharId 'SettingsButton'); Start-Sleep -Milliseconds 1500; Foto "$($n + 1)-configuracoes"

    # 3) Cada papel de parede, escolhido nas Configuracoes. Os tres novos, nas quatro cores.
    $fundos = @(@('Esferas', 'esferas'), @('Aurora', 'aurora'), @('Palco de luz', 'palco-de-luz'))
    foreach ($fundo in $fundos) {
        Marcar $fundo[0]; Start-Sleep -Milliseconds 1200; Voltar
        foreach ($area in $areas) { Focar $area.nome; Start-Sleep -Milliseconds 2600; Foto "fundo-$($fundo[1])-$($area.foto)" }
        Apertar (AcharId 'SettingsButton'); Start-Sleep -Milliseconds 1200
    }
    "preferencia gravada: $((Get-Content $prefs -Raw) -replace '\s+', ' ')"
    $antigos = @(@("Hiperespa${cedilha}o", 'hiperespaco'), @("Part$([char]0xED)culas", 'particulas'), @("Retr$([char]0xF4) neon", 'retro-neon'),
        @('Fase em pixel', 'fase-em-pixel'), @('Painel de jogo', 'painel-de-jogo'), @('Desligado', 'desligado'))
    foreach ($fundo in $antigos) { Marcar $fundo[0]; Start-Sleep -Milliseconds 1500; Foto "fundo-$($fundo[1])" }
    Marcar 'Palco de luz'; Start-Sleep -Milliseconds 800

    # 4) Movimento reduzido: a troca de tela tem de ser imediata (a foto logo depois ja mostra a lista inteira).
    Marcar 'Reduzido'; Start-Sleep -Milliseconds 800; Foto 'movimento-reduzido-configuracoes'; Voltar
    Apertar (Achar 'Meu PC' $Tipo::Button); Start-Sleep -Milliseconds 120; Foto 'movimento-reduzido-abrindo'
    Start-Sleep -Milliseconds 600; Voltar
    Apertar (AcharId 'SettingsButton'); Start-Sleep -Milliseconds 1200; Marcar 'Completo'; Start-Sleep -Milliseconds 500; Voltar

    "Vezes em que o TuneBox tomou o foco durante o teste: $tomouFoco"
    '-- registro do app --'; Get-Content $log
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue; Start-Sleep -Seconds 1
    if ($null -ne $antes) { Set-Content $prefs $antes -NoNewline -Encoding utf8 } else { Remove-Item $prefs -ErrorAction SilentlyContinue }
}
