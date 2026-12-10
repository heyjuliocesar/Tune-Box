# Revisão de segurança da 2.0

Data: 10/12/2026. Desde a 1.5 o TuneBox abre como administrador. A pergunta da revisão: **um
programa ou arquivo SEM administrador consegue fazer o TuneBox (administrador) fazer algo que
ele sozinho não conseguiria?** Isso seria uma "elevação de privilégio": o programa comum usa o
TuneBox como degrau.

Como foi feita: leitura do código de tudo o que roda como administrador, um teste automático para
cada ataque encontrado (`tests/TuneBox.Tests/SecurityTests.cs`, visto falhar antes da correção)
e os ataques de verdade na máquina virtual (`scripts\testar-na-vm.ps1 -Teste seguranca`). Nada
foi atacado no PC do Júlio.

## Resumo

| # | Problema | Gravidade | Situação |
|---|---|---|---|
| 1 | winget rodado como administrador a partir da pasta da conta | **Alta** | Corrigido, provado na VM |
| 2 | Desfazer do hosts e do DNS confiava no Histórico que a conta edita | **Média** | Corrigido, provado na VM |
| 3 | Pasta do app (portátil) alterável pela conta | **Média** | Aberto: documentado no README |
| 4 | `C:\ProgramData\TuneBox` plantada antes (junção ou arquivo falso) | Média | Corrigido, provado na VM |
| 5 | Gravações do administrador em `%LocalAppData%\TuneBox` por junção | Média-baixa | Corrigido |
| 6 | Limpeza: pasta trocada por junção no meio da varredura | Baixa | Corrigido |
| 7 | Desfazer de tarefa agendada de outro programa | Baixa | Corrigido |
| 8 | Ajuste do PC inteiro desfeito com valor do Histórico da conta | Baixa | Corrigido (junto do 2) |
| 9 | Arquivo do código de saída do winget no Temp | Baixa | Aberto (só engana o resultado) |

## Os problemas

### 1. winget pela pasta da conta (alta)

**Ataque.** O TuneBox rodava `%LocalAppData%\Microsoft\WindowsApps\winget.exe`. Essa pasta é da
conta comum: qualquer programa sem administrador apaga esse atalho e põe no lugar um programa
seu com o mesmo nome. Na próxima vez que o Júlio clicasse em "Procurar atualizações", "Atualizar",
"Desinstalar" ou "Reparar o winget", o programa do atacante rodaria **como administrador**.

**Correção.** O arquivo da pasta da conta é um "atalho de aplicativo" do Windows, que guarda o
caminho do winget de verdade. O TuneBox lê esse caminho (`Winget.AppExecLinkTarget`) e só o aceita
se for o `winget.exe` da pasta do Instalador de Aplicativos da Microsoft dentro de
`C:\Program Files\WindowsApps` (`Winget.IsTrustedTarget`), onde só o Windows grava. Se o atalho
foi trocado por um programa comum, não há caminho para ler: o TuneBox diz que o winget não foi
encontrado e não roda nada.

**Testes.** `So_o_winget_da_pasta_protegida_do_Windows_e_aceito`, `Le_o_destino_do_atalho_...`,
`Neste_PC_o_winget_usado_e_o_da_pasta_protegida`. **VM:** ver a seção "Provas na máquina virtual".

### 2. Desfazer com dados de um Histórico editável (média)

**Ataque.** O Histórico ficava em `%LocalAppData%\TuneBox\history.jsonl`, que qualquer programa
da conta edita. Um registro plantado "Gravar o arquivo hosts" com o texto
`1.2.3.4 banco.com.br` aparecia com o botão Desfazer; um clique gravaria esse texto no hosts do
sistema (como administrador), mandando o site do banco para o servidor do atacante. O mesmo com
o DNS (trocar o DNS de todas as placas por um servidor do atacante). A confirmação não mostrava o
texto, então o Júlio não perceberia.

