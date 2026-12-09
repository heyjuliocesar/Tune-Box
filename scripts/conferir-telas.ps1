# Abre o TuneBox, percorre as telas pelo teclado e fotografa cada uma.
# Serve para conferir a interface depois de uma mudanca. Leva uns 30 segundos e precisa
# da janela em primeiro plano: nao use teclado nem mouse enquanto roda.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-telas.ps1 -Pasta C:\algum\lugar
param([Parameter(Mandatory)][string]$Pasta)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$log = Join-Path $env:TEMP 'tunebox-conferir.log'
New-Item -ItemType Directory -Force $Pasta | Out-Null
Remove-Item $log -ErrorAction SilentlyContinue

$anterior = [Win32]::GetForegroundWindow()
$env:TUNEBOX_MEDIR = $log
$p = Start-Process $exe -ArgumentList '--sem-admin' -PassThru
$env:TUNEBOX_MEDIR = $null
Start-Sleep -Seconds 3
$p.Refresh(); $h = $p.MainWindowHandle

# Aperta uma tecla so se o TuneBox estiver mesmo em foco, para nao digitar em outro programa.
function Tecla([byte]$vk, [int]$esperaMs = 900) {
    if ([Win32]::GetForegroundWindow() -ne $h) { [Win32]::Focus($h) | Out-Null; Start-Sleep -Milliseconds 300 }
    if ([Win32]::GetForegroundWindow() -ne $h) { throw 'O TuneBox perdeu o foco; teste interrompido.' }
    [Win32]::Key($vk); Start-Sleep -Milliseconds $esperaMs
}
function Foto([string]$nome) { [Win32]::Snapshot($h, (Join-Path $Pasta "$nome.png")); "foto: $nome" }

# As areas, na ordem da fileira, e as telas de cada uma: nome para a foto e quanto esperar a
# leitura terminar (ms). Area com uma tela so (Perfis) abre direto nela, sem lista.
$areas = @(
    @{ nome = 'meupc'; telas = @(@('processos', 3500), @('disco', 2500), @('espaco', 6000), @('seguranca', 2500)) },
    @{ nome = 'limpeza'; telas = @(@('limpeza', 8000), @('inicializacao', 2000), @('desinstalar', 12000), @('pre-instalados', 4000), @('tarefas', 3500)) },
    @{ nome = 'perfis'; telas = @(@('perfis', 2000), @('privacidade', 1500)) },
    @{ nome = 'aparencia'; telas = @(,@('aparencia', 2000)) },
    @{ nome = 'manutencao'; telas = @(@('atualizacoes', 1500), @('drivers', 7000), @('reparo', 1500)) },
    @{ nome = 'rede'; telas = @(@('dns', 2000), @('reparos-rede', 1500), @('hosts', 1500), @('atalhos', 1500)) }
)

try {
    [Win32]::Focus($h) | Out-Null; Start-Sleep -Seconds 2
    $n = 1
    foreach ($area in $areas) {
        if ($n -gt 1) {
            # Acabou de chegar na area: a explicacao so aparece depois de 1,2 s parado nela.
            Tecla ([Win32]::VK_RIGHT) 300; Foto "$n-home-$($area.nome)-antes-da-explicacao"
            Start-Sleep -Milliseconds 1800
        }
        Foto "$n-home-$($area.nome)"
        if ($area.telas.Count -eq 1) {
            Tecla ([Win32]::VK_RETURN) $area.telas[0][1]; Foto "$n-$($area.telas[0][0])"
        }
        else {
            Tecla ([Win32]::VK_RETURN) 1200; Foto "$n-lista-$($area.nome)"
            foreach ($tela in $area.telas) {
                Tecla ([Win32]::VK_RETURN) $tela[1]; Foto "$n-$($tela[0])"
                Tecla ([Win32]::VK_ESCAPE)          # volta para a lista, na mesma linha
                Tecla ([Win32]::VK_DOWN) 300        # proxima linha
            }
        }
        Tecla ([Win32]::VK_ESCAPE)                  # volta para a home
        $n++
    }
    # O Historico nao e uma area: e um botao no canto. Aciona pelo nome, como um leitor de tela.
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $A = [System.Windows.Automation.AutomationElement]
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, 'HistoryButton')
    $botao = $A::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    $botao.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 1500; Foto "$n-historico"
    Tecla ([Win32]::VK_ESCAPE)
    # As Configuracoes sao o outro botao do canto.
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, 'SettingsButton')
    $botao = $A::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    $botao.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 1500; Foto "$($n + 1)-configuracoes"
    Tecla ([Win32]::VK_ESCAPE); Foto "$($n + 2)-voltou-ao-launcher"
    '-- registro do app --'
    Get-Content $log
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue
    [Win32]::Focus($anterior) | Out-Null
}
