# Gera dist\TuneBox-Setup.exe: publica o app e monta o instalador com o Inno Setup 6.
# Nao publica nada na internet e nao instala nada neste PC.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\gerar-instalador.ps1
#   -Iscc  caminho do compilador do Inno Setup (copia portatil ou instalada)
#   -App   pasta ja publicada (sem isso, publica de novo)
param([string]$Iscc = "$env:USERPROFILE\TuneBox-VM\inno\ISCC.exe", [string]$App)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
if (-not (Test-Path $Iscc)) { throw "Nao achei o Inno Setup em $Iscc. Passe -Iscc com o caminho do ISCC.exe." }
if (-not $App) {
    $App = Join-Path $env:TEMP 'tunebox-publicado'
    Remove-Item $App -Recurse -Force -ErrorAction SilentlyContinue   # sem restos de uma versao antiga
    dotnet publish "$raiz\src\TuneBox.App" -c Release -r win-x64 --self-contained -o $App --nologo -v q
    if ($LASTEXITCODE) { throw 'O publish falhou.' }
}
# Sem o .pri (as telas compiladas) o app abre e fecha na hora.
foreach ($f in 'TuneBox.App.exe', 'TuneBox.App.pri') { if (-not (Test-Path "$App\$f")) { throw "Falta $f em $App." } }
$versao = (Get-Item "$App\TuneBox.App.exe").VersionInfo.FileVersion -replace '\.0$', ''   # 2.1.0.0 -> 2.1.0
& $Iscc /Qp "/DVersao=$versao" "/DOrigem=$App" "$raiz\instalador\TuneBox.iss"
if ($LASTEXITCODE) { throw 'O Inno Setup falhou.' }
$s = Get-Item "$raiz\dist\TuneBox-Setup.exe"
"{0}  {1:N1} MB  versao {2}" -f $s.FullName, ($s.Length / 1MB), $versao
"SHA256: $((Get-FileHash $s.FullName).Hash)"
