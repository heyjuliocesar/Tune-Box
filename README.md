# TuneBox

**Uma vida extra para o seu PC com Windows 11.** O TuneBox junta num lugar só a limpeza, os
ajustes e os consertos do Windows, com um menu que parece o de um videogame. É grátis, de código
aberto e em português.

[![Baixar o TuneBox](https://img.shields.io/badge/Baixar_o_TuneBox-7C3AED?style=for-the-badge)](https://github.com/heyjuliocesar/Tune-Box/releases/download/v2.1.1/TuneBox-Setup.exe)

**[Baixar o TuneBox 2.1.1](https://github.com/heyjuliocesar/Tune-Box/releases/download/v2.1.1/TuneBox-Setup.exe)** (63 MB, para Windows 11). É uma versão de teste; veja
[como instalar](#como-instalar).

Antes de mudar qualquer coisa, ele diz **o que vai acontecer**, **qual é o risco** e **como
desfazer**. Quem decide é você.

![A tela inicial do TuneBox](docs/img/launcher.png)

## O que ele faz

| Área | Para quê |
|---|---|
| 📊 **Meu PC** | Ver os programas abertos, a saúde dos discos, o que ocupa espaço e se o antivírus está ligado |
| 🧹 **Limpeza** | Apagar arquivos que sobraram, desinstalar programas e escolher o que abre sozinho |
| 🎮 **Perfis** | Trocar animações, energia e Modo de Jogo de uma vez, e cuidar da privacidade |
| 🖌️ **Aparência e uso** | Mudar a barra de tarefas, os menus e o mouse |
| 🔧 **Manutenção** | Atualizar aplicativos, drivers e o Windows, e rodar os consertos da Microsoft |
| 🌐 **Rede e reparos** | Trocar o DNS e consertar a internet ou o Windows Update |

Tudo o que o TuneBox muda fica no **Histórico**. O que tem volta mostra o botão **Desfazer**.

![A lista da área Rede e reparos, com as ferramentas em cartões](docs/img/lista-da-area.png)

![A tela Aparência e uso, com os interruptores](docs/img/aparencia-e-uso.png)

![A confirmação: o que vai acontecer, o risco e como desfazer](docs/img/confirmacao.png)

## Como instalar

> Esta é uma **versão de teste**: pode ter falhas. Guarde uma cópia do que for importante antes.

1. Baixe o arquivo **[TuneBox-Setup.exe](https://github.com/heyjuliocesar/Tune-Box/releases/download/v2.1.1/TuneBox-Setup.exe)**. Todas as versões ficam na página
   [Releases](https://github.com/heyjuliocesar/Tune-Box/releases).
2. Abra o arquivo, aceite o pedido do Windows e clique em **Instalar**.
3. Abra o **TuneBox** pelo atalho na área de trabalho.

Para tirar, use *Configurações > Aplicativos > Aplicativos instalados*, como qualquer programa.
O Histórico e as suas preferências ficam guardados, caso você volte.

### "O Windows protegeu o seu PC"

É provável que esse aviso azul, do SmartScreen, apareça ao abrir o instalador. Ele surge porque o
TuneBox é novo e não tem assinatura digital paga, e não porque o Windows achou um vírus.

Só continue se você baixou o arquivo da página Releases deste projeto: clique em **Mais
informações** e depois em **Executar assim mesmo**. Na dúvida, não execute.

### Por que ele pede administrador?

Limpar o Windows, trocar o DNS ou instalar atualizações exige essa permissão. O pedido aparece
uma vez, quando o TuneBox abre. Se você recusar, ele abre mesmo assim, só com o que não precisa dela.

## O que ele não faz

- Não promete deixar o PC ou os jogos mais rápidos.
- Não desliga antivírus, firewall nem outra proteção do Windows.
- Não "limpa o registro" nem remove partes do Windows.
- Não envia nenhum dado seu. Só usa a internet quando você pede para procurar, atualizar ou
  instalar alguma coisa.

## Achou um problema?

Abra uma [issue](https://github.com/heyjuliocesar/Tune-Box/issues) contando o que aconteceu. Se for
uma falha de segurança, **não** abra uma issue: veja [SECURITY.md](SECURITY.md).

---

# Parte técnica

Daqui para baixo é para quem programa ou quer conferir como o TuneBox funciona por dentro.

## Compilar e rodar

Precisa do Windows 11 e do [SDK do .NET 10](https://dotnet.microsoft.com/download).

```powershell
dotnet build -c Release
dotnet test
dotnet run --project src/TuneBox.App -c Release
```

`scripts\gerar-instalador.ps1` monta o `dist\TuneBox-Setup.exe` (precisa do
[Inno Setup 6](https://jrsoftware.org/isinfo.php)).

## Organização

- `src/TuneBox.App`: a tela (C#, WinUI 3).
- `src/TuneBox.Core`: o catálogo de ações e as leituras do sistema, sem tela.
- `tests/TuneBox.Tests`: os testes (xUnit).
- `instalador`: a receita do instalador.
- `scripts`: medição, conferência das telas e os testes na máquina virtual.
- `docs`: o plano, as medições e as revisões de segurança (documentos de trabalho do autor).

## Como a segurança funciona

- O que roda como administrador é só o **nome de uma ação de uma lista fixa** (o catálogo).
  Comandos, caminhos e chaves de registro vindos de fora são recusados; `AdminTests` prova a recusa.
- O que tem volta grava o valor anterior **antes** de mudar. Mudanças no registro também deixam
  uma cópia `.reg` em `%LocalAppData%\TuneBox\registro`.
- O Desfazer que roda como administrador (hosts, DNS, hibernação, ajustes do PC inteiro e tarefas
  de outros programas) só vale para o Histórico em `C:\ProgramData\TuneBox`, que só
  administradores alteram.
- As ferramentas do Windows são chamadas pelo caminho completo, e o winget só da pasta protegida
  do Windows.
- O instalador põe o app em `C:\Program Files\TuneBox`, onde programas comuns não gravam. Se você
  compilar e copiar à mão, use essa mesma pasta.

O que o app faz como administrador está em [SECURITY.md](SECURITY.md); as revisões, com o que
ficou aberto, em [docs/seguranca-2.0.md](docs/seguranca-2.0.md) e
[docs/seguranca-2.1.md](docs/seguranca-2.1.md). O que mudou em cada versão:
[CHANGELOG.md](CHANGELOG.md).

## Licença

[GPL-3.0](LICENSE). Componentes de terceiros e a referência de desenho:
[THIRD-PARTY.md](THIRD-PARTY.md). O TuneBox não tem vínculo com a Microsoft nem com fabricantes de
consoles.

---

## English summary

TuneBox is an open-source (GPL-3.0) maintenance app for Windows 11 with a console-style launcher,
written in C# (.NET 10, WinUI 3). It shows system status (running programs, disks, disk health,
antivirus and firewall), cleans temporary files, manages startup apps, updates apps through
winget, lists pending Windows updates, applies performance profiles (animations, transparency,
power plan, Game Mode) and runs the Windows repair tools (DISM, sfc, chkdsk).

Every change is previewed first (what happens, risk, how to undo) and written to a history;
reversible changes store the previous value before applying, and registry changes also leave a
`.reg` backup. Since 1.5 the app asks for administrator rights at start; administrator actions
accept only an action identifier from a fixed catalog, never commands, paths or registry keys.

Version 2.1 redesigns every screen with cards and plain-language rows, lets you turn scheduled
tasks of third-party programs on and off (with a protected Undo), updates apps with a single
Windows permission prompt, and adds an installer. Full history in [CHANGELOG.md](CHANGELOG.md)
(Portuguese).

Status: 2.1.1 is available as a pre-release on the [Releases](https://github.com/heyjuliocesar/Tune-Box/releases) page. The interface is in
Brazilian Portuguese.
