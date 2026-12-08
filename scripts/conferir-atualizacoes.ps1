# Abre a tela Atualizacoes e clica nos dois botoes "Procurar" (como um leitor de tela faria).
# So consulta: nada e instalado. Usa a internet. Leva ate um minuto e meio.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-atualizacoes.ps1 -Pasta C:\algum\lugar
param([Parameter(Mandatory)][string]$Pasta)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
New-Item -ItemType Directory -Force $Pasta | Out-Null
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
# Clica num botao pelo identificador que ele tem no XAML (x:Name).
function Clicar([string]$id) {
    $A = [System.Windows.Automation.AutomationElement]
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id)
    $b = $A::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if (-not $b) { throw "Nao achei o botao $id." }
    $b.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}
# Le o texto de um elemento pelo identificador.
function Texto([string]$id) {
    $A = [System.Windows.Automation.AutomationElement]
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id)
    $A::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond).Current.Name
}

try {
    [Win32]::Focus($h) | Out-Null; Start-Sleep -Seconds 2
    1..3 | ForEach-Object { Tecla ([Win32]::VK_RIGHT) 400 }   # ate a area Manutencao
    Tecla ([Win32]::VK_RETURN) 1500                           # abre a lista da area
    Tecla ([Win32]::VK_RETURN) 1500                           # Atualizacoes e a primeira linha

    Clicar 'AppsSearch'
    Clicar 'WindowsSearch'
    # Espera as duas consultas terminarem (os botoes voltam a ficar habilitados), ate 90 s.
    $fim = (Get-Date).AddSeconds(90)
    do { Start-Sleep -Seconds 2 } while ((Get-Date) -lt $fim -and ((Texto 'AppsState') -like 'Perguntando*' -or (Texto 'WindowsState') -like 'Perguntando*'))
    "aplicativos: $(Texto 'AppsState')"
    "windows: $(Texto 'WindowsState')"
    Foto 'atualizacoes-depois-de-procurar'

    # Se o Windows tem o que instalar, o botao Instalar aparece: abre a confirmacao e cancela.
    $A = [System.Windows.Automation.AutomationElement]
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, 'WindowsInstall')
    if ($A::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)) {
        $antes = (Get-Item (Join-Path $env:ProgramData 'TuneBox\history.jsonl') -ErrorAction SilentlyContinue).Length
        Clicar 'WindowsInstall'; Start-Sleep -Milliseconds 1500
        Foto 'instalar-confirmacao'
        Tecla ([Win32]::VK_ESCAPE) 1500      # Esc = Cancelar
        Foto 'instalar-depois-de-cancelar'
        "windows depois de cancelar: $(Texto 'WindowsState')"
        $depois = (Get-Item (Join-Path $env:ProgramData 'TuneBox\history.jsonl') -ErrorAction SilentlyContinue).Length
        "Historico do ajudante identico depois de cancelar: $($antes -eq $depois)"
    }
    else { 'O botao Instalar nao apareceu (nada para o TuneBox instalar).' }
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue
    [Win32]::Focus($anterior) | Out-Null
}
