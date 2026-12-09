using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace TuneBox.Core;

// De onde vem uma entrada de inicialização. "User" vale só para a conta atual;
// "Machine" vale para todos os usuários do PC e exige administrador para mudar.
public enum StartupSource { UserRun, UserFolder, MachineRun, MachineRun32, MachineFolder }

// Um programa que abre junto com o Windows.
//   Name: o nome do valor no registro, ou o nome do arquivo de atalho na pasta Inicializar.
//   Command: o que é executado (linha de comando ou caminho do atalho).
public sealed record StartupEntry(string Name, string Command, StartupSource Source, bool Enabled)
{
    // O TuneBox só altera o que é do próprio usuário (não precisa de administrador).
    public bool CanChange => Source is StartupSource.UserRun or StartupSource.UserFolder;
}

// Os lugares onde o Windows guarda a inicialização. No app são as chaves e pastas de verdade
// (Real()); nos testes, uma chave de rascunho e pastas temporárias.
public sealed record StartupPlaces(RegistryKey User, RegistryKey? Machine, string UserFolder, string? CommonFolder)
{
    public static StartupPlaces Real() => new(
        Registry.CurrentUser,
        // Registry64: enxerga o registro como um programa de 64 bits, sem o desvio para WOW6432Node.
        RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64),
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
}

