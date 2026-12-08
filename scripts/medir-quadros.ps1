# Mede a fluidez do TuneBox: quadros por segundo e o maior intervalo entre dois quadros, contados
# pelo proprio app (Diag.CountFrames). Abre o app, devolve o foco a quem estava com ele, espera e
# fecha. Nao altera nada no Windows.
# Mede a thread da interface, nao o compositor do Windows: serve para comparar versoes.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\medir-quadros.ps1 [-Exe caminho] [-Segundos 20]
#      -Log arquivo: em vez de abrir o app, resume um registro ja gravado (o do conferir-visual, por exemplo).
param([string]$Exe, [int]$Segundos = 20, [string]$Log)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"

if (-not $Log) {
    if (-not $Exe) { $Exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe' }
    $Log = Join-Path $env:TEMP 'tunebox-quadros.log'
    Remove-Item $Log -ErrorAction SilentlyContinue
    $anterior = [Win32]::GetForegroundWindow()
    $env:TUNEBOX_MEDIR = $Log
    $p = Start-Process $Exe -ArgumentList '--sem-admin' -PassThru
    $env:TUNEBOX_MEDIR = $null
    Start-Sleep -Seconds 3
    $p.Refresh()
    if ([Win32]::GetForegroundWindow() -eq $p.MainWindowHandle) { [Win32]::Focus($anterior) | Out-Null }
    Start-Sleep -Seconds $Segundos
    $p | Stop-Process -Confirm:$false
}

$linhas = Get-Content $Log
$linhas | Where-Object { $_ -match 'fundo: ' } | ForEach-Object { $_ }
$q = @(); $pior = @()
foreach ($l in $linhas) { if ($l -match 'quadros: (\d+) pior: (\d+) ms') { $q += [int]$Matches[1]; $pior += [int]$Matches[2] } }
# O primeiro segundo e o da abertura: fica fora da conta.
if ($q.Count -gt 1) { $q = $q[1..($q.Count - 1)]; $pior = $pior[1..($pior.Count - 1)] }
if ($q.Count -eq 0) { 'Sem leituras de quadros.'; exit 1 }
$ord = $q | Sort-Object
"segundos medidos: $($q.Count)"
"quadros por segundo: minimo $($ord[0]), mediana $($ord[[int]($ord.Count / 2)]), maximo $($ord[-1])"
"maior intervalo entre quadros: $(($pior | Measure-Object -Maximum).Maximum) ms; segundos com intervalo acima de 50 ms: $(@($pior | Where-Object { $_ -gt 50 }).Count)"
