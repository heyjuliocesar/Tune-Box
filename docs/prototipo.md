# TuneBox: resultado do protótipo

Medido em 07/12/2026. Objetivo único: decidir entre WinUI 3 e WPF.

## Recomendação

**Seguir com WinUI 3.**

As três metas com número definido foram cumpridas com folga nesta máquina, os quatro itens do
protótipo funcionam, e o projeto compila e testa só com o SDK do .NET, sem Visual Studio. Nada do
que foi medido justifica trocar para o plano B.

O WPF **não foi construído nem medido**. Dizer que ele seria pior ou melhor é hipótese; o que os
números mostram é que o WinUI 3 serve.

Três custos do WinUI 3 apareceram e precisam ser conhecidos antes da decisão:

1. **O fundo ligado não é de graça.** Com a janela em foco, o app usa cerca de 20% de um núcleo e
   o compositor do Windows (`dwm.exe`) mais 24%: juntos, uns 3,6% da CPU total desta máquina.
   O monitor aqui é de 239 Hz, então são 239 quadros por segundo.
2. **O app distribuído é grande.** A pasta pronta tem 155,9 MB (56,1 MB em `.zip`), porque leva o
   Windows App SDK junto.
3. **Controles prontos do WinUI têm animações escondidas que custam CPU.** A barra de progresso,
   atualizada uma vez por segundo, gastava sozinha 6% a 8% de um núcleo.

## Metas e resultado

| Meta | Limite | Medido | Resultado |
|---|---|---|---|
| Tempo até a janela aparecer | menos de 1,5 s | 0,40 s até a janela ficar visível; 0,51 s até o primeiro quadro desenhado (medianas de 10 aberturas) | Cumprida |
| Memória com a janela aberta | menos de 150 MB | 34,9 MB privados (o número do Gerenciador de Tarefas); 127,5 MB contando DLLs compartilhadas | Cumprida |
| CPU com a janela minimizada | perto de zero | 0,07% de um núcleo (média de 3 amostras de 30 s) | Cumprida |
| CPU e GPU com o fundo ligado | sem limite definido | App: 19,6% de um núcleo e 1% da GPU. `dwm.exe`: 24,1% de um núcleo e 0% da GPU | Só registrado |

Nenhuma meta foi ajustada. A memória é a que tem menos folga: pela medida mais rigorosa (127,5 MB)
sobram 22,5 MB, e esta janela tem só um texto, uma barra e um botão. O painel de verdade vai pesar mais.

## Números completos

A saída bruta do script está em `docs/prototipo-medicao-bruta.txt`.

### Abertura (10 aberturas seguidas)

| Medida | Mínimo | Mediana | Média | Máximo |
|---|---|---|---|---|
| Janela visível (cronômetro externo) | 386 ms | 399 ms | 408 ms | 507 ms |
| Primeiro quadro desenhado (anotado pelo app) | 495 ms | 507 ms | 510 ms | 557 ms |

A primeira abertura foi a mais lenta nas duas medidas (507 e 557 ms).

### Memória (as mesmas 10 aberturas, 5 s depois de abrir)

| Medida | Mínimo | Mediana | Máximo |
|---|---|---|---|
| Privada (coluna "Memória" do Gerenciador de Tarefas) | 34,6 MB | 34,9 MB | 35,4 MB |
| Conjunto de trabalho total (privada + DLLs compartilhadas) | 127,2 MB | 127,5 MB | 128,1 MB |
| Reservada (commit) | 89,6 MB | 90,1 MB | 91,2 MB |

Depois de 1 min 37 s com o fundo rodando: 35,5 / 129,1 / 90,6 MB. Minimizado: 34,9 / 128,8 / 90,5 MB.
A memória não cresceu com o tempo nesse intervalo.

### CPU e GPU (3 amostras de 30 s por estado, numa mesma execução)

CPU em **% de um núcleo**: 100 significa um núcleo inteiro ocupado. Para converter em % da CPU
total desta máquina (12 núcleos lógicos), divida por 12.

