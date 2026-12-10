using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, na tela Atualizações: marcar e instalar os componentes que os jogos pedem. Usa a mesma
// trava (Jobs.AppUpgrade) e o mesmo caminho de "Atualizar aplicativos".
internal sealed class GameComponentsPanel : UserControl
{
    private readonly Job _job = Jobs.AppUpgrade;
    private readonly RowList _boxes = new();
    private readonly Button _all = new() { Content = "Marcar todos" };
    private readonly Button _install = new() { Content = "Instalar os marcados" };

    public GameComponentsPanel()
    {
        foreach (GameComponent c in GameComponents.All)
        {
            var box = new CheckBox { Tag = c };
            box.Checked += (_, _) => Render();
            box.Unchecked += (_, _) => Render();
            _boxes.Children.Add(new Row("\uE7FC", c.Name, c.What, box));
        }
        _all.Click += (_, _) =>
        {
            bool all = Boxes.All(b => b.IsChecked == true);
            foreach (CheckBox b in Boxes) b.IsChecked = !all;
        };
        _install.Click += async (_, _) => await InstallAsync();

        Content = new Card("Componentes de jogos",
            Ui.Note("Peças da Microsoft que muitos jogos pedem para abrir. Instale quando um jogo reclamar de um arquivo que falta (.dll). Não deixa os jogos mais rápidos."),
            Ui.Bar(_all, _install), _boxes);
        Loaded += (_, _) => { _job.Changed += Render; Render(); };
        Unloaded += (_, _) => _job.Changed -= Render;
    }

    private IEnumerable<CheckBox> Boxes => _boxes.Children.OfType<Row>().Select(r => r.Box).OfType<CheckBox>();

    private void Render()
    {
        bool busy = _job.Running;
        _all.Content = Boxes.All(b => b.IsChecked == true) ? "Desmarcar todos" : "Marcar todos";
        _all.IsEnabled = _install.IsEnabled = !busy;
        foreach (CheckBox b in Boxes) b.IsEnabled = !busy;
    }

    private async Task InstallAsync()
    {
        List<GameComponent> chosen = Boxes.Where(b => b.IsChecked == true).Select(b => (GameComponent)b.Tag).ToList();
        if (chosen.Count == 0 || _job.Blocked || !Winget.IsInstalled) return;
        ActionCatalog.TryGet(GameComponents.ActionId, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(XamlRoot,
                chosen.Count == 1 ? "Instalar 1 componente?" : $"Instalar {chosen.Count} componentes?",
                action!.Changes + "\n" + string.Join("\n", chosen.Select(c => "• " + c.Name)),
                ActionCatalog.Label(action.Risk) + ". Usa a internet para baixar da Microsoft.",
                action.Undo, "Instalar"))
            return;
        if (!_job.TryBegin(GameComponents.ActionId, "Preparando...", DateTime.UtcNow)) return;

        var lines = new List<string>();
        bool allOk = true;
        try
        {
            for (int i = 0; i < chosen.Count && !_job.StopRequested; i++)
            {
                GameComponent c = chosen[i];
                _job.Report($"Instalando {c.Name} ({i + 1} de {chosen.Count})... Não feche o TuneBox.", i * 100 / chosen.Count);
                string result;
                try
                {
                    (int code, _) = await Winget.InstallAsync(c.Id, App.IsAdmin && App.SameAccount,
                        () => _job.Report($"{c.Name} não aceita administrador: rodando pela sua conta comum...", i * 100 / chosen.Count));
                    result = GameComponents.DescribeExit(code);
                    allOk &= GameComponents.Succeeded(code);
                    History.Append(History.UserPath, HistoryEntry.New(GameComponents.ActionId,
                        (GameComponents.Succeeded(code) ? "Instalou: " : "Tentou instalar: ") + c.Name, result));
                }
                catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
                {
                    result = "não foi possível (" + Failure.Explain(ex) + ")";
                    allOk = false;
                }
                lines.Add($"{c.Name}: {result}");
            }
        }
        finally
        {
            _job.End(string.Join("\n", lines), allOk);
        }
    }
}
