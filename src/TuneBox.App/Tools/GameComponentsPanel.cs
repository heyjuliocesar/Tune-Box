using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, na tela Atualizações: marcar e instalar os componentes que os jogos pedem. Usa a mesma
// trava (Jobs.AppUpgrade) e o mesmo caminho pela conta comum de "Atualizar aplicativos".
internal sealed class GameComponentsPanel : UserControl
{
    private readonly Job _job = Jobs.AppUpgrade;
    private readonly StackPanel _boxes = new() { Spacing = 10 };
    private readonly Button _all = new() { Content = "Marcar todos" };
    private readonly Button _install = new() { Content = "Instalar os marcados" };

    public GameComponentsPanel()
    {
        foreach (GameComponent c in GameComponents.All)
        {
            var texts = new StackPanel { Spacing = 2 };
            texts.Children.Add(new TextBlock { Text = c.Name, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] });
            texts.Children.Add(new TextBlock { Text = c.What, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] });
            var box = new CheckBox { Content = texts, Tag = c };
            AutomationProperties.SetName(box, c.Name);
            box.Checked += (_, _) => Render();
            box.Unchecked += (_, _) => Render();
            _boxes.Children.Add(box);
        }
        _all.Click += (_, _) =>
        {
            bool all = Boxes.All(b => b.IsChecked == true);
            foreach (CheckBox b in Boxes) b.IsChecked = !all;
        };
        _install.Click += async (_, _) => await InstallAsync();

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        buttons.Children.Add(_all);
        buttons.Children.Add(_install);
        var page = new StackPanel { Spacing = 12 };
        page.Children.Add(new TextBlock { Text = "Componentes de jogos", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        page.Children.Add(new TextBlock
        {
            Text = "Peças da Microsoft que muitos jogos pedem para abrir. Instale quando um jogo reclamar de um arquivo que falta " +
                   "(por exemplo, um nome terminado em .dll). Não deixa os jogos mais rápidos. O que já está em dia fica como está.",
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });
        page.Children.Add(buttons);
        page.Children.Add(_boxes);
        Content = page;
        Loaded += (_, _) => { _job.Changed += Render; Render(); };
        Unloaded += (_, _) => _job.Changed -= Render;
    }

    private IEnumerable<CheckBox> Boxes => _boxes.Children.OfType<CheckBox>();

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
        bool common = GameComponents.ViaCommonAccount(App.IsAdmin, App.SameAccount);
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
                    int code = common ? await Winget.InstallUnelevatedAsync(c.Id) : await Winget.InstallAsync(c.Id);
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
