# TuneBox: plano do projeto

Planejamento fechado em 07/12/2026, em oito etapas aprovadas pelo Júlio.
Frase da marca: "Uma vida extra para o seu PC".

**Como ler:** o que está marcado como *hipótese* veio de conhecimento geral e ainda não foi testado. O que está marcado como *verificado* foi lido na fonte.

## 1. Visão

- **O que é:** um app para Windows que reúne ferramentas de manutenção em um launcher com cara de console de videogame.
- **Público:** primeiro o próprio Júlio; depois qualquer usuário, inclusive quem não entende de PC.
- **Oferta:** tudo em um lugar, explicado em palavras comuns, grátis e open source.
- **Estratégia:** diferenciar pela oferta, não pelo produto, reunindo funções das referências.
- **Não é objetivo:** prometer FPS, ter base própria de drivers, desligar proteções.

## 2. Regras obrigatórias

1. Toda alteração mostra antes o que vai fazer, o risco e como desfazer.
2. Ponto de restauração e backup das chaves de registro tocadas antes de mudanças no sistema.
3. Nenhuma proteção de segurança é desligada.
4. ~~Administrador só quando a ação exige.~~ Desde a 1.5 (decisão do Júlio em 08/12/2026): o app pede administrador ao abrir. O que roda com esse poder continua sendo só o catálogo fechado de ações.
5. Nenhuma promessa de ganho sem medição antes e depois.
6. Drivers só do Windows Update. Desde a 1.5 o app procura e instala por ele, com ponto de restauração antes; nada de site nem de repositório de terceiros (antes: "do Windows Update e do fabricante", só com link).
7. Respeitar licenças; nada de código, ícones ou identidade visual de software proprietário.
8. Separar fato verificado de hipótese.

## 3. Referências e licenças

| Projeto | Licença | Uso |
|---|---|---|
| winutil | MIT | Código pode ser reaproveitado com o aviso de autoria |
| winscript, RepairKit, Optimizer, Sparkle, optimizerDuck | GPL-3.0 | Código pode ser reaproveitado porque o TuneBox é GPL-3.0 |
| Microsoft PC Manager, Driver Booster | Proprietária | Só referência de funções |
| Interface do PlayStation 5 | Proprietária | Só o padrão geral (fileira, zoom); nada de logo, sons, fontes ou artes |

Licenças verificadas nas páginas dos repositórios; o código-fonte deles não foi lido.

## 4. Inventário

**Versão 1 (P1):** painel de RAM, CPU e disco; saúde do disco; status de antivírus e firewall (só leitura); medição de boot e RAM; limpeza de temporários, lixeira e caches; programas da inicialização; efeitos visuais; plano de energia; Modo de Jogo; `sfc`, `DISM` e `chkdsk`; atualizar apps com winget; listar atualizações do Windows.

**Depois (P2):** drivers; instalar atualizações do Windows; perfil personalizado; processos; análise de espaço e desinstalação; tarefas agendadas; remover apps pré-instalados; privacidade e telemetria; recursos de IA; medir FPS; avisos e notificações.

**Talvez (P3):** reparos de som, rede e impressora; DNS e hosts; instalar apps; preferências; hibernação e inicialização rápida; benchmark; temperaturas.

**Cortado:** boost de memória; desativar SysMain e serviços em massa; limpeza de registro; mexer no Defender; remover Edge ou Microsoft Store; DLLs de jogos; ajustes de GPU pelo registro; prioridade de processos e latência de teclado; limpar o Prefetch; desativar a indexação. Motivos: placebo, risco ou conflito com as regras (*hipótese*, a confirmar com medição quando fizer sentido).

## 5. Entregas

| Versão | Conteúdo | Altera o PC? |
|---|---|---|
| 0.1 Olhar | Launcher, dois fundos, painel só de leitura | Não |
| 0.2 Limpar | Limpeza, inicialização, histórico e desfazer | Sim |
| 0.3 Atualizar | winget e lista do Windows Update | Só os apps escolhidos |
| 1.0 Ajustar e reparar | Quatro perfis, reparo, os cinco fundos | Sim |

