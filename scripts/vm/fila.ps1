# Roda DENTRO da maquina virtual, na area de trabalho da conta de teste, como administrador
# (tarefa agendada "TuneBoxFila", criada na instalacao). Fica olhando C:\TuneBox\fila: cada .ps1
# que aparece la e rodado uma vez; a saida vai para C:\TuneBox\saida\<nome>.log e, no fim,
# <nome>.fim recebe o codigo de saida. E assim que o testar-na-vm.ps1 roda coisas como
# administrador na sessao que tem tela (uma sessao do PowerShell Direct nao tem tela).
$fila = 'C:\TuneBox\fila'; $saida = 'C:\TuneBox\saida'
New-Item -ItemType Directory -Force $fila, $saida | Out-Null
Set-Content "$saida\fila-viva.txt" (Get-Date -Format o)
while ($true) {
    foreach ($job in Get-ChildItem "$fila\*.ps1") {
        $nome = $job.BaseName
        Move-Item $job.FullName "$saida\$nome.ps1" -Force
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$saida\$nome.ps1" *> "$saida\$nome.log"
        Set-Content "$saida\$nome.fim" $LASTEXITCODE
    }
    Start-Sleep -Seconds 2
}
