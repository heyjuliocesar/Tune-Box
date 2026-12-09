# QA da 1.5

Feito em 09/12/2026, neste PC, sobre o commit `97a9442`, numa cópia compilada à parte (o TuneBox
do Júlio estava aberto). Nenhuma ação que altera o Windows foi executada: as confirmações foram
canceladas. Os scripts abriram o app com `--sem-admin`.

## O que passou

| Teste | Resultado |
|---|---|
| Compilação limpa | 0 erros, 0 avisos |
| Testes automáticos | 485 de 485 (eram 410 na 1.4) |
| Abrir cada uma das 15 telas | As 15 abriram e o app continuou vivo (na 1.4 havia telas que fechavam o app) |
| Confirmações das 9 telas que alteram o PC | Windows e histórico idênticos depois de cancelar: 9 de 9 |
| Setas com o ponteiro sobre a fileira | 7 de 7 |
| Quadros por segundo com o fundo animando | Em geral 230 a 240; travadas curtas (de 40 a 118 ms) ao abrir telas |
| Primeiro quadro | 0,82 s |

As fotos mostram: busca em Processos, Limpeza, Inicialização, Desinstalar e Drivers; Processos com
a nota "atualiza sozinha a cada 5 segundos"; "ver detalhes" no lugar do caminho; Perfis com a
linha "Efeitos visuais: 8 de 12 ligados"; Drivers sem links para sites; botão da Limpeza no alto.

## Teste do Júlio (09/12/2026)

No PC dele, com o app como administrador, rodando de verdade: Reparo, Atualizações, Limpeza,
Desinstalar e o aviso ao fechar com uma tarefa rodando funcionaram.

**Pendente:** instalar um driver pelo app. Não houve como testar: o Windows Update não tinha
driver novo para este PC. Testar quando ele oferecer um.

## Fluidez

O `docs/medicoes-1.5.md` diz que a causa da queda era a regra, não o peso: o app obedecia às
animações do Windows (desligadas pelo perfil FPS máximo) e parava o fundo sem foco. Na 1.5 o fundo
anima nas duas situações. Custo: cerca de 28% de um núcleo (uns 2,4% da CPU total) o tempo todo.

## Não testado neste QA

- O app pedindo administrador (a janela do Windows não pode ser acionada por script).
- Instalar driver, atualizar app pelo caminho novo, limpar, desinstalar, encerrar, reparo, remover
  apps: nada disso rodou de verdade.
- Narrador, alto contraste, janela pequena, notebook com bateria.

## O que fica para a próxima versão

1. **Mouse no launcher (pedido do Júlio).** Hoje passar o mouse sobre um ícone não faz nada: não
   há tratamento do ponteiro em `LauncherView.xaml.cs`, só o foco do teclado escolhe a área. Quer:
   o mouse faz o mesmo que as setas (ícone cresce, fundo muda de cor, explicação aparece depois de
   parado). Cuidado com o defeito 2 da 1.0: o mouse parado sobre a fileira não pode roubar o foco
   nem rolar a fileira enquanto o teclado é usado.
2. Travadas de 59 a 118 ms ao abrir Processos, Inicialização e Desinstalar.
3. Espaço vazio entre a busca e a lista em Limpeza e Inicialização.
4. Parar o contador de quadros quando a janela está minimizada.
5. Atualizar app com conta de administrador diferente da conta comum: pode esperar até 30 min.
6. Imagens do README ainda são das versões antigas.
7. Antes de publicar: testes de verdade na máquina virtual e revisão de segurança com o app como
   administrador (a limpeza de `C:\Windows\Temp` continua sendo o ponto aberto).

## Do plano original, ainda não feito

Limpeza de cache do Windows Update, miniaturas e relatórios de erro; backup das chaves de registro
antes de mudanças; selo de risco no ícone; medir FPS; temperaturas; benchmark; avisos (notificação
de atualização ou lentidão); mais papéis de parede.
