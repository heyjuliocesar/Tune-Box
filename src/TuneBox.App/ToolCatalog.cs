using Microsoft.UI.Xaml.Controls;
using TuneBox.App.Tools;
using TuneBox.Core;

namespace TuneBox.App;

// A ficha de uma ferramenta do launcher. Glyph é o código do ícone na fonte de ícones do
// Windows 11 (Segoe Fluent Icons), escrito como "\uXXXX". CreateView é uma função que cria a
// tela da ferramenta só na hora de abrir. Alters diz se a ferramenta pode alterar o PC.
//   Wide:  a tela tem duas colunas de cartões.
//   Hint:  a frase da linha na lista da área, para as ferramentas sem situação para ler (2.1).
//   Short: o nome na lista e na tela, quando é mais curto que o da home.
internal sealed record ToolInfo(string Id, string Title, string Glyph, string What, string Risk,
    Func<UserControl> CreateView, bool Alters = false, bool Wide = false, string? Hint = null, string? Short = null)
{
    public string Name => Short ?? Title;
}

// As ferramentas, na ordem em que aparecem na fileira.
internal static class ToolCatalog
{
    private const string ReadOnly = "Só leitura: não altera nada no PC.";

    public static readonly IReadOnlyList<ToolInfo> All =
    [
        new("processos", "Processos", "",
            "Mostra os programas abertos e quanto cada um usa de memória e de processador.",
            "Encerrar um programa fecha sem salvar. Só acontece depois da sua confirmação.",
            () => new ProcessesView(), Alters: true, Hint: "Os programas abertos e quanto cada um usa"),
        new("disco", "Disco", "",
            "Mostra cada disco do PC e o que o Windows diz sobre a saúde dele.",
            ReadOnly, () => new DiskView()),
        new("espaco", "Espaço", "",
            "Mostra quais pastas ocupam mais espaço, da maior para a menor.",
            ReadOnly, () => new SpaceView()),
        new("seguranca", "Segurança", "",
            "Mostra se o antivírus e o firewall do Windows estão ligados.",
            ReadOnly, () => new SecurityView()),
        new("limpeza", "Limpeza", "",
            "Apaga arquivos temporários, sobras de erros e a lixeira para liberar espaço.",
            "Apaga arquivos de vez. Mostra antes o que vai apagar e pede sua confirmação.",
            () => new CleanupView(), Alters: true),
        new("inicializacao", "Inicialização", "",
            "Escolhe quais programas abrem sozinhos quando o Windows liga.",
            "Muda o que abre com o Windows. Dá para desfazer pelo Histórico.",
            () => new StartupView(), Alters: true),
        new("desinstalar", "Desinstalar", "",
            "Lista os aplicativos instalados e remove os que você não usa mais.",
            "Desinstalar não tem volta pelo TuneBox. Um aplicativo por vez, depois da sua confirmação.",
            () => new UninstallView(), Alters: true, Hint: "Remove programas que você não usa mais"),
        new("tarefas", "Tarefas agendadas", "\uE823",
            "Mostra os programas que o Windows abre sozinho em horas marcadas e liga ou desliga as tarefas deles.",
            "Muda o interruptor de uma tarefa. Dá para desfazer pelo Histórico.",
            () => new TasksView(), Alters: true, Hint: "Programas que abrem em hora marcada"),
        new("pre-instalados", "Apps pré-instalados", "",
            "Remove da sua conta aplicativos que vieram com o Windows e que você não usa.",
            "Remover não tem volta pelo TuneBox: só reinstalando pela Microsoft Store.",
            () => new PreinstalledView(), Alters: true, Hint: "Remove aplicativos que já vieram no PC", Short: "Apps do Windows"),
        new("atualizacoes", "Atualizações", "",
            "Procura versões novas dos seus aplicativos e do Windows, e instala as que você escolher.",
            "Só instala depois da sua confirmação. Usa a internet só quando você clica em Procurar.",
            () => new UpdatesView(), Alters: true, Hint: "Versões novas dos aplicativos e do Windows"),
        new("drivers", "Drivers", "",
            "Procura drivers novos no Windows Update e instala, com ponto de restauração antes.",
            "Só instala depois da sua confirmação. Usa a internet só quando você clica em Procurar.",
            () => new DriversView(), Alters: true, Hint: "Versões novas para as peças do PC"),
        new("perfis", "Perfis", "",
            "Troca de uma vez as animações, a transparência e o plano de energia: mais FPS ou mais visual.",
            "Muda ajustes do Windows. Mostra antes o que muda e dá para desfazer pelo Histórico.",
            () => new ProfilesView(), Alters: true, Wide: true),
        new("privacidade", "Privacidade", "",
            "Liga e desliga o que o Windows pode fazer com os dados da sua conta: anúncios, sugestões e recursos de IA.",
            "Muda ajustes da sua conta do Windows. Dá para desfazer pelo Histórico.",
            () => new PrivacyView(), Alters: true, Wide: true),
        new("aparencia", "Aparência e uso", "",
            "Barra de tarefas à esquerda, menu do botão direito completo, segundos no relógio, mouse sem aceleração e outros ajustes do jeito de usar.",
            "Muda ajustes do Windows. Só aparência e costume; dá para desfazer pelo Histórico.",
            () => new AppearanceView(), Alters: true, Wide: true),
        new("dns", "DNS", "",
            "Mostra e troca o DNS, o serviço que diz ao PC onde fica cada site: Cloudflare, Google, Quad9, AdGuard ou o automático.",
            "Muda o DNS das placas de rede. Guarda o anterior e dá para desfazer pelo Histórico. Pede administrador.",
            () => new DnsView(), Alters: true),
        new("reparos-rede", "Reparos", "",
            "Conserta a rede, o Windows Update e o winget quando eles param de funcionar.",
            "Volta configurações do Windows ao padrão; reparar a rede pede reinício. Não tem desfazer. Pede administrador.",
            () => new NetRepairView(), Alters: true, Hint: "Para quando a internet ou o Windows Update param"),
        new("hosts", "Arquivo hosts", "",
            "Mostra e edita o arquivo hosts, a lista de endereços que o Windows consulta antes do DNS.",
            "Uma linha errada pode bloquear um site. Guarda uma cópia antes e dá para desfazer pelo Histórico. Pede administrador.",
            () => new HostsView(), Alters: true, Hint: "Bloqueia ou redireciona sites"),
        new("atalhos", "Atalhos do Windows", "",
            "Abre as telas do Windows mais usadas: aplicativos, segurança, Windows Update, som, rede, impressoras e outras.",
            ReadOnly, () => new ShortcutsView(), Hint: "Abre telas do Windows com um clique", Wide: true),
        new("reparo", "Reparo", "",
            "Roda as ferramentas de conserto do próprio Windows (DISM, sfc e o exame do disco) e guarda o relatório.",
            "Pode demorar bastante. Só roda depois da sua confirmação.",
            () => new RepairView(), Alters: true, Hint: "Para quando o Windows está com erros"),
    ];