**Perfis:** FPS máximo, FPS com um pouco de animação, Dia a dia e Visual completo. Cada um combina animações, plano de energia e Modo de Jogo.

### Próximas versões (roteiro de 08/12/2026)

| Versão | Conteúdo (área do launcher) | Altera o PC? |
|---|---|---|
| 1.1 Novo visual | `docs/superpowers/specs/2026-12-08-redesign-visual-design.md` e os três defeitos de `docs/qa-1.0.md` | Nada novo |
| 1.2 Conhecer | Drivers, só listar e levar à fonte oficial (Manutenção); espaço em disco, só leitura (Meu PC); perfil personalizado (Perfis) | Só o perfil |
| 1.3 Controlar | Processos (Meu PC); desinstalar apps e tarefas agendadas (Limpeza); instalar atualizações do Windows (Manutenção) | Sim |
| 1.4 Privacidade e jogos | Remover apps pré-instalados (Limpeza); privacidade, telemetria e recursos de IA (área a decidir); medir FPS (Perfis) | Sim |
| 1.5 Correções e melhorias | `docs/superpowers/plans/2026-12-08-1.5-correcoes.md`: administrador ao abrir (o ajudante saiu), perfis com os 12 efeitos visuais, os 7 defeitos do QA da 1.4, progresso em toda tarefa, busca nas listas, Processos se atualizando sozinho, "Marcar todos" nas atualizações, drivers pelo Windows Update | Sim |
| 1.6 Mouse e acabamento | Mouse no launcher (o ícone sob o ponteiro que se mexe escolhe a área); as pendências 2 a 6 do `docs/qa-1.5.md` | Não |
| 1.7 Limpeza ampliada | Miniaturas, relatórios de erro e cache do Windows Update; cópia das chaves de registro antes de cada mudança; selo de risco no ícone | Sim |
| 1.8 Medir FPS | Quadros por segundo de um jogo, pelo PresentMon (Intel, MIT; baixar autorizado pelo Júlio em 09/12/2026). Retirada na 1.10 | Não |
| 1.9 Temperaturas e benchmark | Temperatura da placa de vídeo e, se der, do processador; benchmark simples apoiado na medição de FPS. Retirada na 1.10 | Não |
| 1.10 Foco | Tira FPS, benchmark, temperaturas e a tela Desempenho (decisão do Júlio em 09/12/2026: sem medição nem monitoramento). O foco é limpeza, processos, melhorias do PC, drivers e reparo | Não |
| Depois | Avisos, benchmark, temperaturas, os demais itens P3 e mais papéis de parede | |

Cada versão começa com um desenho curto aprovado pelo Júlio e termina com o teste dele. O que altera
o PC passa pela máquina virtual antes de rodar no PC do Júlio. Publicar sempre depende do sim dele.

**Alcance da versão 1:** Windows 11, em português.

**A 1.0 está pronta quando:** toda mudança tem prévia; tudo o que é reversível foi desfeito com sucesso em máquina virtual; o que não tem volta avisa e pede confirmação; o app abre sem administrador; o Júlio usou por uma semana sem problema.

## 6. Tecnologia

- **Linguagem:** C# com .NET.
- **Interface:** WinUI 3. Decidido em 07/12/2026, depois do protótipo (`docs/prototipo.md`); o plano B (WPF) foi descartado sem ser construído.
- **Método:** `CLAUDE.md` com os comandos de compilar e testar; Superpowers conduz o processo.
- **Forma de trabalho:** o Claude escreve o código e explica cada parte.

**Metas de velocidade:** abrir em menos de 1,5 s; menos de 150 MB de memória com o painel aberto (memória privada, o número da coluna "Memória" do Gerenciador de Tarefas; decidido pelo Júlio em 07/12/2026); CPU perto de zero quando minimizado; a tela nunca trava. As três primeiras foram *verificadas* no protótipo, numa janela quase vazia e em uma só máquina (0,51 s, 35 MB privados, 0,07% de um núcleo); foram medidas de novo na 1.0 em 07/12/2026 (`docs/medicoes-1.0.md`): 0,55 s, 49 MB privados e 0,03% de um núcleo. As três estão cumpridas. Contando DLLs compartilhadas o app ocupa 154 MB; esse número continua sendo anotado, mas não é o da meta. "A tela nunca trava" continua *hipótese*.

