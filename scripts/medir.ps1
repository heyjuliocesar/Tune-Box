# Mede o prototipo do TuneBox: tempo de abertura, memoria, CPU e GPU.
# Antes: dotnet build src/TuneBox.App -c Release
# Uso:   powershell -ExecutionPolicy Bypass -File scripts\medir.ps1
# Durante a medicao a janela do TuneBox fica em primeiro plano: nao use teclado nem mouse.
param(
    [int]$Aberturas = 10,   # quantas vezes abrir o app para medir a abertura
    [int]$Segundos = 30,    # duracao de cada amostra de CPU/GPU
    [int]$Amostras = 3,     # amostras de CPU/GPU por estado
    [switch]$TestarAnimacoesReduzidas  # desliga "Efeitos de animacao" do Windows por alguns segundos e religa
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$log = Join-Path $env:TEMP 'tunebox-medir.log'
$dwmPid = (Get-Process dwm | Where-Object SessionId -eq (Get-Process -Id $PID).SessionId | Select-Object -First 1).Id

# Abre o app e devolve o processo, o tempo ate a janela ficar visivel (cronometro externo)
# e o tempo ate o primeiro quadro desenhado (anotado pelo proprio app).
function Start-App {
    Remove-Item $log -ErrorAction SilentlyContinue
    $env:TUNEBOX_MEDIR = $log
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $exe -PassThru
    $env:TUNEBOX_MEDIR = $null
    while ($true) {
        $p.Refresh()
        if ($p.MainWindowHandle -ne [IntPtr]::Zero -and [Win32]::IsWindowVisible($p.MainWindowHandle)) { break }
        Start-Sleep -Milliseconds 1
    }
    $visivel = $sw.ElapsedMilliseconds
    $quadro = $null
    while ($null -eq $quadro -and $sw.ElapsedMilliseconds -lt 15000) {
        $linha = Get-Content $log -ErrorAction SilentlyContinue | Where-Object { $_ -match 'primeiro quadro: (\d+)' } | Select-Object -First 1
        if ($linha -match 'primeiro quadro: (\d+)') { $quadro = [int]$Matches[1] } else { Start-Sleep -Milliseconds 5 }
    }
    [pscustomobject]@{ Processo = $p; Janela = $p.MainWindowHandle; VisivelMs = $visivel; PrimeiroQuadroMs = $quadro }
}

function Get-Memoria($p) {
    $p.Refresh()
    $c = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($p.Id)"
    [pscustomobject]@{
        PrivadaMB    = [math]::Round($c.WorkingSetPrivate / 1MB, 1)   # "Memoria" do Gerenciador de Tarefas
        TotalMB      = [math]::Round($p.WorkingSet64 / 1MB, 1)        # privada + DLLs compartilhadas
        ReservadaMB  = [math]::Round($p.PrivateMemorySize64 / 1MB, 1) # "commit"
    }
}

# CPU e GPU do app e do dwm.exe (compositor do Windows) durante $Segundos.
# CPU em "% de um nucleo": 100 = um nucleo inteiro ocupado.
function Measure-Carga($p, [string]$estado, [scriptblock]$valido) {
    $okInicio = & $valido
    $p.Refresh(); $t0 = $p.TotalProcessorTime
    $d0 = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$dwmPid"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $gpuApp = @(); $gpuDwm = @()
    while ($sw.Elapsed.TotalSeconds -lt $Segundos) {
        Start-Sleep -Seconds 1
        $g = Get-CimInstance Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine -Filter "Name LIKE 'pid[_]$($p.Id)[_]%' OR Name LIKE 'pid[_]$dwmPid[_]%'"
        $gpuApp += ($g | Where-Object Name -like "pid_$($p.Id)_*" | Measure-Object UtilizationPercentage -Sum).Sum
        $gpuDwm += ($g | Where-Object Name -like "pid_${dwmPid}_*" | Measure-Object UtilizationPercentage -Sum).Sum
    }
    $p.Refresh(); $t1 = $p.TotalProcessorTime; $dt = $sw.Elapsed.TotalSeconds
    $d1 = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$dwmPid"
    [pscustomobject]@{
        Estado     = $estado
        Valida     = ($okInicio -and (& $valido))
        CpuAppPct  = [math]::Round(($t1 - $t0).TotalSeconds / $dt * 100, 2)
        CpuDwmPct  = [math]::Round(($d1.PercentProcessorTime - $d0.PercentProcessorTime) / ($d1.Timestamp_Sys100NS - $d0.Timestamp_Sys100NS) * 100, 2)
        GpuAppPct  = [math]::Round(($gpuApp | Measure-Object -Average).Average, 2)
        GpuDwmPct  = [math]::Round(($gpuDwm | Measure-Object -Average).Average, 2)
    }
}

$anterior = [Win32]::GetForegroundWindow()

'== MAQUINA =='
(Get-CimInstance Win32_Processor).Name
Get-CimInstance Win32_VideoController | ForEach-Object { "$($_.Name) | $($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution) @ $($_.CurrentRefreshRate) Hz" }
"Nucleos logicos: $([Environment]::ProcessorCount) | Windows $([Environment]::OSVersion.Version) | Animacoes do Windows ligadas: $([Win32]::GetAnimations())"

"== ABERTURA ($Aberturas vezes) e memoria 5 s depois =="
$resultados = 1..$Aberturas | ForEach-Object {
    $a = Start-App
    Start-Sleep -Seconds 5
    $m = Get-Memoria $a.Processo
    Stop-Process -Id $a.Processo.Id -Confirm:$false; $a.Processo.WaitForExit()
    Start-Sleep -Seconds 1
    [pscustomobject]@{ N = $_; VisivelMs = $a.VisivelMs; PrimeiroQuadroMs = $a.PrimeiroQuadroMs; PrivadaMB = $m.PrivadaMB; TotalMB = $m.TotalMB; ReservadaMB = $m.ReservadaMB }
}
$resultados | Format-Table -AutoSize | Out-String
foreach ($col in 'VisivelMs', 'PrimeiroQuadroMs', 'PrivadaMB', 'TotalMB', 'ReservadaMB') {
    $s = $resultados | Measure-Object $col -Minimum -Maximum -Average
    $ord = @($resultados.$col | Sort-Object); $med = ($ord[[int][math]::Floor(($ord.Count - 1) / 2)] + $ord[[int][math]::Ceiling(($ord.Count - 1) / 2)]) / 2
    "{0,-17} min {1,7:F1}  mediana {2,7:F1}  media {3,7:F1}  max {4,7:F1}" -f $col, $s.Minimum, $med, $s.Average, $s.Maximum
}

"== CPU e GPU ($Amostras amostras de $Segundos s por estado) =="
$a = Start-App; $p = $a.Processo; $h = $a.Janela
$cargas = @()

[Win32]::Focus($h) | Out-Null; Start-Sleep -Seconds 3
"Fundo ligado, em foco: imagem mudando = $([Win32]::Moving($h, 150))"
$cargas += 1..$Amostras | ForEach-Object { Measure-Carga $p 'fundo ligado (em foco)' { [Win32]::GetForegroundWindow() -eq $h } }
"Memoria apos as amostras com fundo ligado: $(Get-Memoria $p)"

[Win32]::Focus([Win32]::GetShellWindow()) | Out-Null; Start-Sleep -Seconds 3
"Visivel sem foco: imagem mudando = $([Win32]::Moving($h, 150))"
$cargas += 1..$Amostras | ForEach-Object { Measure-Carga $p 'visivel, sem foco (fundo pausado)' { [Win32]::GetForegroundWindow() -ne $h -and -not [Win32]::IsIconic($h) } }

[Win32]::ShowWindow($h, [Win32]::SW_MINIMIZE) | Out-Null; Start-Sleep -Seconds 3
$cargas += 1..$Amostras | ForEach-Object { Measure-Carga $p 'minimizado' { [Win32]::IsIconic($h) } }
"Memoria minimizado: $(Get-Memoria $p)"

$cargas | Format-Table -AutoSize | Out-String
'-- registro do app --'
Get-Content $log
Stop-Process -Id $p.Id -Confirm:$false; $p.WaitForExit()

if ($TestarAnimacoesReduzidas) {
    '== ANIMACOES REDUZIDAS =='
    $antes = [Win32]::GetAnimations()
    try {
        [Win32]::SetAnimations($false)
        $a = Start-App; [Win32]::Focus($a.Janela) | Out-Null; Start-Sleep -Seconds 3
        "Aberto com animacoes desligadas, em foco: imagem mudando = $([Win32]::Moving($a.Janela, 150))  (esperado: False)"
        [Win32]::SetAnimations($true); Start-Sleep -Seconds 3
        "Animacoes religadas com o app aberto:     imagem mudando = $([Win32]::Moving($a.Janela, 150))  (esperado: True)"
        [Win32]::SetAnimations($false); Start-Sleep -Seconds 3
        "Animacoes desligadas com o app aberto:    imagem mudando = $([Win32]::Moving($a.Janela, 150))  (esperado: False)"
        '-- registro do app --'
        Get-Content $log
        Stop-Process -Id $a.Processo.Id -Confirm:$false
    }
    finally { [Win32]::SetAnimations($antes); "Opcao do Windows restaurada para: $([Win32]::GetAnimations())" }
}

[Win32]::Focus($anterior) | Out-Null
