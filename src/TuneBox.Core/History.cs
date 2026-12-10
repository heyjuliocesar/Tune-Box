using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;

namespace TuneBox.Core;

// Um registro do histórico: o que o TuneBox fez, quando, e como desfazer.
//   UndoData: o valor anterior, guardado como texto. null = a ação não tem volta.
//   Undoes:   preenchido quando ESTE registro é o desfazer de outro (guarda o Id do original).
// Guid é um identificador único gerado ao acaso (como um número de série).
//   Failed:   preenchido quando ESTE registro diz que outro não aconteceu (a mudança falhou).
public sealed record HistoryEntry(Guid Id, DateTime WhenUtc, string ActionId, string Title, string Detail,
    string? UndoData = null, Guid? Undoes = null, Guid? Failed = null)
{
    // Atalho para criar um registro novo, com Id e hora preenchidos.
    public static HistoryEntry New(string actionId, string title, string detail,
        string? undoData = null, Guid? undoes = null) =>
        new(Guid.NewGuid(), DateTime.UtcNow, actionId, title, detail, undoData, undoes);
}

// O histórico é um arquivo de texto com um registro JSON por linha. Só recebe acréscimos:
// nada é reescrito, então uma queda de energia no meio estraga no máximo a última linha.
public static class History
{
    // Ações feitas pelo App, como usuário comum.
    public static string UserPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TuneBox", "history.jsonl");

    // Ações de administrador (até a 1.4, feitas pelo ajudante). Fica em C:\ProgramData\TuneBox.
    public static string MachinePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TuneBox", "history.jsonl");

    public static void Append(string path, HistoryEntry entry)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path, JsonSerializer.Serialize(entry) + "\n");
    }

    // O caminho de toda mudança reversível: grava o registro com o valor anterior ANTES, roda a
    // mudança e, se ela falhar (devolver false ou lançar erro), grava que não aconteceu. O
    // arquivo só recebe acréscimos, então a falha é uma linha nova que aponta para a primeira.
    public static async Task<bool> RecordThenRunAsync(string path, HistoryEntry before, Func<Task<bool>> change)
    {
        Append(path, before);
        bool ok = false;
        try { return ok = await change(); }
        finally
        {
            if (!ok)
                Append(path, HistoryEntry.New(before.ActionId, "Falhou: " + before.Title, "A mudança não aconteceu.") with { Failed = before.Id });
        }
    }

    // Lê um ou mais arquivos e devolve tudo junto, do mais novo para o mais antigo. O registro de
    // uma mudança que falhou aparece como "Não aconteceu" e sem o valor anterior (sem Desfazer);
    // a linha que avisa a falha não aparece sozinha.
    // Arquivo ausente ou linha estragada não derruba a leitura: é só pulado.
    public static IReadOnlyList<HistoryEntry> Read(params string[] paths)
    {
        var entries = new List<HistoryEntry>();
        foreach (string path in paths)
        {
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }

            foreach (string line in lines)
            {
                try
                {
                    if (JsonSerializer.Deserialize<HistoryEntry>(line) is { } entry)
                        entries.Add(entry);
                }
                catch (JsonException) { }
            }
        }
        var failed = entries.Where(e => e.Failed is not null).Select(e => e.Failed!.Value).ToHashSet();
        return entries.Where(e => e.Failed is null)
            .Select(e => failed.Contains(e.Id) ? e with { Title = "Não aconteceu: " + e.Title, UndoData = null } : e)
            .OrderByDescending(e => e.WhenUtc).ToList();
    }

    // Uma ação já foi desfeita se existe um registro apontando para ela em Undoes.
    public static bool IsUndone(IReadOnlyList<HistoryEntry> all, HistoryEntry entry) =>
        all.Any(e => e.Undoes == entry.Id);

    // Tranca a pasta do histórico das ações de administrador: administradores e o sistema mandam, os demais só leem.
    // Sem isso, qualquer programa poderia criar ou trocar o arquivo, porque o Windows deixa
    // usuários comuns criarem coisas dentro de C:\ProgramData.
    public static void ProtectFolder(string folder)
    {
        var dir = new DirectoryInfo(folder);
        dir.Create();
        // Se alguém plantou um atalho de pasta com esse nome, o app não escreve através dele.
        if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("A pasta do histórico é um atalho de pasta; o TuneBox não escreve nela.");

        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        // "Vale para esta pasta e para tudo o que for criado dentro dela."
        const InheritanceFlags inside = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false); // ignora as regras da pasta de cima
        security.AddAccessRule(new(admins, FileSystemRights.FullControl, inside, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new(system, FileSystemRights.FullControl, inside, PropagationFlags.None, AccessControlType.Allow));
        security.AddAccessRule(new(users, FileSystemRights.ReadAndExecute, inside, PropagationFlags.None, AccessControlType.Allow));
        // O dono de uma pasta sempre consegue mudar as permissões dela. Quando rodamos como
        // administrador, passamos a posse para o grupo Administradores. (Sem ser administrador o
        // Windows não deixa dar a posse a outro; é o caso dos testes.)
        if (Environment.IsPrivilegedProcess)
            security.SetOwner(admins);
        dir.SetAccessControl(security);
    }
}
