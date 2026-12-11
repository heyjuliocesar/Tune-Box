namespace TuneBox.Core;

// O tamanho do risco de uma ação, mostrado na confirmação.
public enum Risk { Safe, Caution, Advanced }

// O selo de evidência: o ganho foi medido, é só plausível, ou não tem ganho comprovado.
public enum Evidence { Measured, Plausible, NoProvenGain }

// A ficha de uma ação: tudo o que a tela mostra ANTES de alterar o PC e, para as ações de
// administrador, o que é executado. "record" é um tipo só de dados: o C# cria o
// construtor e as propriedades sozinho.
//   What:     para que serve.
//   Changes:  o que muda no PC.
//   Undo:     como desfazer (ou o aviso de que não tem volta).
//   Run:      função sem parâmetros que devolve um código de saída (Func<int>), parecido com um
//             ponteiro de função em C. Só as ações de administrador têm; as outras rodam nas telas.
public sealed record CatalogAction(string Id, string Name, string What, string Changes, Risk Risk, Evidence Evidence,
    bool RequiresAdmin, bool Reversible, string Undo, Func<int>? Run = null);

// O catálogo fixo: a lista fechada de tudo o que o TuneBox sabe alterar.
// Quem pede uma ação só informa o identificador; o que será executado está escrito aqui, no código.
public static class ActionCatalog
{
    // Ação de teste: só responde se o processo está rodando como administrador.
    public const string TestIsElevated = "teste.esta-elevado";
    public const string CleanRecycleBin = "limpeza.lixeira";
    public const string StartupToggle = "inicializacao.alternar";
    public const string UpgradeApps = "apps.atualizar";
    public const string ReinstallApp = "apps.reinstalar";
    public const string ApplyProfile = "perfil.aplicar";
    public const string EndProcess = "processos.encerrar";
    public const string UninstallApp = "apps.desinstalar";
    public const string TaskToggle = "tarefas.alternar";
    public const string PrivacyToggle = "privacidade.alternar";
    public const string RemovePreinstalled = "apps.remover-pre-instalado";
    public const string RestartExplorer = "explorador.reiniciar";

    private const string NoUndo = "Não tem como desfazer: os arquivos são apagados de vez.";

