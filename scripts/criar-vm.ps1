# Cria a maquina virtual de testes "TuneBox-Teste" no Hyper-V e instala o Windows 11 sozinho.
# Roda uma vez, sem administrador (a conta precisa estar no grupo "Administradores do Hyper-V").
# Nao toca em nenhuma outra maquina virtual nem no Windows do PC.
# Uso: powershell -ExecutionPolicy Bypass -File scripts\criar-vm.ps1 -Iso C:\Users\julio\TuneBox-VM\Windows11.iso
#   A senha da conta de teste vem de C:\Users\julio\TuneBox-VM\senha.txt (fora do git).
# Depois de instalar: scripts\testar-na-vm.ps1 -Preparar (tira o snapshot "limpo").
# (Antes era o VirtualBox: sobre o Hyper-V ligado deste PC ele rodava lento demais.)
param(
    [Parameter(Mandatory)][string]$Iso,
    [int]$ImageIndex = 4   # 4 = Windows 11 Pro na ISO pt-BR de varias edicoes
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\vm\hyperv.ps1"
$usuario = 'tbteste'
$senha = (Get-Content "$base\senha.txt" -Raw).Trim()
if (Get-VM -Name $vm -ErrorAction SilentlyContinue) { throw "A maquina $vm ja existe." }

# 1. O disco de respostas: um CD pequeno com autounattend.xml (o instalador do Windows procura
#    esse arquivo em todo CD e responde sozinho as perguntas), a pos-instalacao e a fila.
$cd = Join-Path $base 'respostas'
Remove-Item $cd -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $cd | Out-Null
$s = [Security.SecurityElement]::Escape($senha)
$intl = @'
            <InputLocale>0416:00010416</InputLocale>
            <SystemLocale>pt-BR</SystemLocale>
            <UILanguage>pt-BR</UILanguage>
            <UserLocale>pt-BR</UserLocale>
'@
$comp = 'processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS"'
@"
<?xml version="1.0" encoding="utf-8"?>
<unattend xmlns="urn:schemas-microsoft-com:unattend" xmlns:wcm="http://schemas.microsoft.com/WMIConfig/2002/State">
    <settings pass="windowsPE">
        <component name="Microsoft-Windows-International-Core-WinPE" $comp>
            <SetupUILanguage><UILanguage>pt-BR</UILanguage></SetupUILanguage>
$intl        </component>
        <component name="Microsoft-Windows-Setup" $comp>
            <RunSynchronous>
                <RunSynchronousCommand wcm:action="add"><Order>1</Order><Path>reg add HKLM\SYSTEM\Setup\LabConfig /v BypassTPMCheck /t REG_DWORD /d 1 /f</Path></RunSynchronousCommand>
                <RunSynchronousCommand wcm:action="add"><Order>2</Order><Path>reg add HKLM\SYSTEM\Setup\LabConfig /v BypassSecureBootCheck /t REG_DWORD /d 1 /f</Path></RunSynchronousCommand>
            </RunSynchronous>
            <DiskConfiguration>
                <Disk wcm:action="add">
                    <DiskID>0</DiskID><WillWipeDisk>true</WillWipeDisk>
                    <CreatePartitions>
                        <CreatePartition wcm:action="add"><Order>1</Order><Type>EFI</Type><Size>300</Size></CreatePartition>
                        <CreatePartition wcm:action="add"><Order>2</Order><Type>MSR</Type><Size>16</Size></CreatePartition>
                        <CreatePartition wcm:action="add"><Order>3</Order><Type>Primary</Type><Extend>true</Extend></CreatePartition>
                    </CreatePartitions>
                    <ModifyPartitions>
                        <ModifyPartition wcm:action="add"><Order>1</Order><PartitionID>1</PartitionID><Format>FAT32</Format><Label>EFI</Label></ModifyPartition>
                        <ModifyPartition wcm:action="add"><Order>2</Order><PartitionID>3</PartitionID><Format>NTFS</Format><Label>Windows</Label><Letter>C</Letter></ModifyPartition>
                    </ModifyPartitions>
                </Disk>
            </DiskConfiguration>
            <ImageInstall><OSImage>
                <InstallFrom><MetaData wcm:action="add"><Key>/IMAGE/INDEX</Key><Value>$ImageIndex</Value></MetaData></InstallFrom>
                <InstallTo><DiskID>0</DiskID><PartitionID>3</PartitionID></InstallTo>
            </OSImage></ImageInstall>
            <UserData>
                <AcceptEula>true</AcceptEula>
                <!-- Chave generica publica de instalacao do Pro: instala sem ativar. -->
                <ProductKey><Key>VK7JG-NPHTM-C97JM-9MPGT-3V66T</Key><WillShowUI>OnError</WillShowUI></ProductKey>
            </UserData>
        </component>
    </settings>
    <settings pass="specialize">
        <component name="Microsoft-Windows-Shell-Setup" $comp>
            <ComputerName>TBTESTE</ComputerName>
            <TimeZone>E. South America Standard Time</TimeZone>
        </component>
        <component name="Microsoft-Windows-Deployment" $comp>
            <RunSynchronous>
                <RunSynchronousCommand wcm:action="add"><Order>1</Order><Path>reg add HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\OOBE /v BypassNRO /t REG_DWORD /d 1 /f</Path></RunSynchronousCommand>
                <!-- A conta e criada aqui, como sistema: o Windows 26300 ignorou o campo Group de
                     LocalAccounts (com "administrators" e com "Administradores") e a conta ficava
                     comum. S-1-5-32-544 e o grupo de administradores em qualquer idioma. -->
                <RunSynchronousCommand wcm:action="add"><Order>2</Order><Path>net user $usuario $senha /add /fullname:"TuneBox Teste" /passwordchg:no /y</Path></RunSynchronousCommand>
                <RunSynchronousCommand wcm:action="add"><Order>3</Order><Path>powershell -NoProfile -Command Add-LocalGroupMember -SID S-1-5-32-544 -Member $usuario</Path></RunSynchronousCommand>
                <RunSynchronousCommand wcm:action="add"><Order>4</Order><Path>net accounts /maxpwage:unlimited</Path></RunSynchronousCommand>
            </RunSynchronous>
        </component>
    </settings>
    <settings pass="oobeSystem">
        <component name="Microsoft-Windows-International-Core" $comp>
$intl        </component>
        <component name="Microsoft-Windows-Shell-Setup" $comp>
            <OOBE>
                <HideEULAPage>true</HideEULAPage>
                <HideOEMRegistrationScreen>true</HideOEMRegistrationScreen>
                <HideOnlineAccountScreens>true</HideOnlineAccountScreens>
                <HideLocalAccountScreen>true</HideLocalAccountScreen>
                <HideWirelessSetupInOOBE>true</HideWirelessSetupInOOBE>
                <ProtectYourPC>3</ProtectYourPC>
            </OOBE>
            <AutoLogon>
                <Enabled>true</Enabled><Username>$usuario</Username><LogonCount>999</LogonCount>
                <Password><Value>$s</Value><PlainText>true</PlainText></Password>
            </AutoLogon>
            <FirstLogonCommands>
                <SynchronousCommand wcm:action="add"><Order>1</Order>
                    <CommandLine>cmd /c for %d in (D E F G H) do if exist %d:\pos-instalacao.ps1 powershell -NoProfile -ExecutionPolicy Bypass -File %d:\pos-instalacao.ps1</CommandLine>
                </SynchronousCommand>
            </FirstLogonCommands>
        </component>
    </settings>
</unattend>
"@ | Set-Content (Join-Path $cd 'autounattend.xml') -Encoding UTF8

# Roda no primeiro login, como administrador: login automatico permanente, a pasta C:\TuneBox
# e a tarefa que roda a fila de testes na area de trabalho, como administrador.
@"
`$cd = Split-Path `$MyInvocation.MyCommand.Path
`$w = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
Set-ItemProperty `$w AutoAdminLogon '1'; Set-ItemProperty `$w DefaultUserName '$usuario'; Set-ItemProperty `$w DefaultPassword '$($senha -replace "'", "''")'
Remove-ItemProperty `$w AutoLogonCount -EA 0
New-Item -ItemType Directory -Force C:\TuneBox\fila,C:\TuneBox\saida,C:\TuneBox\teste | Out-Null
Copy-Item "`$cd\fila.ps1" C:\TuneBox\fila.ps1 -Force
Set-ItemProperty C:\TuneBox\fila.ps1 IsReadOnly `$false   # vem do CD marcado como so leitura
# Nome completo: o computador se chama TBTESTE e, sozinho, "tbteste" vira o computador.
`$quem = "`$env:COMPUTERNAME\$usuario"
`$a = New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File C:\TuneBox\fila.ps1'
`$t = New-ScheduledTaskTrigger -AtLogOn -User `$quem
`$p = New-ScheduledTaskPrincipal -UserId `$quem -LogonType Interactive -RunLevel Highest
`$s = New-ScheduledTaskSettingsSet -ExecutionTimeLimit 0 -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask TuneBoxFila -Action `$a -Trigger `$t -Principal `$p -Settings `$s -Force | Out-Null
powercfg /change standby-timeout-ac 0; powercfg /change monitor-timeout-ac 0; powercfg /change hibernate-timeout-ac 0
Start-ScheduledTask TuneBoxFila
"@ | Set-Content (Join-Path $cd 'pos-instalacao.ps1') -Encoding UTF8
Copy-Item "$PSScriptRoot\vm\fila.ps1" $cd

# Grava a pasta como .iso com o gravador de imagens que vem no Windows (IMAPI2).
Add-Type @'
using System; using System.IO; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public static class GravarIso {
    public static void Salvar(object fluxo, string arquivo) {
        var s = (IStream)fluxo; var buf = new byte[65536];
        IntPtr lidos = Marshal.AllocHGlobal(4);
        try {
            using (var f = File.Create(arquivo)) {
                while (true) { s.Read(buf, buf.Length, lidos); int n = Marshal.ReadInt32(lidos); if (n <= 0) break; f.Write(buf, 0, n); }
            }
        } finally { Marshal.FreeHGlobal(lidos); }
    }
}
'@
$img = New-Object -ComObject IMAPI2FS.MsftFileSystemImage
$img.FileSystemsToCreate = 3   # ISO9660 + Joliet
$img.VolumeName = 'RESPOSTAS'
$img.Root.AddTree($cd, $false)
$respostasIso = Join-Path $base 'respostas.iso'
[GravarIso]::Salvar($img.CreateResultImage().ImageStream, $respostasIso)
Remove-Item $cd -Recurse -Force   # a senha fica so dentro do .iso, fora do git

# 2. A maquina: geracao 2 (UEFI), Secure Boot, TPM, 4 nucleos, 8 GB, disco de 60 GB, internet
#    pela rede "Default Switch" do Hyper-V.
$pastaVm = Join-Path $base 'hyperv'
New-Item -ItemType Directory -Force $pastaVm | Out-Null
$disco = Join-Path $pastaVm "$vm.vhdx"
New-VM -Name $vm -Generation 2 -MemoryStartupBytes 8GB -NewVHDPath $disco -NewVHDSizeBytes 60GB `
    -Path $pastaVm -SwitchName 'Default Switch' | Out-Null
Set-VM $vm -ProcessorCount 4 -StaticMemory -AutomaticCheckpointsEnabled $false -CheckpointType Standard
Set-VMFirmware $vm -EnableSecureBoot On -SecureBootTemplate MicrosoftWindows
try { Set-VMKeyProtector $vm -NewLocalKeyProtector; Enable-VMTPM $vm; 'TPM ligado.' }
catch { "Sem TPM ($($_.Exception.Message)); o instalador pula a checagem." }
Get-VMIntegrationService $vm | Enable-VMIntegrationService   # os nomes vem traduzidos; liga todos
Add-VMDvdDrive $vm -Path $Iso
Add-VMDvdDrive $vm -Path $respostasIso
Set-VMFirmware $vm -FirstBootDevice (Get-VMDvdDrive $vm | Where-Object Path -eq $Iso)

# 3. Liga. O CD do Windows pede "aperte uma tecla para iniciar pelo CD": o teclado virtual aperta.
Start-VM $vm
1..20 | ForEach-Object { Start-Sleep -Milliseconds 700; Tecla 13 }
"Instalando. Acompanhe com: . scripts\vm\hyperv.ps1; Foto C:\caminho\foto.png"