## 7. Arquitetura

| Módulo | Função | Roda como |
|---|---|---|
| `TuneBox.App` | Tela | Administrador, pedido ao abrir (desde a 1.5); `--sem-admin` abre sem |
| `TuneBox.Core` | Catálogo de ações, perfis, medições, histórico | Biblioteca |
| ~~`TuneBox.Helper`~~ | Saiu na 1.5: com o App como administrador, um segundo executável elevado não acrescentava nada | |
| Testes | Verificam o núcleo | — |

- **Regra de segurança central:** as ações de administrador passam por uma porta única (`ActionCatalog.RunAdmin`), que só aceita identificadores de ações do catálogo, nunca comandos, caminhos ou chaves livres.
- **Ficha de cada ação:** nome, para que serve, o que muda, risco (seguro, atenção, avançado), selo de evidência (medido, plausível, sem ganho comprovado), se exige administrador, se é reversível, e os passos ler, aplicar, conferir e desfazer.
- **Perfis:** arquivos JSON com ações do catálogo e o valor desejado.
- **Histórico:** o valor anterior é gravado antes de aplicar; desfazer por item ou por lote. O histórico das ações de administrador fica em pasta que só administrador altera.
- **Ferramentas do Windows:** chamadas pelo caminho completo do sistema.

## 8. Design

> A partir da 1.1 vale `docs/superpowers/specs/2026-12-08-redesign-visual-design.md`, aprovado em
> 08/12/2026. O que está abaixo descreve a 1.0.

- **Launcher em estilo console:** fileira horizontal de ferramentas, com a que está em foco maior.
- **Ficar parado** em uma ferramenta mostra cartões com o que ela faz, o risco e a situação.
- **Abrir:** o cartão cresce até tomar a tela e a ferramenta aparece, em cerca de meio segundo. Nunca uma tela de carregamento falsa.
- **Fundos animados**, escolhidos por um ícone discreto no canto: Hiperespaço (padrão), Partículas, Retrô neon, Fase em pixel e Painel de jogo. A 0.1 traz os dois primeiros.
- **O fundo** pausa sem foco ou minimizado, desliga na bateria e com animações reduzidas, e pode ser desligado nas configurações.
- **Histórico e Configurações** ficam sempre visíveis no launcher.
- **Padrão de toda função:** cartão, confirmação, progresso com cancelar, resultado.
- **Acessibilidade:** teclado em tudo, nomes para o leitor de tela, contraste 4,5 para 1, alto contraste, texto ampliado, nada depende só da cor.
- **Tom:** um amigo que entende de PC.
- **Em aberto:** paleta de cores final e o ícone do app.

## 9. Testes e segurança

1. **Testes automáticos** da lógica, sobre um Windows simulado.
2. **Máquina virtual** no Hyper-V, voltando ao ponto salvo após cada rodada.
3. **PC real**, só depois dos dois primeiros.

**Roteiro de cada ação que altera o sistema:** anotar o estado; aplicar e conferir; desfazer e conferir que voltou exatamente; repetir interrompendo no meio; repetir negando o administrador.

**Segurança:** a porta das ações de administrador recusa pedidos fora do catálogo; a limpeza não segue atalhos de pasta; o app não envia dados para fora; nenhuma ação desliga antivírus, firewall ou atualizações.

A máquina virtual não serve para FPS, Modo de Jogo, energia de notebook nem fluidez das animações.

## 10. GitHub e portfólio

- **Repositório:** `tunebox`, público, criado quando o Júlio pedir.
- **Licença:** GPL-3.0, com `THIRD-PARTY.md` para créditos.
- **README:** em português, com resumo em inglês.
- **Releases:** `TuneBox-Setup.exe` com SHA-256. A primeira é a v2.1.1, como pré-release.
- **SmartScreen:** o aviso aparece no começo; avaliar depois a assinatura gratuita da SignPath.

## 11. O que ainda não foi verificado

