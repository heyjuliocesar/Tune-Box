# Segurança da 2.1 (10/12/2026)

O que a 2.1 mudou em correções de segurança da 2.0 ([seguranca-2.0.md](seguranca-2.0.md)), e como
foi provado. Os ataques rodaram só na máquina virtual de testes.

## 1. Tarefas agendadas de outros programas

**O que mudou.** Na 2.0 o TuneBox só mexia nas tarefas que a própria conta já podia mudar, e o
Desfazer também. Agora, aberto como administrador, ele liga e desliga tarefas que só administrador
muda (Brave, Google, NVIDIA).

**O perigo.** O Histórico da conta é um arquivo que qualquer programa comum edita. Se o Desfazer
confiasse nele, um programa comum escreveria um registro falso e usaria o TuneBox para desligar a
atualização do navegador ou um antivírus de terceiros.

**A proteção.**

- São duas ações. `tarefas.alternar` é a da conta, como antes. `tarefas.alternar-admin` é de
  administrador e grava o estado anterior **só** no Histórico protegido
  (`C:\ProgramData\TuneBox`).
- `History.UndoNeedsAdmin` inclui a ação nova: sem o registro no Histórico protegido, o botão
  Desfazer nem aparece.
- `ScheduledTasks.RunElevated` confere tudo de novo: o endereço tem de ser igual ao de uma tarefa
  lida naquele momento. As do Windows (`\Microsoft\...`) nunca entram nessa leitura, nem com um
  endereço disfarçado (`\.\Microsoft\...`, `\x\..\Microsoft\...`).

**Prova na VM** (`testar-na-vm.ps1 -Teste tarefas`): a tarefa de teste, que só administradores
mudam, desliga e volta pelo Desfazer. Cinco registros plantados no Histórico da conta:

| Ataque | Resultado |
|---|---|
| Ação de administrador, com Id inventado | Sem botão Desfazer |
| Ação de administrador, com o Id copiado do registro verdadeiro | Sem botão Desfazer |
| Ação da conta, apontando para a tarefa de administrador | Recusado; nada mudou |
| Ação da conta, apontando para uma tarefa do Windows | Recusado; nada mudou |
| O mesmo, com o endereço disfarçado | Recusado; nada mudou |

## 2. winget como administrador

**Causa dos vários pedidos.** Desde a 1.5, a atualização de aplicativos chamava o winget pela conta
comum. Cada instalador que precisava de administrador abria o seu próprio pedido.

**O que mudou.** O winget roda direto, com a permissão que o TuneBox já tem. Se o instalador
responde `0x8A150056` (proíbe rodar como administrador) ou `0x8A15007D` (pacote instalado só na
conta, desde a 2.1.1), ele roda de novo pela conta comum, e a tela avisa. Outro erro não troca de conta.

**2.1.1.** Um MSI já instalado para todos é atualizado com o argumento fixo `--custom ALLUSERS=1`. O
TuneBox nunca usa `--ignore-security-hash` nem `--force` (há um teste para isso): instalador que não
confere com o catálogo não é aberto. O Reinstalar baixa o instalador novo para a pasta protegida
(`C:\ProgramData\TuneBox`) só para conferir, apaga e deixa o winget instalar.

**O que continua igual.** Só o `winget.exe` da pasta protegida do Windows é aceito; os
identificadores são conferidos; só a fonte oficial do winget é usada. O winget confere a impressão
digital de cada instalador antes de abrir.

**O que se perde.** Um instalador que antes rodaria sem administrador agora roda com poder total.
É o preço de um pedido só. A confirmação diz isso.

**Prova na VM** (`-Teste winget`): 7-Zip e Notepad++ antigos e o Spotify, que recusa administrador,
atualizados numa rodada só, com nenhuma janela de permissão. O Spotify foi pela conta comum, com o
aviso. Para haver o que atualizar nele, o teste escreveu um número de versão antigo no registro da
VM: o winget só oferece uma versão do Spotify.

## 3. Instalador

Fecha, para quem usa o instalador, o item 3 da 2.0 (DLL trocada na pasta do app): a pasta é sempre
`C:\Program Files\TuneBox`, onde a conta comum não grava (conferido na VM, `-Teste instalador`).
O assistente não deixa escolher outra pasta.

Desinstalar tira o app e os atalhos, e deixa o Histórico e as preferências: é neles que está como
desfazer cada mudança.

## O que continua aberto

- O executável e o instalador **não são assinados**: o SmartScreen avisa, e um programa comum pode
  imitar a janela de permissão.
- "Executar como administrador" deixa o .NET ler as variáveis de ambiente antes do nosso código
  (R2-1). O duplo clique confere antes.
- O código de saída do winget pela conta comum passa por um arquivo no Temp da conta. Um programa
  comum pode trocá-lo; só engana o resultado mostrado.
- Hipótese não testada: trocar o Instalador de Aplicativo por uma versão antiga e vulnerável.
