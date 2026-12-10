using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.Win32;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Histórico": o que o TuneBox já alterou, com o botão Desfazer onde há volta.
public sealed partial class HistoryView : UserControl
{
    // Os registros do Histórico protegido (C:\ProgramData\TuneBox), lidos a cada Load.
    private IReadOnlySet<Guid> _machineIds = new HashSet<Guid>();

    // Onde gravar o "Desfez": junto do original (o protegido, para as ações de administrador).
    private string UndoPath(HistoryEntry entry) => _machineIds.Contains(entry.Id) ? History.MachinePath : History.UserPath;

    public HistoryView()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        // Junta o histórico do usuário com o das ações de administrador.
        // Antes de confiar no Histórico protegido, tranca a pasta (e põe de lado arquivo plantado).
        if (App.IsAdmin)
            try { History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        IReadOnlyList<HistoryEntry> all = History.Read(History.UserPath, History.MachinePath);
        _machineIds = History.Read(History.MachinePath).Select(e => e.Id).ToHashSet();

        List.Children.Clear();
        if (all.Count == 0)
        {
            State.Text = "O TuneBox ainda não alterou nada neste PC.";
            return;
        }
        foreach (HistoryEntry entry in all)
            List.Children.Add(CreateRow(entry, all));
    }

    private FrameworkElement CreateRow(HistoryEntry entry, IReadOnlyList<HistoryEntry> all)
    {
        // ToLocalTime converte do horário universal (como é gravado) para o horário do PC.
        string when = entry.WhenUtc.ToLocalTime().ToString("dd/MM/yyyy 'às' HH:mm");
        bool undone = History.IsUndone(all, entry);
        // Só tem Desfazer o que guardou o valor anterior, ainda não foi desfeito e é de um tipo
        // que esta versão sabe desfazer (liga/desliga da inicialização ou de uma tarefa, e perfil aplicado).
        bool canUndo = entry.UndoData is not null && !undone
            && entry.ActionId is ActionCatalog.StartupToggle or ActionCatalog.ApplyProfile or ActionCatalog.TaskToggle
                or ActionCatalog.PrivacyToggle or Tweaks.ToggleActionId or Hosts.SaveActionId
                    or Hibernation.DisableId or Hibernation.EnableId
                || entry.UndoData is not null && !undone && entry.ActionId.StartsWith("rede.dns-", StringComparison.Ordinal);
        // Revisão de segurança: Desfazer que roda como administrador só para registro do Histórico protegido.
        canUndo &= History.TrustedForUndo(entry, _machineIds);

        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(new TextBlock
        {
            Text = entry.Title,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            TextWrapping = TextWrapping.Wrap,
        });
        texts.Children.Add(new TextBlock
        {
            Text = entry.Detail,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            TextWrapping = TextWrapping.Wrap, // o texto inteiro, em quantas linhas precisar
            IsTextSelectionEnabled = true,    // dá para selecionar e copiar
        });
        texts.Children.Add(new TextBlock
        {
            Text = undone ? $"{when} · Desfeito" : when,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });

        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(texts);

        if (canUndo)
        {
            var button = new Button { Content = "Desfazer", VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(button, "Desfazer: " + entry.Title);
            button.Click += (_, _) => Undo(entry);
            Grid.SetColumn(button, 1);
            row.Children.Add(button);
        }
        return row;
    }

    private async void Undo(HistoryEntry entry)
    {
        bool profile = entry.ActionId == ActionCatalog.ApplyProfile;
        if (entry.ActionId == ActionCatalog.TaskToggle)
        {
            UndoTask(entry);
            return;
        }
        if (entry.ActionId == ActionCatalog.PrivacyToggle)
        {
            UndoPrivacy(entry);
            return;
        }
        if (entry.ActionId == Tweaks.ToggleActionId)
        {
            UndoTweak(entry);
            return;
        }
        if (entry.ActionId is Hosts.SaveActionId or Hibernation.DisableId or Hibernation.EnableId
            || entry.ActionId.StartsWith("rede.dns-", StringComparison.Ordinal))
        {
            UndoAdmin(entry);
            return;
        }
        try
        {
            // Para um perfil, lê os ajustes de agora e os de antes (guardados no histórico) para
            // mostrar, na confirmação, exatamente o que vai voltar.
            TuningState now = default!, before = default!;
            if (profile)
            {
                now = Tuning.Read(Registry.CurrentUser);
                before = Tuning.Parse(entry.UndoData!);
            }

            if (!await Ui.ConfirmAsync(XamlRoot, "Desfazer esta alteração?",
                    profile
                        ? $"\"{entry.Title}\" será desfeito. Os ajustes voltam ao que eram antes:\n{string.Join("\n", Tuning.Changes(now, before))}"
                        : $"\"{entry.Title}\" será desfeito: o interruptor de inicialização volta ao valor que tinha antes.",
                    profile ? "Seguro. Só muda ajustes da sua conta do Windows." : "Seguro. O programa não é instalado nem removido.",
                    profile ? "Aplique o perfil de novo na tela Perfis." : "Mude o interruptor de novo na tela Inicialização.",
                    "Desfazer"))
                return;

            RegistryBackup.Save(Registry.CurrentUser, profile ? Tuning.Keys : StartupApps.Keys, "desfazer"); // 1.7: cópia das chaves em %LocalAppData%\TuneBox\registro antes de mexer.
            if (profile) Tuning.Apply(Registry.CurrentUser, now, before);
            else StartupApps.Restore(Places.Startup, entry.UndoData!);
            // O registro "desfez" aponta para o original (Undoes), que passa a aparecer como desfeito.
            History.Append(UndoPath(entry), HistoryEntry.New(entry.ActionId, "Desfez: " + entry.Title,
                profile ? "Os ajustes voltaram ao que eram antes." : "O interruptor voltou ao valor anterior.",
                undoes: entry.Id));
            State.Text = "Desfeito.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or SecurityException)
        {
            State.Text = "Não foi possível desfazer: " + Failure.Explain(e);
        }
        Load();
    }

    // Desfazer de um ajuste de privacidade: o valor do registro volta ao que o histórico guardou.
    private async void UndoPrivacy(HistoryEntry entry)
    {
        try
        {
            if (!await Ui.ConfirmAsync(XamlRoot, "Desfazer esta alteração?",
                    $"\"{entry.Title}\" será desfeito: o ajuste volta ao valor que tinha antes.",
                    "Seguro. Só muda um ajuste da sua conta do Windows.",
                    "Mude o interruptor de novo na tela Privacidade.",
                    "Desfazer"))
                return;

            RegistryBackup.Save(Registry.CurrentUser, Privacy.Keys, "desfazer"); // 1.7: cópia das chaves em %LocalAppData%\TuneBox\registro antes de mexer.
            Privacy.Restore(Registry.CurrentUser, entry.UndoData!);
            History.Append(UndoPath(entry), HistoryEntry.New(entry.ActionId, "Desfez: " + entry.Title,
                "O ajuste voltou ao valor anterior.", undoes: entry.Id));
            State.Text = "Desfeito.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or SecurityException)
        {
            State.Text = "Não foi possível desfazer: " + Failure.Explain(e);
        }
        Load();
    }

    // 2.0: desfazer de um ajuste de registro (Aparência e uso, Privacidade). Os da conta voltam
    // aqui mesmo; os do PC inteiro passam pela ação de administrador do catálogo.
    private async void UndoTweak(HistoryEntry entry)
    {
        try
        {
            Tweak tweak = Tweaks.FromUndo(entry.UndoData!);
            if (!await Ui.ConfirmAsync(XamlRoot, "Desfazer esta alteração?",
                    $"\"{entry.Title}\" será desfeito: o ajuste volta ao valor que tinha antes.",
                    tweak.Hive == Hive.Machine ? "Seguro. Muda um ajuste do PC inteiro; pede administrador." : "Seguro. Só muda um ajuste da sua conta do Windows.",
                    "Mude o interruptor de novo na tela do ajuste.",
                    "Desfazer"))
                return;

            Microsoft.Win32.RegistryKey root = tweak.Hive == Hive.User ? Registry.CurrentUser : Registry.LocalMachine;
            RegistryBackup.Save(root, Tweaks.Keys(tweak), "desfazer");
            if (tweak.Hive == Hive.User) Tweaks.Restore(root, entry.UndoData!, Hive.User);
            else
            {
                Tweaks.PendingUndo = entry.UndoData;
                AdminResult r = await App.RunAdminAsync(Tweaks.UndoActionId);
                if (r.Code != AdminCode.Done) throw new IOException(r.Error ?? "a ação de administrador não terminou.");
            }
            History.Append(UndoPath(entry), HistoryEntry.New(entry.ActionId, "Desfez: " + entry.Title,
                "O ajuste voltou ao valor anterior.", undoes: entry.Id));
            State.Text = "Desfeito.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or SecurityException)
        {
            State.Text = "Não foi possível desfazer: " + Failure.Explain(e);
        }
        Load();
    }

    // 2.0: desfazer do DNS e do arquivo hosts. O valor de antes passa à ação de administrador do
    // catálogo, que confere tudo de novo antes de gravar.
    private async void UndoAdmin(HistoryEntry entry)
    {
        bool hosts = entry.ActionId == Hosts.SaveActionId;
        // Hibernação: desfazer é rodar a ação contrária.
        string? hibernation = entry.ActionId switch
        {
            Hibernation.DisableId => Hibernation.EnableId,
            Hibernation.EnableId => Hibernation.DisableId,
            _ => null,
        };
        try
        {
            if (!hosts && hibernation is null) Network.ParseSnapshot(entry.UndoData!); // recusa já aqui o que não for DNS válido
            if (!await Ui.ConfirmAsync(XamlRoot, "Desfazer esta alteração?",
                    hosts ? "O arquivo hosts volta ao texto que tinha antes."
                    : hibernation == Hibernation.EnableId ? "A hibernação é ligada de novo: o Windows recria o arquivo hiberfil.sys e o início rápido volta."
                    : hibernation is not null ? "A hibernação é desligada de novo: o arquivo hiberfil.sys é apagado."
                    : "Cada placa de rede volta ao DNS que tinha antes.",
                    "Seguro. Pede administrador.",
                    hosts ? "Edite o arquivo de novo na tela Arquivo hosts."
                    : hibernation is not null ? "Use o botão da hibernação na tela Limpeza." : "Escolha o DNS de novo na tela DNS.",
                    "Desfazer"))
                return;
            if (!App.IsAdmin) throw new IOException("pede o TuneBox aberto como administrador.");

            if (hosts) Hosts.Pending = entry.UndoData;
            else if (hibernation is null) Network.PendingDnsUndo = entry.UndoData;
            AdminResult r = await App.RunAdminAsync(hibernation ?? (hosts ? Hosts.SaveActionId : Network.DnsUndoId));
            if (r.Code != AdminCode.Done)
                throw new IOException(hosts ? (r.Error ?? "") + " A cópia do arquivo antigo está em " + Hosts.BackupFolder + "." : r.Error ?? "");
            History.Append(UndoPath(entry), HistoryEntry.New(entry.ActionId, "Desfez: " + entry.Title,
                hosts ? "O arquivo hosts voltou ao texto anterior." : hibernation is not null ? "A hibernação voltou ao que era." : "O DNS voltou ao anterior.",
                undoes: entry.Id));
            State.Text = "Desfeito.";
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            State.Text = "Não foi possível desfazer: " + Failure.Explain(e);
        }
        Load();
    }

    // Desfazer de uma tarefa agendada: o interruptor dela volta ao que o histórico guardou.
    private async void UndoTask(HistoryEntry entry)
    {
        try
        {
            TaskUndo before = ScheduledTasks.ParseUndo(entry.UndoData!);
            if (!ScheduledTasks.MayUndo(before, await Task.Run(ScheduledTasks.Read)))
                throw new InvalidOperationException("Esta tarefa não pode ser mudada pela sua conta; o TuneBox não a altera pelo Histórico.");
            if (!await Ui.ConfirmAsync(XamlRoot, "Desfazer esta alteração?",
                    $"\"{entry.Title}\" será desfeito: a tarefa volta a ficar {(before.Enabled ? "ligada" : "desligada")}.",
                    ScheduledTasks.RiskNote(enabling: before.Enabled),
                    "Mude o interruptor de novo na tela Tarefas agendadas.",
                    "Desfazer"))
                return;

            await Task.Run(() => ScheduledTasks.SetEnabled(before.Path, before.Enabled));
            History.Append(UndoPath(entry), HistoryEntry.New(entry.ActionId, "Desfez: " + entry.Title,
                "A tarefa voltou ao estado anterior.", undoes: entry.Id));
            State.Text = "Desfeito.";
        }
        catch (InvalidOperationException e) // a recusa acima (achado na VM: sem isto o app fechava)
        {
            State.Text = "Não foi possível desfazer: " + e.Message;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException
                                      or System.Runtime.InteropServices.COMException
                                      or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            State.Text = "Não foi possível desfazer: " + Failure.Explain(e);
        }
        Load();
    }
}
