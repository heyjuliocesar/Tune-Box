# Novo visual do TuneBox (aprovado pelo Júlio em 08/12/2026)

Aprovado sobre a prévia `docs/design/previa-fundos.html`. Defeitos citados: `docs/qa-1.0.md`.

## Referência e limite

Referência de **organização e movimento**: "PS5 Interactive UI", de Jarrett Harris, na Comunidade do
Figma (https://www.figma.com/community/file/1059509432545988663/ps5-interactive-ui), CC BY 4.0.

Essa licença cobre o trabalho do autor do arquivo, não a marca da Sony nem a arte dos jogos que
aparecem nele. Por isso: **nenhum** logo, ícone, símbolo, fonte, som, imagem ou capa vem de lá.
Tudo no TuneBox é desenhado por nós (código, SVG próprio e a fonte de ícones do Windows).

Aproveitamos as ideias: fileira de ícones no alto, o item em foco cresce, o fundo muda com ele,
a explicação aparece quando se para nele, abrir faz o item vir para a frente e as configurações
são uma lista simples.

Quem construir deve **abrir a página do Figma antes de começar** e olhar as telas. Só olhar: não
clicar em "Abrir no Figma", que cria uma cópia na conta do Júlio.

## Home: quatro áreas no lugar de oito cartões

| Área | Ferramentas de hoje | Onde entram as futuras |
|---|---|---|
| Meu PC | Desempenho, Disco, Segurança | Espaço em disco |
| Limpeza | Limpeza, Inicialização | |
| Perfis | Perfis | Perfil personalizado |
| Manutenção | Atualizações, Reparo | Drivers |

- No alto à esquerda: o logo e o nome. No alto à direita: Histórico e Configurações.
- Abaixo: quatro ícones quadrados. O que está em foco cresce e ganha borda; o nome aparece.
- Depois de **1,2 s** parado numa área, aparece a explicação: para que serve, o risco e a situação
  de agora. Mudar de área esconde e recomeça a contagem. O leitor de tela recebe o texto na hora.
- Área com uma só ferramenta (Perfis) abre direto nela.
- Área com várias abre uma lista das ferramentas, cada uma com a linha de situação.
- Setas, Enter e Esc continuam funcionando. Passar o mouse **não** pode roubar o foco do teclado
  nem rolar a fileira (defeito 2 do QA).

## Transições

- Abrir (cerca de 450 ms): o ícone escolhido vem para a frente junto com o nome, a home some e o
  papel de parede da área toma a tela; o conteúdo entra em seguida.
- Voltar (cerca de 250 ms): o caminho inverso.
- Com as animações do Windows desligadas, ou "Movimento reduzido": troca imediata.

## Papel de parede

**A prévia `docs/design/previa-fundos.html` é o desenho a seguir** (abrir no navegador). O Júlio
achou o primeiro esboço feio e "quadradão": nada de formas chapadas nem de caixas.

- Três estilos novos, à escolha nas Configurações: **Palco de luz (padrão)**, Esferas e Aurora.
- Todo estilo é tingido pela área em foco: Meu PC verde-água, Limpeza azul, Perfis roxo,
  Manutenção laranja. A cor muda aos poucos ao trocar de área e se mantém dentro dela.
- Haverá mais estilos com o tempo: um fundo novo deve exigir só uma classe nova (como as atuais,
  herdando de `AnimatedBackground`) e uma linha no menu.
- Tudo é elipse com gradiente que some nas bordas, o que o compositor do Windows desenha
  (`CompositionRadialGradientBrush`). Sem desfoque e sem imagens. O custo ainda **não foi medido**.
- Animar poucos grupos, e não cada forma (regra de custo medida no protótipo).
- Interativo: as camadas se deslocam conforme o mouse e a área em foco (profundidade).
- Uma sombra no lado esquerdo mantém o texto legível sobre qualquer cor.
- Continua parando sem foco ou minimizado, na bateria, com animações reduzidas e em alto contraste.
- Nas Configurações: os três novos, os cinco atuais ou desligado. O Júlio quer ver o Palco de luz
  ao abrir a versão nova, mesmo já tendo testado os fundos antigos neste PC.

## Formas

Como na prévia: ícones com cantos bem arredondados e sem borda (só o em foco ganha contorno),
botão "Abrir" em pílula, e listas separadas por linhas finas em vez de um cartão por item.

## Configurações

Lista simples: **Papel de parede**, **Movimento** (completo ou reduzido) e **Sobre** (versão,
licença e créditos, incluindo a referência acima). O botão de fundo do canto vira esta tela.

## Barra de título e logo

- A faixa branca some: o conteúdo ocupa a janela inteira (`ExtendsContentIntoTitleBar`), com os
  botões de minimizar, maximizar e fechar transparentes e uma área para arrastar a janela.
  Alto contraste continua com as cores do sistema.
- Logo: coração arredondado ("vida extra"), o que está no alto da prévia. Vira o `.ico` do app, da
  janela e do atalho, desenhado por nós, em 16, 32, 48 e 256 pixels.

## Defeitos que vão junto

1. Sair e voltar de Reparo ou Atualizações durante uma tarefa não pode permitir iniciá-la de novo:
   o estado da tarefa precisa viver fora da tela, com teste que falha antes.
2. Mouse atrapalhando as setas (coberto acima).
3. Texto de risco errado ao **ligar** um programa na inicialização.

## Fora deste trabalho

Funções novas (Drivers, Espaço em disco, Perfil personalizado) e os dois pontos de segurança do QA,
que precisam ser resolvidos antes de publicar uma versão.

## Como conferir

- Teste primeiro para a lógica (agrupamento das áreas, escolha do papel de parede, tarefa em
  andamento, texto de risco).
- Atualizar os `scripts/conferir-*.ps1`: eles contam as setas pelos oito cartões atuais.
- `scripts/medir.ps1` antes e depois. Metas: abrir em menos de 1,5 s, menos de 150 MB privados e
  CPU perto de zero minimizado. Referência de hoje: 0,55 s, 49 MB, 0,03% de um núcleo.
- Nenhuma ação que altera o sistema roda no PC do Júlio.

## Ordem de construção

Mostrar fotos ao Júlio e esperar o retorno ao fim de cada passo.

1. Barra de título, logo e defeitos.
2. Home com as quatro áreas e a explicação com atraso.
3. Transições.
4. Papéis de parede.
5. Configurações.
