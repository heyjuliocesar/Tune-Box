using System.Runtime.InteropServices;

namespace TuneBox.Core;

// Uma atualização do Windows que ainda não foi instalada.
//   WillInstall: o TuneBox instala esta (ver Installable). As outras ficam para o Windows Update.
public sealed record PendingUpdate(string Title, bool Downloaded, bool WillInstall);

// Um driver que o Windows Update oferece e ainda não está instalado.
//   WillInstall: o TuneBox instala este (não abre janela pedindo resposta).
public sealed record DriverUpdate(string Title, string Provider, string Kind, DateTime? Date, bool WillInstall);

// Conversa com o Windows Update pela interface oficial dele (um objeto COM chamado
// "Microsoft.Update.Session"). "dynamic" diz ao C#: descubra os métodos deste objeto só na hora
// de rodar. É o jeito mais curto de usar um objeto COM sem escrever a descrição de toda a interface.
//
// Procurar não precisa de administrador e não altera nada. Instalar precisa.
public static class WindowsUpdates
{
    public const string ActionId = "windows.atualizar";

    // O relatório da instalação fica ao lado do histórico das ações de administrador, como os do Reparo.
    public static string LogPath => Repair.LogPath(ActionId);

    // O TuneBox instala o que é atualização de programa (não driver), não é opcional e não abre
    // janela pedindo resposta (a instalação roda sem ninguém olhando). As prévias são opcionais e,
    // por garantia, também saem pelo título.
    public static bool Installable(string title, bool isDriver, bool optional, bool needsInput) =>
        !isDriver && !optional && !needsInput
        && !title.Contains("Preview", StringComparison.OrdinalIgnoreCase)
        && !title.Contains("Prévia", StringComparison.OrdinalIgnoreCase);

    // ---------- Drivers (1.5) ----------

    public const string DriversActionId = "drivers.atualizar";

    public static string DriversLogPath => Repair.LogPath(DriversActionId);

    // A frase da tela Drivers depois da busca: diz com todas as letras se há ou não driver novo.
    public static string DescribeDrivers(int found, int installable)
    {
        if (found == 0) return "O Windows Update não tem driver novo para este PC.";
        string text = found == 1
            ? "O Windows Update tem 1 driver novo para este PC."
            : $"O Windows Update tem {found} drivers novos para este PC.";
        return installable == found
            ? text
            : text + $" O TuneBox instala {installable}; os outros pedem resposta na tela e ficam para o Windows Update.";
    }

    public static string Describe(int installed, int failed, bool restart, bool restorePoint, bool drivers = false)
    {
        if (installed == 0 && failed == 0)
            return drivers ? "Não havia driver para o TuneBox instalar." : "Não havia atualização para o TuneBox instalar.";

        string text = drivers
            ? (installed == 1 ? "1 driver instalado" : $"{installed} drivers instalados")
            : (installed == 1 ? "1 atualização instalada" : $"{installed} atualizações instaladas");
        text += (failed, drivers) switch
        {
            (0, _) => ".",
            (1, false) => "; 1 não pôde ser instalada (veja o relatório).",
            (1, true) => "; 1 não pôde ser instalado (veja o relatório).",
            (_, false) => $"; {failed} não puderam ser instaladas (veja o relatório).",
            (_, true) => $"; {failed} não puderam ser instalados (veja o relatório).",
        };
        if (restart) text += " Reinicie o PC para terminar: o TuneBox não reinicia sozinho.";
        return text + (restorePoint ? " Ponto de restauração criado antes." : " Não foi possível criar o ponto de restauração.");
    }

    // Quais não instalaram e o que fazer. O motivo técnico fica no relatório.
    public static string DescribeFailures(IReadOnlyCollection<string> names) => names.Count == 0 ? ""
        : $" Não instalou: {string.Join("; ", names)}. Reinicie o PC e tente de novo; se repetir, use o Windows Update.";

    // ---------- Chamadas de verdade ----------

    private static dynamic NewObject(string progId)
    {
        Type type = Type.GetTypeFromProgID(progId)
            ?? throw new InvalidOperationException("O Windows Update não está disponível neste PC.");
        return Activator.CreateInstance(type)!;
    }

    // As atualizações ainda não instaladas e não escondidas pelo usuário.
    private static dynamic SearchPending(dynamic session) =>
        session.CreateUpdateSearcher().Search("IsInstalled=0 and IsHidden=0").Updates;

    // Os drivers que o Windows Update oferece e ainda não estão instalados (inclui os opcionais).
    private static dynamic SearchDriverUpdates(dynamic session) =>
        session.CreateUpdateSearcher().Search("IsInstalled=0 and Type='Driver'").Updates;

    // Driver que não abre janela pedindo resposta: a instalação roda sem ninguém olhando.
    private static bool WillInstallDriver(dynamic update) => !(bool)update.InstallationBehavior.CanRequestUserInput;

