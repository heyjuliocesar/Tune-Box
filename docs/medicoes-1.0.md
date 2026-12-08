# Medições da 1.0

Medido em 07/12/2026, das 20:30 às 20:43, na compilação Release do commit `283d416`, com o PC
parado. A saída bruta do script está em `docs/medicoes-1.0-bruta.txt`. A máquina e a forma de
medir são as mesmas do protótipo (`docs/prototipo.md`, seção "Como foi medido").

## Metas e resultado

| Meta | Limite | Medido | Resultado |
|---|---|---|---|
| Tempo até a janela aparecer | menos de 1,5 s | 0,47 s até a janela ficar visível; 0,55 s até o primeiro quadro (medianas de 10 aberturas) | Cumprida |
| Memória com a janela aberta | menos de 150 MB | 49,4 MB privados (o número do Gerenciador de Tarefas); 154,3 MB contando DLLs compartilhadas | Cumprida pela medida escolhida: veja abaixo |
| CPU com a janela minimizada | perto de zero | 0,03% de um núcleo (média de 3 amostras de 30 s) | Cumprida |
| CPU e GPU com o fundo ligado | sem limite definido | App: 6,2% de um núcleo. `dwm.exe`: 6,4%. GPU: 0% nos dois | Só registrado |

**Qual medida vale para a meta de memória.** O plano dizia "menos de 150 MB", sem dizer qual
das duas medidas valia. Depois de ver estes números, o Júlio decidiu em 07/12/2026 que vale a
do Gerenciador de Tarefas (49,4 MB): por ela a meta está cumprida com folga. Pela medida mais
rigorosa (154,3 MB) o app passa de 150 MB em 4,3 MB. A diferença entre as duas é o Windows App
SDK, que o Windows pode compartilhar com outros programas. O limite de 150 MB não mudou; o que
ficou definido foi a medida.

A memória foi lida na tela inicial, 5 s depois de abrir. Com cada ferramenta aberta ela **não
foi medida**.

## Abertura e memória (10 aberturas seguidas, fundo Hiperespaço)

| Medida | Mínimo | Mediana | Média | Máximo |
|---|---|---|---|---|
| Janela visível | 464 ms | 471 ms | 505 ms | 792 ms |
| Primeiro quadro desenhado | 527 ms | 554 ms | 571 ms | 755 ms |
| Memória privada | 49,0 MB | 49,4 MB | 49,4 MB | 49,7 MB |
| Conjunto de trabalho total | 153,9 MB | 154,3 MB | 154,3 MB | 154,8 MB |
| Reservada (commit) | 103,9 MB | 105,0 MB | 104,9 MB | 105,5 MB |

A primeira abertura foi a mais lenta (792 ms); as outras nove ficaram entre 464 e 486 ms.
Depois de 1 min 37 s com o fundo rodando a memória era 49,3 / 154,7 / 104,1 MB: não cresceu.

## Custo de cada fundo

CPU em **% de um núcleo** (100 = um núcleo inteiro). Esta máquina tem 12 núcleos lógicos: para
ter a % da CPU total, divida por 12. O `dwm.exe` é o processo do Windows que junta as janelas na tela.

| Fundo | Amostras de 30 s | CPU do app, em foco | CPU do `dwm.exe`, em foco | Sem foco (app / dwm) | Minimizado (app / dwm) |
|---|---|---|---|---|---|
| Hiperespaço | 3 | 6,41 / 5,91 / 6,42 | 6,54 / 6,29 / 6,51 | 0,05 a 0,35 / 0 a 0,10 | 0 a 0,05 / 0,05 a 0,15 |
| Partículas | 1 | 4,34 | 5,75 | 0,35 / 0,05 | 0,10 / 0 |
| Retrô neon | 1 | 3,23 | 5,89 | 1,72 / 0,30 | 0,25 / 0,10 |
| Fase em pixel | 1 | 7,62 | 6,85 | 0,35 / 0,05 | 0,15 / 0,15 |
| Painel de jogo | 1 | 6,92 | 6,35 | 0,71 / 1,16 | 0 / 0,15 |

A GPU deu 0% em todas as amostras, do app e do `dwm.exe`. Esses contadores do Windows
arredondam: servem para dizer "é pouco", não para comparar um fundo com outro.

O que dá para afirmar (*verificado*):

- Somando app e `dwm.exe`, cada fundo custou entre 9% e 15% de um núcleo, ou seja, perto de 1%
  da CPU total desta máquina.
- Os cinco fundos param quando a janela perde o foco. O script comparou duas fotos da janela e
  não viu mudança em nenhum dos cinco.
- As 21 amostras foram válidas: o estado da janela era o esperado no início e no fim de cada uma.

O que **não** dá para afirmar:

- **Que esse custo vale em qualquer condição.** Em 08/12/2026 esta mesma compilação custou de 27%
  a 30% de um núcleo com o Hiperespaço, e não 6%. A causa não foi investigada; veja
  `docs/medicoes-1.1.md`.
- **Qual fundo é o mais leve.** Os quatro últimos têm uma amostra só de 30 s. A diferença entre
  eles pode ser acaso.
- **Por que o Retrô neon gastou 1,72% sem foco**, mais que os outros. É uma amostra só e a causa
  não foi investigada. A imagem estava parada nesse momento.

## Comparação com o protótipo

| Medida | Protótipo | 1.0 |
|---|---|---|
| Janela visível (mediana) | 399 ms | 471 ms |
| Primeiro quadro (mediana) | 507 ms | 554 ms |
| Memória privada | 34,9 MB | 49,4 MB |
| Conjunto de trabalho total | 127,5 MB | 154,3 MB |
| CPU do app com o fundo ligado | 19,6% | 6,2% |
| CPU do `dwm.exe` com o fundo ligado | 24,1% | 6,4% |

O app ficou um pouco mais lento para abrir e 14,5 MB mais pesado, o que era esperado: o
protótipo tinha uma janela quase vazia. O fundo ficou cerca de três vezes mais barato.
*Hipótese* para essa queda: o fundo foi refeito na 0.1 com poucos grupos animados. Isso não foi
medido separadamente.

## Limite da ferramenta, achado nesta rodada

O script confere se a imagem está mudando olhando só o canto de cima, à esquerda, da janela.
No Retrô neon esse canto é céu parado, então o script imprimiu "imagem mudando = False" com o
fundo ligado. Conferi à parte a metade de baixo da janela, com duas fotos a 150 ms uma da outra:
2928 pontos mudaram em foco e nenhum sem foco. O fundo anima e pausa como os outros. O script
`medir.ps1` não foi alterado.

## Como repetir

```powershell
powershell -ExecutionPolicy Bypass -File scripts\medir.ps1
```

Isso mede o fundo que estiver escolhido no menu. Para outro fundo, escolha-o no app, feche o
app e rode de novo; `-Aberturas 1 -Amostras 1` faz a rodada curta usada aqui (uns 2 minutos).
Não use teclado nem mouse enquanto roda.
