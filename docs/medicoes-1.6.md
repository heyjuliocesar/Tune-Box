# Medições da 1.6

## Passo 2: travadas ao abrir as telas (09/12/2026)

Medido com `scripts/conferir-abrir-telas.ps1` numa cópia sem administrador, com o contador de
quadros do app ligado. Para cada tela, o maior intervalo entre dois quadros nos 3 segundos depois
de abri-la. Monitor de 240 Hz: um quadro dura uns 4 ms; acima de 50 ms a travada se vê.
O PC estava em uso; por isso o "depois" é a faixa de várias rodadas.

| Tela | Antes (1 rodada) | Depois (3 a 5 rodadas) | O que mudou |
|---|---|---|---|
| Processos | 85 ms | 46 a 54 ms | As cerca de 100 linhas entram em lotes de 12, com um quadro desenhado entre eles |
| Desinstalar | 82 ms | menos de 41 ms | Abrir o processo do winget saiu da linha da tela; linhas em lotes |
| Inicialização | 71 ms | 40 a 45 ms | Linhas em lotes |
| Limpeza | 63 ms | 48 a 61 ms | Nada resolveu. Testado e desfeito: esperar a tela aparecer antes de medir os arquivos (continuou igual) |
| Espaço | 40 ms | 29 a 66 ms | Nada mudou nela; a travada vem depois de 2,5 s, quando chegam as contagens de pastas |

A caixa de busca virou uma `TextBox` simples (a `AutoSuggestBox` trazia uma lista de sugestões
que o TuneBox não usa). Não deu para separar o efeito dela do efeito dos lotes.

**Ainda acima de 50 ms:** Limpeza e, às vezes, Processos e Espaço. A causa da Limpeza não foi
achada: ela tem só 5 itens e a medição dos arquivos não é a culpada.

## Passo 2: contador de quadros com a janela minimizada

Com o registro de medição ligado (`TUNEBOX_MEDIR`), o app minimizado gastava 4% a 5% de um núcleo
(medido na 1.5.0). Agora o contador para quando a janela some: 0,23%, 0,16% e 0% em três amostras
de 20 s, e nenhuma linha de quadros no registro depois de minimizar.
