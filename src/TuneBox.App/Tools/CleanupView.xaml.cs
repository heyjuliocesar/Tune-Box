using Microsoft.UI.Xaml;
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

    public CleanupView()
    {
        InitializeComponent();

        // A ordem da tela: do mais inofensivo para o que pede mais cuidado.
        string[] order = [Cleanup.UserTemp, Cleanup.CrashDumps, Cleanup.ShaderCache,
            ActionCatalog.CleanRecycleBin, Cleanup.WindowsTemp];
        foreach (string id in order)
        {
            ActionCatalog.TryGet(id, out CatalogAction? action);
            _items.Add(CreateItem(action!));
        }

        Loaded += (_, _) => MeasureItems();
        // Saiu da tela no meio de uma limpeza: para de apagar.
        Unloaded += (_, _) => _cancel?.Cancel();
    }

    private Item CreateItem(CatalogAction action)
    {
        var size = new TextBlock { Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] };
        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(new TextBlock
        {
            Text = action.Name + (action.RequiresAdmin ? " (pede administrador)" : ""),
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
        });
        texts.Children.Add(new TextBlock
        {
            Text = action.What,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });
        texts.Children.Add(size);

        var box = new CheckBox
        {
            Content = texts,
            // Já vem marcado só o que é seguro e não pede administrador.
            IsChecked = action.Risk == Risk.Safe && !action.RequiresAdmin,
        };
        Items.Children.Add(box);

        return new Item
        {
            Action = action,
            Target = Cleanup.Targets.FirstOrDefault(t => t.ActionId == action.Id),
            Box = box,
            Size = size,
        };
    }

    // Mede cada item sem apagar nada. É a mesma varredura da limpeza, com delete = false.
    private async void MeasureItems()
    {
        DateTime cutoff = DateTime.UtcNow - Cleanup.MinAge;
        foreach (Item item in _items)
        {
            if (item.Action.RequiresAdmin)
            {
                // Sem administrador o Windows não deixa nem listar esta pasta.
                item.Found = null;
                item.Size.Text = "O tamanho só aparece depois de limpar: a pasta só abre para administrador.";
                continue;
            }

            item.Size.Text = "Medindo...";
            item.Found = await Task.Run(() => item.Target is null
                ? RecycleBin.Query()
                : Cleanup.Sweep(item.Target.Folder, cutoff, delete: false));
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
        if (chosen.Any(i => i.Action.RequiresAdmin))
            risks.Add("Um dos itens vai pedir a permissão de administrador do Windows.");

        if (!await Ui.ConfirmAsync(XamlRoot, "Apagar estes arquivos?", what, string.Join(" ", risks),
                chosen[0].Action.Undo, "Apagar"))
            return;

        _cancel = new CancellationTokenSource();
        SetBusy(true);
        var lines = new List<string>();
        var total = new SweepResult();
        try
        {
            // Primeiro o que roda como usuário comum; o item de administrador fica por último.
            foreach (Item item in chosen.OrderBy(i => i.Action.RequiresAdmin))
            {
                if (_cancel.IsCancellationRequested) break;
                State.Text = $"Limpando: {item.Action.Name}...";
                (string line, SweepResult result) = await CleanAsync(item, _cancel.Token);
                lines.Add($"{item.Action.Name}: {line}");
                total += result;
            }

            if (_cancel.IsCancellationRequested)
                lines.Add("Cancelado. O que já tinha sido apagado continua apagado.");
            lines.Add($"Total liberado: {Format.Bytes(total.Bytes)}.");
            State.Text = string.Join("\n", lines);
        }
        finally
        {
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
            if (item.Action.RequiresAdmin)
            {
                int? code = await HelperLauncher.RunAsync(item.Action.Id);
                if (code is null)
                    return ("você não autorizou o administrador; nada foi tocado.", default);
                if (code != HelperExit.Done)
                    return ("o ajudante não conseguiu terminar.", default);
                // O ajudante devolve só um código; o resultado ele grava no histórico da máquina.
                HistoryEntry? done = History.Read(History.MachinePath).FirstOrDefault(h => h.ActionId == item.Action.Id);
                return (done?.Detail ?? "concluído.", default);
            }

            SweepResult result = await Task.Run(() => item.Target is null
                ? RecycleBin.Empty(History.UserPath)
                : Cleanup.Run(item.Target, History.UserPath, DateTime.UtcNow, ct));
            return (Cleanup.Describe(result), result);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return ("não foi possível limpar (" + e.Message + ")", default);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => _cancel?.Cancel();

    private void SetBusy(bool busy)
    {
        Busy.IsActive = busy;
        CleanButton.IsEnabled = !busy;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        foreach (Item item in _items) item.Box.IsEnabled = !busy;
    }
}
