# Medições da 1.5

## Passo 1: fluidez (08/12/2026, 19:33 às 19:40)

Medido com `scripts/medir-quadros.ps1`, em cópias compiladas à parte, com o contador de quadros
do próprio app (`Diag.CountFrames`). Monitor de 240 Hz. Durante a medição o Windows estava com o
perfil FPS máximo aplicado (animações do Windows desligadas) e a janela do TuneBox ficou visível,
sem foco. Havia outros programas abertos.

O contador mede a thread da interface, não o compositor do Windows: serve para comparar versões
e achar travadas, não é o número exato do que a placa de vídeo entrega.

| Versão | Fundo | Quadros por segundo (mediana) | Maior intervalo entre quadros |
|---|---|---|---|
| 1.0 como era | Parado (`Frozen`) | 240 | 10 ms |
| 1.4 como era | Parado (`Frozen`) | 240 | 15 ms |
| 1.0 com o fundo forçado a animar | Animando | 240 | 10 ms |
| 1.5, parada na home | Animando (`Running`) | 240 | 12 ms |
| 1.5, percorrendo todas as telas (162 s) | Animando | 239 (mínimo 214) | 85 ms |

## O que os números dizem

- **A causa era a regra, não o peso.** Na 1.0 e na 1.4 o fundo ficava parado porque o app
  obedecia às animações do Windows (desligadas pelo perfil) e também parava sem foco. A interface
  já entregava 240 quadros por segundo com o fundo parado.
- **Na 1.5 o fundo anima** na mesma condição, e a interface continua em 240 quadros por segundo.
  Os fundos novos não pesam mais que o Hiperespaço da 1.0 nesta medida.
- **Sobraram travadas curtas ao abrir telas com lista:** em 7 dos 162 segundos houve um intervalo
  de 59 a 85 ms (uns 15 a 20 quadros perdidos), ao abrir Processos, Inicialização e Desinstalar.
  Fica para o passo 5, que mexe nessas listas.

## Não medido

- O custo de CPU do fundo animando sem foco (na 1.1 eram uns 25% de um núcleo em foco).
- A fluidez com o Windows com as animações ligadas (o resultado deve ser igual; não foi conferido).
- A 1.4 "como era" só teve 7 segundos de leitura: o contador parou de receber quadros depois
  disso, não sei por quê.

## Medições finais da 1.5.0 (08/12/2026, 23:05 às 23:12)

Medido com `scripts/medir.ps1` (6 aberturas; 2 amostras de 15 s por estado) e
`scripts/medir-quadros.ps1` (20 s), numa cópia compilada à parte, sem administrador, com o fundo
Palco de luz. Ryzen 5 3600, GTX 1650 SUPER. Havia outros programas abertos, inclusive o TuneBox
do Júlio, e o PC estava em uso: são números de comparação, não de laboratório.

| Meta | Limite | Medido | Resultado |
|---|---|---|---|
| Tempo até a janela aparecer | menos de 1,5 s | 0,73 s até ficar visível; 0,80 s até o primeiro quadro (medianas de 6) | Cumprida |
| Memória com a janela aberta | menos de 150 MB | 48,2 MB privados (mediana) | Cumprida |
| CPU com a janela minimizada | perto de zero | 0,1% de um núcleo (3 amostras de 20 s: 0,16%, 0% e 0,16%) | Cumprida |
| CPU com o fundo ligado | sem limite definido | 26% a 30% de um núcleo em foco; 28% a 29% visível sem foco | Só registrado |
| Quadros por segundo, parado na home | sem limite definido | mediana 240 (mínimo 237); maior intervalo 17 ms; nenhum acima de 50 ms | Só registrado |

- **O `medir.ps1` mostra 4% a 5% de um núcleo minimizado, e isso é do medidor.** Ele liga o
  registro do app, e com o registro ligado o contador de quadros da 1.5 continua pedindo quadros
  mesmo com a janela minimizada. Medido de novo sem o registro: 0,1%. O número da tabela é esse.
  Fica como pendência parar o contador de quadros quando a janela some.
- **O fundo agora custa o mesmo com e sem foco** (uns 28% de um núcleo, perto de 2,4% da CPU
  total desta máquina): é a consequência da decisão do passo 1, de animar também sem foco.
- Não foi medido de novo: percorrer todas as telas contando quadros (as travadas de 59 a 85 ms ao
  abrir Processos, Inicialização e Desinstalar não foram mexidas na 1.5).
