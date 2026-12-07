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
$p = Start-Process $exe -PassThru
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

try {
    [Win32]::Focus($h) | Out-Null; Start-Sleep -Seconds 2
    Foto '1-launcher-desempenho'
    Tecla ([Win32]::VK_RETURN) 1500; Foto '2-desempenho'
    Tecla ([Win32]::VK_ESCAPE);      Foto '3-voltou-ao-launcher'
    Tecla ([Win32]::VK_RIGHT);       Foto '4-launcher-disco'
    Tecla ([Win32]::VK_RETURN) 2500; Foto '5-disco'
    Tecla ([Win32]::VK_ESCAPE)
    Tecla ([Win32]::VK_RIGHT);       Foto '6-launcher-seguranca'
    Tecla ([Win32]::VK_RETURN) 2500; Foto '7-seguranca'
    Tecla ([Win32]::VK_ESCAPE)
    Tecla ([Win32]::VK_LEFT);        Foto '8-launcher-voltou-para-disco'
    '-- registro do app --'
    Get-Content $log
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue
    [Win32]::Focus($anterior) | Out-Null
}