**Correção.** As ações de administrador com Desfazer (hosts, DNS, hibernação e os ajustes do PC
inteiro em Aparência e uso) gravam no Histórico protegido, `C:\ProgramData\TuneBox\history.jsonl`,
cuja pasta o app tranca (só administradores e o sistema gravam). A tela Histórico só oferece o
Desfazer dessas ações para registros que vieram de lá (`History.UndoNeedsAdmin` e
`History.TrustedForUndo`). Registros dessas ações no Histórico da conta continuam aparecendo, como
texto, sem Desfazer.

**Efeito colateral.** O que foi feito antes desta correção (hosts, DNS, hibernação e ajustes do
PC inteiro gravados no Histórico da conta) perde o botão Desfazer. A cópia do hosts em
`%LocalAppData%\TuneBox\hosts` e as cópias `.reg` continuam lá para voltar à mão.

### 3. Pasta do app portátil (média, aberto)

**Ataque.** O TuneBox é um .zip: se for extraído em Downloads ou na Área de Trabalho, qualquer
programa da conta troca o `TuneBox.App.exe` ou uma das DLLs ao lado dele. Na próxima abertura o
Windows pede administrador para o TuneBox, o Júlio aceita, e o código trocado roda como
administrador. O Windows procura as DLLs primeiro na pasta do programa, então não dá para evitar
isso de dentro do app.

**Situação.** Não corrigido (seria função nova: instalador ou aviso). O README agora pede para
extrair em `C:\Program Files\TuneBox`, onde só administradores gravam. **Decisão para o Júlio:**
um aviso na abertura quando a pasta do app aceita gravação da conta comum, ou um instalador.

### 4. `C:\ProgramData\TuneBox` plantada antes (média)

**Ataque.** A conta comum pode criar pastas dentro de `C:\ProgramData`. Antes de o TuneBox criar a
sua, um programa podia (a) criá-la como junção (atalho de pasta) para outro lugar, e o app
gravaria o Histórico, os relatórios e a exportação de drivers lá, ou trancaria a pasta errada; ou
(b) criar a pasta normal com um `history.jsonl` dele, com permissão só para ele. Trancar a pasta
não muda a permissão de um arquivo que já existe: o registro falso ganharia o Desfazer.

**Correção.** `History.ProtectFolder` já recusava a junção; agora roda antes de toda ação de
administrador, antes de abrir o Histórico e antes da exportação de drivers
(`DriverBackup.PrepareStaging`, que antes não trancava a pasta). E põe de lado (renomeia para
`*.nao-confiavel-<hora>`) todo arquivo da pasta cujo dono não é o grupo Administradores nem o
sistema (`History.SetAsideForeignFiles`).

Testes: `Exportar_drivers_recusa_pasta_mae_que_e_juncao`,
`Arquivo_plantado_na_pasta_protegida_por_outro_dono_e_posto_de_lado`, `Arquivo_de_dono_confiavel_fica`.

### 5. Gravações em `%LocalAppData%\TuneBox` (média-baixa)

**Ataque.** O app (administrador) grava na pasta da conta: Histórico da conta, cópias `.reg`,
cópia do hosts e configurações. Um programa comum pode trocar `registro` (ou outra dessas pastas)
por uma junção para, por exemplo, `C:\Windows\System32`, e o administrador criaria ou
sobrescreveria arquivos lá (com nome fixo e conteúdo do TuneBox, mas ainda assim gravando onde não
devia).

**Correção.** `SafePath.WriteText`: abre o arquivo e pergunta ao Windows o caminho real dele
depois de seguir todos os atalhos; se não for exatamente o pedido, recusa sem escrever. Usado pelo
Histórico, pelas cópias `.reg`, pela cópia do hosts e pelas configurações.

Testes: `Gravar_por_uma_juncao_e_recusado_e_nada_e_escrito_fora`, `Gravar_numa_pasta_normal_...`.

### 6. Limpeza e junção trocada no meio (baixa)

