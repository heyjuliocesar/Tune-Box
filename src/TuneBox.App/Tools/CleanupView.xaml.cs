using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Limpeza": mede cada item (só leitura), pede confirmação e só então apaga.
public sealed partial class CleanupView : UserControl
{
    // Uma linha da tela: a ação do catálogo, a pasta (null para a lixeira), a caixa de marcar,
    // o texto do tamanho e o que a medição encontrou.
    private sealed class Item
    {
        public required CatalogAction Action { get; init; }
        public CleanupTarget? Target { get; init; }
        public required CheckBox Box { get; init; }
        public required TextBlock Size { get; init; }
        public SweepResult? Found { get; set; }
    }

    private readonly List<Item> _items = [];
    private CancellationTokenSource? _cancel; // não é null enquanto uma limpeza está rodando
    private readonly Job _job = new();        // a ficha da limpeza, só para o painel de progresso
    private readonly RowList _hibernation = new();
    private readonly TextBlock _hibernationState = Ui.State(inCard: true);

    public CleanupView()
    {
        InitializeComponent();
        Ui.HideWhenEmpty(State);

        // A ordem da tela: do mais inofensivo para o que pede mais cuidado.
        string[] order = [Cleanup.UserTemp, Cleanup.CrashDumps, Cleanup.ShaderCache, Cleanup.Thumbnails,
            ActionCatalog.CleanRecycleBin, Cleanup.ErrorReports, Cleanup.WindowsTemp, Cleanup.UpdateCache];
        foreach (string id in order)
        {
            ActionCatalog.TryGet(id, out CatalogAction? action);
            _items.Add(CreateItem(action!));
        }

        // O painel de progresso fica acima do texto de situação.
        StackPanel page = Root; // o painel de fora da tela, nomeado no XAML
        page.Children.Insert(page.Children.IndexOf(State), new JobPanel(_job));
        // 2.0: a hibernação fica à parte da lista: não é apagar sobras, é desligar um recurso (e tem volta).
        page.Children.Add(new Card("Hibernação", _hibernation, _hibernationState));
        RenderHibernation();

        Loaded += (_, _) => MeasureItems();
        // Saiu da tela no meio de uma limpeza: para de apagar.
        Unloaded += (_, _) => _cancel?.Cancel();
    }

