# Confere o defeito 2 do QA da 1.0: o mouse nao pode atrapalhar as setas. Deixa o ponteiro em
# cima de um item da fileira e confere duas coisas: que o foco nao mudou so por isso, e que
# depois cada seta anda exatamente um item. Quem diz qual item esta em foco e o Windows, do
# jeito que um leitor de tela pergunta.
# Desde a 1.6 confere tambem o contrario: o mouse que se MEXE sobre um item escolhe a area (o
# foco vai para ele), a explicacao com o botao Abrir aparece com o ponteiro parado e a seta
# seguinte parte do item escolhido pelo mouse.
# Leva uns 25 segundos, mexe no ponteiro e o devolve no fim: nao use teclado nem mouse enquanto roda.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-setas.ps1 [-Exe C:\copia\TuneBox.App.exe]
param([string]$Exe)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]

# Os itens da fileira, na ordem. Os acentos sao montados com [char] porque o PowerShell 5.1 le
# este arquivo sem acentos.
# (Nomes compridos de proposito: no PowerShell $a e $A sao a mesma variavel.)
$cedilha = [char]0xE7; $aTil = [char]0xE3
$nomes = 'Meu PC', 'Limpeza', 'Perfis', "Manuten${cedilha}${aTil}o"

$exe = if ($Exe) { $Exe } else { Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe' }
$anterior = [Win32]::GetForegroundWindow()
$ponteiro = New-Object Win32+POINT; [Win32]::GetCursorPos([ref]$ponteiro) | Out-Null
$p = Start-Process $exe -ArgumentList '--sem-admin' -PassThru
# Espera a janela existir (ate 10 s): numa maquina ocupada ela demora mais de 3 s.
for ($i = 0; $i -lt 40 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 250; $p.Refresh() }
Start-Sleep -Seconds 1
$h = $p.MainWindowHandle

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

    # 3) O mouse que desliza ate um item escolhe a area. Desliza em 20 passos, como uma
    #    mao: cada passo e um movimento de verdade, que a janela percebe.
    $alvo = 2 # Perfis
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, $nomes[$alvo])
    $caixa = $A::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond).Current.BoundingRectangle
    $xFim = [int]($caixa.Left + $caixa.Width / 2); $yFim = [int]($caixa.Top + $caixa.Height / 2)
    [Win32]::GlidePointer($xFim, $yFim)
    Start-Sleep -Milliseconds 700
    $onde = EmFoco; $total++
    if ($onde -eq $alvo) { $certas++; "Mouse deslizou ate $($nomes[$alvo]): o foco foi para ele" }
    else { "  mouse deslizou ate $($nomes[$alvo]), mas o foco ficou em $($A::FocusedElement.Current.Name)" }

    # 4) Com o ponteiro parado, a explicacao aparece e o botao Abrir passa a aceitar o foco.
    Start-Sleep -Milliseconds 1500
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, 'Abrir')
    $abrir = $A::FromHandle($h).FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    $total++
    if ($abrir -and $abrir.Current.IsKeyboardFocusable) { $certas++; 'Ponteiro parado: a explicacao com o botao Abrir apareceu' }
    else { '  ponteiro parado: o botao Abrir nao apareceu' }

    # 5) A seta seguinte parte do item que o mouse escolheu, com o ponteiro ainda em cima dele.
    Tecla ([Win32]::VK_RIGHT)
    $onde = EmFoco; $total++
    if ($onde -eq $alvo + 1) { $certas++; "Seta para a direita depois do mouse: foi para $($nomes[$alvo + 1])" }
    else { "  seta depois do mouse: esperado $($nomes[$alvo + 1]), ficou em $($A::FocusedElement.Current.Name)" }

    "Conferencias certas: $certas de $total"
    if ($certas -ne $total) { exit 1 }
}
finally {
    Stop-Process -Id $p.Id -Confirm:$false -ErrorAction SilentlyContinue
    [Win32]::SetCursorPos($ponteiro.X, $ponteiro.Y) | Out-Null
    [Win32]::Focus($anterior) | Out-Null
}
