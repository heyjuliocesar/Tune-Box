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
powershell -ExecutionPolicy Bypass -File scripts\medir.ps1   # medir abertura, memória, CPU e GPU
```

O executável fica em `src\TuneBox.App\bin\Release\net10.0-windows10.0.19041.0\win-x64\TuneBox.App.exe`.

## Módulos

- `src/TuneBox.App`: a tela (WinUI 3). Roda como usuário comum.
- `src/TuneBox.Core`: biblioteca com o catálogo de ações e as leituras do sistema. Sem tela.
- `src/TuneBox.Helper`: executável iniciado como administrador sob demanda.
- `tests/TuneBox.Tests`: testes (xUnit).

## Regras que não podem ser quebradas

- O ajudante só aceita um identificador de ação do catálogo (`ActionCatalog`). Nunca passe a ele
  comandos, caminhos ou chaves de registro. `HelperTests` prova a recusa: mantenha esses testes.
- O App nunca pede administrador para si; só o ajudante é elevado, e só quando a ação exige.
- Teste primeiro: escreva o teste, veja falhar, depois escreva o código.
- Não instale nem baixe nada sem autorização do Júlio. Os pacotes vêm só do nuget.org (`nuget.config`).
- Não crie repositório no GitHub nem publique nada sem ele pedir.
