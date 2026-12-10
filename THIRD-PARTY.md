# Componentes de terceiros

O TuneBox é GPL-3.0. Esta página lista o que ele usa e não foi escrito para o projeto.
As licenças abaixo foram lidas nos próprios pacotes, em 07/12/2026.

## Distribuídos junto com o app

| Componente | Versão | Licença | Para quê |
|---|---|---|---|
| .NET (runtime) | 10 | MIT | Roda o app; vai junto porque o app é "self-contained" |
| System.Management | 11.0.0 | MIT | Ler a saúde dos discos e criar o ponto de restauração (WMI) |
| Inno Setup | 6.7.3 | Inno Setup License (permite uso e distribuição do instalador gerado) | Só no `TuneBox-Setup.exe`: instalar e desinstalar |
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

## Referência de desenho (1.1)

A organização das telas e o movimento da 1.1 foram inspirados em **"PS5 Interactive UI"**, de
Jarrett Harris, na Comunidade do Figma
(https://www.figma.com/community/file/1059509432545988663/ps5-interactive-ui), licença CC BY 4.0.

Só as ideias foram aproveitadas: fileira de ícones no alto, o item em foco cresce, o fundo muda
com ele, a explicação aparece quando se para no item e as configurações são uma lista simples.
Nenhum ícone, imagem, fonte, som, capa ou marca veio de lá nem da Sony: tudo no TuneBox é
desenhado pelo projeto (código, formas próprias e a fonte de ícones do Windows). O logo (os
blocos da tela inicial com um play) foi desenhado pelo projeto (`scripts/gerar-icone.ps1`).

## Código de outros projetos

Nenhum código foi copiado. Até a 1.10, os projetos citados em `docs/planejamento.md` serviram
só de referência de funções, sem leitura do código.

Na 2.0, com autorização do Júlio, estes projetos foram baixados fora da pasta do TuneBox e
lidos só para conferir **valores**: chaves e valores do registro, endereços de DNS e os comandos
do Windows usados nos reparos. O código do TuneBox foi escrito pelo projeto a partir desses
valores, que são fatos do Windows e dos serviços de DNS:

| Projeto | Licença | O que foi conferido |
|---|---|---|
| winutil (Chris Titus Tech) | MIT | Ajustes de aparência e privacidade, endereços de DNS, redefinir o Windows Update |
| winscript | GPL-3.0 | Ajustes de privacidade e da barra de tarefas |
| Optimizer (hellzerg) | GPL-3.0 | Ajustes de privacidade, arquivo hosts |
| Sparkle | GPL-3.0 | Ajustes de aparência, hibernação |
| optimizerDuck | GPL-3.0 | Ajustes de aparência e uso |
| RepairKit | GPL-3.0 | Reparo da rede e do winget |

Nada foi tirado de Driver Booster nem do Microsoft PC Manager. Os fundos animados são formas próprias: retângulos e arcos nos
da 1.0, elipses com degradê nos da 1.1.

## Ponto em aberto

O Windows App SDK não é software livre: tem licença própria da Microsoft, que permite
distribuí-lo junto com o app. Isso não impede publicar o código do TuneBox como GPL-3.0, porque
todo o código do projeto é do próprio autor. **Não verificado:** se essa combinação continuaria
válida caso o TuneBox passasse a reaproveitar código GPL de outros projetos. Antes de copiar
código GPL de terceiros, conferir esse ponto.
