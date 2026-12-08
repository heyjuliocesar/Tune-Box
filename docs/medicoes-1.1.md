# Medições da 1.1

Medido em 08/12/2026, das 15:22 às 15:42, na compilação Release do commit `7cce0d7`, nos
momentos em que o PC ficou sem teclado nem mouse (havia outros programas abertos). A saída bruta
está em `docs/medicoes-1.1-bruta.txt`. A máquina e a forma de medir são as da 1.0
(`docs/medicoes-1.0.md`).

## Metas e resultado

| Meta | Limite | Medido | Resultado |
|---|---|---|---|
| Tempo até a janela aparecer | menos de 1,5 s | 0,77 s até a janela ficar visível; 0,86 s até o primeiro quadro (medianas de 10 aberturas) | Cumprida |
| Memória com a janela aberta | menos de 150 MB | 50,7 MB privados (o número do Gerenciador de Tarefas) | Cumprida |
| CPU com a janela minimizada | perto de zero | 0,15% de um núcleo (média de 3 amostras de 30 s) | Cumprida |
| CPU com o fundo ligado | sem limite definido | App: 25% de um núcleo no Palco de luz, perto de 2% da CPU total desta máquina | Só registrado: veja "O custo do fundo" |

## Abertura e memória (10 aberturas seguidas, fundo Palco de luz)

| Medida | Mínimo | Mediana | Média | Máximo |
|---|---|---|---|---|
| Janela visível | 741 ms | 771 ms | 782 ms | 855 ms |
| Primeiro quadro desenhado | 832 ms | 863 ms | 864 ms | 896 ms |
| Memória privada | 50,3 MB | 50,7 MB | 50,7 MB | 51,2 MB |
| Conjunto de trabalho total | 159,0 MB | 159,6 MB | 159,6 MB | 160,2 MB |
| Reservada (commit) | 109,1 MB | 109,7 MB | 109,8 MB | 110,5 MB |

- **A 1.1 abre uns 0,2 s mais devagar que a 1.0.** Medida no mesmo dia, a 1.0 levou 0,62 e
  0,63 s até o primeiro quadro (duas aberturas); a 1.1 ficou entre 0,76 e 0,90 s. *Hipótese*: a
  home tem mais coisa para montar (quatro áreas, a explicação, as linhas de situação). Não foi
  medido separadamente.
- **A memória subiu 5,5 MB com o fundo rodando**: 50,7 MB ao abrir e 56,2 MB depois de 1 min 37 s
  (na 1.0 ficou igual). Não sei se continua subindo: só há essas duas leituras. Fica para
  conferir numa sessão longa.

## O custo do fundo

CPU em **% de um núcleo** (100 = um núcleo inteiro; esta máquina tem 12). Amostras de 30 s.

| Estado (Palco de luz) | CPU do app | CPU do `dwm.exe` |
|---|---|---|
| Em foco, fundo rodando | 25,9 / 25,5 / 24,1 | 40,8 / 39,5 / 40,1 |
| Visível sem foco, fundo parado | 0,5 / 0,5 / 0,65 | 18,2 / 21,6 / 23,2 |
| Minimizado | 0,3 / 0 / 0,15 | 20,2 / 13,9 / 15,9 |

O `dwm.exe` (o processo do Windows que junta as janelas na tela) gastava perto de 20% mesmo com
o TuneBox minimizado: outros programas abertos o mantinham ocupado. Por isso o número do
`dwm.exe` desta rodada não pode ser posto na conta do TuneBox.

Os fundos lado a lado, 20 s em foco cada um, um depois do outro:

| Versão | Fundo | CPU do app | CPU do `dwm.exe` | Amostra válida |
|---|---|---|---|---|
| 1.1 | Desligado | 1,6 e 1,3 | 19,2 e 17,2 | sim |
| 1.1 | Palco de luz | 24,4 / 24,6 / 22,2 | 42,0 / 43,6 / 32,6 | sim |
| 1.1 | Esferas | 26,8 | 43,9 | **não** (a janela perdeu o foco no meio) |
| 1.1 | Aurora | 22,5 | 43,1 | sim |
| 1.1 | Hiperespaço | 29,4 | 38,8 | sim |
| 1.0 | Desligado | 0,3 | 19,4 | sim |
| 1.0 | Hiperespaço | 30,1 e 27,3 | 39,1 e 32,3 | sim |
| passo 1 | Hiperespaço | 32,3 | 41,9 | sim |
| passo 2 | Hiperespaço | 31,2 | 43,1 | sim |

O que dá para afirmar (*verificado*):

- **Os três fundos novos não custam mais que os da 1.0.** No mesmo dia e na mesma condição, o
  Palco de luz e a Aurora ficaram entre 22% e 25% de um núcleo, e o Hiperespaço da 1.0 entre 27%
  e 30%.
- **O novo visual não encareceu o fundo.** O Hiperespaço custa o mesmo na 1.0, no passo 1, no
  passo 2 e na 1.1.
- Com o fundo desligado, parado (sem foco) ou minimizado o app gasta menos de 2% de um núcleo.
- O fundo se mexe em foco e para sem foco, com "Movimento reduzido" e com "Desligado"
  (`conferir-fundos.ps1` e `medir.ps1`, comparando duas fotos da janela).

O que **não** dá para afirmar:

- **Por que o mesmo programa custou 6% em 07/12 e 27% a 30% hoje.** A compilação da 1.0 é a
  mesma; o que mudou foi o estado do PC. As duas rodadas não podem ser comparadas entre si, e o
  "perto de 1% da CPU total" escrito em `docs/medicoes-1.0.md` vale só para aquela condição.
  *Hipóteses*, não investigadas: o monitor estava apagado na medição de 07/12 (feita à noite, com
  o PC parado), e aí o Windows não redesenha a tela 60 vezes por segundo; ou os programas
  abertos hoje pesaram na conta. O protótipo tinha medido 19,6%, mais perto do número de hoje.
- **Qual dos fundos é o mais leve.** Uma ou duas amostras de 20 s por fundo; a diferença entre
  eles pode ser acaso. A amostra das Esferas nem é válida.
- **O custo de vídeo (GPU).** Os contadores do Windows deram 1% no app e 1% no `dwm.exe` em foco;
  eles arredondam e só servem para dizer "é pouco".

## Como repetir

```powershell
powershell -ExecutionPolicy Bypass -File scripts\medir.ps1
```

Mede o papel de parede que estiver escolhido nas Configurações. Para outro, escolha-o no app,
feche o app e rode de novo. Não use teclado nem mouse enquanto roda. Para comparar com uma
versão antiga, compile-a em outra pasta (`git worktree add`) e meça as duas na mesma hora: a
comparação entre dias diferentes não vale, como se viu acima.
