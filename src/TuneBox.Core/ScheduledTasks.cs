using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;

namespace TuneBox.Core;

// Uma tarefa agendada: um programa que o Windows abre sozinho numa hora marcada, ao ligar ou ao
// entrar na conta. Muitos programas criam uma para se atualizar.
//   Path:      o endereço da tarefa dentro do Agendador, como "\Pasta\Nome".
//   Command:   o programa que ela roda.
//   CanChange: a conta do usuário consegue ligar e desligar sem administrador.
public sealed record TaskInfo(string Path, string Name, string Command, bool Enabled, bool CanChange);

// O que o histórico guarda para desfazer: qual tarefa e como ela estava antes.
public sealed record TaskUndo(string Path, bool Enabled);

// Lê as tarefas agendadas dos programas instalados e liga ou desliga. São dois caminhos (2.1):
//   - a tarefa que a própria conta já pode mudar: direto, com o registro no Histórico da conta;
//   - a que só administrador muda (Brave, Google, NVIDIA...): pela ação de administrador do
//     catálogo, com o registro só no Histórico protegido.
// As do Windows (pasta "\Microsoft\") ficam sempre de fora.
public static class ScheduledTasks
{
    private const string WindowsFolder = @"\Microsoft\";

    // Aparecem as tarefas de fora da pasta "\Microsoft\" (a do próprio Windows) que rodam um
    // programa. As que não rodam programa nenhum são peças internas do Windows.
    public static bool IsVisible(string path, string command) =>
        !path.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase) && command.Length > 0;

    // Diz se alguma das identidades pode ALTERAR a tarefa, lendo a lista de permissões dela.
    // "sddl" é o texto em que o Windows escreve essa lista: uma fila de regras "permitir" ou
    // "negar", cada uma para uma conta ou grupo. Vale a primeira regra que fala de gravar para
    // alguma das identidades, e é por isso que um "negar" antes de um "permitir" ganha.
    public static bool CanWrite(string sddl, IEnumerable<SecurityIdentifier> identities)
    {
        const int WriteData = 0x2; // o "bit" de gravar, dentro do número de permissões da regra

        RawSecurityDescriptor descriptor;
        try { descriptor = new RawSecurityDescriptor(sddl); }
        catch (ArgumentException) { return false; } // texto que não é uma lista de permissões
        if (descriptor.DiscretionaryAcl is null) return false;

        HashSet<SecurityIdentifier> mine = [.. identities];
        foreach (GenericAce rule in descriptor.DiscretionaryAcl)
        {
            // CommonAce é a regra comum (permitir ou negar). InheritOnly = a regra não vale para
            // esta tarefa, só para o que estiver "dentro" dela.
            if (rule is not CommonAce ace || ace.AceFlags.HasFlag(AceFlags.InheritOnly)) continue;
            if (!mine.Contains(ace.SecurityIdentifier) || (ace.AccessMask & WriteData) == 0) continue;
            return ace.AceType == AceType.AccessAllowed;
        }
        return false; // ninguém me deu permissão de gravar
    }

    // A conta que está usando o PC e os grupos dela, como se o app rodasse SEM administrador.
    // Segurança (R2-3): no app administrador o grupo Administradores vem ligado; com ele, quase
    // toda tarefa de outro programa parecia "da sua conta" (e o Desfazer pelo Histórico mexeria nela).
    public static IReadOnlyList<SecurityIdentifier> MyIdentities()
    {
        using WindowsIdentity me = WindowsIdentity.GetCurrent();
        return UserIdentities(me.User!, me.Groups?.OfType<SecurityIdentifier>() ?? []);
    }

    public static IReadOnlyList<SecurityIdentifier> UserIdentities(SecurityIdentifier user, IEnumerable<SecurityIdentifier> groups)
    {
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        return [user, .. groups.Where(g => g != admins)];
    }

    // "Fotografa" a tarefa antes de mexer: é o que o histórico guarda para desfazer.
    public static string Snapshot(TaskInfo task) => JsonSerializer.Serialize(new TaskUndo(task.Path, task.Enabled));

    // Lê o registro guardado. O texto vem de um arquivo, então é conferido: tem de ser o caminho
    // de uma tarefa (começa com "\") e não pode ser uma tarefa do Windows.
    public static TaskUndo ParseUndo(string undoData)
    {
        TaskUndo? undo;
        try { undo = JsonSerializer.Deserialize<TaskUndo>(undoData); }
        catch (JsonException) { undo = null; }

        if (undo?.Path is not { Length: > 1 } path || path[0] != '\\'
            || path.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("O registro desta tarefa no histórico não pôde ser lido.");
        return undo;
    }

    // Revisão de segurança: o Histórico da conta qualquer programa edita, e o app é administrador.
    // O Desfazer só mexe numa tarefa que a própria conta já poderia ligar e desligar.
    public static bool MayUndo(TaskUndo undo, IEnumerable<TaskInfo> tasks) =>
        tasks.Any(t => t.CanChange && string.Equals(t.Path, undo.Path, StringComparison.OrdinalIgnoreCase));

    // ---------- Tarefas que só administrador muda (2.1) ----------

    public const string AdminActionId = "tarefas.alternar-admin";

    // Com qual ação mudar a tarefa (e, com isso, em qual Histórico ela fica).
    public static string ToggleActionId(TaskInfo task) => task.CanChange ? ActionCatalog.TaskToggle : AdminActionId;

    // Qual tarefa mudar e como deixá-la. A tela grava aqui e logo chama RunAdmin(AdminActionId); a
    // ação lê uma vez e esvazia. São só dados: RunElevated confere tudo de novo.
    public static TaskUndo? Pending { get; set; }

    // "read" e "set" são as chamadas de verdade; o teste passa falsas, para não mexer no PC.
    public static int RunElevated(Func<IReadOnlyList<TaskInfo>> read, Action<string, bool> set)
    {
        TaskUndo? wanted = Pending;
        Pending = null;
        // O endereço tem de ser IGUAL ao de uma tarefa lida agora. A leitura nunca devolve as do
        // Windows, então nem um endereço disfarçado ("\x\..\Microsoft\...") chega a elas.
        TaskInfo task = read().FirstOrDefault(t => string.Equals(t.Path, wanted?.Path, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Esta tarefa não existe mais ou é do próprio Windows. O TuneBox não mexeu em nada.");
        set(task.Path, wanted!.Enabled);
        return AdminCode.Done;
    }

    internal static CatalogAction CatalogAction() => new(AdminActionId, "Ligar ou desligar uma tarefa de outro programa",
        "Escolhe se o Windows continua abrindo sozinho um programa nas horas marcadas por ele.",
        "Muda só o interruptor da tarefa no Agendador de Tarefas do Windows. A tarefa não é apagada e o programa continua instalado. Pede administrador.",
        Risk.Caution, Evidence.Plausible, RequiresAdmin: true, Reversible: true,
        "Mude o interruptor de volta nesta tela ou use Desfazer no Histórico.",
        () => RunElevated(Read, SetEnabled));

    // Os fabricantes mais comuns: o pedaço que aparece no nome ou no programa da tarefa, como
    // escrever na frase e se a frase é no plural.
    private static readonly (string Mark, string Who, bool Many)[] Makers =
    [
        ("brave", "O Brave", false), ("google", "Os programas do Google (como o Chrome)", true),
        ("edge", "O Edge", false), ("nvidia", "Os programas da NVIDIA", true), ("onedrive", "O OneDrive", false),
        ("adobe", "Os programas da Adobe", true), ("mozilla", "O Firefox", false), ("firefox", "O Firefox", false),
        ("opera", "O Opera", false), ("dropbox", "O Dropbox", false),
    ];

    // O nome sem o código que alguns programas põem no fim ("..._{B2FE1952-...}", "...-S-1-5-21-...").
    // Só para a tela: quem identifica a tarefa é sempre o endereço completo (Path).
    public static string ShortName(string name) =>
        System.Text.RegularExpressions.Regex.Replace(name, @"(?<=.)(_?\{[0-9A-Fa-f-]{36}\}|-S-1-5-21[0-9-]+)$", "");

    // O que para de funcionar com a tarefa desligada. É um palpite pelo nome e pelo programa dela:
    // o Windows não diz para que uma tarefa serve.
    public static string WhatStops(TaskInfo task)
    {
        string text = task.Name + " " + task.Command;
        bool Has(params string[] marks) => marks.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));

        (_, string? who, bool many) = Makers.FirstOrDefault(m => Has(m.Mark));
        who ??= ShortName(task.Name);
        string stops = who + (many ? " deixam de " : " deixa de ");
        if (Has("crash", "telemetry", "tmrep")) return stops + "enviar relatórios ao fabricante.";
        if (Has("update")) return stops + (many ? "se atualizar sozinhos" : "se atualizar sozinho")
            + ". Sem atualização, falhas de segurança ficam abertas até você atualizar à mão.";
        return stops + (many ? "rodar sozinhos" : "rodar sozinho") + " nas horas marcadas. O que essa tarefa fazia para de acontecer.";
    }

    public static string RiskNote(bool enabling) => enabling
        ? "Seguro. A tarefa volta a rodar nas horas marcadas, como antes."
        : "Atenção. Muitas tarefas existem para um programa se atualizar sozinho: desligada, ele deixa de " +
          "receber versões novas e correções de segurança até você atualizar à mão. O programa continua instalado.";

    // ---------- Chamadas de verdade ----------

    // Abre o Agendador de Tarefas do Windows (um objeto COM chamado "Schedule.Service").
    // "dynamic" = o C# descobre os métodos do objeto só na hora de rodar (ver WindowsUpdates).
    private static dynamic Connect()
    {
        Type type = Type.GetTypeFromProgID("Schedule.Service")
            ?? throw new InvalidOperationException("O Agendador de Tarefas não está disponível neste PC.");
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        return service;
    }

    // Lê as tarefas que aparecem (ver IsVisible), em ordem alfabética. Não altera nada.
    // Pode lançar COMException se o serviço do Agendador estiver parado: quem chama trata.
    public static IReadOnlyList<TaskInfo> Read()
    {
        IReadOnlyList<SecurityIdentifier> me = MyIdentities();
        var tasks = new List<TaskInfo>();
        Walk(Connect().GetFolder(@"\"), me, tasks);
        return tasks.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Percorre uma pasta do Agendador e as pastas dentro dela (função recursiva).
    private static void Walk(dynamic folder, IReadOnlyList<SecurityIdentifier> me, List<TaskInfo> tasks)
    {
        const int IncludeHidden = 1, ExecAction = 0, PermissionsOnly = 4;

        foreach (dynamic task in folder.GetTasks(IncludeHidden))
        {
            try
            {
                string path = task.Path;
                string command = "";
                foreach (dynamic action in task.Definition.Actions)
                {
                    if ((int)action.Type != ExecAction) continue; // só as ações "rodar um programa"
                    command = (string?)action.Path ?? "";
                    break;
                }
                if (!IsVisible(path, command)) continue;

                tasks.Add(new TaskInfo(path, (string)task.Name, command, (bool)task.Enabled,
                    CanWrite((string)task.GetSecurityDescriptor(PermissionsOnly), me)));
            }
            // Uma tarefa estragada ou que não deixa ler fica de fora, sem derrubar a lista.
            catch (Exception e) when (e is COMException or UnauthorizedAccessException or IOException
                                          or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
            }
        }
        foreach (dynamic sub in folder.GetFolders(0))
            Walk(sub, me, tasks);
    }

    // Liga ou desliga uma tarefa. Altera o PC. Lança UnauthorizedAccessException ou COMException
    // se o Windows recusar, e FileNotFoundException se a tarefa não existir mais.
    public static void SetEnabled(string path, bool enabled)
    {
        dynamic task = Connect().GetFolder(@"\").GetTask(path);
        task.Enabled = enabled;
    }
}
