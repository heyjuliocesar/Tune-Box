using System.Runtime.InteropServices;

namespace TuneBox.Core;

// Uma atualização do Windows que ainda não foi instalada.
//   WillInstall: o TuneBox instala esta (ver Installable). As outras ficam para o Windows Update.
public sealed record PendingUpdate(string Title, bool Downloaded, bool WillInstall);

// Conversa com o Windows Update pela interface oficial dele (um objeto COM chamado
// "Microsoft.Update.Session"). "dynamic" diz ao C#: descubra os métodos deste objeto só na hora
// de rodar. É o jeito mais curto de usar um objeto COM sem escrever a descrição de toda a interface.
//
// Procurar não precisa de administrador e não altera nada. Instalar precisa: é o ajudante que faz.
public static class WindowsUpdates
{
    public const string ActionId = "windows.atualizar";

    // O relatório da instalação fica ao lado do histórico do ajudante, como os do Reparo.
    public static string LogPath => Repair.LogPath(ActionId);

    // O TuneBox instala o que é atualização de programa (não driver), não é opcional e não abre
    // janela pedindo resposta (o ajudante roda sem ninguém olhando). As prévias são opcionais e,
    // por garantia, também saem pelo título.
    public static bool Installable(string title, bool isDriver, bool optional, bool needsInput) =>
        !isDriver && !optional && !needsInput
        && !title.Contains("Preview", StringComparison.OrdinalIgnoreCase)
        && !title.Contains("Prévia", StringComparison.OrdinalIgnoreCase);

    public static string Describe(int installed, int failed, bool restart, bool restorePoint)
    {
        if (installed == 0 && failed == 0) return "Não havia atualização para o TuneBox instalar.";

        string text = installed == 1 ? "1 atualização instalada" : $"{installed} atualizações instaladas";
        text += failed switch
        {
            0 => ".",
            1 => "; 1 não pôde ser instalada (veja o relatório).",
            _ => $"; {failed} não puderam ser instaladas (veja o relatório).",
        };
        if (restart) text += " Reinicie o PC para terminar: o TuneBox não reinicia sozinho.";
        return text + (restorePoint ? " Ponto de restauração criado antes." : " Não foi possível criar o ponto de restauração.");
    }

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

    // O que o ajudante executa para "windows.atualizar". Não recebe nada de fora: ele mesmo
    // refaz a busca e instala o que passar em Installable, uma atualização por vez, escrevendo
    // o andamento no relatório. Nunca reinicia o PC.
    // Não há como testar sem alterar o PC: é executado primeiro na máquina virtual.
    internal static int RunElevated()
    {
        const int Succeeded = 2, SucceededWithErrors = 3; // códigos de resultado do Windows Update
        try
        {
            History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.WriteAllText(LogPath, "Procurando as atualizações...\n");
            void Log(string line) => File.AppendAllText(LogPath, line + "\n");

            dynamic session = NewObject("Microsoft.Update.Session");
            session.ClientApplicationID = "TuneBox";
            var chosen = new List<dynamic>();
            foreach (dynamic update in SearchPending(session))
                if (WillInstall(update)) chosen.Add(update);

            int installed = 0, failed = 0;
            bool restart = false, restorePoint = false;
            if (chosen.Count > 0)
            {
                Log("Pedindo um ponto de restauração ao Windows...");
                restorePoint = RestorePoint.TryCreate("TuneBox: antes das atualizações do Windows");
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
                    if (code is Succeeded or SucceededWithErrors) installed++; else failed++;
                    Log($"Resultado {code} (2 = instalada): {title}");
                }
                catch (Exception e) when (e is COMException or InvalidOperationException
                                              or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                    failed++;
                    Log($"Falhou ({e.Message.Trim()}): {title}");
                }
            }

            string summary = Describe(installed, failed, restart, restorePoint);
            Log(summary);
            History.Append(History.MachinePath, HistoryEntry.New(ActionId, "Atualizações do Windows", summary));
            return HelperExit.Done;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
                                      or COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            return HelperExit.Failed;
        }
    }
}