- A fluidez do WinUI 3 em números (quadros por segundo) e a abertura a frio, logo depois de ligar o PC. A abertura normal já foi verificada no protótipo.
- O comportamento em outras máquinas: notebook, vídeo integrado, monitor de 60 Hz.
- A interface de programação do winget (a 0.3 usa a linha de comando, *verificada*: tabela de 4 colunas, lida pelas posições do cabeçalho).
- O limite do Windows para criar pontos de restauração.
- ~~Se dá para listar atualizações do Windows sem administrador.~~ *Verificado* em 07/12/2026: dá, pela interface `Microsoft.Update.Session` (14 s nesta máquina).
- ~~A licença dos ícones Fluent UI System Icons.~~ Não se aplica: o app usa a fonte de ícones que já vem no Windows 11 (Segoe Fluent Icons) e não a distribui.
- Se a licença do Windows App SDK (própria da Microsoft, lida no pacote) continua compatível caso o TuneBox reaproveite código GPL de outros projetos. Hoje não reaproveita nenhum; ver `THIRD-PARTY.md`.
- ~~Quanto os três fundos novos (Retrô neon, Fase em pixel, Painel de jogo) custam de processador e vídeo.~~ *Verificado* em 07/12/2026: cada um dos cinco fundos custa perto de 1% da CPU total desta máquina e para sem foco (`docs/medicoes-1.0.md`). Qual é o mais leve não dá para dizer: uma amostra só por fundo.
- ~~Qual medida de memória vale para a meta de 150 MB.~~ Decidido pelo Júlio em 07/12/2026: a do Gerenciador de Tarefas (49 MB, cumprida). A que conta DLLs compartilhadas deu 154 MB.
- Quanta memória o app usa com cada ferramenta aberta. Só a tela inicial foi medida.
- Quanto o fundo animado custa de verdade. A mesma compilação da 1.0 deu 6% de um núcleo em 07/12/2026 e de 27% a 30% em 08/12/2026; os fundos da 1.1 ficaram entre 22% e 25% nesse segundo dia (`docs/medicoes-1.1.md`). Falta descobrir o que muda de um dia para o outro (monitor apagado? outros programas?) e medir numa condição conhecida.
- Se a memória continua subindo com o fundo rodando: na 1.1 foi de 50,7 para 56,2 MB em 1 min 37 s.
- Na 1.5: **pendente** (confirmado no teste do Júlio de 09/12/2026): instalar um driver pelo app nunca rodou (em 08/12/2026 o Windows Update não tinha driver novo para este PC; a busca respondeu em 13 s). Atualizar um aplicativo pelo caminho novo, "pela conta comum", nunca rodou com um instalador de verdade: o caminho só foi provado com `winget --version`; também não foi visto o botão "Tentar de novo como administrador". Se a conta de administrador for outra que a da área de trabalho, o arquivo com o código de saída do winget pode não ser gravado e a espera vai até o limite de 30 minutos. O painel de progresso foi visto pelo Júlio no sfc (porcentagem real); em Limpeza, Atualizações, Desinstalar e Drivers ainda não. O aviso "Fechar com uma tarefa rodando?" e a recusa de duas tarefas rivais não foram vistos ao vivo. As travadas de 59 a 85 ms ao abrir Processos, Inicialização e Desinstalar não foram mexidas.
- Na 1.4: se os ajustes "Resultados da web na busca" e "Botão do Copilot" ainda têm efeito no Windows 11 atual (a tela avisa que podem não ter). Remover um app pré-instalado nunca rodou. O Recall e a telemetria do PC inteiro não têm interruptor: a conta não grava em `HKCU\Software\Policies` (conferido em 08/12/2026); fazer isso pelo ajudante, com administrador, é uma decisão em aberto. Medir FPS: adiado; as opções eram o PresentMon (precisa de autorização para baixar e de administrador) ou só apontar para a Xbox Game Bar.
- Na 1.3: a instalação das atualizações do Windows nunca rodou (o código que baixa e instala só pode ser provado na máquina virtual); se "opcional", como o Windows Update informa, cobre mesmo todas as prévias (por isso o título também é conferido). Ligar e desligar uma tarefa agendada e desinstalar um app também nunca rodaram de verdade. O uso do processador de um grupo pode aparecer como 0 por uma leitura quando um processo do grupo fecha.
- Na 1.2: se os botões da tela Drivers abrem a página certa no navegador (não foram clicados; as páginas da NVIDIA, da AMD e da Realtek responderam a um pedido de teste em 08/12/2026, a da Intel recusou o pedido automático). Se a contagem de espaço bate com o Explorador em pastas do OneDrive (este PC não foi conferido nisso).
- Na 1.1: o fundo seguir o ponteiro do mouse, as setas com o ponteiro sobre os ícones (falta a mão do Júlio; o app não percebe o mouse simulado), a leitura pelo Narrador e as cores no alto contraste.
- Se o tempo de boot dá para medir sem administrador. *Verificado* em 07/12/2026 que o registro de eventos de desempenho do boot não abre para usuário comum; a medição de boot ficou fora da 1.0.
- Registro de marca e domínio do nome TuneBox; existem apps de áudio com esse nome.
- Os critérios da SignPath para projetos abertos.

