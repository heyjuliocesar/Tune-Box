# QA da 1.4

Feito em 08/12/2026, neste PC, sobre o commit `eaaa32a`. O QA não alterou o Windows: as
confirmações foram sempre canceladas.

## O que passou

| Teste | Resultado |
|---|---|
| Compilação limpa, em pasta separada | 0 erros, 0 avisos |
| Testes automáticos | 410 de 410 (eram 209 na 1.0) |
| Todas as telas, as 4 áreas, Histórico e Configurações | Abrem com dados reais |
| Confirmações das 9 telas que alteram o PC | Mostram o que muda, o risco e como desfazer; Cancelar é o padrão |
| Cancelar não muda o Windows nem o histórico | 9 de 9 |
| Setas com o ponteiro sobre a fileira (defeito 2 da 1.0) | 7 de 7, corrigido |
| Fundos: mexem, param com Movimento reduzido e Desligado | Sim |
| Primeiro quadro | 0,76 a 0,81 s (meta: 1,5 s) |
| Memória privada, percorrendo todas as telas | 49 MB ao abrir, no máximo 90 MB (meta: 150 MB) |

Os defeitos 1 e 3 da 1.0 aparecem corrigidos: a tarefa em andamento agora fica fora da tela
(`Job`), e o texto de risco ao ligar um programa na inicialização está certo.

## Perfis já rodaram neste PC

O histórico mostra 6 perfis aplicados e os 6 desfeitos, entre 17:12 e 17:15 de 08/12. Os ajustes
atuais são iguais aos de antes do primeiro. Vale como teste real de aplicar e desfazer. Foi fora
da máquina virtual: se não foi o Júlio clicando, precisa ser investigado.

## Defeitos

| # | Gravidade | Defeito | Como sei |
|---|---|---|---|
| 1 | Média | Processos: o botão Encerrar fecha todos os processos de mesmo nome, mesmo de programas diferentes. `msedgewebview2` tinha 18 processos, abertos pelo PC Manager, pelo Raycast e pela busca do Windows; a confirmação fala em "o programa escolhido" | Código e processos deste PC; nada foi encerrado |
| 2 | Média | Fechar o TuneBox durante desinstalação, atualização ou reparo não avisa. A tarefa pode continuar sem registro no histórico | Lido no código (não há tratamento do fechamento) |
| 3 | Média | Dá para abrir duas janelas do TuneBox, cada uma sem saber o que a outra roda: dois reparos ou duas atualizações juntos | Duas cópias abertas durante o QA; o resto lido no código |
| 4 | Baixa | `ApplicationFrameHost` tem Encerrar: fechá-lo derruba os apps da Microsoft Store abertos | Código e processo deste PC |
| 5 | Baixa | Desinstalar e atualizar usam fichas separadas, assim como reparo e Windows Update: os pares podem rodar ao mesmo tempo | Lido no código |
| 6 | Baixa | O plano "Ultimate Performance" aparece como "outro plano" | Histórico e `powercfg /list` |
| 7 | Baixa | No Histórico, o que mudou é cortado com "..." e não dá para ler o resto | Lido no código |

## Melhorias de uso

- Busca nas listas longas: Desinstalar (69 apps) e Processos (123 programas).
- Botão principal sempre visível: na Limpeza, "Limpar o que está marcado" fica abaixo da dobra.
- Esconder os caminhos de arquivo em Inicialização e Tarefas atrás de um "ver detalhes".
- Textos de ajuda e de situação maiores ou mais claros: são pequenos e cinza.
- Nas confirmações de Privacidade, trocar "Seguro. Plausível:" por uma frase simples.
- Aproveitar a largura: as listas usam pouco mais da metade do painel.

## Pendente para publicar

- Testar na máquina virtual o que nunca rodou: encerrar, desinstalar, tarefas, privacidade, apps
  pré-instalados, limpeza, reparo e atualizações.
- Os dois pontos de segurança do QA da 1.0 (ajudante dentro da pasta do app; limpeza de
  `C:\Windows\Temp` como administrador). Não foram reavaliados neste QA.

## Não testado

Janela pequena ou maximizada, Narrador, alto contraste, texto ampliado, uso por muitas horas,
CPU com o app minimizado nesta versão, notebook e outras máquinas.

## Ordem sugerida

1. **1.4.1, correções:** defeitos 1 a 7.
2. **1.4.2, uso:** as melhorias acima.
3. **Máquina virtual e segurança**, depois a primeira release.
4. **Funções novas:** medir FPS, temperaturas, benchmark, avisos.
