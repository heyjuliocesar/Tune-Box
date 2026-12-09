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
    @{ nome = 'Meu PC'; telas = @('Processos', 'Disco', "Espa${c}o", "Seguran${c}a") },
    @{ nome = 'Limpeza'; telas = @('Limpeza', "Inicializa${c}${a}o", 'Desinstalar', "Apps pr$([char]0xE9)-instalados", 'Tarefas agendadas') },
    @{ nome = 'Perfis'; telas = @('Perfis', 'Privacidade') },
    @{ nome = "Apar$([char]0xEA)ncia e uso"; telas = @("Apar$([char]0xEA)ncia e uso"); direta = $true },   # abre direto na tela
    @{ nome = "Manuten${c}${a}o"; telas = @("Atualiza${c}${o}es", 'Drivers', 'Reparo') },
    @{ nome = 'Rede e reparos'; telas = @('DNS', 'Reparos', 'Arquivo hosts', 'Atalhos do Windows') }
)
$script:p = $null; $script:h = 0
function Abrir {
    $env:TUNEBOX_MEDIR = $log
    $script:h = 0
    $script:p = Start-Process $Exe -ArgumentList '--sem-admin' -PassThru
    $env:TUNEBOX_MEDIR = $null
    # Espera a janela existir (ate 20 s) e mais um pouco para a home montar os icones.
    for ($i = 0; $i -lt 100 -and $script:h -eq 0; $i++) { Start-Sleep -Milliseconds 200; $script:p.Refresh(); $script:h = $script:p.MainWindowHandle }
    if ($script:h -eq 0) { throw "A janela do TuneBox nao abriu em 20 s" }
    Start-Sleep -Seconds 2
}
# Procura o botao de novo a cada 200 ms, por ate 10 s, em vez de esperar um tempo fixo: a lista
# da area pode demorar a aparecer. $script:ms guarda quanto demorou, para o relatorio.
function Botao([string]$nome, [int]$limite = 10000) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($UIA::ControlTypeProperty, $Tipo::Button)
    $relogio = [Diagnostics.Stopwatch]::StartNew()
    do {
        foreach ($b in $UIA::FromHandle($script:h).FindAll($Sub, $cond)) {
            if ($b.Current.Name -eq $nome) { $script:ms = $relogio.ElapsedMilliseconds; return $b }
        }
        Start-Sleep -Milliseconds 200
    } while ($relogio.ElapsedMilliseconds -lt $limite)
    throw "Nao achei $nome"
}
# A home fica na tela durante os 450 ms da animacao de abrir uma area. Limpeza e Perfis tem uma
# tela com o mesmo nome da area: sem esperar, o script acharia o icone da home e nao a fileira.
# Espera sumir o icone de outra area, sinal de que a home saiu.
function EsperarHomeSair([string]$outraArea) {
    $relogio = [Diagnostics.Stopwatch]::StartNew()
    while ($relogio.ElapsedMilliseconds -lt 10000) {
        try { Botao $outraArea 0 | Out-Null } catch { return }
        Start-Sleep -Milliseconds 100
    }
    throw "A home nao saiu em 10 s"
}
function Apertar($e) { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Voltar {
    $cond = New-Object System.Windows.Automation.PropertyCondition($UIA::AutomationIdProperty, 'BackButton')
    for ($i = 0; $i -lt 50; $i++) {
        $e = $UIA::FromHandle($script:h).FindFirst($Sub, $cond)
        if ($e) { Apertar $e; Start-Sleep -Milliseconds 900; return }
        Start-Sleep -Milliseconds 200
    }
    throw "Nao achei o botao Voltar"
}
try {
    foreach ($area in $areas) {
        foreach ($tela in $area.telas) {
            if (-not $script:p -or $script:p.HasExited) { Abrir }
            try {
                Apertar (Botao $area.nome); $msArea = $script:ms
                EsperarHomeSair ($areas | Where-Object { $_.nome -ne $area.nome } | Select-Object -First 1).nome
                if ($area.direta) { $msTela = 0 } else { Apertar (Botao $tela); $msTela = $script:ms }
                Start-Sleep -Milliseconds 2500
                if ($script:p.HasExited) { "FECHOU: $tela"; continue }
                [Win32]::Snapshot($script:h, (Join-Path $Pasta "tela-$($tela -replace '[^A-Za-z]', '').png"))
                "ok: $tela (area achada em $msArea ms, tela em $msTela ms)"
                Voltar; if (-not $area.direta) { Voltar }
            } catch { "ERRO em ${tela}: $($_.Exception.Message)"; if (-not $script:p.HasExited) { $script:p.Kill() } }
        }
    }
}
finally {
    if ($script:p -and -not $script:p.HasExited) { $script:p.CloseMainWindow() | Out-Null; Start-Sleep 1; if (-not $script:p.HasExited) { $script:p.Kill() } }
    [Win32]::Focus($anterior) | Out-Null
    if (Test-Path $log) { Get-Content $log | Select-String 'erro' | Select-Object -First 6 | ForEach-Object { $_.Line.Substring(0, [Math]::Min(700, $_.Line.Length)) } }
}
