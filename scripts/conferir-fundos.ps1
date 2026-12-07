# Abre o TuneBox, troca o fundo pelo menu (como um leitor de tela faria, sem mexer no mouse),
# fotografa cada fundo e confere que a escolha fica guardada entre uma abertura e outra.
# No fim devolve a preferencia que estava antes.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\conferir-fundos.ps1 -Pasta C:\algum\lugar
param([Parameter(Mandatory)][string]$Pasta)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\win32.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$exe = Join-Path $PSScriptRoot '..\src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe'
$prefs = Join-Path $env:LOCALAPPDATA 'TuneBox\settings.json'
$log = Join-Path $env:TEMP 'tunebox-conferir.log'
New-Item -ItemType Directory -Force $Pasta | Out-Null
$antes = if (Test-Path $prefs) { Get-Content $prefs -Raw } else { $null }
$anterior = [Win32]::GetForegroundWindow()

function Abrir {
    Remove-Item $log -ErrorAction SilentlyContinue
    $env:TUNEBOX_MEDIR = $log
    $script:p = Start-Process $exe -PassThru
    $env:TUNEBOX_MEDIR = $null
    Start-Sleep -Seconds 3
    $script:p.Refresh(); $script:h = $script:p.MainWindowHandle
    [Win32]::Focus($script:h) | Out-Null; Start-Sleep -Seconds 2
}
function Fechar { Stop-Process -Id $script:p.Id -Confirm:$false -ErrorAction SilentlyContinue; Start-Sleep -Seconds 1 }

# Procura um controle pelo nome que o leitor de tela enxerga.
function Achar($raiz, [string]$nome) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $nome)
    $e = $raiz.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
    if (-not $e) { throw "Nao achei o controle '$nome'." }
    $e
}
# "Aperta" um controle do jeito que ele aceitar: cada tipo de controle oferece um comando diferente.
function Acionar($e) {
    $o = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$o)) { $o.Invoke(); return }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$o)) { $o.Select(); return }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$o)) { $o.Toggle(); return }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$o)) { $o.Expand(); return }
    throw "O controle '$($e.Current.Name)' ($($e.Current.ControlType.ProgrammaticName)) nao aceita nenhum comando."
}
function Escolher([string]$item) {
    $janela = [System.Windows.Automation.AutomationElement]::FromHandle($script:h)
    Acionar (Achar $janela 'Escolher o fundo animado')
    Start-Sleep -Milliseconds 800
    # O menu abre numa janelinha propria; por isso a busca parte da area de trabalho.
    Acionar (Achar ([System.Windows.Automation.AutomationElement]::RootElement) $item)
    Start-Sleep -Seconds 2
}
function Foto([string]$nome) { [Win32]::Snapshot($script:h, (Join-Path $Pasta "$nome.png")); "foto: $nome" }

# Os nomes com acento sao montados pelo codigo da letra: o PowerShell 5 le este arquivo sem
# entender acentos e procuraria um nome errado.
$particulas = 'Part' + [char]0xED + 'culas'
$hiperespaco = 'Hiperespa' + [char]0xE7 + 'o'

try {
    Abrir
    Escolher $particulas; Foto 'fundo-particulas'
    "preferencia gravada: $(Get-Content $prefs -Raw)"
    Fechar; Abrir
    Foto 'fundo-particulas-depois-de-reabrir'
    Escolher 'Desligado'; Foto 'fundo-desligado'
    Escolher ('Retr' + [char]0xF4 + ' neon'); Foto 'fundo-retro-neon'
    Escolher 'Fase em pixel'; Foto 'fundo-fase-em-pixel'
    Escolher 'Painel de jogo'; Foto 'fundo-painel-de-jogo'
    Escolher $hiperespaco; Foto 'fundo-hiperespaco'
    '-- registro do app --'; Get-Content $log
}
finally {
    Fechar
    if ($null -ne $antes) { Set-Content $prefs $antes -NoNewline -Encoding utf8 } else { Remove-Item $prefs -ErrorAction SilentlyContinue }
    [Win32]::Focus($anterior) | Out-Null
}