**Ataque.** A limpeza já não entrava em atalhos de pasta. Mas entre listar `Temp\x\arquivo` e
apagá-lo, um programa podia trocar `x` por uma junção para outra pasta, e o administrador apagaria
o arquivo de mesmo nome do outro lado (corrida difícil, mas possível). E se a própria pasta a
limpar (o Temp da conta) fosse uma junção, a limpeza seguia por ela.

**Correção.** `SafePath.DeleteInside`: abre o item sem seguir atalho, confere que o caminho real
continua dentro do caminho real da pasta e apaga **pelo arquivo já aberto** (ninguém o troca entre
conferir e apagar). Pasta a limpar que é atalho não é limpa (`SafePath.RealFolder`).

Testes: `Limpeza_nao_apaga_arquivo_cujo_caminho_real_esta_fora_da_pasta`,
`Pasta_a_limpar_que_e_uma_juncao_nao_e_limpa`, `Limpeza_apaga_normalmente_o_que_esta_dentro`.

### 7. Desfazer de tarefa agendada (baixa)

**Ataque.** Um registro plantado no Histórico da conta com o caminho de uma tarefa de outro
programa (um antivírus de terceiros, por exemplo). A tela só deixa mexer nas tarefas que a conta
pode alterar, mas o Desfazer, rodando como administrador, ligaria ou desligaria qualquer tarefa
que não fosse do Windows.

**Correção.** `ScheduledTasks.MayUndo`: o Desfazer só mexe numa tarefa que a própria conta já
poderia ligar e desligar. Teste: `Desfazer_de_tarefa_so_vale_para_tarefa_que_a_conta_pode_mudar`.

### 8. Ajuste do PC inteiro (baixa)

Os ajustes de Aparência e uso que valem para o PC inteiro (tela azul detalhada) eram desfeitos
com o valor guardado no Histórico da conta. As chaves vêm da lista do código, então só o valor
podia ser escolhido. Corrigido junto com o 2: vão para o Histórico protegido.

### 9. Código de saída do winget no Temp (baixa, aberto)

O winget pela conta comum escreve o código de saída num arquivo do Temp da conta. Um programa
comum pode trocar esse número, e o TuneBox diria "feito" sem ter feito (ou o contrário). Não roda
nada nem grava fora: fica aberto.

## O que foi conferido e está bem

- **Programas chamados** (ponto 1): netsh, ipconfig, net, Dism, sfc, pnputil, powercfg, cmd, mmc,
  explorer: todos pelo caminho completo dentro de `C:\Windows`, com os argumentos em lista (sem
  passar por um shell que interprete o texto). Nenhum depende do PATH nem da pasta atual.
  A pasta do Temp vem das pastas padrão do Windows, não da variável TEMP.
- **Telas e links** (ponto 6): `ms-settings:`, `windowsdefender:` e os outros endereços abrem pelo
  Windows, na conta comum. Os Atalhos que abrem `.msc` e `.cpl` (Gerenciador de Dispositivos) e o
  Agendador de Tarefas abrem como administrador, porque o próprio app é: o Júlio já aceitou o
  pedido do Windows, então não é um degrau para um programa comum. O winget "pela conta comum"
  continua passando pelo Explorador, sem administrador.
- **Regra do `ActionCatalog.RunAdmin`** (ponto 7): continua aceitando só identificadores do
  catálogo; os dados das ações (texto do hosts, DNS anterior) passam por campos fixos e são
  conferidos de novo dentro da ação. `AdminTests` mantidos e passando.
- **Inicialização**: o Desfazer só aceita as fontes da conta e o formato do valor do Windows.
- **Relatórios do Reparo e do Windows Update**: já ficavam em `C:\ProgramData\TuneBox\logs`, na pasta
  trancada.

## O que ficou sem verificar

- A corrida do item 6 (trocar a pasta no meio da limpeza) foi provada só pelo teste automático,
  com a junção já feita; não foi cronometrada uma troca de verdade durante a limpeza.
- A junção na própria pasta `C:\Windows\Temp` ou no Temp da conta não foi feita na VM (o Windows
  usa essas pastas o tempo todo); o teste automático cobre o caso.
