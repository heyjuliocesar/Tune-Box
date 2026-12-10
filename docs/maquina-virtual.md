# Máquina virtual de testes

Decisão do Júlio em 09/12/2026: o que altera o sistema e pede administrador é testado de verdade
numa máquina virtual, não no PC dele. A máquina é descartável: cada teste volta a um snapshot "limpo".

Em 10/12/2026 a máquina passou do VirtualBox para o **Hyper-V**. O Hyper-V já estava ligado no PC
(junto com a integridade de memória do Windows); por cima dele o VirtualBox não tem a aceleração
do processador e rodava lento demais (2h30 instalando, tela parando, relógio 1 hora atrasado). No
Hyper-V a instalação leva poucos minutos. Nada foi ativado no Windows do PC: só a conta `julio`
entrou no grupo "Administradores do Hyper-V", para os scripts rodarem sem pedir administrador.

## O que existe

| O quê | Onde |
|---|---|
| Máquina | Hyper-V, nome `TuneBox-Teste`, arquivos em `C:\Users\julio\TuneBox-VM\hyperv` |
| Windows | Windows 11 Pro 26300, sem ativar (chave genérica pública de instalação), pt-BR. ISO oficial da Microsoft, SHA-256 conferido |
| Hardware virtual | Geração 2 (UEFI), TPM, Secure Boot, 4 núcleos, 8 GB, disco de 60 GB, rede "Default Switch" |
| Conta | `tbteste`, administrador local de teste, computador `TBTESTE`; entra sozinha (login automático) |
| Senha e ISOs | `C:\Users\julio\TuneBox-VM\` (fora do projeto e do git). `respostas.iso` tem a senha dentro |
| App publicado | `C:\Users\julio\TuneBox-VM\app` (com o .NET e o Windows App SDK embutidos) |
| Resultados | `C:\Users\julio\TuneBox-VM\resultados\<teste>` |

Permissão: a conta precisa estar no grupo "Administradores do Hyper-V" (feito uma vez, como
administrador, seguido de sair e entrar na conta). O nome curto `julio` é o do computador
também; use o completo:

```powershell
net localgroup "Administradores do Hyper-V" JULIO\julio /add      # para desfazer: /delete
```

## Como funciona

- `criar-vm.ps1` grava um CD de respostas (`autounattend.xml`, `pos-instalacao.ps1`, `fila.ps1`)
  com o gravador de imagens do próprio Windows, cria a máquina e liga. O instalador do Windows lê
  as respostas sozinho; no primeiro login a pós-instalação liga o login automático e cria a
  tarefa agendada `TuneBoxFila`.
- A `TuneBoxFila` roda `C:\TuneBox\fila.ps1` (`scripts\vm\fila.ps1`) a cada login, como
  administrador, **na área de trabalho**. Uma sessão do PowerShell Direct (que passa pelo Hyper-V,
  sem rede) não tem tela, então o `testar-na-vm.ps1` só copia arquivos para `C:\TuneBox` e põe um
  script em `C:\TuneBox\fila`; a fila roda e grava o log e o código de saída em `C:\TuneBox\saida`.
- Os testes de verdade estão em `scripts\vm\teste.ps1`: abrem o TuneBox, acionam os botões pela
  automação de interface do Windows, **confirmam** e conferem o registro e os arquivos antes e
  depois. Cada conferência vira uma linha `PASSOU|...` ou `FALHOU|...` em `resultado.txt`. O
  script se recusa a rodar fora da máquina (nome do computador `TBTESTE`).
- Fotos da tela e teclado virtual vêm de fora, pelo Hyper-V (`scripts\vm\hyperv.ps1`: `Foto` e
  `Tecla`). Recusar o pedido de administrador não dá para fazer por script dentro da máquina (a
  janela fica numa tela protegida): o `-Teste recusar-admin` aperta Esc pelo teclado virtual.

## Comandos

```powershell
# 1. Uma vez: criar a máquina e instalar o Windows (alguns minutos, sem janela)
powershell -ExecutionPolicy Bypass -File scripts\criar-vm.ps1 -Iso C:\Users\julio\TuneBox-VM\Windows11_Client_x64_pt-br_26300_9457.iso
# 2. Uma vez, depois da instalação: tirar o snapshot "limpo" (espera a instalação acabar)
powershell -ExecutionPolicy Bypass -File scripts\testar-na-vm.ps1 -Preparar
# 3. A cada mudança no app: publicar
dotnet publish src\TuneBox.App -c Release -r win-x64 --self-contained -o C:\Users\julio\TuneBox-VM\app
# 4. Rodar um teste (volta ao "limpo" antes, a menos que se passe -SemRestaurar)
powershell -ExecutionPolicy Bypass -File scripts\testar-na-vm.ps1 -Teste dns
```

Testes: `abrir`, `ajustes-maquina`, `dns`, `reparos`, `hosts`, `hibernacao`, `drivers`,
`componentes`, `aparencia-conta`, `limpeza`, `inicializacao`, `perfis`, `reparo`, `recusar-admin`.

## Ver a tela e voltar ao snapshot à mão

Abra o "Gerenciador do Hyper-V" e dê dois cliques em `TuneBox-Teste`. Ou, no PowerShell:

```powershell
. .\scripts\vm\hyperv.ps1; Foto C:\fotos\tela.png
Stop-VM TuneBox-Teste -TurnOff -Force; Restore-VMSnapshot -VMName TuneBox-Teste -Name limpo -Confirm:$false
```

## Apagar tudo

```powershell
Stop-VM TuneBox-Teste -TurnOff -Force; Remove-VM TuneBox-Teste -Force
```
Depois apague `C:\Users\julio\TuneBox-VM` e, se quiser, tire a conta do grupo (comando acima com `/delete`).
