using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Tarefas agendadas": os programas que o Windows abre sozinho em horas marcadas, com um
// interruptor nas tarefas que a conta do usuário pode alterar. Não tem XAML: é montada aqui mesmo.
internal sealed class TasksView : UserControl
{
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _mine = new() { Spacing = 12 };
    private readonly StackPanel _others = new() { Spacing = 12 };
    private readonly TextBox _search;

    // true enquanto a própria tela mexe num interruptor (ao voltar atrás), para o evento
    // "Toggled" não achar que foi o usuário.
    private bool _settingUp;

    public TasksView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        var scheduler = new Button { Content = "Abrir o Agendador de Tarefas" };
        scheduler.Click += (_, _) => OpenScheduler();

        _search = Ui.SearchBox("Procurar tarefa", ApplySearch);

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Tarefa agendada é um programa que o Windows abre sozinho numa hora marcada, ao ligar ou ao " +
                   "entrar na sua conta. Muitos programas criam uma para se atualizar. Aqui aparecem as que não " +
                   "são do próprio Windows. Desligar não apaga a tarefa nem desinstala o programa.",
        });
        page.Children.Add(_search);
        page.Children.Add(_state);
        page.Children.Add(Ui.Heading("Você pode ligar e desligar"));
        page.Children.Add(_mine);
        page.Children.Add(Ui.Heading("O TuneBox só mostra"));
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Estas são do sistema ou de outras contas, e o TuneBox não mexe nelas. Para mudar, use o Agendador de Tarefas do Windows.",
        });
        page.Children.Add(scheduler);
        page.Children.Add(_others);
        Content = page;

        Loaded += (_, _) => Load();
    }

    private async void Load()
    {
        _state.Text = "Lendo...";
        IReadOnlyList<TaskInfo> tasks;
        try
        {
            tasks = await Task.Run(ScheduledTasks.Read);
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or UnauthorizedAccessException
                                      or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            _state.Text = "Não foi possível ler as tarefas agendadas: " + Failure.Explain(e);
            return;
        }

        _mine.Children.Clear();
        _others.Children.Clear();
        foreach (TaskInfo task in tasks)
            (task.CanChange ? _mine : _others).Children.Add(CreateRow(task));

        if (_mine.Children.Count == 0) _mine.Children.Add(Hint("Nenhuma."));
        if (_others.Children.Count == 0) _others.Children.Add(Hint("Nenhuma."));
        _state.Text = tasks.Count == 1 ? "1 tarefa." : $"{tasks.Count} tarefas.";
        ApplySearch(_search.Text);
    }

    private void ApplySearch(string query)
    {
        Ui.Filter(_mine, query);
        Ui.Filter(_others, query);
    }

    private static TextBlock Hint(string text) =>
        new() { Text = text, Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] };

    // Uma linha: nome e programa à esquerda, interruptor à direita.
    private FrameworkElement CreateRow(TaskInfo task)
    {
        var toggle = new ToggleSwitch
        {
            IsOn = task.Enabled,
            OnContent = "Ligada",
            OffContent = "Desligada",
            IsEnabled = task.CanChange,
            MinWidth = 0,
        };
        AutomationProperties.SetName(toggle, $"Tarefa {task.Name}");
        if (task.CanChange)
            toggle.Toggled += (_, _) => OnToggled(toggle, task);
        return Ui.Searchable(Ui.ActionRow(task.Name, task.Command, toggle, details: true), task.Name + " " + task.Command);
    }

    private async void OnToggled(ToggleSwitch toggle, TaskInfo task)
    {
        if (_settingUp) return;
        bool wanted = toggle.IsOn;

        ActionCatalog.TryGet(ActionCatalog.TaskToggle, out CatalogAction? action);
        bool confirmed = await Ui.ConfirmAsync(XamlRoot,
            wanted ? $"Ligar a tarefa {task.Name}?" : $"Desligar a tarefa {task.Name}?",
            action!.Changes + "\nPrograma: " + task.Command,
            ScheduledTasks.RiskNote(enabling: wanted),
            action.Undo,
            wanted ? "Ligar" : "Desligar");

        string? error = null;
        if (confirmed)
        {
            try
            {
                // Ordem importa: grava no histórico como a tarefa estava e SÓ ENTÃO altera.
                // "task" ainda tem o estado de antes do clique.
                await History.RecordThenRunAsync(History.UserPath, HistoryEntry.New(ActionCatalog.TaskToggle,
                    (wanted ? "Ligou a tarefa: " : "Desligou a tarefa: ") + task.Name,
                    task.Command, ScheduledTasks.Snapshot(task)),
                    async () => { await Task.Run(() => ScheduledTasks.SetEnabled(task.Path, wanted)); return true; });
            }
            catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException
                                          or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                error = "O Windows não deixou alterar esta tarefa: " + Failure.Explain(e);
            }
        }

        if (!confirmed || error is not null)
        {
            // Nada mudou: devolve o interruptor à posição anterior.
            _settingUp = true;
            toggle.IsOn = !wanted;
            _settingUp = false;
        }
        if (confirmed && error is null) Load(); // relê: as linhas guardam o estado novo
        _state.Text = error ?? (confirmed
            ? (wanted ? $"A tarefa {task.Name} está ligada." : $"A tarefa {task.Name} está desligada.")
            : _state.Text);
    }

    // Abre o Agendador de Tarefas do Windows pelo caminho completo do programa que o mostra.
    private void OpenScheduler()
    {
        try
        {
            var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "mmc.exe"))
            {
                UseShellExecute = true, // o mmc pede administrador sozinho; isso exige o shell
            };
            start.ArgumentList.Add(Path.Combine(Environment.SystemDirectory, "taskschd.msc"));
            System.Diagnostics.Process.Start(start)?.Dispose();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
        {
            _state.Text = "Não foi possível abrir o Agendador de Tarefas.";
        }
    }
}
