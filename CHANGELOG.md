# Mudanças

O que mudou em cada versão, do mais novo para o mais antigo. Ainda não há release para baixar:
as versões abaixo existem só no código.

## 2.0 (09 e 10/12/2026)

- Área nova **Aparência e uso**: barra à esquerda, menu de contexto clássico, segundos no relógio,
  "Finalizar tarefa" na barra, tela azul detalhada e outros ajustes, todos com Desfazer.
- Cinco interruptores novos na Privacidade (Recall e Otimização de Entrega entre eles).
- Área nova **Rede e reparos**: trocar o DNS, reparar a rede, redefinir o Windows Update, reparar o
  winget, editar o arquivo hosts e atalhos para telas do Windows.
- Limpeza: desligar e ligar a hibernação.
- Drivers: copiar os drivers de terceiros para uma pasta.
- Atualizações: instalar componentes de jogos (Visual C++, .NET 8, DirectX).
- Uma mudança que falha aparece no Histórico como "Não aconteceu", sem Desfazer.
- Nenhuma mensagem de erro mostra o texto cru do Windows: tudo em português.
- "Esconder os Widgets" saiu; no lugar, um botão abre as Configurações da barra de tarefas.
- Testes de verdade numa máquina virtual do Hyper-V, como administrador.
- Revisão de segurança ([docs/seguranca-2.0.md](docs/seguranca-2.0.md)): o winget só roda da pasta
  protegida do Windows; o Desfazer que roda como administrador só vale para o Histórico protegido;
  a limpeza e as gravações não seguem atalhos de pasta.
- Segunda revisão de segurança: o .NET do app ignora a variável `DOTNET_STARTUP_HOOKS`; antes de
  pedir administrador o app confere as variáveis da conta que mudam o .NET e, com uma delas, avisa
  e não vira administrador; o Histórico não aceita registro com Id copiado do Histórico
  protegido; a cópia dos drivers roda pela conta comum; as tarefas agendadas "da sua conta" não
  contam o grupo Administradores; subpastas plantadas em `C:\ProgramData\TuneBox` são postas de
  lado; a gravação na pasta da conta não deixa trocar a pasta no meio; a recusa do Desfazer de
  uma tarefa de outro programa não fecha mais o app.

## 1.10 (09/12/2026)

- Saíram as telas de FPS, benchmark, temperaturas e Desempenho (1.8 e 1.9). O foco volta para
  limpeza, processos, melhorias, drivers e reparo.

## 1.9 e 1.8 (09/12/2026)

- Medir FPS de um jogo (pelo PresentMon), temperaturas e benchmark. Retirados na 1.10.

## 1.7 (09/12/2026)

- Limpeza de miniaturas, relatórios de erro do Windows e cache do Windows Update.
- Antes de mudar o registro, uma cópia das chaves em arquivo `.reg`.
- Um triângulo no ícone marca as ferramentas que alteram o PC.

## 1.6 (09/12/2026)

- O mouse escolhe a área na tela inicial.
- Menos travadas, sem espaço vazio nas telas, aviso quando a conta de administrador é outra.

## 1.5 (08/12/2026)

- O app pede administrador ao abrir (o programa ajudante saiu).
- Perfis cobrem doze efeitos visuais do Windows.
- Progresso nas tarefas, busca nas listas, Processos se atualiza sozinho.
- "Marcar todos" nas atualizações, winget pela conta comum e drivers pelo Windows Update.
- Correções do QA da 1.4 (telas que fechavam o app ao abrir, entre outras).

## 1.4 (08/12/2026)

- Interruptores de privacidade da conta e remoção de apps pré-instalados (lista fechada).

## 1.3 (08/12/2026)

- Processos, Desinstalar, Tarefas agendadas e instalar atualizações do Windows.

## 1.2 (08/12/2026)

- Telas Drivers e Espaço, e o perfil Personalizado.

## 1.1 (08/12/2026)

- Visual novo: barra de título própria, logo, ícone, tela inicial por áreas, transições e os
  papéis de parede Palco de luz, Esferas e Aurora. Configurações com "Movimento reduzido".

## 1.0 (07/12/2026)

- Perfis de desempenho com Desfazer, Reparo (DISM, sfc, exame do disco) com ponto de restauração.
- Papéis de parede Retrô neon, Fase em pixel e Painel de jogo.

## 0.3 (07/12/2026)

- Atualizar aplicativos pelo winget e ver a lista do Windows Update.

## 0.2 (07/12/2026)

- Limpeza, Inicialização e Histórico com Desfazer.

## 0.1 (07/12/2026)

- Tela inicial em estilo de console, saúde dos discos, antivírus, firewall e espaço, só leitura.
  Papéis de parede Hiperespaço e Partículas.