- DLL plantada na pasta do app (item 3) não foi provada: é o comportamento conhecido do Windows.

## Provas na máquina virtual

10/12/2026, VM TuneBox-Teste (Windows 11 Pro 26300), voltando ao snapshot "limpo" antes de cada
teste, com o app publicado desta versão. Fotos em `C:\Users\julio\TuneBox-VM\resultados\`.

`-Teste seguranca`, 10 conferências, todas PASSOU:

- `C:\ProgramData\TuneBox` criada antes como junção para outra pasta: a ação de administrador
  ("Limpar o cache de DNS") é recusada com "A pasta do histórico é um atalho de pasta; o TuneBox
  não escreve nela."; nada foi gravado do outro lado e as permissões de lá não mudaram.
- Com o atalho normal, o TuneBox acha o winget de verdade (em `C:\Program Files\WindowsApps`) e
  procura atualizações como administrador.
- Um `winget.exe` falso que grava em `C:\Windows` (rodado à mão como administrador, ele grava: o
  ataque é real) posto no lugar do atalho da conta: o TuneBox **não** o rodou, e a tela diz que
  o winget não foi encontrado.
- Registros "Gravar o arquivo hosts" e "DNS Cloudflare" plantados no Histórico da conta aparecem
  como texto, **sem** Desfazer (foto `historico-plantado.png`).
- Junção dentro do Temp da conta para uma pasta com um arquivo de 30 dias: a limpeza não o apagou.

Os caminhos normais continuam funcionando com o Histórico protegido (todos PASSOU):
`-Teste hosts` (gravar e Desfazer), `-Teste dns` (Cloudflare e Desfazer) e `-Teste ajustes-maquina`
(tela azul detalhada, Recall e Otimização de Entrega, e os Desfazer).

## Segunda revisão (10/12/2026)

Uma segunda revisão, sem confiar no texto acima, achou 7 problemas. Todos foram corrigidos com
o teste que reproduz o ataque escrito antes (`tests/TuneBox.Tests/SecondReviewTests.cs`, visto
falhando) e provados na VM com `-Teste seguranca2` e `-Teste id-copiado`, antes (FALHOU) e depois
(PASSOU) da correção.

| # | Problema | Gravidade | Correção |
|---|----------|-----------|----------|
| R2-1 | Variáveis de ambiente da conta (`DOTNET_STARTUP_HOOKS`, profiler, rastreamento do .NET) chegavam ao app administrador: um programa comum rodava código como administrador | alta | `StartupHookSupport=false` no projeto; antes de pedir administrador o app lê o próprio ambiente e o registro da conta (`HKCU\Environment` e `Volatile Environment`) e, com uma variável suspeita, avisa e não pede; aberto já como administrador com uma delas, avisa e fecha (`SafeEnvironment`, `App.xaml.cs`) |
| R2-2 | Registro no Histórico da conta com o Id copiado de um registro protegido ganhava Desfazer de administrador com o texto do atacante | média | `History.Read`: Id repetido vale só no arquivo mais confiável (o protegido) |
| R2-3 | Com o app administrador, o grupo Administradores contava como "sua conta" nas tarefas agendadas: o Desfazer plantado desligava tarefa de outro programa | média | `ScheduledTasks.UserIdentities` tira esse grupo |
| R2-4 | A cópia dos drivers para a pasta escolhida rodava como administrador num destino de nome previsível: uma junção plantada levava os arquivos para `C:\Windows` | média | A cópia é um script do PowerShell rodado pela conta comum (`DriverBackup.CopyAsUserAsync`) |
| R2-5 | Subpasta (`logs`) plantada em `C:\ProgramData\TuneBox` antes do app continuava da conta comum: os relatórios do Reparo iam para onde ela apontasse | baixa | `SetAsideForeignFiles` põe de lado subpastas de outro dono e todo atalho de pasta |
| R2-6 | Corrida em `SafePath.WriteText`: entre conferir a pasta e criar o arquivo, ela podia virar junção | baixa | A pasta fica aberta sem permitir renomear nem apagar até o fim da gravação |
| R2-7 | Marca "Desfez"/"Não aconteceu" plantada na conta escondia o Desfazer de um registro protegido | baixa | Marca só vale para registro do mesmo arquivo |

**Mesma família do R2-1, conferida:** o gancho (`DOTNET_STARTUP_HOOKS`) rodou na cópia publicada
(confirmado) e agora é ignorado; o rastreamento (`DOTNET_EnableEventPipe` +
`DOTNET_EventPipeOutputPath`) gravou 3,8 MB onde a variável mandou (confirmado: serve de prova na
VM); o despejo de memória (`DOTNET_DbgEnableMiniDump`, o `createdump.exe` vai junto) e o profiler
(`CORECLR_PROFILER_PATH`) não foram provados (o profiler pede uma DLL nativa, e não há compilador
de C aqui), mas são barrados do mesmo jeito, porque o app recusa todo `DOTNET_*`, `COMPlus_*`,
`CORECLR_*`, `COREHOST_*` e `COR_*` (menos `DOTNET_CLI_*`, `DOTNET_NOLOGO` e
`DOTNET_SKIP_FIRST_TIME_EXPERIENCE`, do comando `dotnet`). O Windows App SDK
(`MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY`): o próprio SDK grava essa variável com a pasta do
app antes do nosso código, por cima de qualquer valor de fora; testado no PC sem efeito.

**Achados da VM durante as correções:**

- O processo administrador não recebe o ambiente do processo que pediu, e sim o da conta, lido do
  registro. Limpar o próprio ambiente não bastava: o rastreamento ainda gravava em `C:\Windows`.
  Por isso a etapa comum passou a ler o registro e recusar.
- A recusa do Desfazer de tarefa (da primeira revisão) lançava um erro que a tela não tratava, e o
  app fechava. Agora a tela diz "Esta tarefa não pode ser mudada pela sua conta".

**Provas na VM (todas PASSOU depois da correção):** `seguranca2` (R2-1 a R2-7, 10 conferências),
`id-copiado`, `abrir`, `hosts`, `dns`, `ajustes-maquina`, `drivers` (cópia normal para
`C:\Backup`, pela conta comum) e `seguranca` (primeira revisão). Resultados de antes em
`resultados\seguranca2-antes` e `resultados\id-copiado-antes`.

**O que continua aberto:**

- **Abrir direto como administrador** (o "Executar como administrador", um atalho com essa opção ou
  a marca de compatibilidade `RUNASADMIN` que um programa comum grava em `HKCU`): o .NET lê as
  variáveis antes do nosso código. O gancho não roda mais e o app fecha com o aviso, mas o
  rastreamento chega a gravar o arquivo onde a variável manda (provado na VM). Fechar isso pede um
  lançador nativo ou o app compilado em código nativo (NativeAOT), que exigem baixar ferramentas.
- **O executável não é assinado**: um programa comum pode mostrar uma janela de administrador
  falsa com o nome "TuneBox.App". Na mesma conta, a janela de administrador do Windows não é uma
  barreira de segurança; assinar o app é o que deixaria o pedido verificável.
- Itens 3 (DLL na pasta do app) e 9 (código de saída do winget no Temp), como antes.
- Não verificado: o winget antigo de outra versão (troca por uma versão vulnerável do Instalador
  de Aplicativo) ficou como hipótese.
## Pronto para a semana de uso?

Sim. Os problemas sérios das duas revisões (winget, Desfazer pelo Histórico editável e as
variáveis de ambiente do .NET) estão fechados e provados na VM, e os Desfazer normais seguem funcionando. Para a semana: **extraia o TuneBox em
`C:\Program Files\TuneBox`** (item 3), porque esse é o único caminho aberto que ainda permite a
um programa comum rodar código como administrador.

E abra o TuneBox sempre com o duplo clique, sem "Executar como administrador": é o caminho que
confere as variáveis de ambiente antes de pedir administrador.
