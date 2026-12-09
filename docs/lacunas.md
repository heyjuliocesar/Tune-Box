# Lacunas: o que os projetos de referência têm e o TuneBox não (09/12/2026)

**Fatos verificados:** li as listas de funções dos arquivos dos próprios projetos (clones rasos feitos neste dia): winutil (`config/tweaks.json`, `feature.json`, `dns.json`), winscript (pastas de ajustes), Sparkle (`tweaks/`), Optimizer (README), optimizerDuck (categorias do código), RepairKit (README).
Licenças conferidas nos arquivos LICENSE: winutil MIT; winscript, Optimizer, Sparkle, optimizerDuck e RepairKit GPL-3.0.
**Não verificado:** o comportamento de cada ajuste no Windows 11 deste PC. Cada item novo ainda precisa de leitura do valor antes, teste e, onde mexe no registro, a cópia `.reg` que a 1.7 já faz.
**Driver Booster e PC Manager:** não foram baixados nem instalados. São proprietários (regra: só referência de funções) e o Driver Booster traz drivers de repositório de terceiros, que a sua regra proíbe. As funções deles vêm da descrição pública e estão no bloco C.

## A. Alta utilidade, baixo risco (reversível, sem placebo conhecido)
| Função | Fonte | Observação |
|---|---|---|
| Desligar a hibernação (apaga o hiberfil.sys, libera GBs) | winutil, winscript, optimizerDuck | Ganho real e medível em disco; desfazer = ligar de novo. Avisar que some a hibernação e o início rápido |
| Trocar o DNS por uma lista pronta (Cloudflare, Google, Quad9, AdGuard) e voltar ao automático | winutil `dns.json`, Optimizer | Guardar o DNS anterior antes. Não prometer velocidade |
| Limpar o cache de DNS | Optimizer | Um comando, sem risco |
| Reparar a rede (redefinir Winsock, TCP/IP, DNS) | winutil `FixesNetwork` | Pede reinício; avisar |
| Redefinir o Windows Update quando trava | winutil `FixesUpdate` | Para os serviços, renomeia as pastas, religa; usar a mesma trava da Limpeza do cache do Update |
| Reparar o winget | winutil `FixesWinget` | Resolve o "winget não funciona" |
| Backup dos drivers instalados e restaurar | (ideia do Driver Booster; comando do próprio Windows) | Só exporta os drivers de terceiros para uma pasta; sem baixar nada |
| Atalhos do sistema (Apps e recursos, Segurança do Windows, Windows Update, Som, Rede, Impressoras, Data e hora...) | RepairKit, winutil painéis | Só abre telas do Windows; zero risco |
| Editar o arquivo hosts | Optimizer | Com cópia antes; risco médio (bloqueios de sites), avisar |
| Desligar o delay dos menus, mostrar segundos no relógio, "Finalizar tarefa" no botão direito da barra, BSOD detalhado, desligar aceleração do mouse | winscript, Sparkle, winutil | Todos reversíveis por registro; entram numa área nova "Aparência e uso" |
| Barra de tarefas: alinhar à esquerda, esconder Visão de Tarefas, Widgets e busca; menu de contexto clássico | winscript, Sparkle, winutil | Reversível; efeito visual, sem promessa de desempenho |
| Desligar dicas e sugestões da tela de bloqueio e recursos para consumidores (apps sugeridos) | winscript, winutil | Cabe em Privacidade |
| Desligar Wi-Fi Sense, rastreio de localização, Recall | winscript, winutil | Cabe em Privacidade (a 1.4 já tem seis ajustes; conferir os que já estão) |
| Desligar a Otimização de Entrega (envio de atualizações para outros PCs) | winutil | Reversível; economiza banda |
| Armazenamento reservado do Windows | winutil | Libera uns 7 GB; reversível, mas leva a falhas em atualizações grandes: marcar risco médio |
| Plano de energia Ultimate Performance | winscript, Sparkle | Já existe em Perfis (confirmar se cria o plano quando falta) |
| Instalar componentes que jogos pedem (Visual C++, .NET, DirectX) pelo winget | (ideia do Driver Booster, "Game Components") | Usa o caminho de atualização de apps que já existe |

## B. Útil, com cuidado (risco médio ou ganho incerto)
| Função | Observação |
|---|---|
| Janelas: recursos opcionais (Hyper-V, Sandbox, WSL, .NET 3.5, mídia legada) | Liga e desliga pelo DISM; pede reinício |
| Inicialização do Windows: menu de recuperação antigo | winutil; ajuda em PC que não liga |
| Hora em UTC | Só para quem usa dual boot; **não** incluir por padrão |
| Prioridade do Win32, HAGS, otimizações de jogo em janela | Ganho depende do PC; **só com medição**, e a medição foi cortada: deixar de fora |

## C. Funções dos programas proprietários (só ideias, código nosso)
- **PC Manager:** limpeza profunda, gerente de armazenamento, processos, apps de inicialização, verificação de saúde. O TuneBox já cobre; a "verificação de saúde" em uma tela só (resumo do que limpar, do que atualizar e do que reparar) é a única ideia nova e barata.
- **Driver Booster:** atualizar drivers (feito, pelo Windows Update), backup de drivers (A), componentes de jogos (A), ponto de restauração antes (feito).

## D. Não fazer (cortado no plano ou contra as suas regras)
Remover Edge ou OneDrive à força; desligar o Defender ou a proteção em tempo real; desligar a isolação de núcleo ou o BitLocker; parar atualizações; serviços em massa para "manual"; desligar indexação e IPv6/Teredo; bloquear domínios da Adobe, Razer e Logitech; desinstalar Brave/Edge por script; mexer em HPET ou prioridade de processos.
Motivos: segurança, risco de quebrar atualizações ou placebo.

## Proposta de versão 1.11 (escolha do Júlio)
Bloco A inteiro em duas áreas: **Rede e reparos** (DNS, limpar DNS, reparar rede, redefinir Windows Update, reparar winget, hosts, atalhos) e **Aparência e uso** (barra de tarefas, menus, relógio, mouse, BSOD), mais hibernação em Limpeza, backup de drivers em Drivers e componentes de jogos em Atualizações.
Tudo passa por `Ui.ConfirmAsync`, histórico e cópia `.reg`; ações de administrador entram em `ActionCatalog.RunAdmin` por identificador.
