# Confere o defeito 2 do QA da 1.0: o mouse nao pode atrapalhar as setas. Deixa o ponteiro em
# cima de um item da fileira e confere duas coisas: que o foco nao mudou so por isso, e que
# depois cada seta anda exatamente um item. Quem diz qual item esta em foco e o Windows, do
# jeito que um leitor de tela pergunta.
# Leva uns 20 segundos, mexe no ponteiro e o devolve no fim: nao use teclado nem mouse enquanto roda.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-setas.ps1
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]

# Os itens da fileira, na ordem. Os acentos sao montados com [char] porque o PowerShell 5.1 le
# este arquivo sem acentos.
# (Nomes compridos de proposito: no PowerShell $a e $A sao a mesma variavel.)
$cedilha = [char]0xE7; $aTil = [char]0xE3; $oTil = [char]0xF5
$nomes = 'Desempenho', 'Disco', "Seguran${cedilha}a", 'Limpeza', "Inicializa${cedilha}${aTil}o", "Atualiza${cedilha}${oTil}es", 'Perfis', 'Reparo'

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$anterior = [Win32]::GetForegroundWindow()
$ponteiro = New-Object Win32+POINT; [Win32]::GetCursorPos([ref]$ponteiro) | Out-Null
$p = Start-Process $exe -PassThru
Start-Sleep -Seconds 3
$p.Refresh(); $h = $p.MainWindowHandle

function EmFoco { [array]::IndexOf($nomes, $A::FocusedElement.Current.Name) }
function Tecla([byte]$vk) {
    if ([Win32]::GetForegroundWindow() -ne $h) { throw 'O TuneBox perdeu o foco; teste interrompido.' }
    [Win32]::Key($vk); Start-Sleep -Milliseconds 700
}

try {
    [Win32]::Focus($h) | Out-Null; Start-Sleep -Seconds 2
    # Poe o ponteiro em cima do item vizinho ao que esta em foco (um item e meio para a direita).
    $antes = EmFoco
    $item = $A::FocusedElement.Current.BoundingRectangle
    [Win32]::MovePointer([int]($item.Left + $item.Width * 1.6), [int]($item.Top + $item.Height / 2))
    Start-Sleep -Milliseconds 700

    # 1) So passar o mouse nao pode tirar o foco de onde o teclado o deixou.
    $onde = EmFoco
    $certas = 0; $total = 1
    if ($onde -eq $antes) { $certas++; "Ponteiro sobre o vizinho: o foco continuou em $($nomes[$antes])" }
    else { "  ponteiro sobre o vizinho: o foco saiu de $($nomes[$antes]) para $($A::FocusedElement.Current.Name)" }
    if ($onde -lt 0) { $onde = $antes }

    # 2) Com o ponteiro parado ali, cada seta anda exatamente um item.
    foreach ($passo in (@(1) * ($nomes.Count - 1)) + (@(-1) * ($nomes.Count - 1))) {
        if ($passo -eq 1) { Tecla ([Win32]::VK_RIGHT) } else { Tecla ([Win32]::VK_LEFT) }
        # Na ponta da fileira a seta nao tem para onde ir: o foco fica onde esta.
        $esperado = [math]::Max(0, [math]::Min($nomes.Count - 1, $onde + $passo))
        $onde = EmFoco; $total++
        if ($onde -eq $esperado) { $certas++ }
        else { "  seta $total ($(if ($passo -eq 1) { 'direita' } else { 'esquerda' })): esperado $($nomes[$esperado]), ficou em $($A::FocusedElement.Current.Name)" }
        if ($onde -lt 0) { $onde = $esperado }
    }
    "Conferencias certas: $certas de $total"
    if ($certas -ne $total) { exit 1 }
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue
    [Win32]::SetCursorPos($ponteiro.X, $ponteiro.Y) | Out-Null
    [Win32]::Focus($anterior) | Out-Null
}
