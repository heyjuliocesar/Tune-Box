# QA 2.0 pela conversa de planejamento (10/12/2026)

Commit `f582b04` (igual ao do GitHub). Cópia aberta sem administrador; nada no PC foi alterado.
A prova com administrador está em `docs/qa-2.0-vm.md`.

## Passou
- Compila sem avisos; 582 testes passam.
- As 19 telas abrem.
- Confirmações abertas e canceladas, com Windows e Histórico idênticos depois: aparencia, dns,
  reparos-rede, hosts, hibernacao, drivers, componentes, privacidade.
- Telas novas olhadas por foto (Aparência e uso, DNS, Reparos, Arquivo hosts, Atalhos): textos em
  português, sem promessa de desempenho.

## Observação menor
- `PublishTests.PublicarLevaOArquivoDeTelasDoApp` falha quando os testes são compilados fora da
  pasta do projeto (`--artifacts-path`), porque procura o projeto subindo a partir do binário.
  No `dotnet test` normal passa. Não é defeito do app.

## Falta antes de publicar
- Revisão de segurança com o app como administrador (inclui a limpeza do Temp do Windows).
- Imagens novas do README.
- O Júlio usar por uma semana; conferir a transparência no olho; instalar um driver quando houver.
- Release (`.zip` com SHA-256), só com o sim do Júlio.
