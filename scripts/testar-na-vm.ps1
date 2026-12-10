# Roda um teste do TuneBox DENTRO da maquina virtual "TuneBox-Teste" (Hyper-V), como administrador,
# e traz de volta o log, as fotos e o resultado. O PC de quem roda nao e alterado: tudo acontece na VM.
# Uso:
#   powershell -ExecutionPolicy Bypass -File scripts\testar-na-vm.ps1 -Teste dns -Pasta C:\fotos
#   ... -SemRestaurar      continua da VM como esta (sem voltar ao snapshot "limpo")
#   ... -Preparar          so uma vez, depois de criar-vm.ps1: tira o snapshot "limpo"
# Os testes estao em scripts\vm\teste.ps1 (parametro -Teste = um dos nomes de la).
# Antes, publique o app: dotnet publish src\TuneBox.App -c Release -r win-x64 --self-contained -o $env:USERPROFILE\TuneBox-VM\app
param(
    [string]$Teste,
    [string]$Pasta = "$env:USERPROFILE\TuneBox-VM\resultados",
    [switch]$SemRestaurar,
    [switch]$Preparar,
    [int]$LimiteMin = 30
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\vm\hyperv.ps1"

function Ligada { (Get-VM $vm).State -eq 'Running' }
function Desligar {
    if (-not (Ligada)) { return }
    Stop-VM $vm -Force -ErrorAction SilentlyContinue   # desliga pelo Windows de dentro
    if (Ligada) { Stop-VM $vm -TurnOff -Force }
}

# Poe um script na fila (scripts\vm\fila.ps1, que roda como administrador na area de trabalho
# da conta de teste) e espera ele acabar. Devolve o nome do trabalho.
function Rodar($sessao, [string]$conteudo, [int]$limiteMin) {
    $nome = 'job-' + (Get-Date -Format 'HHmmssfff')
    Invoke-Command -Session $sessao { param($n, $c) Set-Content "C:\TuneBox\fila\$n.tmp" $c -Encoding UTF8; Rename-Item "C:\TuneBox\fila\$n.tmp" "$n.ps1" } -ArgumentList $nome, $conteudo
    $fim = (Get-Date).AddMinutes($limiteMin)
    while (-not (Invoke-Command -Session $sessao { param($n) Test-Path "C:\TuneBox\saida\$n.fim" } -ArgumentList $nome)) {
        if ((Get-Date) -gt $fim) { throw "O trabalho $nome passou de $limiteMin minutos." }
        Start-Sleep -Seconds 3
    }
    $nome
}

# Espera a conta de teste entrar e a fila responder (um trabalho vazio que precisa terminar).
function Esperar-Fila($sessao) { Rodar $sessao 'exit 0' 10 | Out-Null }

if ($Preparar) {
    if (-not (Ligada)) { Start-VM $vm }
    # A instalacao ainda reinicia e a pos-instalacao cria C:\TuneBox no primeiro login: insiste
    # (sessao nova a cada volta) ate a fila existir.
    $fim = (Get-Date).AddHours(1)
    while ($true) {
        try {
            $s = Sessao 60
            if (Invoke-Command -Session $s { Test-Path C:\TuneBox\fila.ps1 }) { Esperar-Fila $s; Remove-PSSession $s; break }
            Remove-PSSession $s
        } catch { }
        if ((Get-Date) -gt $fim) { throw 'A instalacao nao terminou em 1 hora.' }
        Start-Sleep 20
    }
    Start-Sleep -Seconds 30   # deixa o Windows terminar de abrir a area de trabalho
    Desligar
    # Os CDs da instalacao saem; o disco passa a ser o primeiro a dar partida.
    Get-VMDvdDrive $vm | Remove-VMDvdDrive
    Set-VMFirmware $vm -FirstBootDevice (Get-VMHardDiskDrive $vm)
    Get-VMSnapshot $vm -Name limpo -ErrorAction SilentlyContinue | Remove-VMSnapshot
    Checkpoint-VM $vm -SnapshotName limpo
    'Snapshot "limpo" tirado.'
    return
}

if (-not $Teste) { throw 'Diga qual teste: -Teste <nome> (veja scripts\vm\teste.ps1).' }
$app = Join-Path $base 'app\TuneBox.App.exe'
if (-not (Test-Path $app)) { throw "Publique o app antes: falta $app" }

if (-not $SemRestaurar) {
    Desligar
    Restore-VMSnapshot -VMName $vm -Name limpo -Confirm:$false
}
if (-not (Ligada)) { Start-VM $vm }
$s = Sessao
Esperar-Fila $s

# O app vai num .zip (um arquivo so copia muito mais rapido que centenas).
$zip = Join-Path $base 'app.zip'
if (-not (Test-Path $zip) -or (Get-Item $zip).LastWriteTime -lt (Get-Item $app).LastWriteTime) {
    Remove-Item $zip -ErrorAction SilentlyContinue
    Compress-Archive "$base\app\*" $zip
}
Copy-Item -ToSession $s $zip, "$PSScriptRoot\vm\teste.ps1", "$PSScriptRoot\win32.ps1" -Destination C:\TuneBox\teste
if ($Teste -eq 'instalador') { Copy-Item -ToSession $s "$PSScriptRoot\..\dist\TuneBox-Setup.exe" -Destination C:\TuneBox\teste }

$saidaVm = "C:\TuneBox\saida\$Teste"
$destino = Join-Path $Pasta $Teste
Remove-Item $destino -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $destino | Out-Null
$expandir = @"
if (-not (Test-Path C:\TuneBox\app\TuneBox.App.exe) -or (Get-Item C:\TuneBox\teste\app.zip).LastWriteTime -gt (Get-Item C:\TuneBox\app\TuneBox.App.exe).LastWriteTime) {
    Remove-Item C:\TuneBox\app -Recurse -Force -ErrorAction SilentlyContinue
    Expand-Archive C:\TuneBox\teste\app.zip C:\TuneBox\app -Force
}

"@

if ($Teste -eq 'recusar-admin') {
    # Abre o app como conta comum (tarefa sem administrador). O app pede administrador ao Windows;
    # a janela do pedido fica numa tela protegida que script nenhum clica: quem responde e o
    # teclado virtual da VM (Esc = Nao), mandado daqui de fora.
    Rodar $s ($expandir + @"
New-Item -ItemType Directory -Force '$saidaVm' | Out-Null
`$a = New-ScheduledTaskAction -Execute C:\TuneBox\app\TuneBox.App.exe
`$p = New-ScheduledTaskPrincipal -UserId "`$env:COMPUTERNAME\tbteste" -LogonType Interactive -RunLevel Limited
Register-ScheduledTask TuneBoxComum -Action `$a -Principal `$p -Force | Out-Null
Start-ScheduledTask TuneBoxComum
"@) 5 | Out-Null
    Start-Sleep -Seconds 15
    Foto (Join-Path $destino 'pedido-de-administrador.png')
    Tecla 27   # Esc
    Start-Sleep -Seconds 20
    Foto (Join-Path $destino 'depois-de-recusar.png')
    $nome = Rodar $s @"
`$r = '$saidaVm\resultado.txt'
Set-Content `$r 'teste: recusar-admin'
`$p = Get-Process TuneBox.App -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
Add-Content `$r (`$(if (`$p) { 'PASSOU' } else { 'FALHOU' }) + '|depois do Nao, o app continua aberto: ' + [bool]`$p)
# O titulo e desenhado pelo app (o da janela do Windows e so "TuneBox"): le o texto pela acessibilidade.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
`$c = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::NameProperty), 'TuneBox (sem administrador)'
`$t = if (`$p) { [System.Windows.Automation.AutomationElement]::FromHandle(`$p.MainWindowHandle).FindFirst([System.Windows.Automation.TreeScope]::Descendants, `$c) }
Add-Content `$r (`$(if (`$t) { 'PASSOU' } else { 'FALHOU' }) + '|o titulo avisa: TuneBox (sem administrador)')
Get-Process TuneBox.App -ErrorAction SilentlyContinue | Stop-Process -Force
"@ 5
}
else {
    $nome = Rodar $s ($expandir + @"
& C:\TuneBox\teste\teste.ps1 -Teste '$Teste' -Saida '$saidaVm'
exit `$LASTEXITCODE
"@) $LimiteMin
}
Copy-Item -FromSession $s "C:\TuneBox\saida\$nome.log" -Destination $destino
if (Invoke-Command -Session $s { param($p) Test-Path $p } -ArgumentList $saidaVm) {
    Copy-Item -FromSession $s "$saidaVm\*" -Destination $destino -Recurse
}
Remove-PSSession $s
Foto (Join-Path $destino 'tela-final.png')
Get-Content (Join-Path $destino "$nome.log")
if (Test-Path (Join-Path $destino 'resultado.txt')) { '---'; Get-Content (Join-Path $destino 'resultado.txt') }