- Na 1.5, riscos aceitos ao rodar o app inteiro como administrador: qualquer falha do app ou do que ele abre (links, instaladores, o Agendador) acontece com poder total; conta comum que digita a senha de outro administrador passa a mexer nos ajustes desse outro (o app avisa); o Windows mostra o pedido a cada abertura. Ainda aberto: rodar o winget em nível comum (alguns instaladores falham ou instalam no lugar errado como administrador), tratado no passo 6 da 1.5. Com administrador, Processos e Tarefas agendadas passam a alcançar mais itens: os textos e os limites dessas telas são revistos nos passos 4 e 5.

## 12. Primeiro passo

Um protótipo pequeno: uma janela que abre, mostra o uso de RAM, roda o fundo Hiperespaço e pede administrador para uma ação de teste que não altera nada. Ele decide entre WinUI 3 e WPF.

Antes: instalar o SDK do .NET, com autorização do Júlio.

**Feito em 07/12/2026.** Resultado em `docs/prototipo.md`. O próximo passo é a entrega 0.1 Olhar.

## 13. Andamento

Atualizado em 08/12/2026. O Júlio delegou as decisões de desenho até a 1.0; da 1.1 em diante ele
aprova um desenho curto antes de cada versão.

| Entrega | Código e testes | Conferido neste PC | Falta |
|---|---|---|---|
| 0.1 Olhar | Pronto | Telas, teclado, dois fundos, preferência gravada | Nada: medido em 07/12/2026 (`docs/medicoes-1.0.md`) |
| 0.2 Limpar | Pronto | Telas com dados reais só de leitura; confirmação cancelada não muda nada | Executar limpeza, liga/desliga, desfazer e UAC na máquina virtual |
| 0.3 Atualizar | Pronto | "Procurar" achou os mesmos 14 apps do `winget upgrade` e a mesma pendência do Windows Update | Atualizar um app de verdade na máquina virtual |
| 1.0 Ajustar e reparar | Pronto (209 testes no total) | Perfis mostra o estado real e a prévia; as confirmações de Perfis e Reparo abrem e, canceladas, não mudam nada; os cinco fundos aparecem, foram medidos e param sem foco | Aplicar e desfazer um perfil, criar ponto de restauração e rodar DISM, sfc e chkdsk na máquina virtual |
| 1.1 Novo visual | Pronto (241 testes no total) | Home com quatro áreas, listas, transições, três papéis de parede novos nas quatro cores, Configurações e "Movimento reduzido": percorridos pelo teclado e fotografados; os fundos se mexem em foco e param com "Reduzido"; confirmações canceladas não mudam nada; medido (`docs/medicoes-1.1.md`): abre em 0,86 s, 50,7 MB, 0,15% de CPU minimizado | O Júlio passar o mouse sobre os ícones e usar as setas (defeito 2 do QA) e ver o fundo seguir o ponteiro; Narrador e alto contraste; o que depende da máquina virtual continua igual |
| 1.2 Conhecer | Pronto (288 testes no total) | Drivers lista os 19 drivers de outros fabricantes deste PC; Espaço mede as pastas e bate com o Windows (656,8 GB contados no C:, 651,4 GB usados segundo o Windows); o perfil personalizado mostra a prévia e, cancelado, não muda nada | Aplicar e desfazer o perfil personalizado na máquina virtual; o Júlio clicar nos botões das páginas dos fabricantes |
| 1.3 Controlar | Pronto (374 testes no total) | Processos lista os programas abertos e só oferece Encerrar nos da conta; Desinstalar lista 69 aplicativos deste PC, sem as peças compartilhadas; Tarefas agendadas separa as 3 que a conta pode alterar das 10 que pedem administrador; a busca do Windows Update marca o que o TuneBox instalaria (4 de 4 em 08/12/2026) | Na máquina virtual: encerrar um programa pela tela, desinstalar, ligar e desligar uma tarefa e desfazer, instalar as atualizações do Windows |
| 1.4 Privacidade | Pronto (410 testes no total). Medir FPS ficou para depois, por decisão do Júlio | Privacidade lê os seis ajustes da conta; Apps pré-instalados mostra só os da lista fechada que estão instalados; a área Perfis abre uma lista com Perfis e Privacidade | Na máquina virtual: mudar e desfazer um ajuste de privacidade (e ver se os de busca na web e do Copilot têm efeito), remover um app pré-instalado |
| 1.5 Correções e melhorias | Pronto (485 testes no total) | Pelo Júlio, no PC dele, como administrador: perfis FPS máximo e Visual completo mudam as caixas das Opções de Desempenho do Windows; o sfc rodou até o fim com o painel de progresso (2 min 7 s, sem erro); o exame do disco funciona. Pelo Claude, numa cópia sem administrador: as 15 telas abrem; Processos se atualiza sozinho, mantém a rolagem e tira o programa encerrado em 0,3 s; busca nas listas; "Marcar todos" marca os 18 aplicativos achados; Drivers diz "não tem driver novo" | Testado pelo Júlio em 09/12/2026 (`docs/qa-1.5.md`): Reparo, Atualizações, Limpeza, Desinstalar e o aviso ao fechar funcionaram. **Pendente:** instalar um driver, quando o Windows Update oferecer um |
| 1.6 Mouse e acabamento | Pronto (495 testes no total) | `conferir-setas.ps1`: 10 de 10 (a 1.5 dava 8 de 10: o mouse não escolhia a área); o ponteiro simulado dos scripts passou a ser percebido pelo app (antes nunca era). Travadas ao abrir: Processos de 85 para uns 50 ms, Desinstalar de 82 para menos de 41, Inicialização de 71 para uns 43 (`docs/medicoes-1.6.md`); contador de quadros parado com a janela minimizada | A Limpeza ainda trava uns 55 ms ao abrir, sem causa achada. O caso "administrador de outra conta" não foi visto ao vivo (não há segunda conta neste PC). O Júlio passar o mouse pela fileira |
| 1.7 Limpeza ampliada | Pronto (505 testes no total) | Limpeza mede as miniaturas (174 MB neste PC) e mostra os dois itens novos de administrador; a cópia `.reg` é provada pelo próprio `reg import` na chave de teste; o selo aparece só nas ferramentas que alteram o PC; as 15 telas abrem | Limpar miniaturas, relatórios de erro e cache do Windows Update de verdade; ver um arquivo em `%LocalAppData%\TuneBox\registro` depois de aplicar um perfil |
| 1.8 Medir FPS | Pronto (516 testes no total) | PresentMon 2.6.1 baixado do GitHub da Intel, SHA-256 igual ao publicado e assinatura válida; a tela FPS abre e, sem administrador, explica por que não mede; a leitura do CSV e o resumo têm testes | Retirada na 1.10, sem uma medição de verdade |
| 1.9 Temperaturas e benchmark | Pronto (526 testes no total) | Desempenho mostra a GTX 1650 SUPER a 46 °C pelo nvidia-smi; o processador (Ryzen 5 3600) aparece como "o Windows não informa": não há zona térmica e o sensor exigiria instalar um driver; guardar e comparar medições têm testes | Retirada na 1.10, sem ter sido testada como administrador |
| 1.10 Foco | Pronto (493 testes no total; eram 526) | Saíram as telas FPS e Desempenho, o PresentMon e as leituras de temperatura, memória e processador ao vivo; as 14 telas abrem numa cópia sem administrador | Pelo Júlio, como administrador: limpezas de administrador (relatórios de erro, cache do Windows Update), a cópia `.reg` do registro feita pelo app e instalar um driver |
| 2.0 Bloco A das lacunas | Pronto (561 testes no total; eram 493) | Áreas novas Aparência e uso e Rede e reparos (6 áreas, 19 telas); cinco ajustes novos na Privacidade; hibernação na Limpeza; cópia dos drivers; componentes de jogos nas Atualizações. Numa cópia sem administrador: as 19 telas abrem; Aparência e DNS mostram o estado real deste PC; as confirmações de aparência, privacidade, DNS, reparos, hosts, hibernação, drivers e componentes abrem e, canceladas, não mudam nada | Feito no QA da VM (linha abaixo) |
| 2.0 QA na máquina virtual | Pronto (582 testes no total; eram 561) | Na VM do Hyper-V, como administrador (`docs/qa-2.0-vm.md`): tudo da 2.0 e o que faltava da 1.x rodou de verdade e passou. Corrigidos: app publicado fechava ao abrir (faltava o `.pri`); componentes de jogos parados num segundo pedido de administrador; "Reparar a rede" dava falha num Windows limpo. Decisões do Júlio: "Esconder os Widgets" saiu (o Windows proíbe gravar a regra até para administrador) e virou um botão que abre as Configurações da barra; o Histórico marca como "Não aconteceu", sem Desfazer, toda mudança que falha; nenhuma falha mostra texto cru do Windows; "Reparar o winget" que falha pede para esperar e tentar de novo | Hibernação (a VM não tem); a transparência mudar na hora (a foto da VM não mostra); instalar um driver de verdade |
| 2.1 Fácil para leigo | Pronto (652 testes no total) | Telas em cartões, logo novo, tarefas de outros programas com Desfazer protegido, winget com um só pedido e instalador. Provado na VM (`docs/seguranca-2.1.md`); medido no PC do autor (`docs/medicoes-2.1.md`) | Alto contraste e leitor de tela em uso real; o Júlio usar por uma semana |
| 2.1.1 Falhas do winget | Pronto (690 testes no total) | Conta comum também para pacotes da conta (atualizar e desinstalar), MSI "para todos", Reinstalar, toda falha explicada. As falhas do PC do autor foram reproduzidas e corrigidas na VM (`testar-na-vm.ps1 -Teste winget-falhas`) | O Júlio repetir a atualização no PC dele |

