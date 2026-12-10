# QA da 2.0 na máquina virtual

Testes de verdade, como administrador, na máquina virtual `TuneBox-Teste` (Hyper-V, Windows 11 Pro
26300 pt-BR recém-instalado, ver `docs/maquina-virtual.md`). Cada teste volta ao snapshot "limpo"
antes. Os resultados completos (log, `resultado.txt` e fotos) ficam em
`C:\Users\julio\TuneBox-VM\resultados\<teste>`. Rodar de novo:
`powershell -ExecutionPolicy Bypass -File scripts\testar-na-vm.ps1 -Teste <nome>`.

Data: 10/12/2026.

## Achados no app

| # | Achado | Situação |
|---|---|---|
| 1 | O `dotnet publish` (como se monta o .zip portátil) gerava uma pasta sem o `TuneBox.App.pri`. Num Windows limpo o app abria e fechava na hora (`Microsoft.UI.Xaml.dll`, 0xc000027b). No PC do Júlio nunca aparecia: os scripts usam a pasta do build, que tem o arquivo. | **Corrigido** (commit `0a87aee`): `EnableMsixTooling` no projeto; teste `PublishTests`; `abrir` passa na VM. |
| 2 | "Esconder os Widgets" não funciona: o Windows 26300 proíbe gravar o valor `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests`, até para administrador (a chave `Dsh` pode ser criada; o valor dá "acesso negado"; outras chaves ao lado gravam normalmente). O app mostra "Não foi possível alterar: Attempted to perform an unauthorized operation." (em inglês), devolve o interruptor e deixa uma linha no Histórico de uma mudança que não aconteceu. | **Resolvido** (decisão do Júlio): o ajuste saiu; no lugar, um botão abre as Configurações da barra de tarefas (`ms-settings:taskbar`), sem confirmação. Teste `Widgets_e_so_um_atalho_para_as_configuracoes_da_barra`; na VM: o interruptor não existe mais, o botão abre as Configurações, nada no registro nem no Histórico (teste `widgets`). A linha fantasma no Histórico e o erro em inglês viraram os achados 6 e 7. |

| 3 | Com o app como administrador, "Instalar os marcados" (componentes de jogos) chamava o winget pela conta comum. O instalador do Visual C++ pede administrador, então o Windows abria um **segundo** pedido e a instalação ficava parada em 0% (até 30 min). | **Corrigido** (`eb7c868`): os componentes vão direto como administrador. Teste `Componentes_nunca_vao_pela_conta_comum`; na VM instala em 2 min. |
| 4 | "Reparar a rede" num Windows limpo: `netsh int ip reset` redefine tudo, dá "Acesso negado" em um item protegido, pede para reiniciar e sai com 1. O app dizia "não foi possível" e nem limpava o cache de DNS. | **Corrigido** (`7812b98`): só esse comando aceita o 1. Teste `Na_rede_so_o_reset_do_ip_aceita_o_codigo_1`; na VM: "Reparar a rede: feito." |
| 5 | "Reparar o winget" falhou uma vez em três (`Add-AppxPackage -RegisterByFamilyName` saiu com 1). Rodado de novo à mão na mesma VM: código 0. Provável: a Loja atualizando o Instalador de Aplicativos logo depois de ligar (a versão já era 1.26). | **Intermitente; o reparo não mudou** (decisão do Júlio). Quando falha, a mensagem pede para esperar alguns minutos e tentar de novo, sem a linha de comando. Teste `Reparar_o_winget_que_falha_pede_para_esperar_e_tentar_de_novo`. |
| 6 | Toda mudança reversível grava no Histórico o valor anterior **antes** de aplicar. Se a mudança falhava, a linha ficava lá como feita e com "Desfazer" (visto com os Widgets). | **Corrigido na causa, para todas as ações**: `History.RecordThenRunAsync` grava antes, roda e, se falhar, acrescenta uma linha que marca a primeira; o Histórico a mostra como "Não aconteceu: ..." e sem Desfazer. Usado nos ajustes, Privacidade, Inicialização, Tarefas, Perfis e nas ações de administrador com desfazer (DNS, hosts, hibernação). Testes em `HistoryTests`; na VM (teste `falha-historico`, com a chave do Recall trancada contra administradores): "Não aconteceu: Desligar: Recall", sem Desfazer, valor anterior gravado antes. |
| 7 | Falhas mostravam o texto cru do Windows, em inglês ("Attempted to perform an unauthorized operation."). | **Corrigido**: `Failure.Explain` dá a explicação em português (permissão, arquivo em uso, arquivo que não existe, código do Windows, tempo esgotado); as frases do próprio TuneBox passam como estão. Usada em `ActionCatalog.Try` e em todas as telas. Testes em `FailureTests`; na VM: "Não foi possível alterar: O Windows não deu permissão para esta mudança, nem ao TuneBox aberto como administrador." |