// Lê e altera os programas da inicialização do mesmo jeito que o Gerenciador de Tarefas:
// a entrada em si (chave Run ou atalho na pasta) nunca é apagada; o que muda é um "interruptor"
// guardado à parte, na chave StartupApproved.
public static class StartupApps
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Run32 = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    // O interruptor é um valor de 12 bytes: 4 de estado e 8 com a data em que foi desligado.
    // Estado par (2, 6) = ligado; ímpar (3, 7) = desligado. Sem valor nenhum = ligado.
    // (Conferido lendo o registro de um Windows 11; a Microsoft não documenta esse formato.)
    public static bool IsEnabled(byte[]? blob) => blob is null || blob.Length == 0 || blob[0] % 2 == 0;

    public static byte[] Blob(bool enabled, DateTime nowUtc)
    {
        var blob = new byte[12]; // já nasce todo zerado
        blob[0] = enabled ? (byte)2 : (byte)3;
        if (!enabled)
            // FILETIME é como o Windows guarda datas: um inteiro de 64 bits, byte menos significativo primeiro.
            BinaryPrimitives.WriteInt64LittleEndian(blob.AsSpan(4), nowUtc.ToFileTimeUtc());
        return blob;
    }

    // A frase que acompanha o risco na confirmação. Ligar e desligar têm efeitos opostos, então
    // cada um tem a sua. Nenhuma promete ganho: o TuneBox não mede o tempo de entrada (regra 5).
    public static string RiskNote(bool enabling) => enabling
        ? "Mais um programa abrindo junto pode deixar a entrada no Windows mais lenta; o TuneBox ainda não mede essa diferença."
        : "Menos programas abrindo junto costuma deixar a entrada no Windows mais leve, mas o TuneBox ainda não mede esse ganho.";

    // Todas as entradas, primeiro as do usuário, em ordem alfabética dentro de cada lugar.
    public static IReadOnlyList<StartupEntry> Read(StartupPlaces places)
    {
        var entries = new List<StartupEntry>();
        entries.AddRange(FromRegistry(places.User, Run, "Run", StartupSource.UserRun));
        entries.AddRange(FromFolder(places.User, places.UserFolder, StartupSource.UserFolder));
        if (places.Machine is not null)
        {
            entries.AddRange(FromRegistry(places.Machine, Run, "Run", StartupSource.MachineRun));
            entries.AddRange(FromRegistry(places.Machine, Run32, "Run32", StartupSource.MachineRun32));
            entries.AddRange(FromFolder(places.Machine, places.CommonFolder, StartupSource.MachineFolder));
        }
        return entries;
    }

    private static IEnumerable<StartupEntry> FromRegistry(RegistryKey root, string runKey, string approvedSub, StartupSource source)
    {
        // "using" fecha a chave ao sair, como um fclose automático. OpenSubKey devolve null se não existe.
        using RegistryKey? run = root.OpenSubKey(runKey);
        if (run is null) return [];
        using RegistryKey? approved = root.OpenSubKey(Approved + approvedSub);

        return run.GetValueNames()
            .Where(name => name.Length > 0) // o valor "(Padrão)" sem nome não é um programa
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Select(name => new StartupEntry(name, run.GetValue(name)?.ToString() ?? "", source,
                IsEnabled(approved?.GetValue(name) as byte[])))
            .ToList(); // ToList lê tudo agora, antes de o "using" fechar as chaves
    }

    private static IEnumerable<StartupEntry> FromFolder(RegistryKey root, string? folder, StartupSource source)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return [];
        using RegistryKey? approved = root.OpenSubKey(Approved + "StartupFolder");

        return Directory.EnumerateFiles(folder)
            .Where(path => !Path.GetFileName(path).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(path => new StartupEntry(Path.GetFileName(path), path, source,
                IsEnabled(approved?.GetValue(Path.GetFileName(path)) as byte[])))
            .ToList();
    }

    // ---------- Alterar e desfazer ----------

    // O que vai para o histórico: onde está o interruptor e quanto ele valia (null = não existia).
    private sealed record UndoData(
        [property: JsonConverter(typeof(JsonStringEnumConverter))] StartupSource Source,
        string Name, byte[]? Previous);

    // As chaves que o interruptor toca: é o que a cópia do registro (RegistryBackup) guarda.
    public static IReadOnlyList<string> Keys { get; } = [Approved + "Run", Approved + "StartupFolder"];

    // A subchave de StartupApproved de cada lugar que o TuneBox pode alterar.
    private static string ApprovedKey(StartupSource source) => source switch
    {
        StartupSource.UserRun => Approved + "Run",
        StartupSource.UserFolder => Approved + "StartupFolder",
        _ => throw new InvalidOperationException(
            "Esta entrada vale para todos os usuários; o TuneBox só altera as do usuário atual."),
    };

    // Fotografa o interruptor ANTES de mudar. O texto devolvido vai para o histórico e é o que
    // o Restore usa para desfazer.
    public static string Snapshot(StartupPlaces places, StartupEntry entry)
    {
        using RegistryKey? key = places.User.OpenSubKey(ApprovedKey(entry.Source));
        return JsonSerializer.Serialize(new UndoData(entry.Source, entry.Name, key?.GetValue(entry.Name) as byte[]));
    }

    public static void SetEnabled(StartupPlaces places, StartupEntry entry, bool enabled, DateTime nowUtc)
    {
        // CreateSubKey abre a chave para escrita e a cria se ainda não existir.
        using RegistryKey key = places.User.CreateSubKey(ApprovedKey(entry.Source));
        key.SetValue(entry.Name, Blob(enabled, nowUtc), RegistryValueKind.Binary);
    }

    // Desfaz: devolve o interruptor ao valor fotografado. Os dados vêm de um arquivo que qualquer
    // programa do usuário pode editar, por isso são conferidos antes: só os dois lugares do
    // usuário, nome não vazio e valor de exatamente 12 bytes (ou nenhum).
    public static void Restore(StartupPlaces places, string undoData)
    {
        UndoData? data;
        try { data = JsonSerializer.Deserialize<UndoData>(undoData); }
        catch (JsonException e) { throw new InvalidDataException("Dados de desfazer ilegíveis.", e); }

        if (data is null || string.IsNullOrEmpty(data.Name)
            || data.Source is not (StartupSource.UserRun or StartupSource.UserFolder)
            || data.Previous is { Length: not 12 })
            throw new InvalidDataException("Dados de desfazer inválidos.");

        using RegistryKey key = places.User.CreateSubKey(ApprovedKey(data.Source));
        if (data.Previous is null)
            key.DeleteValue(data.Name, throwOnMissingValue: false);
        else
            key.SetValue(data.Name, data.Previous, RegistryValueKind.Binary);
    }
}
