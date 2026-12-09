using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Processos": os programas abertos, do que usa mais memória para o que usa menos, e o
// botão Encerrar nos que são do usuário. Não tem XAML: é montada aqui mesmo.
internal sealed class ProcessesView : UserControl
{
    private readonly Button _refresh = new() { Content = "Atualizar a lista" };
    private readonly ProgressRing _busy = new() { IsActive = false, Width = 20, Height = 20 };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _list = new() { Spacing = 12 };

    // A leitura anterior: o tempo de processador de cada grupo e o instante em que foi lido.
    // O uso do processador só existe entre duas leituras (ver Processes.CpuPercent).
    private Dictionary<string, TimeSpan>? _before;
    private long _beforeAt;

    public ProcessesView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        _refresh.Click += (_, _) => Refresh();

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        bar.Children.Add(_refresh);
        bar.Children.Add(_busy);

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Os programas abertos agora, do que usa mais memória para o que usa menos. O processador é a " +
                   "média desde a leitura anterior. Só têm o botão Encerrar os programas da sua conta: os do " +
                   "Windows e os que rodam como administrador aparecem sem ele (para esses, use o Gerenciador de Tarefas).",
        });
        page.Children.Add(bar);
        page.Children.Add(_state);
        page.Children.Add(_list);
        Content = page;

        Loaded += (_, _) => Refresh();
    }

    // Lê os processos fora da thread da interface e redesenha a lista.
    private async void Refresh(string? message = null)
    {
        if (_busy.IsActive) return; // já há uma leitura em andamento
        _busy.IsActive = true;
        _refresh.IsEnabled = false;
        try
        {
            using Process me = Process.GetCurrentProcess();
            int session = me.SessionId;

            // Primeira vez: não há leitura anterior para comparar. Lê, espera 1 segundo e lê de novo.
            if (_before is null)
            {
                _state.Text = "Lendo...";
                Remember(await Task.Run(() => Processes.Group(Processes.Read(), session)));
                await Task.Delay(1000);
            }

            IReadOnlyList<ProcessGroup> groups = await Task.Run(() => Processes.Group(Processes.Read(), session));
            TimeSpan elapsed = Stopwatch.GetElapsedTime(_beforeAt);
            Dictionary<string, TimeSpan> before = _before!;
            Remember(groups);

            _list.Children.Clear();
            foreach (ProcessGroup group in groups)
            {
                // Grupo que não existia na leitura anterior: compara com ele mesmo e dá 0.
                double cpu = Processes.CpuPercent(before.GetValueOrDefault(group.Name, group.Cpu), group.Cpu,
                    elapsed, Environment.ProcessorCount);
                _list.Children.Add(CreateRow(group, cpu));
            }
            _state.Text = message ?? $"{groups.Count} programas, {groups.Sum(g => g.Count)} processos.";
        }
        finally
        {
            _busy.IsActive = false;
            _refresh.IsEnabled = true;
        }
    }

    private void Remember(IReadOnlyList<ProcessGroup> groups)
    {
        _before = groups.ToDictionary(g => g.Name, g => g.Cpu, StringComparer.OrdinalIgnoreCase);
        _beforeAt = Stopwatch.GetTimestamp();
    }

    private FrameworkElement CreateRow(ProcessGroup group, double cpu)
    {
        string title = group.Count == 1 ? group.Name : $"{group.Name} ({group.Count} processos)";
        string detail = $"{Format.Bytes(group.Bytes)} de memória · {Format.Percent(cpu)} do processador";

        Button? end = null;
        if (group.CanEnd)
        {
            end = new Button { Content = "Encerrar" };
            AutomationProperties.SetName(end, "Encerrar: " + group.Name);
            end.Click += (_, _) => End(group);
        }
        return Ui.ActionRow(title, detail, end);
    }

    private async void End(ProcessGroup group)
    {
        ActionCatalog.TryGet(ActionCatalog.EndProcess, out CatalogAction? action);
        string count = group.Count == 1 ? "1 processo" : $"{group.Count} processos";
        // As peças do programa com outro nome (o msedgewebview2 de um app, por exemplo): a
        // confirmação diz que elas também fecham.
        string parts = string.Join(", ", group.Members.Select(m => m.Name)
            .Where(n => !n.Equals(group.Name, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase));
        if (!await Ui.ConfirmAsync(XamlRoot, $"Encerrar {group.Name}?",
                action!.Changes + $"\nPrograma: {group.Name} ({count}, {Format.Bytes(group.Bytes)} de memória)."
                    + (parts.Length > 0 ? $"\nInclui os processos que ele abriu: {parts}." : ""),
                ActionCatalog.Label(action.Risk) + ". Se houver trabalho aberto nesse programa, salve antes: o que não foi salvo se perde.",
                action.Undo, "Encerrar"))
            return;

        EndResult result = await Task.Run(() => Processes.End(group.Members));
        string text = result switch
        {
            { Failed: 0, Ended: 0 } => $"{group.Name} já tinha fechado.",
            { Failed: 0 } => $"{group.Name} foi encerrado.",
            { Ended: 0 } => $"O Windows não deixou encerrar {group.Name} (pede administrador).",
            _ => $"{group.Name}: {result.Ended} encerrados; {result.Failed} o Windows não deixou encerrar.",
        };
        // Sem volta, então não há valor anterior a guardar: o histórico registra o que aconteceu.
        if (result.Ended > 0)
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.EndProcess,
                "Encerrou: " + group.Name, $"{result.Ended} de {count}. " + Format.Bytes(group.Bytes) + " de memória."));
        Refresh(text);
    }
}
