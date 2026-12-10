# Segurança

## Como avisar sobre uma falha

Não abra uma issue pública. Use o aviso privado do GitHub: na página do repositório, aba
**Security**, botão **Report a vulnerability**. Só o autor vê o aviso.

Diga o que acontece, a versão (ou o commit) e, se der, os passos para repetir. A resposta vem
pelo próprio aviso.

## O que o TuneBox faz como administrador

O app pede administrador ao abrir (o Windows mostra o pedido uma vez). Com ele, o TuneBox:

- muda chaves do registro do PC inteiro (Privacidade, Aparência e uso, perfis);
- troca o DNS das placas de rede e grava o arquivo `hosts`;
- roda ferramentas do próprio Windows: `netsh`, `ipconfig`, `DISM`, `sfc`, `pnputil`, `powercfg`;
- apaga temporários do Windows, relatórios de erro e o cache do Windows Update;
- instala atualizações do Windows e drivers do Windows Update, e aplicativos pelo `winget`;
- liga e desliga tarefas agendadas de outros programas (nunca as do Windows);
- liga e desliga a hibernação e cria pontos de restauração.

As regras que protegem isso:

- O que roda como administrador é só o **nome de uma ação de uma lista fixa**. Comandos, caminhos
  e chaves vindos de fora são recusados (testes em `tests/TuneBox.Tests/AdminTests.cs`).
- Toda alteração passa por uma confirmação (o que acontece, risco, como desfazer) e vai para o
  Histórico; o que tem volta grava o valor anterior antes de mudar.
- As ferramentas do Windows são chamadas pelo caminho completo; o `winget` só da pasta protegida
  `C:\Program Files\WindowsApps`.
- O Desfazer que roda como administrador só vale para o Histórico em `C:\ProgramData\TuneBox`,
  que só administradores alteram.
- Variáveis de ambiente que fazem o .NET carregar código de fora ou gravar arquivos
  (`DOTNET_*`, `COMPlus_*`, `CORECLR_*`, `COREHOST_*`, `COR_*`): com uma delas na conta, o app avisa e
  não pede administrador; aberto já como administrador com uma delas, avisa e fecha.
- O que o app copia para uma pasta escolhida por você (a cópia dos drivers) é copiado pela sua
  conta comum, não como administrador.
- O app não envia dados para fora do PC.

As duas revisões de segurança da 2.0, com o que foi corrigido e o que ficou aberto, estão em
[docs/seguranca-2.0.md](docs/seguranca-2.0.md).

As da 2.1 (tarefas de outros programas, winget e instalador) estão em
[docs/seguranca-2.1.md](docs/seguranca-2.1.md).

**Onde instalar:** o instalador põe o app em `C:\Program Files\TuneBox`, onde só administradores
gravam. Se você compilar e copiar à mão, use essa mesma pasta, e não uma que qualquer programa da
sua conta altera (Downloads, Área de Trabalho).

**Limites conhecidos:** o executável e o instalador não são assinados; com
"Executar como administrador", o .NET lê as variáveis de ambiente antes de o app conferi-las. Abra
com o duplo clique.
