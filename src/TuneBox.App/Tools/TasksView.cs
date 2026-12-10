using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Tarefas agendadas": os programas que o Windows abre sozinho em horas marcadas, com um
// interruptor em cada um (2.1: também nas tarefas que só administrador muda). As do próprio
// Windows ficam travadas. Não tem XAML: é montada aqui mesmo.
internal sealed class TasksView : UserControl
{
    private readonly TextBlock _state = Ui.State();
    private readonly RowList _list = new();
    private readonly TextBox _search;

    // true enquanto a própria tela mexe num interruptor (ao voltar atrás), para o evento
    // "Toggled" não achar que foi o usuário.
    private bool _settingUp;

    public TasksView()
    {
        _search = Ui.SearchBox("Procurar tarefa", query => Ui.Filter(_list, query));
        Content = Ui.Page(
            Ui.Intro("Muitos programas criam uma tarefa para se atualizar. Desligar não apaga a tarefa nem desinstala o programa." +
                (App.IsAdmin ? "" : " Os interruptores apagados só mudam com o TuneBox aberto como administrador.")),
            Ui.Bar(_search), _state,
            new Card("De programas instalados", _list),
            Card.Of("Do próprio Windows",
            [
                new Row("\uE72E", "Travadas",
                    "Elas cuidam das atualizações, da segurança e da manutenção do PC. Desligar uma pode deixar o Windows sem correções, por isso o TuneBox não mexe nelas.",
                    Ui.Button("Ver no Windows", OpenScheduler, "Abrir o Agendador de Tarefas")),
            ]));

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

        _list.Children.Clear();
        foreach (TaskInfo task in tasks) _list.Children.Add(CreateRow(task));
        if (tasks.Count == 0) _list.Children.Add(Ui.Note("Nenhuma."));
        _state.Text = tasks.Count == 1 ? "1 tarefa." : $"{tasks.Count} tarefas.";
        Ui.Filter(_list, _search.Text);
    }

    // Uma linha: nome e programa à esquerda, interruptor à direita.
    private FrameworkElement CreateRow(TaskInfo task)
    {
        var toggle = new ToggleSwitch
        {
            IsOn = task.Enabled,
            OnContent = "Ligada",
            OffContent = "Desligada",
            IsEnabled = task.CanChange || App.IsAdmin,
        };
        AutomationProperties.SetName(toggle, $"Tarefa {task.Name}");
        toggle.Toggled += (_, _) => OnToggled(toggle, task);
        return Ui.Searchable(Ui.PathRow("\uE823", ScheduledTasks.ShortName(task.Name), task.Command, toggle), task.Name + " " + task.Command);
    }

    private async void OnToggled(ToggleSwitch toggle, TaskInfo task)
    {
        if (_settingUp) return;
        bool wanted = toggle.IsOn;

        string actionId = ScheduledTasks.ToggleActionId(task); // da conta ou de administrador
        ActionCatalog.TryGet(actionId, out CatalogAction? action);
        bool confirmed = await Ui.ConfirmAsync(XamlRoot,
            wanted ? $"Ligar a tarefa {task.Name}?" : $"Desligar a tarefa {task.Name}?",
            (wanted ? "" : ScheduledTasks.WhatStops(task) + "\n") + action!.Changes + "\nPrograma: " + task.Command,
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
                string historyPath = History.UserPath;
                if (!task.CanChange)
                {
                    // Segurança: o Desfazer desta roda como administrador, então só vale do
                    // Histórico protegido, que a conta comum não edita.
                    History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);
                    historyPath = History.MachinePath;
                }
                AdminResult? r = null;
                bool ok = await History.RecordThenRunAsync(historyPath, HistoryEntry.New(actionId,
                    (wanted ? "Ligou a tarefa: " : "Desligou a tarefa: ") + task.Name,
                    task.Command, ScheduledTasks.Snapshot(task)), async () =>
                {
                    if (task.CanChange)
                    {
                        await Task.Run(() => ScheduledTasks.SetEnabled(task.Path, wanted));
                        return true;
                    }
                    ScheduledTasks.Pending = new TaskUndo(task.Path, wanted);
                    r = await App.RunAdminAsync(actionId);
                    return r.Code == AdminCode.Done;
                });
                if (!ok) error = "O Windows não deixou alterar esta tarefa: " + r?.Error;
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
