using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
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
        // Conferido: se a pasta for um atalho para outro lugar, recusa (o app roda como administrador).
        SafePath.WriteText(path, JsonSerializer.Serialize(entry) + "\n", new UTF8Encoding(false), append: true);
    }

    // Revisão de segurança: o Desfazer destas ações roda como administrador com os dados do
    // registro (o texto do hosts, o DNS, o valor de um ajuste do PC inteiro). O Histórico da conta
    // (%LocalAppData%) qualquer programa comum edita; por isso elas gravam e desfazem só pelo
    // Histórico protegido (C:\ProgramData\TuneBox, onde só administradores gravam).
    public static bool UndoNeedsAdmin(HistoryEntry e) =>
        e.ActionId is Hosts.SaveActionId or Hibernation.DisableId or Hibernation.EnableId or ScheduledTasks.AdminActionId
        || e.ActionId.StartsWith("rede.dns-", StringComparison.Ordinal)
        || e.ActionId == Tweaks.ToggleActionId && e.UndoData is { } data && IsMachineTweak(data);

    private static bool IsMachineTweak(string undoData)
    {
        try { return Tweaks.FromUndo(undoData).Hive == Hive.Machine; }
        catch (InvalidDataException) { return true; } // ilegível: trata como o caso mais restrito
    }

    // Pode oferecer Desfazer? As ações de administrador só se o registro veio do Histórico protegido.
    public static bool TrustedForUndo(HistoryEntry e, IReadOnlySet<Guid> machineIds) =>
        !UndoNeedsAdmin(e) || machineIds.Contains(e.Id);

    // Põe de lado (renomeia para "nome.nao-confiavel-<hora>") os arquivos da pasta cujo dono não
    // está em "trusted". Serve para um arquivo plantado pela conta comum antes de a pasta ser
    // trancada: trancar a pasta não muda a permissão dele. Renomear é permitido ao administrador
    // pela permissão da pasta, mesmo que o arquivo negue.
    // Segurança (R2-5): vale também para subpastas (uma "logs" da conta comum, onde o app grava os
    // relatórios) e para todo atalho de pasta, de qualquer dono.
    public static void SetAsideForeignFiles(string folder, IEnumerable<SecurityIdentifier> trusted)
    {
        var ok = trusted.ToHashSet();
        foreach (FileSystemInfo item in new DirectoryInfo(folder).EnumerateFileSystemInfos().ToList())
        {
            if (item.Name.Contains(".nao-confiavel-", StringComparison.Ordinal)) continue;
            bool link = item.Attributes.HasFlag(FileAttributes.ReparsePoint);
            IdentityReference? owner = null;
            try
            {
                if (!link)
                    owner = item is DirectoryInfo d ? d.GetAccessControl().GetOwner(typeof(SecurityIdentifier))
                        : ((FileInfo)item).GetAccessControl().GetOwner(typeof(SecurityIdentifier));
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException) { }
            if (owner is SecurityIdentifier sid && ok.Contains(sid)) continue;
            string aside = $"{item.FullName}.nao-confiavel-{DateTime.Now:yyyyMMddHHmmss}";
            if (item is DirectoryInfo dir) dir.MoveTo(aside); else File.Move(item.FullName, aside);
        }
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
    // Segurança (R2-2 e R2-7): os arquivos vêm do menos para o mais confiável (o da conta, depois o
    // protegido). Um Id que aparece em mais de um arquivo vale só no último (o atacante não copia o
    // Id de um registro protegido para dar a ele o texto que quiser), e uma marca ("desfez", "não
    // aconteceu") só vale para registro do mesmo arquivo.
    public static IReadOnlyList<HistoryEntry> Read(params string[] paths)
    {
        var files = new List<List<HistoryEntry>>();
        foreach (string path in paths)
        {
            var list = new List<HistoryEntry>();
            files.Add(list);
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }

            foreach (string line in lines)
            {
                try
                {
                    if (JsonSerializer.Deserialize<HistoryEntry>(line) is { } entry)
                        list.Add(entry);
                }
                catch (JsonException) { }
            }
        }
        // De que arquivo é cada Id (o último ganha).
        var owner = new Dictionary<Guid, int>();
        for (int i = 0; i < files.Count; i++)
            foreach (HistoryEntry e in files[i]) owner[e.Id] = i;
        bool SameFile(Guid? target, int file) => target is not { } id || !owner.TryGetValue(id, out int f) || f == file;
        var entries = files.SelectMany((list, i) => list.Where(e => owner[e.Id] == i && SameFile(e.Undoes, i) && SameFile(e.Failed, i)))
            .ToList();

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
        // Arquivo plantado antes (dono que não é administrador nem o sistema): posto de lado.
        if (Environment.IsPrivilegedProcess)
            SetAsideForeignFiles(folder, [admins, system]);
    }
}
