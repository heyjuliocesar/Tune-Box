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
