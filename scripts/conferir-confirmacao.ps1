# Confere a janela de confirmacao SEM alterar nada: abre a tela Inicializacao, mexe em um
# interruptor (como um leitor de tela faria), fotografa a pergunta, CANCELA com Esc e prova que
# o registro do Windows ficou identico e que nada foi para o historico.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-confirmacao.ps1 -Pasta C:\algum\lugar
param([Parameter(Mandatory)][string]$Pasta)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$historico = Join-Path $env:LOCALAPPDATA 'TuneBox\history.jsonl'
New-Item -ItemType Directory -Force $Pasta | Out-Null

# Fotografa os interruptores de inicializacao do usuario como texto, para comparar antes e depois.
function Interruptores {
    $linhas = foreach ($sub in 'Run', 'StartupFolder') {
        $k = Get-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\$sub" -ErrorAction SilentlyContinue
        if ($k) { foreach ($n in ($k.GetValueNames() | Sort-Object)) { "$sub|$n|" + (($k.GetValue($n) | ForEach-Object { $_.ToString('X2') }) -join '') } }
    }
    $linhas -join "`n"
}
$antes = Interruptores
$historicoAntes = if (Test-Path $historico) { (Get-Item $historico).Length } else { -1 }

$anterior = [Win32]::GetForegroundWindow()
$p = Start-Process $exe -PassThru
Start-Sleep -Seconds 3
$p.Refresh(); $h = $p.MainWindowHandle

function Tecla([byte]$vk, [int]$esperaMs = 900) {
    if ([Win32]::GetForegroundWindow() -ne $h) { [Win32]::Focus($h) | Out-Null; Start-Sleep -Milliseconds 300 }
    if ([Win32]::GetForegroundWindow() -ne $h) { throw 'O TuneBox perdeu o foco; teste interrompido.' }
    [Win32]::Key($vk); Start-Sleep -Milliseconds $esperaMs
}
function Foto([string]$nome) { [Win32]::Snapshot($h, (Join-Path $Pasta "$nome.png")); "foto: $nome" }

try {
    [Win32]::Focus($h) | Out-Null; Start-Sleep -Seconds 2
    1..4 | ForEach-Object { Tecla ([Win32]::VK_RIGHT) 400 }   # ate o cartao Inicializacao
    Tecla ([Win32]::VK_RETURN) 2500

    # Acha o primeiro interruptor que pode ser mexido.
    $janela = [System.Windows.Automation.AutomationElement]::FromHandle($h)
    $todos = $janela.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $alvo = $null; $padrao = $null
    foreach ($e in $todos) {
        if ($e.Current.Name -like 'Abrir * junto com o Windows' -and $e.Current.IsEnabled -and
            $e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$padrao)) { $alvo = $e; break }
    }
    if (-not $alvo) { throw 'Nao achei nenhum interruptor que possa ser mexido.' }
    "interruptor: $($alvo.Current.Name)"

    $padrao.Toggle(); Start-Sleep -Milliseconds 1500
    Foto 'confirmacao'
    Tecla ([Win32]::VK_ESCAPE) 1500      # Esc = Cancelar
    Foto 'depois-de-cancelar'
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue
    [Win32]::Focus($anterior) | Out-Null
}

$historicoDepois = if (Test-Path $historico) { (Get-Item $historico).Length } else { -1 }
"registro identico depois de cancelar: $($antes -eq (Interruptores))"
"historico intocado: $($historicoAntes -eq $historicoDepois)"