    // A ficha de uma ferramenta pelo identificador (as áreas, no Core, guardam só os identificadores).
    public static ToolInfo Get(string id) => All.First(t => t.Id == id);

    // O Histórico não fica na fileira: tem um botão próprio, sempre visível no canto da janela.
    public static readonly ToolInfo History = new("historico", "Histórico", "",
        "Lista tudo o que o TuneBox alterou neste PC.",
        "Só desfaz o que o próprio TuneBox mudou.",
        () => new HistoryView(), Alters: true);

    // As Configurações também: são o outro botão do canto.
    public static readonly ToolInfo Settings = new("configuracoes", "Configurações", "",
        "Escolhe o papel de parede e o movimento do TuneBox.",
        "Só muda o próprio TuneBox, nada no Windows.",
        () => new SettingsView());
}

// As preferências do usuário (papel de parede e movimento), lidas do arquivo uma vez ao abrir.
// Quem muda é a tela Configurações; a janela principal se inscreve em Changed para aplicar na hora.
internal static class Prefs
{
    public static AppSettings Current { get; private set; } = SettingsStore.Load(SettingsStore.DefaultPath);

    public static event Action? Changed;

    public static void Set(AppSettings settings)
    {
        if (settings == Current) return;
        Current = settings;
        try
        {
            SettingsStore.Save(SettingsStore.DefaultPath, settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Não conseguiu gravar: a mudança vale agora, só não será lembrada na próxima abertura.
            Diag.Log("configuração: não gravou (" + ex.Message + ")");
        }
        Changed?.Invoke();
    }
}

// Os lugares de verdade onde o Windows guarda os programas da inicialização.
// Criado uma vez só e reaproveitado pelas telas.
internal static class Places
{
    public static readonly StartupPlaces Startup = StartupPlaces.Real();
}

// As tarefas demoradas que continuam rodando quando o usuário sai da tela (ver Job, no Core).
// "static readonly" = criadas uma vez e vivas enquanto o app estiver aberto. É por morarem aqui,
// e não dentro da tela, que voltar à tela não deixa começar a mesma tarefa de novo.
internal static class Jobs
{
    public static readonly Job Repair = new();     // DISM, sfc ou chkdsk: um por vez
    public static readonly Job AppUpgrade = new(); // a rodada de atualização de aplicativos
    public static readonly Job AppUninstall = new(); // a desinstalação de um aplicativo
    public static readonly Job WindowsUpdate = new(); // o instalador do Windows Update: atualizações ou drivers, um por vez

