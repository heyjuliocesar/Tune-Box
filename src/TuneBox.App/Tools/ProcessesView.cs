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
    private const int RefreshSeconds = 5; // de quanto em quanto tempo a lista se atualiza sozinha

    private readonly TextBox _search;
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _list = new() { Spacing = 12 };

    // As linhas já desenhadas, pelo nome do programa. A cada atualização a linha é reaproveitada
    // e só os textos mudam: é isso que mantém a rolagem no lugar (recriar tudo voltava ao topo).
    private readonly Dictionary<string, Row> _rows = new(StringComparer.OrdinalIgnoreCase);
    private sealed class Row
    {
        public required Grid Element;
        public required TextBlock Title, Detail;
        public required ProcessGroup Group; // a leitura mais recente: é ela que o Encerrar usa
    }

    private bool _reading;      // já há uma leitura em andamento
    private int _ticks;         // segundos desde a última leitura
    private string? _message;   // o resultado do último Encerrar, mostrado no lugar da contagem

    // A leitura anterior: o tempo de processador de cada grupo e o instante em que foi lido.
    // O uso do processador só existe entre duas leituras (ver Processes.CpuPercent).
    private Dictionary<string, TimeSpan>? _before;
    private long _beforeAt;

    public ProcessesView()
    {
        _search = Ui.SearchBox("Procurar programa", _ => ShowCount());

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Os programas abertos agora, do que usa mais memória para o que usa menos. O processador é a " +
                   "média desde a leitura anterior. A lista se atualiza sozinha a cada 5 segundos. Um programa " +
                   "conta com todos os processos que ele abriu. As peças do Windows e os programas de outras " +
                   "contas aparecem sem o botão Encerrar (para esses, use o Gerenciador de Tarefas).",
        });
        page.Children.Add(_search);
        page.Children.Add(_state);
        page.Children.Add(_list);
        Content = page;

        Loaded += (_, _) =>
        {
            Pulse.Tick += OnPulse;
            Refresh();
        };
        Unloaded += (_, _) => Pulse.Tick -= OnPulse;
    }

    // O pulso do app bate uma vez por segundo; a cada 5 batidas, relê os processos.
    private void OnPulse()
    {
        if (++_ticks >= RefreshSeconds) Refresh();
    }

    // Lê os processos fora da thread da interface e acerta a lista. Não mostra "Lendo..." nem
    // desliga nada: roda a cada 5 segundos e não pode atrapalhar quem está usando a tela.
    private async void Refresh()
    {
        if (_reading) return;
        _reading = true;
        _ticks = 0;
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

            // 1) Quem fechou sai da lista.
            var alive = groups.Select(g => g.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string gone in _rows.Keys.Where(name => !alive.Contains(name)).ToList())
                Remove(gone);

            // 2) Quem continua tem os textos atualizados; quem abriu ganha uma linha.
            var wanted = new List<Grid>();
            foreach (ProcessGroup group in groups)
            {
                // Grupo que não existia na leitura anterior: compara com ele mesmo e dá 0.
                double cpu = Processes.CpuPercent(before.GetValueOrDefault(group.Name, group.Cpu), group.Cpu,
                    elapsed, Environment.ProcessorCount);
                // O botão só existe em quem pode ser encerrado: se isso mudou, a linha é refeita.
                if (_rows.TryGetValue(group.Name, out Row? row) && row.Group.CanEnd != group.CanEnd)
                {
                    Remove(group.Name);
                    row = null;
                }
                row ??= _rows[group.Name] = CreateRow(group);
                row.Group = group;
                row.Title.Text = group.Count == 1 ? group.Name : $"{group.Name} ({group.Count} processos)";
                row.Detail.Text = $"{Format.Bytes(group.Bytes)} de memória · {Format.Percent(cpu)} do processador";
                wanted.Add(row.Element);
            }

            // 3) A ordem (do que usa mais memória para o que usa menos): só mexe se mudou.
            //    Na primeira vez entram umas 100 linhas: vão em lotes (Ui.Breathe).
            int moved = 0;
            for (int i = 0; i < wanted.Count; i++)
            {
                if (i < _list.Children.Count && ReferenceEquals(_list.Children[i], wanted[i])) continue;
                _list.Children.Remove(wanted[i]); // se estava em outro lugar, sai de lá
                _list.Children.Insert(Math.Min(i, _list.Children.Count), wanted[i]);
                await Ui.Breathe(++moved);
            }
            ShowCount();
        }
        finally
        {
            _reading = false;
        }
    }

    private void Remove(string name)
    {
        if (_rows.Remove(name, out Row? row)) _list.Children.Remove(row.Element);
    }

    // Aplica a busca e mostra a contagem (ou o resultado do último Encerrar).
    private void ShowCount()
    {
        int shown = Ui.Filter(_list, _search.Text);
        string count = $"{_rows.Count} programas, {_rows.Values.Sum(r => r.Group.Count)} processos.";
        if (_search.Text.Trim().Length > 0) count = $"{shown} de {count}";
        _state.Text = _message is null ? count : _message + " " + count;
    }

    private void Remember(IReadOnlyList<ProcessGroup> groups)
    {
        _before = groups.ToDictionary(g => g.Name, g => g.Cpu, StringComparer.OrdinalIgnoreCase);
        _beforeAt = Stopwatch.GetTimestamp();
    }

    private Row CreateRow(ProcessGroup group)
    {
        Button? end = null;
        if (group.CanEnd)
        {
            end = new Button { Content = "Encerrar" };
            AutomationProperties.SetName(end, "Encerrar: " + group.Name);
            // Usa a leitura mais recente guardada na linha, não a de quando a linha foi criada.
            end.Click += (_, _) => End(_rows[group.Name].Group);
        }
        Grid element = Ui.Searchable(Ui.ActionRow("", "", end), group.Name);
        var texts = (StackPanel)element.Children[0]; // o primeiro filho da linha é a pilha de textos
        return new Row
        {
            Element = element,
            Title = (TextBlock)texts.Children[0],
            Detail = (TextBlock)texts.Children[1],
            Group = group,
        };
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
            { Ended: 0 } => $"O Windows não deixou encerrar {group.Name}.",
            _ => $"{group.Name}: {result.Ended} encerrados; {result.Failed} o Windows não deixou encerrar.",
        };
        // Sem volta, então não há valor anterior a guardar: o histórico registra o que aconteceu.
        if (result.Ended > 0)
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.EndProcess,
                "Encerrou: " + group.Name, $"{result.Ended} de {count}. " + Format.Bytes(group.Bytes) + " de memória."));
        _message = text;
        // Some da lista na hora, sem esperar a próxima leitura (a não ser que nada tenha fechado).
        if (result.Failed == 0) Remove(group.Name);
        ShowCount();
        Refresh();
    }
}
