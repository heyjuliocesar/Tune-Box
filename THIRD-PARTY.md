# Componentes de terceiros

O TuneBox é GPL-3.0. Esta página lista o que ele usa e não foi escrito para o projeto.
As licenças abaixo foram lidas nos próprios pacotes, em 07/12/2026.

## Distribuídos junto com o app

| Componente | Versão | Licença | Para quê |
|---|---|---|---|
| .NET (runtime) | 10 | MIT | Roda o app; vai junto porque o app é "self-contained" |
| System.Management | 11.0.0 | MIT | Ler a saúde dos discos e criar o ponto de restauração (WMI) |
| Windows App SDK (WinUI 3) | 2.7.0 | Termos de Licença de Software da Microsoft (o arquivo `license.txt` do pacote) | A tela |

## Usados só para desenvolver e testar

| Componente | Versão | Licença |
|---|---|---|
| xunit | 2.9.3 | Apache-2.0 |
| xunit.runner.visualstudio | 3.1.4 | Apache-2.0 |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT |

Todos vêm só do nuget.org (ver `nuget.config`).

## Ícones

Os ícones são da fonte Segoe Fluent Icons, que já vem instalada no Windows 11. O TuneBox só
pede os ícones ao Windows; a fonte não é copiada nem distribuída com o app.

## Código de outros projetos

Nenhum. Os projetos citados em `docs/planejamento.md` (winutil, winscript, RepairKit, Optimizer,
Sparkle, optimizerDuck, Microsoft PC Manager) serviram só de referência de funções; o código
deles não foi lido nem copiado. Os fundos animados são formas próprias, feitas de retângulos e
arcos.

## Ponto em aberto

O Windows App SDK não é software livre: tem licença própria da Microsoft, que permite
distribuí-lo junto com o app. Isso não impede publicar o código do TuneBox como GPL-3.0, porque
todo o código do projeto é do próprio autor. **Não verificado:** se essa combinação continuaria
válida caso o TuneBox passasse a reaproveitar código GPL de outros projetos. Antes de copiar
código GPL de terceiros, conferir esse ponto.
