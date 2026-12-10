using System.Diagnostics;
using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "Aparência e uso": um interruptor por ajuste (barra de tarefas, menus, relógio, mouse,
// tela azul). Sem XAML: é montada aqui mesmo. Ligado = o ajuste do TuneBox está aplicado.
internal sealed class AppearanceView : UserControl
{
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _list = new() { Spacing = 14 };

    public AppearanceView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        var restart = new Button { Content = "Reiniciar o Explorador" };
        restart.Click += (_, _) => RestartExplorer();

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Text = "Cada interruptor muda o jeito do Windows, não a velocidade do PC. Desligado é como o Windows vem de fábrica, " +
                   "e tudo volta pelo Histórico." + (App.IsAdmin ? "" : " Os ajustes do PC inteiro pedem o TuneBox aberto como administrador."),
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            TextWrapping = TextWrapping.Wrap,
        });
        page.Children.Add(_state);
        page.Children.Add(_list);
        // Widgets: só abre as Configurações (não muda nada, por isso sem confirmação).
        var widgets = new Button { Content = "Abrir as Configurações" };
        AutomationProperties.SetName(widgets, "Abrir: " + Tweaks.WidgetsShortcut.Name);
        widgets.Click += async (_, _) => _state.Text = await ShortcutsView.OpenAsync(Tweaks.WidgetsShortcut);
        page.Children.Add(Ui.ActionRow(Tweaks.WidgetsShortcut.Name, Tweaks.WidgetsShortcut.What, widgets, wrap: true));
        page.Children.Add(Ui.ActionRow("Reiniciar o Explorador",
            "O menu do botão direito completo só aparece depois disso. A barra de tarefas some por alguns segundos.", restart, wrap: true));
        Content = page;

        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        _list.Children.Clear();
        try
        {
            foreach (Tweak tweak in Tweaks.Appearance)
                _list.Children.Add(TweakRows.Create(this, tweak, showFeature: false, text => _state.Text = text));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            _state.Text = "Não foi possível ler os ajustes: " + Failure.Explain(e);
        }
    }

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
