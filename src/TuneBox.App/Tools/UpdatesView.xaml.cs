using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Atualizações": aplicativos pelo winget e a lista de pendências do Windows Update.
//
// A rodada de atualização pode durar minutos. O estado dela (rodando, texto, pedido de parar)
// mora em Jobs.AppUpgrade, fora da tela: sair e voltar não deixa começar outra rodada, e o
// botão "Parar depois deste" continua valendo para a rodada que já estava em andamento.
public sealed partial class UpdatesView : UserControl
{
    private readonly Job _job = Jobs.AppUpgrade;
    private bool _searching; // a busca no winget é só leitura e pertence a esta tela

    public UpdatesView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _job.Changed += RenderJob;
            RenderJob();
        };
        Unloaded += (_, _) => _job.Changed -= RenderJob;
    }

    // ---------- Aplicativos ----------

    private async void AppsSearch_Click(object sender, RoutedEventArgs e)
    {
        if (!Winget.IsInstalled)
        {
            AppsState.Text = "O winget não foi encontrado neste PC. Ele vem com o \"Instalador de Aplicativo\", da Microsoft Store.";
            return;
        }

        AppsList.Children.Clear();
        AppsState.Text = "Perguntando ao winget... Pode levar alguns segundos.";
        _searching = true;
        RenderButtons();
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
            _searching = false;
            RenderButtons();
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

        // TryBegin é quem garante "uma rodada por vez": devolve false se já houver uma em andamento.
        if (!_job.TryBegin(ActionCatalog.UpgradeApps, "Preparando...", DateTime.UtcNow))
            return;

        var lines = new List<string>();
        try
        {
            for (int i = 0; i < chosen.Count && !_job.StopRequested; i++)
            {
                var app = (AppUpgrade)chosen[i].Tag;
                _job.Report($"Atualizando {app.Name} ({i + 1} de {chosen.Count})... Não feche o TuneBox.");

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
            if (_job.StopRequested) lines.Add("Parado a pedido. Os aplicativos restantes não foram tocados.");
        }
        finally
        {
            // Roda mesmo que o usuário tenha saído da tela: o resultado fica guardado na ficha.
            _job.End(string.Join("\n", lines));
        }
    }

    private void AppsStop_Click(object sender, RoutedEventArgs e) => _job.RequestStop();

    // A ficha mudou (ou a tela acabou de abrir): mostra o texto dela e acerta os botões.
    private void RenderJob()
    {
        // Key null = nenhuma rodada aconteceu desde que o app abriu: não há o que mostrar.
        if (_job.Key is not null) AppsState.Text = _job.State;
        RenderButtons();
    }

    // Os botões dependem de duas coisas: a busca desta tela e a rodada guardada na ficha.
    private void RenderButtons()
    {
        bool busy = _searching || _job.Running;
        List<CheckBox> boxes = AppsList.Children.OfType<CheckBox>().ToList();

        AppsBusy.IsActive = busy;
        AppsSearch.IsEnabled = !busy;
        AppsUpgrade.IsEnabled = !busy;
        AppsUpgrade.Visibility = boxes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AppsStop.Visibility = _job.Running ? Visibility.Visible : Visibility.Collapsed;
        AppsStop.IsEnabled = !_job.StopRequested; // depois de pedido, não há mais o que clicar
        foreach (CheckBox box in boxes) box.IsEnabled = !busy;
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
