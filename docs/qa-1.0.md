# QA da 1.0

Feito em 08/12/2026, neste PC, sobre o commit `09ea371`. Nenhuma ação que altera o Windows foi executada.

## Como abrir

Dê dois cliques no atalho **TuneBox** na área de trabalho.

## O que pode testar agora, sem risco

- Passar pelos cartões com o mouse e com as setas; Enter abre, Esc volta.
- Abrir Desempenho, Disco e Segurança (só leem).
- Em Atualizações, clicar em **Procurar** (usa a internet, não instala).
- Trocar o fundo no ícone de pincel, no canto superior direito.
- Em Limpeza, Inicialização, Perfis e Reparo: abrir a confirmação e clicar em **Cancelar**.

**Não confirme** Apagar, Ligar, Desligar, Aplicar, Rodar nem Atualizar. Pelo plano, essas ações rodam primeiro na máquina virtual.

## Enquanto testa, anote

1. A animação de abrir uma ferramenta ficou como você imaginou?
2. Qual fundo você mais gostou, e qual ficou estranho?
3. Algum texto que você não entendeu?
4. Algo travou ou demorou?

## O que passou

| Teste | Resultado |
|---|---|
| Compilação | 0 erros, 0 avisos |
| Testes automáticos | 209 de 209 |
| Oito ferramentas e Histórico abrem com dados reais | Sim |
| Abre sem pedir administrador; primeiro quadro | 0,6 a 0,8 s |
| Confirmações de Inicialização, Perfis e Reparo | Mostram o que muda, risco e como desfazer; Cancelar é o padrão |
| Cancelar não muda o Windows nem o histórico | Confirmado nas três |
| Procurar atualizações | 16 apps; Windows em dia |
| Cinco fundos trocam e a escolha é lembrada | Sim |
| Setas com o ponteiro fora da janela | 12 de 12 no cartão certo |

Os testes de confirmação de Inicialização e Perfis falharam nas duas primeiras tentativas e passaram na terceira. A falha é intermitente; a causa mais provável é o ponteiro ou o uso do PC durante o teste (ver defeito 2).

## Defeitos

| # | Gravidade | Defeito | Como sei |
|---|---|---|---|
| 1 | Alta | Sair de Reparo ou Atualizações durante uma tarefa e voltar mostra os botões livres: dá para iniciar uma segunda vez (dois `sfc`/DISM ou dois winget juntos), e a atualização antiga não pode mais ser parada | Lido no código; não executado |
| 2 | Média | Com o ponteiro parado sobre a fileira, as setas podem parar no cartão errado (`LauncherView.xaml.cs`, `PointerEntered` toma o foco quando a fileira rola) | Reproduzido neste PC |
| 3 | Baixa | Ao **ligar** um programa na inicialização, o texto de risco fala de "menos programas abrindo" | Visto na tela |

## Diferenças em relação ao que foi planejado

| # | Planejado | Como está |
|---|---|---|
| 4 | Abrir: o app "vem na sua cara" | Só um retângulo quase transparente cresce; sem ícone nem nome |
| 5 | Fundos como nas demonstrações | Partículas são quadradinhos, não bolinhas; Painel de jogo virou arcos, sem as barras de CPU e RAM; Fase em pixel não tem o personagem |
| 6 | Detalhes aparecem quando se fica parado numa ferramenta | O painel de detalhes está sempre visível |
| 7 | Selo de risco no cartão e selo de evidência | O risco só aparece na confirmação; o selo de evidência existe no código e não é mostrado |
| 8 | Histórico e Configurações sempre visíveis | Não há Configurações; só Histórico e fundo |
| 9 | Limpeza com cache do Windows Update, miniaturas e relatórios de erro | Não estão |
| 10 | Backup das chaves de registro e ponto de restauração antes de mudanças | Guarda o valor anterior no histórico, sem exportar a chave; ponto de restauração só em Perfis (opcional) e Reparo |
| 11 | Identidade própria | Barra de título branca e ícone genérico |
| 12 | Explicado para quem não entende de PC | Inicialização mostra o caminho completo de cada programa |

## Segurança, antes de publicar

Lidos no código; nenhum foi demonstrado.

- O ajudante é iniciado da pasta do app. Numa versão em `.zip`, outro programa do usuário poderia trocar os arquivos e ganhar administrador quando o usuário aceitasse o UAC. A regra de "só identificadores do catálogo" não protege contra isso.
- A limpeza de `C:\Windows\Temp` roda como administrador numa pasta onde qualquer usuário cria arquivos. Há uma janela teórica entre conferir se é atalho de pasta e entrar nela.

## Não testado

- Todas as ações que alteram o Windows (máquina virtual).
- Fluidez das animações (precisa do olho do Júlio).
- Contraste, leitor de tela, alto contraste e texto ampliado.
- Notebook, bateria e outras máquinas.

## Ordem sugerida

1. Defeitos 1 a 3.
2. Visual: itens 4, 5, 6 e 11, com o retorno do teste do Júlio.
3. Máquina virtual.
4. Itens de segurança, antes da primeira release.
