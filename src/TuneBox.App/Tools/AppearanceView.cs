using System.Diagnostics;
using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "Aparência e uso": um interruptor por ajuste (barra de tarefas, menus, relógio, mouse,
// tela azul). Sem XAML: é montada aqui mesmo. Ligado = o ajuste do TuneBox está aplicado.
internal sealed class AppearanceView : UserControl
{
    private readonly TextBlock _state = Ui.State();

    public AppearanceView()
    {
        try
        {
            List<Card> cards = Tweaks.AppearanceGroups.Select(g => Card.Of(g.Title, g.Ids.Select(CreateRow))).ToList();
            cards.Add(Card.Of("Atalhos",
            [
                new Row("\uE72C", "Reiniciar o Explorador", "A barra some por alguns segundos",
                    Ui.Button("Reiniciar", RestartExplorer, "Reiniciar o Explorador")),
                // Widgets: só abre as Configurações (não muda nada, por isso sem confirmação).
                new Row("\uF0E2", "Widgets", "Desligue na tela do Windows",
                    Ui.Button("Abrir", OpenWidgets, "Abrir: " + Tweaks.WidgetsShortcut.Name)),
            ]));
            // O primeiro cartão (a barra de tarefas) à esquerda; os outros à direita.
            Content = Ui.Page(_state, new CardColumns(cards.Take(1), cards.Skip(1)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            _state.Text = "Não foi possível ler os ajustes: " + Failure.Explain(e);
            Content = _state;
        }
        if (!App.IsAdmin && _state.Text.Length == 0)
            _state.Text = "O ajuste do PC todo só muda com o TuneBox aberto como administrador.";
    }

    private UIElement CreateRow(string id) =>
        TweakRows.Create(this, Tweaks.Appearance.First(t => t.Id == id), showFeature: false, text => _state.Text = text);

    private async void OpenWidgets() => _state.Text = await ShortcutsView.OpenAsync(Tweaks.WidgetsShortcut);

    // Fecha o Explorador; o próprio Windows o abre de novo em seguida (é o que acontece quando ele cai).
    private async void RestartExplorer()
    {
        ActionCatalog.TryGet(ActionCatalog.RestartExplorer, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(XamlRoot, "Reiniciar o Explorador?", action!.What + "\n" + action.Changes,
                "É seguro.", action.Undo, "Reiniciar"))
            return;
        try
        {
            foreach (Process p in Process.GetProcessesByName("explorer"))
                using (p) p.Kill();
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.RestartExplorer, "Reiniciou o Explorador", action.Changes));
            _state.Text = "Explorador reiniciado. A barra de tarefas volta em alguns segundos.";
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException)
        {
            _state.Text = "Não foi possível reiniciar o Explorador: " + Failure.Explain(e);
        }
    }
}
