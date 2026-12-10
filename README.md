# TuneBox

App de manutenção para Windows 11, de código aberto, com um menu em estilo de console.
Mostra a situação do PC, limpa o que sobra, atualiza aplicativos, troca perfis de desempenho e
chama as ferramentas de conserto do próprio Windows. Antes de qualquer alteração, diz o que vai
fazer, qual é o risco e como desfazer.

*English summary at the end.*

O que mudou em cada versão: [CHANGELOG.md](CHANGELOG.md). Como avisar sobre uma falha de
segurança e o que o app faz como administrador: [SECURITY.md](SECURITY.md).

![A tela inicial do TuneBox](docs/img/launcher.png)

## Situação

Versão **2.0.0 em teste pelo autor**. O código está completo e os testes automáticos passam.
Parte do que altera o sistema já rodou de verdade no PC do autor (perfis, sfc, exame do disco);
instalar atualizações e drivers, desinstalar e limpar ainda não. Ainda não há release para baixar. O andamento fica em [docs/planejamento.md](docs/planejamento.md), seção 13.

## O que faz

A tela inicial tem seis áreas. Parar numa delas mostra para que serve, o risco e a situação de
agora; abrir mostra as ferramentas da área.

| Área | Ferramenta | O que faz | Altera o PC? |
|---|---|---|---|
| Meu PC | Processos | Os programas abertos (cada um com os processos que abriu), com memória e processador; a lista se atualiza sozinha e tem o botão Encerrar nos da sua conta | Sim |
| Meu PC | Disco | Cada disco e o que o Windows diz da saúde dele | Não |
| Meu PC | Espaço | Quais pastas ocupam mais espaço, da maior para a menor | Não |
| Meu PC | Segurança | Se o antivírus e o firewall estão ligados | Não |
| Limpeza | Limpeza | Apaga temporários, sobras de erros, cache do DirectX, miniaturas, a lixeira, relatórios de erro do Windows e o cache do Windows Update; desliga e liga a hibernação (mostra o tamanho do `hiberfil.sys` antes) | Sim; a hibernação com Desfazer |
| Limpeza | Inicialização | Liga e desliga o que abre junto com o Windows | Sim, com Desfazer |
| Limpeza | Desinstalar | Lista os aplicativos que o winget conhece e desinstala um por vez | Sim |
| Limpeza | Apps pré-instalados | Remove da sua conta apps que vieram com o Windows, de uma lista fechada (nunca Edge, Store ou peças do sistema) | Sim |
| Limpeza | Tarefas agendadas | Liga e desliga as tarefas que não são do Windows e que a sua conta pode alterar | Sim, com Desfazer |
| Perfis | Perfis | Animações, os 12 efeitos visuais do Windows, transparência, plano de energia e Modo de Jogo de uma vez: quatro perfis prontos e um personalizado | Sim, com Desfazer |
| Perfis | Privacidade | Onze interruptores: anúncios, sugestões, busca na web, botão do Copilot, dicas da tela de bloqueio, apps sugeridos, localização, Recall e Otimização de Entrega (os dois últimos pedem administrador) | Sim, com Desfazer |
| Aparência e uso | Aparência e uso | Barra de tarefas à esquerda, esconder Visão de Tarefas e busca, menu de contexto clássico, segundos no relógio, "Finalizar tarefa" na barra, tela azul detalhada, menus sem atraso e mouse sem aceleração. Só mudam aparência e uso: não deixam o PC mais rápido. Para os Widgets, um botão abre as Configurações da barra de tarefas (o Windows não deixa programa nenhum esconder) | Sim, com Desfazer |
| Manutenção | Atualizações | Atualiza aplicativos pelo winget, um a um ou com "Marcar todos", instala componentes de jogos (Visual C++, .NET 8, DirectX) e as atualizações do Windows (menos drivers, opcionais e prévias) | Só depois de você confirmar |
| Manutenção | Drivers | Procura drivers novos só no Windows Update e instala, com ponto de restauração antes; também lista os instalados e copia os drivers de terceiros para uma pasta (pelo `pnputil` do Windows). Não abre site nem usa repositório de terceiros | Só depois de você confirmar |
| Manutenção | Reparo | Roda DISM, sfc e o exame do disco e guarda o relatório | Sim |
| Rede e reparos | DNS | Mostra o DNS de cada placa e troca por Cloudflare, Google, Quad9, AdGuard ou o automático; limpa o cache de DNS | Sim, com Desfazer |
| Rede e reparos | Reparos | Repara a rede (Winsock, TCP/IP, DNS; pede reinício), redefine o Windows Update e repara o winget | Sim |
| Rede e reparos | Arquivo hosts | Mostra e edita o arquivo hosts, conferindo cada linha e guardando uma cópia antes | Sim, com Desfazer |
| Rede e reparos | Atalhos do Windows | Abre telas do Windows: aplicativos, segurança, Windows Update, som, rede, impressoras, data e hora, energia, armazenamento e Gerenciador de Dispositivos | Não |
| (canto) | Histórico | Tudo o que o TuneBox já alterou, com Desfazer onde há volta. Uma mudança que falhou aparece como "Não aconteceu", sem Desfazer | — |
| (canto) | Configurações | Papel de parede e movimento do próprio TuneBox | Não |

Na lista de cada área, a ferramenta que pode alterar o PC tem um triângulo pequeno no canto do ícone.

![A lista de ferramentas da área Rede e reparos](docs/img/lista-da-area.png)

![A tela Aparência e uso](docs/img/aparencia-e-uso.png)

![A tela Limpeza, com o tamanho de cada item](docs/img/limpeza.png)