    // Dictionary = tabela de busca por chave. StringComparer.Ordinal compara byte a byte:
    // maiúsculas, espaços ou qualquer coisa a mais tornam o identificador diferente.
    private static readonly Dictionary<string, CatalogAction> Actions = new CatalogAction[]
    {
        new(TestIsElevated, "Verificar se está rodando como administrador",
            "Teste interno: confirma se o app está rodando como administrador.",
            "Nada. Só responde sim ou não.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: true, Reversible: true, "Não há o que desfazer.",
            () => Environment.IsPrivilegedProcess ? AdminCode.Yes : AdminCode.No),

        new(Cleanup.UserTemp, "Arquivos temporários",
            "Sobras que os programas deixam enquanto trabalham e esquecem de apagar.",
            "Apaga da sua pasta de temporários o que não é mexido há mais de 24 horas.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: false, Reversible: false, NoUndo),

        new(Cleanup.CrashDumps, "Despejos de erro",
            "Arquivos grandes que o Windows grava quando um programa trava. Só servem para o fabricante investigar o erro.",
            "Apaga os despejos de erro com mais de 24 horas.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: false, Reversible: false, NoUndo),

        new(Cleanup.ShaderCache, "Cache do DirectX",
            "Cópias prontas de efeitos gráficos que os jogos guardam para carregar mais rápido.",
            "Apaga o cache com mais de 24 horas. Os jogos recriam o que precisarem; o primeiro carregamento depois disso pode demorar um pouco mais.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: false, Reversible: false, NoUndo),

        new(CleanRecycleBin, "Lixeira",
            "Os arquivos que você mandou para a lixeira e que ainda ocupam espaço.",
            "Esvazia a lixeira de todas as unidades.",
            Risk.Caution, Evidence.Measured, RequiresAdmin: false, Reversible: false, NoUndo),

        new(Cleanup.WindowsTemp, "Temporários do Windows",
            "Sobras de instalações e atualizações que ficam na pasta de temporários do próprio Windows.",
            @"Apaga de C:\Windows\Temp o que não é mexido há mais de 24 horas.",
            Risk.Caution, Evidence.Measured, RequiresAdmin: true, Reversible: false, NoUndo,
            () => Cleanup.RunElevated(Cleanup.WindowsTemp)),

        new(Cleanup.Thumbnails, "Miniaturas",
            "As imagens pequenas que o Explorador de Arquivos guarda das suas fotos e vídeos.",
            @"Apaga os arquivos thumbcache_*.db de %LocalAppData%\Microsoft\Windows\Explorer. O Explorador refaz as miniaturas sozinho quando você abre as pastas de novo; a primeira abertura de uma pasta com muitas fotos fica mais lenta. O arquivo que o Explorador estiver usando é mantido.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: false, Reversible: false,
            "Não precisa desfazer: o Windows refaz as miniaturas sozinho."),

        new(Cleanup.ErrorReports, "Relatórios de erro do Windows",
            "Os relatórios que o Windows guarda quando um programa trava, depois de enviados ou na fila para envio.",
            @"Apaga de C:\ProgramData\Microsoft\Windows\WER as pastas ReportArchive e ReportQueue, no que não é mexido há mais de 24 horas. As outras pastas do WER ficam. Pede administrador.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: true, Reversible: false, NoUndo,
            () => Cleanup.RunElevated(Cleanup.ErrorReports)),

        new(Cleanup.UpdateCache, "Cache do Windows Update",
            "Os arquivos de atualização que o Windows já baixou. Atualização instalada não precisa mais deles.",
            @"Apaga de C:\Windows\SoftwareDistribution\Download o que não é mexido há mais de 24 horas. O serviço do Windows Update não é parado: o que ele estiver usando é mantido, e o que for preciso ele baixa de novo. Pede administrador.",
            Risk.Caution, Evidence.Measured, RequiresAdmin: true, Reversible: false,
            "Não tem desfazer, e não precisa: se o Windows Update precisar de algum arquivo apagado, ele baixa de novo.",
            () => Cleanup.RunElevated(Cleanup.UpdateCache)),

        new(StartupToggle, "Ligar ou desligar um programa na inicialização",
            "Escolhe se um programa abre sozinho quando o Windows liga.",
            "Muda só o interruptor que o Gerenciador de Tarefas também usa. O programa continua instalado e pode ser aberto normalmente.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: false, Reversible: true,
            "Mude o interruptor de volta nesta tela ou use Desfazer no Histórico."),

        new(UpgradeApps, "Atualizar aplicativos",
            "Instala a versão mais nova dos aplicativos que você escolher, usando o winget, o instalador de pacotes do próprio Windows.",
            "Baixa e instala a versão nova de cada aplicativo marcado. Ao continuar, você aceita a licença de cada um deles.",
            Risk.Caution, Evidence.NoProvenGain, RequiresAdmin: false, Reversible: false,
            "Não dá para voltar à versão anterior pelo TuneBox. Se precisar, reinstale a versão antiga pelo site do aplicativo."),

        new(ReinstallApp, "Reinstalar um aplicativo",
            "Para quando a versão nova usa outro tipo de instalador: desinstala a atual e instala a nova, pelo winget.",
            "Confere o instalador novo, desinstala o aplicativo e instala a versão nova. As configurações dele podem se perder. " +
            "Se a instalação falhar, o aplicativo fica removido. Ao continuar, você aceita a licença dele.",
            Risk.Caution, Evidence.NoProvenGain, RequiresAdmin: false, Reversible: false,
            "Não tem desfazer pelo TuneBox. Se algo der errado, baixe o aplicativo do site oficial dele."),

        new(ApplyProfile, "Aplicar um perfil",
            "Ajusta de uma vez as animações e os efeitos visuais do Windows, a transparência, o plano de energia e o Modo de Jogo.",
            "Só mexe nesses ajustes do Windows. Nenhum programa é instalado, removido ou desligado.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: false, Reversible: true,
            "Use Desfazer no Histórico: os ajustes voltam exatamente ao que eram."),

        new(EndProcess, "Encerrar um programa",
            "Fecha à força um programa que travou ou que está pesando no PC.",
            "Fecha na hora todos os processos do programa escolhido, sem dar a ele a chance de salvar. Nada é desinstalado: o programa pode ser aberto de novo.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: false, Reversible: false,
            "Não tem como desfazer: o que não estava salvo nesse programa se perde. Para voltar a usar, abra o programa de novo."),

        new(UninstallApp, "Desinstalar um aplicativo",
            "Remove do PC um aplicativo que você não usa mais, pelo winget, o instalador de pacotes do próprio Windows.",
            "Roda o desinstalador do próprio aplicativo. Arquivos e ajustes que o aplicativo criou podem ficar no PC.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: false, Reversible: false,
            "Não tem como desfazer pelo TuneBox. Para ter o aplicativo de volta, instale de novo; ajustes e dados dele podem não voltar."),

        new(TaskToggle, "Ligar ou desligar uma tarefa agendada",
            "Escolhe se o Windows continua abrindo sozinho um programa nas horas marcadas por ele.",
            "Muda só o interruptor da tarefa no Agendador de Tarefas do Windows. A tarefa não é apagada e o programa continua instalado.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: false, Reversible: true,
            "Mude o interruptor de volta nesta tela ou use Desfazer no Histórico."),

        new(PrivacyToggle, "Ligar ou desligar um ajuste de privacidade",
            "Escolhe o que o Windows pode fazer com os dados da sua conta: anúncios, sugestões e recursos de IA.",
            "Muda um ajuste da sua conta do Windows, o mesmo que as Configurações do Windows mudam. Nenhum programa é instalado ou removido. Alguns ajustes só aparecem depois de sair da conta e entrar de novo.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: false, Reversible: true,
            "Mude o interruptor de volta nesta tela ou use Desfazer no Histórico."),

        new(RemovePreinstalled, "Remover um aplicativo pré-instalado",
            "Tira da sua conta um aplicativo que veio com o Windows e que você não usa.",
            "Remove o aplicativo da sua conta do Windows, com os dados que ele guardou no PC. As outras contas do PC não mudam.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: false, Reversible: false,
            "Não tem desfazer pelo TuneBox. Para ter o aplicativo de volta, instale de novo pela Microsoft Store."),

        new(RestartExplorer, "Reiniciar o Explorador",
            "Fecha e abre de novo o Explorador do Windows, que desenha a barra de tarefas, o menu Iniciar e a área de trabalho. Alguns ajustes de aparência só valem depois disso.",
            "A barra de tarefas some por alguns segundos e as janelas do Explorador de Arquivos abertas são fechadas. Os outros programas continuam abertos.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: false, Reversible: false,
            "Não precisa desfazer. Se a barra não voltar em alguns segundos, aperte Ctrl+Shift+Esc, escolha \"Executar nova tarefa\" e digite explorer."),

        new(RestorePoint.ActionId, "Criar um ponto de restauração",
            "Pede ao Windows uma \"foto\" do sistema, para onde dá para voltar pela Restauração do Sistema.",
            "Cria um ponto de restauração chamado TuneBox. Ocupa um pouco de espaço no disco do sistema.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: true, Reversible: true,
            "Pontos de restauração podem ser apagados em Proteção do Sistema, no Windows.",
            RestorePoint.RunElevated),

        new(WindowsUpdates.ActionId, "Instalar as atualizações do Windows",
            "Baixa e instala as atualizações que o Windows Update tem pendentes, sem precisar abrir as Configurações.",
            "Instala as atualizações de programa obrigatórias. Ficam de fora os drivers, as opcionais e as prévias. Ao continuar, você aceita a licença de cada atualização. Usa a internet e pode levar de alguns minutos a mais de uma hora. O TuneBox não reinicia o PC: só avisa se o reinício for necessário. Pede permissão de administrador.",
            Risk.Caution, Evidence.NoProvenGain, RequiresAdmin: true, Reversible: false,
            "Não tem desfazer pelo TuneBox. Uma atualização pode ser removida em Configurações > Windows Update > Histórico de atualizações > Desinstalar atualizações. Antes de instalar, o TuneBox pede ao Windows um ponto de restauração; o resultado diz se ele foi criado.",
            WindowsUpdates.RunElevated),

        new(WindowsUpdates.DriversActionId, "Instalar drivers pelo Windows Update",
            "Baixa e instala os drivers novos que o Windows Update oferece para este PC, sem abrir site nenhum.",
            "Instala só os drivers que vêm do Windows Update, da Microsoft; nada de site ou repositório de terceiros. Ao continuar, você aceita a licença de cada driver. Usa a internet e pode levar vários minutos. A tela pode piscar durante a troca de um driver de vídeo. O TuneBox não reinicia o PC: só avisa se o reinício for necessário.",
            Risk.Caution, Evidence.NoProvenGain, RequiresAdmin: true, Reversible: false,
            "Não tem desfazer pelo TuneBox. Antes de instalar, o TuneBox pede ao Windows um ponto de restauração; o resultado diz se ele foi criado. Para voltar um driver, use o Gerenciador de Dispositivos (Propriedades > Driver > Reverter Driver) ou a Restauração do Sistema.",
            WindowsUpdates.RunDriversElevated),

        new(Repair.Dism, "Consertar a imagem do Windows (DISM)",
            "Confere e conserta a cópia interna de onde o Windows tira arquivos bons. É o primeiro passo quando o sistema está estranho.",
            "Roda o DISM do Windows com /RestoreHealth. Pode baixar arquivos do Windows Update. Leva de 5 a 30 minutos e não pode ser interrompido com segurança.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: true, Reversible: false,
            "Não tem desfazer: é um conserto. Antes de rodar, o TuneBox pede ao Windows um ponto de restauração; o resultado diz se ele foi criado.",
            () => Repair.RunElevated(Repair.Dism)),

        new(Repair.Sfc, "Conferir os arquivos do sistema (sfc)",
            "Compara os arquivos do Windows com os originais e troca os que estiverem estragados.",
            "Roda o sfc /scannow do Windows. Leva de 5 a 30 minutos e não pode ser interrompido com segurança.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: true, Reversible: false,
            "Não tem desfazer: é um conserto. Antes de rodar, o TuneBox pede ao Windows um ponto de restauração; o resultado diz se ele foi criado.",
            () => Repair.RunElevated(Repair.Sfc)),

        new(Repair.Chkdsk, "Examinar o disco do sistema",
            "Procura erros na organização dos arquivos do disco onde o Windows está.",
            "Pede ao Windows o exame do disco com o PC funcionando (o mesmo do chkdsk /scan). Erros pequenos o Windows conserta na hora; os outros ele só aponta. Leva alguns minutos.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: true, Reversible: false,
            "Não há o que desfazer: o exame só conserta erros da organização do disco, e não mexe nos seus arquivos.",
            () => Repair.RunElevated(Repair.Chkdsk)),
    }.Concat(Tweaks.CatalogActions()).Concat(Network.CatalogActions()).Concat(Hibernation.CatalogActions()).Append(DriverBackup.CatalogAction()).Append(GameComponents.CatalogAction()).Append(ScheduledTasks.CatalogAction()).ToDictionary(a => a.Id, StringComparer.Ordinal);

    public static IReadOnlyCollection<CatalogAction> All => Actions.Values;

    // Devolve true e preenche "action" se o identificador existe; senão devolve false.
    // "out" é um parâmetro de saída, como passar um ponteiro para a função preencher em C.
    public static bool TryGet(string id, out CatalogAction? action) => Actions.TryGetValue(id, out action);

    // A porta única das ações de administrador. Recebe SÓ o identificador: o que será executado
    // está escrito no catálogo, no código. Qualquer texto que não seja exatamente um identificador
    // de ação de administrador é recusado sem executar nada (AdminTests prova isso).
    //   elevated: o app está rodando como administrador? Sem isso a ação nem começa.
    public static AdminResult RunAdmin(string id, bool elevated)
    {
        if (!TryGet(id, out CatalogAction? action) || !action!.RequiresAdmin || action.Run is null)
            return new(AdminCode.Refused, "Pedido recusado: não é uma ação de administrador do catálogo.");
        // A ação de teste só responde "sim" ou "não": pode rodar sem administrador.
        if (!elevated && id != TestIsElevated)
            return new(AdminCode.NeedsAdmin,
                "O TuneBox foi aberto sem administrador. Feche e abra de novo, aceitando o pedido do Windows.");
        return Try(action.Run);
    }

    // Roda a ação e, se ela quebrar, devolve o motivo em vez de derrubar o app. Pegar qualquer
    // exceção aqui é de propósito: é a fronteira onde o erro vira uma frase para a tela.
    public static AdminResult Try(Func<int> run)
    {
        try { return new(run(), null); }
        // A explicação em português (Failure); o código do Windows vai junto quando houver.
        catch (Exception e) { return new(AdminCode.Failed, Failure.Explain(e)); }
    }

    public static string Label(Risk risk) => risk switch
    {
        Risk.Safe => "Seguro",
        Risk.Caution => "Atenção",
        _ => "Avançado",
    };

    public static string Label(Evidence evidence) => evidence switch
    {
        Evidence.Measured => "Medido",
        Evidence.Plausible => "Plausível",
        _ => "Sem ganho comprovado",
    };
}

// O resultado de uma ação de administrador, como número. (Eram os códigos de saída do ajudante,
// que saiu na 1.5; os valores ficaram os mesmos.)
public static class AdminCode
{
    public const int Yes = 10;     // a ação de teste rodou e respondeu "sim"
    public const int No = 11;      // a ação de teste rodou e respondeu "não"
    public const int Done = 20;    // a ação rodou até o fim; o resultado está no histórico
    public const int Failed = 21;  // a ação começou e não conseguiu terminar
    public const int NeedsAdmin = 30; // o app está sem administrador: a ação não começou
    public const int Refused = 64; // pedido recusado: não é uma ação de administrador do catálogo
}

// O que RunAdmin devolve: o código (ver AdminCode) e, quando deu errado, o motivo em palavras.
public sealed record AdminResult(int Code, string? Error);
