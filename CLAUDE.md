# TuneBox

App de manutenção para Windows 11 (C#, .NET 10, WinUI 3, GPL-3.0). O plano completo e as regras
obrigatórias estão em `docs/planejamento.md`: leia antes de qualquer trabalho. As medições do
protótipo estão em `docs/prototipo.md`.

Responda em português do Brasil, em linguagem simples, e explique cada parte do código escrito
(o autor conhece C e está aprendendo C#).

## Comandos

Rode na raiz do projeto.

```powershell
dotnet build -c Release                      # compilar tudo
dotnet test                                  # rodar os testes
dotnet run --project src/TuneBox.App -c Release   # compilar e abrir o app
dotnet run --project src/TuneBox.App -c Release -- --sem-admin   # abrir sem pedir administrador (ações de administrador desligadas)
powershell -ExecutionPolicy Bypass -File scripts\medir.ps1   # medir abertura, memória, CPU e GPU
powershell -ExecutionPolicy Bypass -File scripts\medir-quadros.ps1   # medir quadros por segundo e travadas
powershell -ExecutionPolicy Bypass -File scripts\conferir-telas.ps1 -Pasta C:\fotos    # percorrer as telas pelo teclado e fotografar
powershell -ExecutionPolicy Bypass -File scripts\conferir-visual.ps1 -Pasta C:\fotos   # percorrer as telas SEM tomar o foco (dá para rodar com o Júlio usando o PC) e fotografar
powershell -ExecutionPolicy Bypass -File scripts\conferir-fundos.ps1 -Pasta C:\fotos   # trocar o fundo e o movimento pelas Configurações, fotografar e conferir se a imagem se mexe
powershell -ExecutionPolicy Bypass -File scripts\conferir-confirmacao.ps1 -Pasta C:\fotos   # abrir uma confirmação, cancelar e provar que nada mudou (-Tela inicializacao, perfis, personalizado, reparo, processos, desinstalar, tarefas, privacidade, pre-instalados, aparencia, dns, reparos-rede, hosts, hibernacao, drivers ou componentes)
powershell -ExecutionPolicy Bypass -File scripts\conferir-atualizacoes.ps1 -Pasta C:\fotos  # clicar em "Procurar" na tela Atualizações e cancelar a confirmação de instalar (usa a internet; não instala nada)
powershell -ExecutionPolicy Bypass -File scripts\conferir-abrir-telas.ps1 -Pasta C:\fotos   # abrir cada uma das 19 telas e dizer se o app continuou vivo (-Exe para testar uma cópia)
powershell -ExecutionPolicy Bypass -File scripts\conferir-setas.ps1    # setas com o ponteiro parado sobre a fileira e o mouse escolhendo uma área (mexe no ponteiro e devolve; -Exe para uma cópia)
powershell -ExecutionPolicy Bypass -File scripts\testar-na-vm.ps1 -Teste dns   # testar DE VERDADE, como administrador, na máquina virtual TuneBox-Teste do Hyper-V (volta ao snapshot "limpo" antes; ver docs/maquina-virtual.md)
powershell -ExecutionPolicy Bypass -File scripts\gerar-instalador.ps1  # montar dist\TuneBox-Setup.exe (Inno Setup portátil em C:\Users\julio\TuneBox-VM\inno; não publica)
powershell -ExecutionPolicy Bypass -File scripts\gerar-icone.ps1       # redesenhar o logo e gravar src\TuneBox.App\Assets\TuneBox.ico
```

O executável fica em `src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe`.

## Módulos

- `src/TuneBox.App`: a tela (WinUI 3). Pede administrador ao abrir (desde a 1.5); `--sem-admin` abre sem.
- `src/TuneBox.Core`: biblioteca com o catálogo de ações e as leituras do sistema. Sem tela.
- `tests/TuneBox.Tests`: testes (xUnit).

## Regras que não podem ser quebradas

- As ações de administrador passam por `ActionCatalog.RunAdmin`, que só aceita um identificador
  de ação do catálogo. Nunca passe a ele comandos, caminhos ou chaves de registro. `AdminTests`
  prova a recusa: mantenha esses testes.
- O App pede administrador ao abrir (decisão do Júlio em 08/12/2026; o ajudante saiu na 1.5). Os
  scripts `conferir-*.ps1` abrem o app com `--sem-admin`: um script comum não aciona uma janela
  de administrador.
- Teste primeiro: escreva o teste, veja falhar, depois escreva o código.
- Ação que altera o sistema (apagar arquivos, mudar o registro) nunca é executada no PC do Júlio
  sem avisar antes (regra dele desde a 1.5; antes era "nunca antes da máquina virtual"). Os testes usam pastas temporárias e a chave `HKCU\Software\TuneBox.Tests`.
  Os scripts `conferir-*.ps1` só leem ou cancelam.
- Toda alteração passa por `Ui.ConfirmAsync` (o que vai acontecer, risco, como desfazer) e grava
  no histórico; o que é reversível grava o valor anterior **antes** de aplicar.
- Não instale nem baixe nada sem autorização do Júlio. Os pacotes vêm só do nuget.org (`nuget.config`).
- Não crie repositório no GitHub nem publique nada sem ele pedir.
