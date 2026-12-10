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

// Lê as tarefas agendadas e liga ou desliga as que o usuário pode alterar. Tudo como usuário
// comum: o TuneBox não pede administrador para mexer em tarefa.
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