    public static readonly Job[] All = [Repair, AppUpgrade, AppUninstall, WindowsUpdate];

    public const string BusyText = "Outra tarefa do TuneBox está rodando. Espere ela terminar e tente de novo.";

    // Enquanto uma ação de administrador roda: a etapa é a última linha que ela escreveu no
    // relatório (o arquivo de Repair.LogPath). Um arquivo mais antigo que o começo é de uma
    // rodada anterior e não vale.
    public static void ReportFromLog(Job job)
    {
        if (!job.Running || job.Key is null) return;
        string last = "";
        try
        {
            string path = TuneBox.Core.Repair.LogPath(job.Key);
            if (File.Exists(path) && File.GetLastWriteTimeUtc(path) >= job.StartedUtc)
            {
                // FileShare.ReadWrite: a ação continua escrevendo no arquivo enquanto lemos.
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(file);
                last = TuneBox.Core.Repair.LastLine(reader.ReadToEnd());
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        if (last.Length == 0) return; // ainda não começou a escrever

        job.Report(last + " Não feche o TuneBox.", TuneBox.Core.Repair.LastPercent(last));
    }

    // Construtor estático: roda uma vez, antes do primeiro uso da classe. Liga as fichas que não
    // podem rodar juntas: reparo com Windows Update (os dois mexem nos arquivos do sistema) e
    // desinstalar com atualizar aplicativos (os dois usam o winget).
    static Jobs()
    {
        Repair.Rival = WindowsUpdate;
        WindowsUpdate.Rival = Repair;
        AppUpgrade.Rival = AppUninstall;
        AppUninstall.Rival = AppUpgrade;
    }
}

// O "pulso" do app: um evento que dispara uma vez por segundo enquanto a janela está visível.
// Quem precisa se atualizar (Processos, Drivers, o painel de tarefas) se inscreve aqui, em vez de cada
// um ter o próprio timer. Um "event" em C# é uma lista de funções a chamar quando algo acontece.
internal static class Pulse
{
    public static event Action? Tick;

    public static void Raise() => Tick?.Invoke();
}

// A linha de "situação" de cada ferramenta (texto e ícone), num lugar só. Quem mostra é a home
// e a lista de cada área; as duas se inscrevem em Changed para se redesenhar quando algo muda.
internal static class ToolStatus
{
    private static readonly Dictionary<string, (string Text, string Glyph)> Lines = new();

    public static event Action? Changed;

    // Construtor estático: roda uma vez, sozinho, antes do primeiro uso da classe.
    static ToolStatus()
    {
        foreach (ToolInfo tool in ToolCatalog.All) Lines[tool.Id] = ("Lendo...", Ui.Info);
        // Atualizações usa a internet, então nada é consultado antes de o usuário pedir.
        Lines["atualizacoes"] = ("Abra para procurar atualizações", Ui.Info);
        // Reparo não tem o que ler: só roda quando o usuário pede.
        Lines["reparo"] = ("Use quando o Windows estiver com erros", Ui.Info);
        // Ler os drivers leva alguns segundos: só quando o usuário abre a tela.
        Lines["drivers"] = ("Abra para ver os drivers instalados", Ui.Info);

        Lines["tarefas"] = ("Abra para ver as tarefas agendadas", Ui.Info);
        Lines["pre-instalados"] = ("Abra para ver os aplicativos que vieram com o Windows", Ui.Info);
        // A lista de aplicativos vem do winget, que demora: só com a tela aberta.
        Lines["desinstalar"] = ("Abra para ver os aplicativos instalados", Ui.Info);
        // Processos mudam o tempo todo: a lista só é lida com a tela aberta.
        Lines["processos"] = ("Abra para ver os programas abertos", Ui.Info);
        Lines["reparos-rede"] = ("Use quando a rede, o Windows Update ou o winget pararem", Ui.Info);
        Lines["hosts"] = ("Abra para ver o arquivo hosts", Ui.Info);
        Lines["atalhos"] = ("Telas do Windows a um clique", Ui.Info);
    }

    public static (string Text, string Glyph) Of(string toolId) => Lines[toolId];

    private static Microsoft.Win32.RegistryKey Root(Tweak t) =>
        t.Hive == Hive.User ? Microsoft.Win32.Registry.CurrentUser : Microsoft.Win32.Registry.LocalMachine;

    private static void Set(string toolId, (string Text, string Glyph) line)
    {
        if (Lines[toolId] == line) return; // nada mudou: ninguém precisa se redesenhar
        Lines[toolId] = line;
        Changed?.Invoke();
    }

    // Relê o que é lento (discos, segurança, inicialização, perfis e limpeza) fora da thread da
    // interface. leftTool é a ferramenta de onde o usuário acabou de voltar (null ao abrir o app).
    // "async void" porque ninguém espera o resultado; as telas se atualizam quando a leitura chega.
    public static async void Refresh(string? leftTool = null)
    {
        Set("disco", await Task.Run(() =>
        {
            try
            {
                IReadOnlyList<PhysicalDisk> disks = DiskHealth.Read();
                bool attention = disks.Any(d => d.Health is HealthState.Warning or HealthState.AtRisk);
                return (Summaries.Disks(disks), attention ? Ui.Warn : Ui.Ok);
            }
            catch (Exception e) when (e is System.Management.ManagementException or UnauthorizedAccessException)
            {
                return ("Não foi possível ler os discos", Ui.Unknown);
            }
        }));

        // O espaço livre do disco do Windows: leitura rápida, o Windows já sabe o número.
        Set("espaco", await Task.Run(() =>
        {
            try
            {
                return (Summaries.Space(Drives.ReadFixed(),
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows)), Ui.Info);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return ("Abra para ver o que ocupa espaço", Ui.Info);
            }
        }));

        Set("seguranca", await Task.Run(() =>
        {
            SecurityReport report = SecurityStatus.Read();
            return (Summaries.Security(report), Summaries.SecurityNeedsAttention(report) ? Ui.Warn : Ui.Ok);
        }));

        Set("inicializacao", await Task.Run(() =>
        {
            try { return (Summaries.Startup(StartupApps.Read(Places.Startup)), Ui.Info); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return ("Não foi possível ler a inicialização", Ui.Unknown);
            }
        }));

        // Leitura rápida (algumas chamadas ao Windows), mas fora da thread da interface mesmo assim.
        Set("perfis", await Task.Run(() =>
            (Summaries.Profile(Tuning.Read(Microsoft.Win32.Registry.CurrentUser), Tuning.PowerPlans(),
                Prefs.Current.CustomProfile), Ui.Info)));

        // Leituras rápidas do registro (da conta e, nos ajustes novos da 2.0, do PC).
        Set("privacidade", await Task.Run(() =>
        {
            try
            {
                int on = Privacy.Settings.Count(s => Privacy.IsOn(Microsoft.Win32.Registry.CurrentUser, s))
                    // 2.0: nos ajustes novos, "ligado" é o recurso do Windows, ou seja, o ajuste NÃO aplicado.
                    + Tweaks.PrivacyExtra.Count(t => !Tweaks.IsApplied(Root(t), t));
                return (Summaries.Privacy(Privacy.Settings.Count + Tweaks.PrivacyExtra.Count, on), Ui.Info);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return ("Não foi possível ler os ajustes de privacidade", Ui.Unknown);
            }
        }));

        Set("dns", await Task.Run(() => (Summaries.Dns(Network.ReadAdapters()), Ui.Info)));

        Set("aparencia", await Task.Run(() =>
        {
            try { return (Summaries.Appearance(Tweaks.Appearance.Count(t => Tweaks.IsApplied(Root(t), t))), Ui.Info); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return ("Não foi possível ler os ajustes", Ui.Unknown);
            }
        }));

        // Medir a limpeza percorre milhares de arquivos: só ao abrir o app e ao voltar da Limpeza.
        if (leftTool is null or "limpeza")
        {
            Set("limpeza", await Task.Run(() =>
            {
                long bytes = (RecycleBin.Query()?.Bytes ?? 0) + Cleanup.Targets
                    // As pastas do sistema só abrem como administrador.
                    .Where(t => App.IsAdmin || ActionCatalog.TryGet(t.ActionId, out CatalogAction? a) && !a!.RequiresAdmin)
                    .Sum(t => Cleanup.Measure(t, DateTime.UtcNow).Bytes);
                return (Summaries.Cleanup(bytes), Ui.Info);
            }));
        }
    }
}
