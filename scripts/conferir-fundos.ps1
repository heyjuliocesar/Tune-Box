# Abre o TuneBox, troca o fundo e o movimento pela tela Configuracoes (como um leitor de tela
# faria, sem mexer no mouse), fotografa cada fundo, confere se a imagem se mexe ou fica parada e
# se a escolha fica guardada entre uma abertura e outra. So muda a preferencia do proprio
# TuneBox, e no fim devolve a que estava antes. Leva uns dois minutos.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-fundos.ps1 -Pasta C:\algum\lugar
param([Parameter(Mandatory)][string]$Pasta)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$prefs = Join-Path $env:LOCALAPPDATA 'TuneBox\settings.json'
$log = Join-Path $env:TEMP 'tunebox-conferir.log'
New-Item -ItemType Directory -Force $Pasta | Out-Null
$antes = if (Test-Path $prefs) { Get-Content $prefs -Raw } else { $null }
$anterior = [Win32]::GetForegroundWindow()

function Abrir {
    Remove-Item $log -ErrorAction SilentlyContinue
    $env:TUNEBOX_MEDIR = $log
    $script:p = Start-Process $exe -ArgumentList '--sem-admin' -PassThru
    $env:TUNEBOX_MEDIR = $null
    Start-Sleep -Seconds 3
    $script:p.Refresh(); $script:h = $script:p.MainWindowHandle
    [Win32]::Focus($script:h) | Out-Null; Start-Sleep -Seconds 2
}
function Fechar { Stop-Process -Id $script:p.Id -Confirm:$false -ErrorAction SilentlyContinue; Start-Sleep -Seconds 1 }

# Procura um controle pelo nome que o leitor de tela enxerga.
function Achar($raiz, [string]$nome) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $nome)
    $e = $raiz.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if (-not $e) { throw "Nao achei o controle '$nome'." }
    $e
}
# "Aperta" um controle do jeito que ele aceitar: cada tipo de controle oferece um comando diferente.
function Acionar($e) {
    $o = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$o)) { $o.Invoke(); return }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$o)) { $o.Select(); return }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$o)) { $o.Toggle(); return }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$o)) { $o.Expand(); return }
    throw "O controle '$($e.Current.Name)' ($($e.Current.ControlType.ProgrammaticName)) nao aceita nenhum comando."
}
function Tecla([byte]$vk, [int]$esperaMs = 900) {
    if ([Win32]::GetForegroundWindow() -ne $script:h) { [Win32]::Focus($script:h) | Out-Null; Start-Sleep -Milliseconds 300 }
    if ([Win32]::GetForegroundWindow() -ne $script:h) { throw 'O TuneBox perdeu o foco; teste interrompido.' }
    [Win32]::Key($vk); Start-Sleep -Milliseconds $esperaMs
}
function Foto([string]$nome) { [Win32]::Snapshot($script:h, (Join-Path $Pasta "$nome.png")); "foto: $nome" }
# Abre as Configuracoes, marca uma opcao (fundo ou movimento) e fotografa a propria tela.
function Escolher([string]$item, [string]$foto) {
    $janela = [System.Windows.Automation.AutomationElement]::FromHandle($script:h)
    Acionar (Achar $janela ('Configura' + [char]0xE7 + [char]0xF5 + 'es'))
    Start-Sleep -Milliseconds 1200
    Acionar (Achar $janela $item)
    Start-Sleep -Milliseconds 1500
    if ($foto) { Foto $foto }
    Tecla ([Win32]::VK_ESCAPE) 1200      # volta para a home
}
# O fundo so esta "rodando" se a imagem muda; parado ou desligado, duas fotos seguidas saem iguais.
function Mexendo { [Win32]::Focus($script:h) | Out-Null; Start-Sleep -Milliseconds 500; [Win32]::Moving($script:h, 400) }

# Os nomes com acento sao montados pelo codigo da letra: o PowerShell 5 le este arquivo sem
# entender acentos e procuraria um nome errado.
$particulas = 'Part' + [char]0xED + 'culas'
$hiperespaco = 'Hiperespa' + [char]0xE7 + 'o'
$retro = 'Retr' + [char]0xF4 + ' neon'

try {
    Abrir
    Foto 'ao-abrir'; "ao abrir: imagem mudando = $(Mexendo)"
    Escolher 'Esferas' 'configuracoes'; Foto 'fundo-esferas'; "Esferas: imagem mudando = $(Mexendo)"
    "preferencia gravada: $(Get-Content $prefs -Raw)"
    Fechar; Abrir
    Foto 'fundo-esferas-depois-de-reabrir'
    Escolher 'Aurora'; Foto 'fundo-aurora'; "Aurora: imagem mudando = $(Mexendo)"
    Escolher 'Palco de luz'; Foto 'fundo-palco-de-luz'; "Palco de luz: imagem mudando = $(Mexendo)"
    # As quatro cores: cada area tinge o fundo com a sua.
    foreach ($area in 'limpeza', 'perfis', 'manutencao') { Tecla ([Win32]::VK_RIGHT) 2500; Foto "fundo-palco-de-luz-$area" }
    1..3 | ForEach-Object { Tecla ([Win32]::VK_LEFT) 300 }
    Escolher 'Reduzido'; Foto 'movimento-reduzido'; "Movimento reduzido: imagem mudando = $(Mexendo)  (esperado: False)"
    Escolher 'Completo'; "Movimento completo: imagem mudando = $(Mexendo)  (esperado: True)"
    Escolher 'Desligado'; Foto 'fundo-desligado'; "Desligado: imagem mudando = $(Mexendo)  (esperado: False)"
    Escolher $particulas; Foto 'fundo-particulas'
    Escolher $retro; Foto 'fundo-retro-neon'
    Escolher 'Fase em pixel'; Foto 'fundo-fase-em-pixel'
    Escolher 'Painel de jogo'; Foto 'fundo-painel-de-jogo'
    Escolher $hiperespaco; Foto 'fundo-hiperespaco'
    '-- registro do app --'; Get-Content $log
}
finally {
    Fechar
    if ($null -ne $antes) { Set-Content $prefs $antes -NoNewline -Encoding utf8 } else { Remove-Item $prefs -ErrorAction SilentlyContinue }
    [Win32]::Focus($anterior) | Out-Null
}
