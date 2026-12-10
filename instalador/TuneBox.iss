; Receita do instalador do TuneBox (Inno Setup 6). Não rode à mão: use scripts\gerar-instalador.ps1,
; que publica o app, confere os arquivos e chama o compilador do Inno Setup com Versao e Origem.

[Setup]
; O AppId identifica o programa para o Windows: NUNCA mude, ou a versão nova não substitui a antiga.
AppId={{7B0C6B0E-5E0B-4B57-9C0E-2F2E3A1D5C21}
AppName=TuneBox
AppVersion={#Versao}
UninstallDisplayName=TuneBox
AppPublisher=heyjuliocesar
AppPublisherURL=https://github.com/heyjuliocesar/Tune-Box
VersionInfoVersion={#Versao}
; Segurança: sempre em C:\Program Files, onde só administradores gravam. O TuneBox roda como
; administrador; numa pasta comum, qualquer programa poderia trocar um arquivo dele.
DefaultDirName={autopf}\TuneBox
DisableDirPage=yes
UsePreviousAppDir=no
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; 10.0.22000 = Windows 11.
MinVersion=10.0.22000
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no
SetupIconFile=..\src\TuneBox.App\Assets\TuneBox.ico
UninstallDisplayIcon={app}\TuneBox.App.exe
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\dist
OutputBaseFilename=TuneBox-Setup

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Files]
Source: "{#Origem}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\TuneBox"; Filename: "{app}\TuneBox.App.exe"
Name: "{autodesktop}\TuneBox"; Filename: "{app}\TuneBox.App.exe"

[Run]
; shellexec = abre como um duplo clique na conta de quem instalou; o TuneBox pede administrador sozinho.
Filename: "{app}\TuneBox.App.exe"; Description: "Abrir o TuneBox"; Flags: postinstall nowait skipifsilent shellexec

; Desinstalar tira só o que foi instalado. O Histórico e as preferências ficam (em
; %LocalAppData%\TuneBox e C:\ProgramData\TuneBox): é neles que está como desfazer cada mudança.
