# Funcoes comuns aos scripts da maquina virtual de testes no Hyper-V (criar-vm.ps1 e
# testar-na-vm.ps1). Precisa da conta no grupo "Administradores do Hyper-V" (ver
# docs\maquina-virtual.md); nada aqui pede administrador do Windows.
$vm = 'TuneBox-Teste'
$base = "$env:USERPROFILE\TuneBox-VM"
$ns = 'root\virtualization\v2'

function Maquina { Get-CimInstance -Namespace $ns -ClassName Msvm_ComputerSystem -Filter "ElementName='$vm'" }

# Fotografa a tela da VM (a mesma imagem que o Gerenciador do Hyper-V mostra) e grava em PNG.
# O Hyper-V entrega os pontos em 16 bits (RGB565); o .NET converte para PNG.
function Foto([string]$arquivo, [int]$largura = 1024, [int]$altura = 768) {
    Add-Type -AssemblyName System.Drawing
    $svc = Get-CimInstance -Namespace $ns -ClassName Msvm_VirtualSystemManagementService
    $cfg = Get-CimAssociatedInstance -InputObject (Maquina) -ResultClassName Msvm_VirtualSystemSettingData |
        Where-Object VirtualSystemType -eq 'Microsoft:Hyper-V:System:Realized'
    $r = Invoke-CimMethod -InputObject $svc -MethodName GetVirtualSystemThumbnailImage `
        -Arguments @{ TargetSystem = $cfg; WidthPixels = [uint16]$largura; HeightPixels = [uint16]$altura }
    $bmp = New-Object Drawing.Bitmap $largura, $altura, ([Drawing.Imaging.PixelFormat]::Format16bppRgb565)
    $dados = $bmp.LockBits((New-Object Drawing.Rectangle 0, 0, $largura, $altura), 'WriteOnly', $bmp.PixelFormat)
    [Runtime.InteropServices.Marshal]::Copy([byte[]]$r.ImageData, 0, $dados.Scan0, $largura * $altura * 2)   # vem 4 bytes a mais no fim
    $bmp.UnlockBits($dados)
    $bmp.Save($arquivo, [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

# Teclado virtual da VM. Tecla = codigo de tecla do Windows (13 = Enter, 27 = Esc).
# Funciona ate na tela protegida do pedido de administrador, onde script nenhum clica.
function Teclado { Get-CimAssociatedInstance -InputObject (Maquina) -ResultClassName Msvm_Keyboard }
function Tecla([int]$codigo) { Invoke-CimMethod -InputObject (Teclado) -MethodName TypeKey -Arguments @{ keyCode = $codigo } | Out-Null }

# Sessao do PowerShell dentro da VM (PowerShell Direct: passa pelo Hyper-V, sem rede).
function Credencial {
    $s = ConvertTo-SecureString (Get-Content "$base\senha.txt" -Raw).Trim() -AsPlainText -Force
    New-Object Management.Automation.PSCredential 'tbteste', $s
}
function Sessao([int]$limiteS = 900) {
    $fim = (Get-Date).AddSeconds($limiteS)
    while ($true) {
        try { return New-PSSession -VMName $vm -Credential (Credencial) -ErrorAction Stop }
        catch { if ((Get-Date) -gt $fim) { throw "A VM nao abriu sessao: $($_.Exception.Message)" }; Start-Sleep 10 }
    }
}