## Resultado por teste

| Teste | Resultado | O que foi provado |
|---|---|---|
| `abrir` | passou | O app publicado abre como administrador num Windows limpo (depois do achado 1). |
| `recusar-admin` | passou | Recusando o pedido de administrador (Esc = Não), o app continua aberto e o título diz "TuneBox (sem administrador)". |
| `ajustes-maquina` | passou | Tela azul detalhada, Recall e Otimização de Entrega gravam os valores; desfazer pelo Histórico tira os valores; cópias `.reg` gravadas antes. (Widgets saiu: achado 2.) |
| `dns` | passou | Cloudflare 1.1.1.1/1.0.0.1, a internet resolve nomes, limpar o cache, desfazer volta ao automático. |
| `reparos` | passou | Reparar a rede (depois do achado 4), Winsock intacto, redefinir o Windows Update (Download → Download.bak, BITS e Criptografia de volta), reparar o winget (achado 5), o winget responde. |
| `hosts` | passou | Linha nova gravada, quebras de linha do Windows mantidas, cópia de antes em `%LocalAppData%\TuneBox\hosts`, o Windows usa a linha, desfazer volta igual. |
| `hibernacao` | **sem prova** | O Hyper-V não oferece hibernação à VM ("o firmware do sistema não oferece suporte"). Provado só que, sem hibernação, o botão fica desligado e a tela avisa. |
| `drivers` | passou | A janela de escolher pasta **abre normalmente com o app como administrador**; os 2 pacotes de terceiros foram copiados (4 `.inf`, 13 MB) e conferidos. |
| `componentes` | passou | Visual C++ 2015-2022 x64 instalado pelo winget (depois do achado 3), aparece no Windows e no Histórico. |
| `aparencia-conta` | passou | Barra à esquerda (`TaskbarAl=0`), menu clássico do botão direito, "Reiniciar o Explorador" (Explorador volta com hora nova), desfazer a barra. |
| `inicializacao` | passou | Desligar grava 03 em `StartupApproved\Run`, ligar volta a 02, desfazer desliga de novo. |
| `limpeza` | passou | Apagou o lixo de teste em Temp da conta, `Windows\Temp`, relatórios de erro e cache do Windows Update (itens de administrador marcados à mão: vêm desmarcados de propósito); foi para o Histórico. |
| `perfis` | passou | Os 4 perfis aplicam e conferem; desfazer o último volta ao estado de antes dele. |
| `reparo` | passou | DISM (23 min), sfc (2,6 min) e exame do disco terminam sem erro. |
| `ponto` | passou | Com a Proteção do Sistema ligada, o reparo cria o ponto "TuneBox: antes de Examinar o disco do sistema". Num Windows recém-instalado ela vem desligada: o app avisa "Não foi possível criar o ponto de restauração" e segue (aviso correto). |

## As duas hipóteses dos Perfis

- **`AutoGameModeEnabled` é o Modo de Jogo das Configurações: provado.** Sem o valor, o interruptor
  em Configurações > Jogos > Modo de Jogo está ligado; gravando 0, ele aparece desligado.
- **A transparência muda na hora: sem prova.** O valor `EnableTransparency` muda e o app confere,
  mas a foto da VM (miniatura do Hyper-V, 1024×768) não mostra a diferença da barra de tarefas
  com segurança. Fica para o QA no PC de verdade.

## Ficou de fora (de propósito)

Instalar um driver de verdade; aparência e velocidade em hardware real.