| Estado | CPU do app | CPU do `dwm.exe` | GPU do app | GPU do `dwm.exe` |
|---|---|---|---|---|
| Fundo ligado, janela em foco | 19,0 / 19,4 / 20,3 | 23,9 / 23,7 / 24,8 | 1 / 1 / 1 | 0 / 0 / 0 |
| Visível, sem foco (fundo pausado) | 0,2 / 0,45 / 0,2 | 0,45 / 0,35 / 0 | 0 | 0 |
| Minimizado | 0,1 / 0,1 / 0 | 0,1 / 0,05 / 0,25 | 0 | 0 |

O `dwm.exe` é o processo do Windows que junta as janelas na tela. Ele entra na conta porque
trabalha mais quando a nossa janela muda a cada quadro, e esse gasto não aparece no nosso processo.

## Como foi medido

**Máquina:** AMD Ryzen 5 3600 (6 núcleos, 12 lógicos), 32 GB de RAM, NVIDIA GeForce GTX 1650 SUPER,
monitor 1920x1080 a 239 Hz, Windows 11 Pro 10.0.26300.

**Programa medido:** compilação Release, .NET 10.0.404, Windows App SDK 2.7.0, app sem pacote
(roda direto do `.exe`), usando o runtime do .NET já instalado na máquina. Janela de 1100x700.

**Ferramenta:** `scripts/medir.ps1`. Para repetir: `powershell -ExecutionPolicy Bypass -File scripts\medir.ps1`.

- **Janela visível:** cronômetro do script, do pedido de abertura até o Windows informar que a
  janela principal existe e está visível. Inclui o tempo do próprio PowerShell para criar o processo.
- **Primeiro quadro:** o app anota quanto tempo passou do início do processo até o primeiro quadro
  desenhado (evento `CompositionTarget.Rendered`). Esse registro só liga com a variável de ambiente
  `TUNEBOX_MEDIR`; no uso normal fica desligado.
- **Memória:** lida do Windows 5 s depois de abrir. "Privada" é o contador `WorkingSetPrivate`.
- **CPU do app:** diferença do tempo de processador do processo entre o início e o fim de cada
  amostra de 30 s, dividida por 30 s.
- **CPU do `dwm.exe` e GPU:** contadores de desempenho do Windows (classes WMI
  `Win32_PerfRawData_PerfProc_Process` e `Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine`),
  a GPU lida uma vez por segundo e tirada a média.
- **Estados:** o script traz a janela para a frente, depois passa o foco para a área de trabalho,
  depois minimiza. Cada amostra confere no início e no fim se o estado continuava o esperado; as
  9 amostras foram válidas. O PC ficou sem uso de teclado e mouse durante a rodada.
- **Fundo pausado ou rodando:** conferido tirando duas fotos da janela com 150 ms de intervalo e
  comparando um canto onde só há estrelas.

**Quantas vezes:** a rodada completa foi feita duas vezes. A primeira foi descartada porque achei
um defeito no fundo depois dela (veja abaixo) e o código mudou; os números deste documento são só
da segunda. As duas deram valores muito próximos (primeiro quadro 512 e 507 ms de mediana; CPU
com fundo ligado 19,6% nas duas).

## Os quatro itens

| Item | Situação | Como foi conferido |
|---|---|---|
| 1. Janela WinUI 3 como usuário comum | Funciona | O manifesto pede `asInvoker`; o app abriu 20+ vezes sem pedir administrador |
| 2. RAM na tela, 1 vez por segundo, só com a janela visível | Funciona | O registro do app mostra "timer parado" ao minimizar e "timer ligado" ao restaurar; a CPU minimizada é ~0 |
| 3. Fundo Hiperespaço, pausa sem foco ou minimizado, respeita animações reduzidas | Funciona | Fotos da janela: mexe em foco, congela sem foco. Com "Efeitos de animação" do Windows desligado, abre parado; religando, anda; desligando de novo, para |
| 4. Botão que inicia o ajudante com UAC | Funciona | O Júlio clicou, aceitou o UAC e a janela mostrou "Funcionou: o ajudante rodou como administrador" (conferido por foto da janela) |
| Ajudante recusa o que não é do catálogo | Funciona | 12 testes automáticos passam, 10 deles sobre a recusa, um deles rodando o `TuneBox.Helper.exe` de verdade |