    // Pergunta ao Windows Update que drivers novos ele tem para este PC. Usa a internet, leva uns
    // 15 segundos e não altera nada. Pode lançar COMException: quem chama trata.
    public static IReadOnlyList<DriverUpdate> SearchDrivers()
    {
        var drivers = new List<DriverUpdate>();
        foreach (dynamic update in SearchDriverUpdates(NewObject("Microsoft.Update.Session")))
        {
            // Alguns drivers vêm sem fabricante, tipo ou data: aí fica o que houver.
            string provider = "", kind = "";
            DateTime? date = null;
            try
            {
                provider = (string?)update.DriverProvider ?? "";
                kind = (string?)update.DriverClass ?? "";
                date = (DateTime)update.DriverVerDate;
            }
            catch (Exception e) when (e is COMException or InvalidCastException
                                          or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
            drivers.Add(new DriverUpdate((string)update.Title, provider, kind, date, WillInstallDriver(update)));
        }
        return drivers;
    }

    private static bool WillInstall(dynamic update)
    {
        const int Driver = 2; // o tipo da atualização: 1 = programa, 2 = driver
        return Installable((string)update.Title, (int)update.Type == Driver, (bool)update.BrowseOnly,
            (bool)update.InstallationBehavior.CanRequestUserInput);
    }

    // Pergunta ao Windows Update o que está pendente. Usa a internet e pode levar de alguns
    // segundos a um minuto. Pode lançar COMException (sem internet, serviço parado): quem chama trata.
    public static IReadOnlyList<PendingUpdate> Search()
    {
        var updates = new List<PendingUpdate>();
        foreach (dynamic update in SearchPending(NewObject("Microsoft.Update.Session")))
            updates.Add(new PendingUpdate((string)update.Title, (bool)update.IsDownloaded, WillInstall(update)));
        return updates;
    }

    // O que roda, como administrador, para "windows.atualizar". Não recebe nada de fora: ele mesmo
    // refaz a busca e instala o que passar em Installable, uma atualização por vez, escrevendo
    // o andamento no relatório. Nunca reinicia o PC.
    // Não há como testar sem alterar o PC: é executado primeiro na máquina virtual.
    internal static int RunElevated() => Install(drivers: false);

    // O que roda, como administrador, para "drivers.atualizar": o mesmo caminho, só com os
    // drivers que o Windows Update oferece. Nada vem de fora nem de site de terceiros.
    internal static int RunDriversElevated() => Install(drivers: true);

    private static int Install(bool drivers)
    {
        const int Succeeded = 2, SucceededWithErrors = 3; // códigos de resultado do Windows Update
        string logPath = drivers ? DriversLogPath : LogPath;
        History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        File.WriteAllText(logPath, drivers ? "Procurando os drivers...\n" : "Procurando as atualizações...\n");
        void Log(string line) => File.AppendAllText(logPath, line + "\n");

        dynamic session = NewObject("Microsoft.Update.Session");
        session.ClientApplicationID = "TuneBox";
        var chosen = new List<dynamic>();
        foreach (dynamic update in drivers ? SearchDriverUpdates(session) : SearchPending(session))
            if (drivers ? WillInstallDriver(update) : WillInstall(update)) chosen.Add(update);

        int installed = 0;
        var failed = new List<string>(); // os nomes das que não instalaram
        bool restart = false, restorePoint = false;
        if (chosen.Count > 0)
        {
            Log("Pedindo um ponto de restauração ao Windows...");
            restorePoint = RestorePoint.TryCreate(drivers ? "TuneBox: antes dos drivers" : "TuneBox: antes das atualizações do Windows");
        }

        for (int i = 0; i < chosen.Count; i++)
        {
            dynamic update = chosen[i];
            string title = update.Title;
            string step = $"({i + 1} de {chosen.Count}) {title}";
            try
            {
                // O Windows Update trabalha com listas: uma lista com esta atualização só.
                dynamic one = NewObject("Microsoft.Update.UpdateColl");
                one.Add(update);
                if (!(bool)update.EulaAccepted) update.AcceptEula(); // a confirmação avisou disso

                if (!(bool)update.IsDownloaded)
                {
                    Log("Baixando " + step);
                    dynamic downloader = session.CreateUpdateDownloader();
                    downloader.Updates = one;
                    downloader.Download();
                }

                Log("Instalando " + step);
                dynamic installer = session.CreateUpdateInstaller();
                installer.Updates = one;
                dynamic result = installer.Install();

                int code = (int)result.ResultCode;
                restart |= (bool)result.RebootRequired;
                if (code is Succeeded or SucceededWithErrors) installed++; else failed.Add(title);
                Log($"Resultado {code} (2 = instalada): {title}");
            }
            catch (Exception e) when (e is COMException or InvalidOperationException
                                          or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                failed.Add(title);
                Log($"Falhou ({e.Message.Trim()}): {title}");
            }
        }

        string summary = Describe(installed, failed.Count, restart, restorePoint, drivers) + DescribeFailures(failed);
        Log(summary);
        History.Append(History.MachinePath, HistoryEntry.New(drivers ? DriversActionId : ActionId,
            drivers ? "Drivers pelo Windows Update" : "Atualizações do Windows", summary));
        return AdminCode.Done;
    }
}
