using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Atualizações": aplicativos pelo winget e a lista de pendências do Windows Update.
public sealed partial class UpdatesView : UserControl
{
    private bool _stop; // o usuário pediu para parar depois do aplicativo atual

    public UpdatesView() => InitializeComponent();

    // ---------- Aplicativos ----------

    private async void AppsSearch_Click(object sender, RoutedEventArgs e)
    {
        if (!Winget.IsInstalled)
        {
            AppsState.Text = "O winget não foi encontrado neste PC. Ele vem com o \"Instalador de Aplicativo\", da Microsoft Store.";
            return;
        }

        AppsList.Children.Clear();
        AppsUpgrade.Visibility = Visibility.Collapsed;
        AppsState.Text = "Perguntando ao winget... Pode levar alguns segundos.";
        SetAppsBusy(true);
        try
        {
            WingetList list = await Winget.ListAsync();
            foreach (AppUpgrade app in list.Apps)
            {
                var texts = new StackPanel { Spacing = 2 };
                texts.Children.Add(new TextBlock
                {
                    Text = app.Name,
                    Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
                });
                texts.Children.Add(new TextBlock
                {
                    Text = $"{app.Current} → {app.Available} · {app.Id}",
                    Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
                });
                // Nada vem marcado: o TuneBox só atualiza o que o usuário escolher. Tag guarda o app.
                AppsList.Children.Add(new CheckBox { Content = texts, Tag = app });
            }

            AppsUpgrade.Visibility = list.Apps.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            AppsState.Text = list.Apps.Count switch
            {
                0 when list.ExitCode == 0 => "Nenhum aplicativo com versão nova.",
                0 => $"O winget não respondeu como esperado (código 0x{list.ExitCode:X8}). Confira a internet e tente de novo.",
                1 => "1 aplicativo com versão nova. Marque para atualizar.",
                var n => $"{n} aplicativos com versão nova. Marque os que quer atualizar.",
            };
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            AppsState.Text = "Não foi possível consultar o winget: " + ex.Message;
        }
        finally
        {
            SetAppsBusy(false);
        }
    }

    private async void AppsUpgrade_Click(object sender, RoutedEventArgs e)
    {
        List<CheckBox> chosen = AppsList.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).ToList();
        if (chosen.Count == 0)
        {
            AppsState.Text = "Marque pelo menos um aplicativo.";
            return;
        }

        ActionCatalog.TryGet(ActionCatalog.UpgradeApps, out CatalogAction? action);
        string list = string.Join("\n", chosen.Select(c => (AppUpgrade)c.Tag)
            .Select(a => $"• {a.Name}: {a.Current} → {a.Available}"));
        if (!await Ui.ConfirmAsync(XamlRoot,
                chosen.Count == 1 ? "Atualizar 1 aplicativo?" : $"Atualizar {chosen.Count} aplicativos?",
                action!.Changes + "\n" + list,
                ActionCatalog.Label(action.Risk) + ". Feche antes os aplicativos marcados, para não perder trabalho aberto. Atualizar corrige falhas e brechas; não é promessa de PC mais rápido.",
                action.Undo, "Atualizar"))
            return;

        _stop = false;
        SetAppsBusy(true, upgrading: true);
        var lines = new List<string>();
        try
        {
            for (int i = 0; i < chosen.Count && !_stop; i++)
            {
                var app = (AppUpgrade)chosen[i].Tag;
                AppsState.Text = $"Atualizando {app.Name} ({i + 1} de {chosen.Count})... Não feche o TuneBox.";

                string result;
                try
                {
                    int code = await Winget.UpgradeAsync(app);
                    result = Winget.DescribeExit(code);
                    if (code == 0) AppsList.Children.Remove(chosen[i]); // atualizado: sai da lista
                    History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.UpgradeApps,
                        (code == 0 ? "Atualizou: " : "Tentou atualizar: ") + app.Name,
                        $"{app.Current} → {app.Available}. {result}"));
                }
                catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
                {
                    result = "não foi possível (" + ex.Message + ")";
                }
                lines.Add($"{app.Name}: {result}");
            }
            if (_stop) lines.Add("Parado a pedido. Os aplicativos restantes não foram tocados.");
            AppsState.Text = string.Join("\n", lines);
        }
        finally
        {
            SetAppsBusy(false);
            AppsUpgrade.Visibility = AppsList.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void AppsStop_Click(object sender, RoutedEventArgs e)
    {
        _stop = true;
        AppsStop.IsEnabled = false;
    }

    private void SetAppsBusy(bool busy, bool upgrading = false)
    {
        AppsBusy.IsActive = busy;
        AppsSearch.IsEnabled = !busy;
        AppsUpgrade.IsEnabled = !busy;
        AppsStop.IsEnabled = true;
        AppsStop.Visibility = busy && upgrading ? Visibility.Visible : Visibility.Collapsed;
        foreach (CheckBox box in AppsList.Children.OfType<CheckBox>()) box.IsEnabled = !busy;
    }

    // ---------- Windows ----------

    private async void WindowsSearch_Click(object sender, RoutedEventArgs e)
    {
        WindowsList.Children.Clear();
        WindowsState.Text = "Perguntando ao Windows Update... Pode levar até um minuto.";
        WindowsBusy.IsActive = true;
        WindowsSearch.IsEnabled = false;
        try
        {
            // A consulta é demorada: roda em outra thread para a janela continuar respondendo.
            IReadOnlyList<PendingUpdate> updates = await Task.Run(WindowsUpdates.Search);
            foreach (PendingUpdate update in updates)
                WindowsList.Children.Add(Ui.StatusRow(Ui.Info, update.Title,
                    update.Downloaded ? "Já baixada; falta instalar." : "Ainda não baixada."));
            WindowsState.Text = updates.Count switch
            {
                0 => "O Windows está em dia: nenhuma atualização pendente.",
                1 => "1 atualização pendente. Para instalar, abra o Windows Update.",
                var n => $"{n} atualizações pendentes. Para instalar, abra o Windows Update.",
            };
        }
        // COMException: o Windows Update respondeu com erro (sem internet, serviço parado...).
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            WindowsState.Text = "Não foi possível consultar o Windows Update: " + ex.Message;
        }
        finally
        {
            WindowsBusy.IsActive = false;
            WindowsSearch.IsEnabled = true;
        }
    }

    private async void OpenWindowsUpdate_Click(object sender, RoutedEventArgs e)
    {
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:windowsupdate"));
    }
}
