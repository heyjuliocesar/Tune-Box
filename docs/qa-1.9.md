# QA 1.9 (09/12/2026)

Feito sem mexer no PC: compilação separada (`--artifacts-path`), app aberto com `--sem-admin`.

## Passou
- Compila sem avisos; 526 testes passam.
- 16 telas abrem (ver "Pendente" sobre a falha ocasional).

## Pendente
- `conferir-abrir-telas.ps1` falhou em 1 tela por rodada, **uma diferente a cada vez** (1ª: Processos, 2ª: Segurança), e na repetição passou. Parece o script chegando antes da lista carregar, não uma tela quebrada, mas **não confirmado**: o build deve esperar a lista aparecer (ou repetir 1x) e investigar se o app demora a mostrar a fileira.
- Não testado aqui (pedem administrador): limpezas de administrador, cópia do registro dentro do app, instalação de driver.

## Decisão do Júlio: sai o que é medição
FPS, PresentMon, temperaturas, benchmark e o monitoramento ao vivo da tela Desempenho saem do app.
O foco é limpeza, processos, melhorias do PC, drivers e reparo.

### O que sai (13 arquivos com ocorrências)
- `src/TuneBox.Core/Fps.cs`, `Temperatures.cs` e os testes `FpsTests.cs`, `TemperaturesTests.cs`
- `src/TuneBox.App/Tools/FpsView.cs`; entrada "fps" e a linha `Lines["fps"]` em `ToolCatalog.cs`
- bloco "Temperaturas" em `PerformanceView.xaml(.cs)`
- pasta `tools/PresentMon` e a linha `<Content ...PresentMon>` do `TuneBox.App.csproj`
- README (linhas de Desempenho, FPS, "sem driver para sensores", versão 1.8/1.9), `THIRD-PARTY.md` (PresentMon), `docs/planejamento.md`
- ajustar `CatalogTests` (contagem de telas 16 → 15 se a tela Desempenho for mantida só com uso de memória/CPU; decidir abaixo)

### Decisão aberta
Tela **Desempenho** (uso de memória/CPU/discos ao vivo) também é monitoramento. O Júlio disse "monitoramento a gente não vai fazer". Sugestão: remover a tela inteira; Processos já mostra o consumo de quem pesa.
