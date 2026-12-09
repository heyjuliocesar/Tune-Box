# Abre cada tela da copia do TuneBox e diz se o app continuou vivo. So le; nao aciona nada dentro das telas.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-abrir-telas.ps1 -Pasta C:\fotos [-Exe C:\copia\TuneBox.App.exe]
param([Parameter(Mandatory)][string]$Pasta, [string]$Exe)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
if (-not $Exe) { $Exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe' }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$UIA = [System.Windows.Automation.AutomationElement]
$Tipo = [System.Windows.Automation.ControlType]
$Sub = [System.Windows.Automation.TreeScope]::Descendants
New-Item -ItemType Directory -Force $Pasta | Out-Null
$log = Join-Path $Pasta 'diag.log'
Remove-Item $log -ErrorAction SilentlyContinue
$anterior = [Win32]::GetForegroundWindow()
$c = [char]0xE7; $a = [char]0xE3; $o = [char]0xF5
$areas = @(
    @{ nome = 'Meu PC'; telas = @('Desempenho', 'Processos', 'Disco', "Espa${c}o", "Seguran${c}a") },
    @{ nome = 'Limpeza'; telas = @('Limpeza', "Inicializa${c}${a}o", 'Desinstalar', "Apps pr$([char]0xE9)-instalados", 'Tarefas agendadas') },
    @{ nome = 'Perfis'; telas = @('Perfis', 'Privacidade', 'FPS') },
    @{ nome = "Manuten${c}${a}o"; telas = @("Atualiza${c}${o}es", 'Drivers', 'Reparo') }
)
$script:p = $null; $script:h = 0
function Abrir {
    $env:TUNEBOX_MEDIR = $log
    $script:p = Start-Process $Exe -ArgumentList '--sem-admin' -PassThru
    $env:TUNEBOX_MEDIR = $null
    Start-Sleep -Seconds 5; $script:p.Refresh(); $script:h = $script:p.MainWindowHandle
}
function Botao([string]$nome) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($UIA::ControlTypeProperty, $Tipo::Button)
    foreach ($b in $UIA::FromHandle($script:h).FindAll($Sub, $cond)) { if ($b.Current.Name -eq $nome) { return $b } }
    throw "Nao achei $nome"
}
function Apertar($e) { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Voltar {
    $e = $UIA::FromHandle($script:h).FindFirst($Sub, (New-Object System.Windows.Automation.PropertyCondition($UIA::AutomationIdProperty, 'BackButton')))
    Apertar $e; Start-Sleep -Milliseconds 900
}
try {
    foreach ($area in $areas) {
        foreach ($tela in $area.telas) {
            if (-not $script:p -or $script:p.HasExited) { Abrir }
            try {
                Apertar (Botao $area.nome); Start-Sleep -Milliseconds 1600
                Apertar (Botao $tela); Start-Sleep -Milliseconds 2500
                if ($script:p.HasExited) { "FECHOU: $tela"; continue }
                [Win32]::Snapshot($script:h, (Join-Path $Pasta "tela-$($tela -replace '[^A-Za-z]', '').png"))
                "ok: $tela"
                Voltar; Voltar
            } catch { "ERRO em ${tela}: $($_.Exception.Message)"; if (-not $script:p.HasExited) { $script:p.Kill() } }
        }
    }
}
finally {
    if ($script:p -and -not $script:p.HasExited) { $script:p.CloseMainWindow() | Out-Null; Start-Sleep 1; if (-not $script:p.HasExited) { $script:p.Kill() } }
    [Win32]::Focus($anterior) | Out-Null
    if (Test-Path $log) { Get-Content $log | Select-String 'erro' | Select-Object -First 6 | ForEach-Object { $_.Line.Substring(0, [Math]::Min(700, $_.Line.Length)) } }
}