O teste do UAC foi feito antes da última correção do fundo. Essa correção mexeu só em
`Hyperspace.cs`; o caminho do botão e do ajudante não mudou.

**Como os testes foram escritos:** primeiro os testes, que falharam os 12 (o ajudante ainda
aceitava tudo); depois a lógica, e passaram os 12. A tela não tem teste automático: foi conferida
rodando o app, pelo registro e por fotos da janela.

## O que foi descoberto no caminho

Tudo abaixo foi medido nesta máquina, em amostras de 8 a 12 s (mais curtas que as da tabela).

- **A primeira versão do fundo custava o dobro.** Animar cada uma das 220 estrelas (660 fórmulas
  por quadro) dava 38% de um núcleo. Agrupar as estrelas em 10 "cascas" e animar só o zoom de cada
  casca (20 fórmulas) baixou para cerca de 20%.
- **Há um piso fixo.** Com uma única estrela animada o app já usa 8,75% de um núcleo: é o custo
  de redesenhar a janela 239 vezes por segundo. Cada estrela soma mais ou menos 0,04%. Com 880
  estrelas foi a 46%.
- **A barra de progresso era o maior gasto com a janela parada.** Sem foco, o app gastava 7,4%
  de um núcleo; sem a barra, 1,4%. Mandar um valor quebrado novo a cada segundo reiniciava a
  animação interna do controle. Arredondar para porcentagem inteira resolveu: 0,3% de média.
- **Pausar a animação não mudou o consumo.** Troquei "pausar" por "parar guardando a posição"
  achando que era a causa do gasto sem foco; não era (era a barra). Ficou a versão de parar, que
  é mais simples.
- **O WinUI avisa "janela ativada" mesmo quando ela abre atrás de outra.** Acontece quando o app
  é iniciado por outro programa em segundo plano. O fundo ficaria rodando sem foco. O app agora
  confere o foco real uma vez por segundo, no mesmo timer da RAM.
- **Defeito meu, corrigido:** o zoom e o brilho de cada casca recebiam velocidades sorteadas em
  separado e saíam de sincronia; depois de alguns minutos quase todas as estrelas sumiam. Só
  apareceu numa foto tirada com o app aberto há vários minutos.

## O que não foi verificado

- **Abertura a frio.** As 10 aberturas foram com os arquivos já na memória do Windows. O tempo
  logo depois de ligar o PC não foi medido.
- **Outras máquinas.** Nada foi medido em notebook, em vídeo integrado, em monitor de 60 Hz ou
  em PC mais fraco. Num monitor de 60 Hz o fundo deve custar bem menos, por desenhar um quarto
  dos quadros (*hipótese*).
- **Fluidez em números.** Não medi quadros por segundo nem quadros perdidos. A animação roda no
  compositor, fora da thread da interface, mas se ela está lisa quem julga é o olho: vale o Júlio
  olhar e dizer.
- **"A tela nunca trava".** Não há medição. Por construção nada demorado roda na thread da
  interface: ler a RAM leva microssegundos e a espera pelo ajudante fica em outra thread.
- **Comparação com WPF.** Não existe versão em WPF para comparar.
- **Precisão da GPU.** Os contadores do Windows deram 1% e 0% redondos; servem para dizer "é
  pouco", não para comparar valores finos.
- **Tamanho do app.** Os 155,9 MB incluem bibliotecas do Windows App SDK que o TuneBox não usa
  (`onnxruntime.dll` de 22,5 MB e `DirectML.dll` de 17,8 MB, por exemplo) e 87 pastas de idioma.
  Dá para enxugar (*hipótese*, não testado).

## Fora do protótipo, de propósito

Desligar o fundo na bateria, o botão de desligar o fundo nas configurações, os outros fundos, o
launcher, o histórico e a ficha completa das ações do catálogo. Ficam para a 0.1 em diante.

## Próximo passo

**Decidido pelo Júlio em 07/12/2026: o TuneBox segue com WinUI 3.** A entrega 0.1 não foi começada.

Três coisas deste protótipo valem para a 0.1: medir a CPU de cada controle
animado antes de adotá-lo, decidir quantas estrelas o fundo padrão terá sabendo o custo de cada
uma, e enxugar a pasta do app antes do primeiro `.zip`.