Desenho de cada entrega em `docs/superpowers/specs/` (esta pasta e o `CLAUDE.md` são material interno:
ficam só no PC do autor, fora do repositório). Até a 1.4 nenhuma ação que altera o sistema
tinha sido executada no PC do Júlio. Na 1.5 a regra mudou (ele testa no próprio PC; o que não tem
volta é avisado antes) e ele rodou perfis, sfc e o exame do disco.

**O que falta para a 1.0 valer como pronta** (critérios da seção 5), em ordem:

1. ~~Medir com o PC parado.~~ Feito em 07/12/2026 (`docs/medicoes-1.0.md`): as três metas
   medidas estão cumpridas.
2. ~~Criar a máquina virtual e executar de verdade limpezas, inicialização, perfis, ponto de
   restauração, DISM, sfc, chkdsk e recusar o pedido de administrador.~~ Feito em 10/12/2026
   (`docs/qa-2.0-vm.md`). Atualizar um aplicativo pelo winget ficou provado pelos componentes de jogos.
3. Hipóteses da tela Perfis: `AutoGameModeEnabled` **é** o Modo de Jogo (provado na VM em
   10/12/2026). Falta ver a transparência mudar na hora, num PC de verdade.
4. O Júlio usar o app por uma semana.
5. Só então publicar a release (`.zip` com SHA-256), com a confirmação do Júlio.