    private Item CreateItem(CatalogAction action)
    {
        var box = new CheckBox
        {
            // Já vem marcado só o que é seguro e não pede administrador.
            IsChecked = action.Risk == Risk.Safe && !action.RequiresAdmin,
        };
        var row = new Row(Glyph(action.Id), action.Name, action.What, box);
        // O tamanho fica embaixo da explicação, com a letra inteira branca: é o que mais importa.
        var size = new TextBlock { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        row.Texts.Children.Add(size);
        Items.Children.Add(row);

        return new Item
        {
            Action = action,
            Target = Cleanup.Targets.FirstOrDefault(t => t.ActionId == action.Id),
            Box = box,
            Size = size,
        };
    }

    private static string Glyph(string id) => id switch
    {
        Cleanup.UserTemp => "\uE8B7",                 // pasta
        Cleanup.CrashDumps => "\uE7BA",               // aviso
        Cleanup.ShaderCache => "\uE7FC",              // controle de jogo
        Cleanup.Thumbnails => "\uEB9F",               // fotos
        ActionCatalog.CleanRecycleBin => "\uE74D",    // lixeira
        Cleanup.ErrorReports => "\uE9F9",             // relatório
        Cleanup.WindowsTemp => "\uE8B7",
        _ => "\uE895",                                // atualização
    };

    // Mede cada item sem apagar nada. É a mesma varredura da limpeza, com delete = false.
    private async void MeasureItems()
    {
        foreach (Item item in _items)
        {
            // A pasta de temporários do Windows só abre como administrador: sem ele, não dá para medir.
            if (item.Action.RequiresAdmin && !App.IsAdmin)
            {
                item.Found = null;
                item.Size.Text = "Sem administrador não dá para medir esta pasta.";
                continue;
            }

            item.Size.Text = "Medindo...";
            item.Found = await Task.Run(() => item.Target is null
                ? RecycleBin.Query()
                : Cleanup.Measure(item.Target, DateTime.UtcNow));
            item.Size.Text = item.Found switch
            {
                null => "Não foi possível medir.",
                { Files: 0 } => "Nada para apagar agora.",
                { Files: 1 } f => $"{Format.Bytes(f.Bytes)} em 1 item.",
                var f => $"{Format.Bytes(f.Value.Bytes)} em {Format.Count(f.Value.Files)} itens.",
            };
        }
    }

    private async void CleanButton_Click(object sender, RoutedEventArgs e)
    {
        List<Item> chosen = _items.Where(i => i.Box.IsChecked == true).ToList();
        if (chosen.Count == 0)
        {
            State.Text = "Marque pelo menos um item.";
            return;
        }

        // A confirmação: o que será apagado, o risco e que não tem volta.
        string what = string.Join("\n", chosen.Select(i =>
            $"• {i.Action.Name}: {i.Action.Changes}" + (i.Found is { Files: > 0 } f ? $" Agora: {Format.Bytes(f.Bytes)}." : "")));
        var risks = new List<string>
        {
            ActionCatalog.Label(chosen.Max(i => i.Action.Risk)) + ". O que for apagado não volta.",
        };
        if (chosen.Any(i => i.Action.Id == ActionCatalog.CleanRecycleBin))
            risks.Add("A lixeira guarda arquivos seus: confira antes se não quer algum de volta.");

        if (!await Ui.ConfirmAsync(XamlRoot, "Apagar estes arquivos?", what, string.Join(" ", risks),
                chosen[0].Action.Undo, "Apagar"))
            return;

        _cancel = new CancellationTokenSource();
        SetBusy(true);
        State.Text = "";
        _job.TryBegin("Limpeza", "Começando...", DateTime.UtcNow);
        var lines = new List<string>();
        var total = new SweepResult();
        try
        {
            // Primeiro o que roda como usuário comum; o item de administrador fica por último.
            List<Item> ordered = chosen.OrderBy(i => i.Action.RequiresAdmin).ToList();
            for (int i = 0; i < ordered.Count && !_cancel.IsCancellationRequested; i++)
            {
                Item item = ordered[i];
                // A porcentagem é a dos itens já terminados: é um número de verdade.
                _job.Report($"Limpando: {item.Action.Name} ({i + 1} de {ordered.Count})...", i * 100 / ordered.Count);
                (string line, SweepResult result) = await CleanAsync(item, _cancel.Token);
                lines.Add($"{item.Action.Name}: {line}");
                total += result;
            }

            if (_cancel.IsCancellationRequested)
                lines.Add("Cancelado. O que já tinha sido apagado continua apagado.");
            lines.Add($"Total liberado: {Format.Bytes(total.Bytes)}.");
        }
        finally
        {
            // Terminou com erro se algum item não pôde ser limpo.
            _job.End(string.Join("\n", lines), ok: !lines.Any(l => l.Contains("não foi possível")));
            _cancel = null;
            SetBusy(false);
        }
        MeasureItems(); // mede de novo para a tela mostrar o que sobrou
    }

    // Limpa um item e devolve a frase do resultado. Tudo o que é demorado roda fora da thread
    // da interface (Task.Run), para a janela não travar.
    private static async Task<(string, SweepResult)> CleanAsync(Item item, CancellationToken ct)
    {
        try
        {
            // 2.0: o cache do Update usa a mesma trava do Windows Update (instalar, redefinir) e do
            // Reparo: nunca roda junto com eles.
            Job? update = item.Action.Id == Cleanup.UpdateCache ? Jobs.WindowsUpdate : null;
            if (update is not null && !update.TryBegin(Cleanup.UpdateCache, "Limpando o cache do Windows Update...", DateTime.UtcNow))
                return ("não foi possível limpar agora (o Windows Update ou um reparo está rodando; tente quando terminar)", default);
            try
            {
                if (item.Action.RequiresAdmin)
                {
                    AdminResult admin = await App.RunAdminAsync(item.Action.Id);
                    if (admin.Code != AdminCode.Done)
                        return ("não foi possível limpar (" + (admin.Error ?? "motivo desconhecido") + ")", default);
                    // A ação devolve só um código; o resultado ela grava no histórico da máquina.
                    HistoryEntry? done = History.Read(History.MachinePath).FirstOrDefault(h => h.ActionId == item.Action.Id);
                    return (done?.Detail ?? "concluído.", default);
                }

                SweepResult result = await Task.Run(() => item.Target is null
                    ? RecycleBin.Empty(History.UserPath)
                    : Cleanup.Run(item.Target, History.UserPath, DateTime.UtcNow, ct));
                return (Cleanup.Describe(result), result);
            }
            finally { update?.End("Cache do Windows Update limpo."); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return ("não foi possível limpar (" + Failure.Explain(e) + ")", default);
        }
    }

    // A linha da hibernação: como está, o tamanho do arquivo e o botão que desliga (ou liga de novo).
    private void RenderHibernation()
    {
        bool? on = Hibernation.IsEnabled(Microsoft.Win32.Registry.LocalMachine);
        long size = Hibernation.FileSize();
        var button = new Button { Content = on == false ? "Ligar" : "Desligar", IsEnabled = on is not null };
        AutomationProperties.SetName(button, on == false ? "Ligar a hibernação" : "Desligar a hibernação");
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            _hibernationState.Text = on == false
                ? await AdminActions.ConfirmAndRunAsync(this, Hibernation.EnableId, "Ligar a hibernação?", undoData: "desligada") ?? ""
                : await AdminActions.ConfirmAndRunAsync(this, Hibernation.DisableId, "Desligar a hibernação?",
                    extra: Hibernation.Warning(size), undoData: "ligada") ?? "";
            RenderHibernation();
        };
        string detail = on switch
        {
            true => $"Ligada. O arquivo hiberfil.sys ocupa {Format.Bytes(size)}. Desligar libera esse espaço, mas somem a hibernação e o início rápido.",
            false => "Desligada: o arquivo hiberfil.sys não ocupa espaço. Dá para ligar de novo.",
            null => "O Windows não informou se a hibernação está ligada.",
        };
        _hibernation.Children.Clear();
        _hibernation.Children.Add(new Row("\uE708", "Arquivo de hibernação", detail, button));
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => _cancel?.Cancel();

    private void SetBusy(bool busy)
    {
        CleanButton.IsEnabled = !busy;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        foreach (Item item in _items) item.Box.IsEnabled = !busy;
    }
}