Oito papéis de parede animados. Os três da 1.1 (Palco de luz, que é o padrão, Esferas e Aurora)
mudam de cor conforme a área em foco e se deslocam um pouco com o mouse; os cinco da 1.0
(Hiperespaço, Partículas, Retrô neon, Fase em pixel, Painel de jogo) continuam à escolha. Todos
ficam parados quando a janela perde o foco, quando as animações do Windows estão desligadas ou
quando se escolhe "Movimento reduzido" nas Configurações, e somem na bateria e no alto contraste.

![O papel de parede Esferas na cor da área Perfis](docs/img/fundo-esferas.png)

![Confirmação antes de apagar arquivos: o que acontece, o risco e como desfazer](docs/img/confirmacao.png)

## O que o TuneBox não faz

- Não desliga antivírus, firewall nem outra proteção do Windows.
- Não promete ganho de desempenho sem medir antes e depois.
- Não "limpa o registro", não mexe em serviços em massa e não remove partes do Windows.
- Não mede FPS nem monitora o PC ao vivo: as telas FPS, de temperaturas e Desempenho (1.8 e 1.9)
  saíram na 1.10. O foco é limpeza, processos, melhorias do PC, drivers e reparo.
- Não envia nenhum dado para fora do PC. Só usa a internet quando você clica em "Procurar" nas
  telas Atualizações e Drivers.

## Como a segurança funciona

- Desde a 1.5 o app **pede administrador ao abrir** (decisão do autor): o Windows mostra o pedido
  uma vez, e não a cada ação. Se você recusar, ele abre mesmo assim, sem as ações que exigem
  administrador. Se a conta de administrador usada for outra, o app avisa.
- O que roda como administrador é apenas o **nome de uma ação de uma lista fixa** (o catálogo).
  Comandos, caminhos de arquivo e chaves de registro são recusados. Os testes em `AdminTests`
  provam a recusa.
- Toda alteração passa por uma confirmação (o que acontece, risco, como desfazer) e vai para o
  histórico. O que tem volta grava o valor anterior **antes** de mudar.
- Desde a 1.7, antes de mudar o registro (Perfis, Privacidade, Inicialização e os Desfazer deles),
  o app grava uma cópia das chaves que vai tocar em `%LocalAppData%\TuneBox\registro`, no formato
  `.reg` do Editor do Registro. Dois cliques no arquivo devolvem os valores.
- As ferramentas do Windows são chamadas pelo caminho completo dentro da pasta do sistema. O
  winget é o de dentro de `C:\Program Files\WindowsApps`, nunca o atalho da pasta da conta.
- O Desfazer que roda como administrador (hosts, DNS, hibernação, ajustes do PC inteiro) só vale
  para o que está no Histórico protegido, em `C:\ProgramData\TuneBox`, que só administradores
  alteram. A limpeza e as gravações nas pastas da conta conferem o caminho real e não seguem
  atalhos de pasta. A revisão completa está em [docs/seguranca-2.0.md](docs/seguranca-2.0.md).

Limite conhecido: o app é portátil, então a pasta dele pode ser alterada por qualquer programa
do usuário, que passaria a rodar como administrador na próxima abertura. **Extraia o TuneBox em
`C:\Program Files\TuneBox`** (só administradores gravam lá), e não em Downloads ou na Área de
Trabalho. Assinar o executável e ter um instalador fica para depois.

## Compilar e rodar

Precisa do Windows 11 e do [SDK do .NET 10](https://dotnet.microsoft.com/download).

```powershell
dotnet build -c Release
```

```powershell
dotnet test
```

```powershell
dotnet run --project src/TuneBox.App -c Release
```

## Organização

- `src/TuneBox.App`: a tela (WinUI 3).
- `src/TuneBox.Core`: o catálogo de ações e as leituras do sistema, sem tela.
- `tests/TuneBox.Tests`: os testes (xUnit).
- `scripts`: medição e conferência das telas (pelo teclado, ou sem tomar o foco de quem usa o PC).
- `docs`: o plano, as medições do protótipo e o desenho de cada entrega.

## Licença

[GPL-3.0](LICENSE). Os componentes de terceiros e a referência de desenho estão em
[THIRD-PARTY.md](THIRD-PARTY.md). O TuneBox não tem vínculo com a Microsoft nem com fabricantes
de consoles.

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
Version 2.0 adds two areas (Appearance and use: taskbar and Explorer tweaks; Network and repair:
DNS, network/Windows Update/winget repair, hosts editor, Windows shortcuts), five more privacy
switches, turning hibernation off and on, a third-party driver backup and game components
(Visual C++, .NET, DirectX) through winget.
Version 1.10 removes the FPS, temperature and live performance screens added in 1.8 and 1.9: the
app focuses on cleanup, processes, PC tweaks, drivers and repair.

Version 1.1 groups the tools into four areas on a new home screen, with animated wallpapers
tinted by the focused area.

Version 1.2 adds a read-only driver list, a read-only disk space view and a custom profile.

Version 1.3 adds a process list with End, app uninstall through winget, scheduled-task switches
and Windows Update installation through the elevated helper.

Version 1.4 adds per-account privacy switches and removal of preinstalled apps from a fixed list.

Version 1.5 asks for administrator once at start, covers the 12 Windows visual effects in
profiles, adds driver search and install through Windows Update only (restore point first),
select-all for app updates, search boxes in long lists and one progress panel for every task.

Status: 1.5.0 in testing by the author. Code and automated tests are complete; some
system-changing actions have run for real, others have not, and there is no release yet. The interface is in
Brazilian Portuguese.
