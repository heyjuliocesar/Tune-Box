using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Atualizações": aplicativos pelo winget e as atualizações do Windows (listar e instalar).
//
// A rodada de atualização pode durar minutos. O estado dela (rodando, texto, pedido de parar)
// mora em Jobs.AppUpgrade, fora da tela: sair e voltar não deixa começar outra rodada, e o
// botão "Parar depois deste" continua valendo para a rodada que já estava em andamento.
public sealed partial class UpdatesView : UserControl
{
    private readonly Job _job = Jobs.AppUpgrade;
    private bool _searching; // a busca no winget é só leitura e pertence a esta tela
    private bool _offerAdmin; // a última rodada, pela conta comum, deixou algum app sem atualizar

    // A instalação das atualizações do Windows, feita por uma ação de administrador. Também mora fora da tela.
    private readonly Job _windowsJob = Jobs.WindowsUpdate;
    private bool _windowsSearching;
    private int _installable;                                    // quantas a última busca achou para instalar
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _progress; // a cada 2 s, relê o relatório

    public UpdatesView()
    {
        InitializeComponent();
        Ui.HideWhenEmpty(AppsState, WindowsState);
        // Um painel de progresso para cada parte, logo acima da lista dela.
        StackPanel page = Root; // o painel de fora da tela, nomeado no XAML
        page.Children.Insert(page.Children.IndexOf(AppsList), new JobPanel(_job));
        page.Children.Insert(page.Children.IndexOf(WindowsList), new JobPanel(_windowsJob));
        // 2.0: os componentes de jogos ficam logo depois da lista de aplicativos.
        page.Children.Insert(page.Children.IndexOf(AppsList) + 1, new GameComponentsPanel());

        _progress = DispatcherQueue.CreateTimer();
        _progress.Interval = TimeSpan.FromSeconds(2);
        _progress.Tick += (_, _) => ShowWindowsProgress();

        Loaded += (_, _) =>
        {
            _job.Changed += RenderJob;
            _windowsJob.Changed += RenderWindows;
            RenderJob();
            RenderWindows();
        };
        Unloaded += (_, _) =>
        {
            _job.Changed -= RenderJob;
            _windowsJob.Changed -= RenderWindows;
            _progress.Stop();
        };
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
        _offerAdmin = false;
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
                var box = new CheckBox { Content = texts, Tag = app };
                // Marcar ou desmarcar muda o texto do botão "Marcar todos".
                box.Checked += (_, _) => RenderButtons();
                box.Unchecked += (_, _) => RenderButtons();
                AppsList.Children.Add(box);
            }

            AppsState.Text = list.Apps.Count switch
            {
                0 when list.ExitCode == 0 => "Nenhum aplicativo com versão nova: está tudo em dia.",
                0 => $"O winget não respondeu como esperado (código 0x{list.ExitCode:X8}). Confira a internet e tente de novo.",
                1 => "1 aplicativo com versão nova. Marque para atualizar: o TuneBox baixa e instala sozinho.",
                var n => $"{n} aplicativos com versão nova. Marque os que quer (ou \"Marcar todos\"): o TuneBox baixa e instala sozinho, um por vez.",
            };
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            AppsState.Text = "Não foi possível consultar o winget: " + Failure.Explain(ex);
        }
        finally
        {
            _searching = false;
            RenderButtons();
        }
    }

    // Marca todos; se já estiverem todos marcados, desmarca todos.
    private void AppsAll_Click(object sender, RoutedEventArgs e)
    {
        List<CheckBox> boxes = AppsList.Children.OfType<CheckBox>().ToList();
        bool all = boxes.All(c => c.IsChecked == true);
        foreach (CheckBox box in boxes) box.IsChecked = !all;
    }

    private async void AppsUpgrade_Click(object sender, RoutedEventArgs e) => await UpgradeAsync(asAdmin: false);

    // Só aparece depois de uma rodada pela conta comum em que algum app não atualizou.
    private async void AppsRetry_Click(object sender, RoutedEventArgs e) => await UpgradeAsync(asAdmin: true);

    // Uma rodada de atualização. O TuneBox roda como administrador, mas alguns instaladores só
    // funcionam na conta comum: por isso a rodada normal chama o winget pela conta comum
    // (asAdmin = false) e a de "tentar de novo" chama direto, como administrador.
    private async Task UpgradeAsync(bool asAdmin)
    {
        bool common = Winget.ViaCommonAccount(App.IsAdmin, asAdmin, App.SameAccount); // pela área de trabalho
        List<CheckBox> chosen = AppsList.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).ToList();
        if (chosen.Count == 0)
        {
            AppsState.Text = "Marque pelo menos um aplicativo.";
            return;
        }

        if (_job.Blocked) { AppsState.Text = Jobs.BusyText; return; }
        ActionCatalog.TryGet(ActionCatalog.UpgradeApps, out CatalogAction? action);
        string list = string.Join("\n", chosen.Select(c => (AppUpgrade)c.Tag)
            .Select(a => $"• {a.Name}: {a.Current} → {a.Available}"));
        if (!await Ui.ConfirmAsync(XamlRoot,
                chosen.Count == 1 ? "Atualizar 1 aplicativo?" : $"Atualizar {chosen.Count} aplicativos?",
                action!.Changes + (common
                    ? " Cada instalador roda pela sua conta comum, como se você mesmo o abrisse; se ele precisar de administrador, o Windows pergunta."
                    : asAdmin ? " Desta vez cada instalador roda como administrador."
                    : App.IsAdmin ? " Cada instalador roda como administrador: o TuneBox abriu com outra conta, e o caminho pela sua conta comum não funciona nesse caso." : "") + "\n" + list,
                ActionCatalog.Label(action.Risk) + ". Feche antes os aplicativos marcados, para não perder trabalho aberto. Atualizar corrige falhas e brechas; não é promessa de PC mais rápido.",
                action.Undo, "Atualizar"))
            return;

        // TryBegin é quem garante "uma rodada por vez": devolve false se já houver uma em andamento.
        if (!_job.TryBegin(ActionCatalog.UpgradeApps, "Preparando...", DateTime.UtcNow))
            return;

        AppsState.Text = "";
        var lines = new List<string>();
        bool allOk = true;
        try
        {
            for (int i = 0; i < chosen.Count && !_job.StopRequested; i++)
            {
                var app = (AppUpgrade)chosen[i].Tag;
                // A porcentagem é a dos aplicativos já terminados: é um número de verdade.
                _job.Report($"Atualizando {app.Name} ({i + 1} de {chosen.Count})... Não feche o TuneBox.",
                    i * 100 / chosen.Count);

                string result;
                try
                {
                    int code = common ? await Winget.UpgradeUnelevatedAsync(app) : await Winget.UpgradeAsync(app);
                    result = Winget.DescribeExit(code);
                    if (code != 0) allOk = false;
                    if (code == 0) AppsList.Children.Remove(chosen[i]); // atualizado: sai da lista
                    History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.UpgradeApps,
                        (code == 0 ? "Atualizou: " : "Tentou atualizar: ") + app.Name,
                        $"{app.Current} → {app.Available}. {result}"));
                }
                catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
                {
                    result = "não foi possível (" + Failure.Explain(ex) + ")";
                    allOk = false;
                }
                lines.Add($"{app.Name}: {result}");
            }
            if (_job.StopRequested) lines.Add("Parado a pedido. Os aplicativos restantes não foram tocados.");
            // Falhou pela conta comum: o mesmo instalador pode funcionar como administrador.
            _offerAdmin = common && !allOk;
            if (_offerAdmin) lines.Add("Os que não atualizaram continuam na lista. Se quiser, marque-os e use \"Tentar de novo como administrador\".");
        }
        finally
        {
            // Roda mesmo que o usuário tenha saído da tela: o resultado fica guardado na ficha.
            _job.End(string.Join("\n", lines), allOk);
        }
    }

    private void AppsStop_Click(object sender, RoutedEventArgs e) => _job.RequestStop();

    // A ficha mudou (ou a tela acabou de abrir): mostra o texto dela e acerta os botões.
    private void RenderJob()
    {
        // Key null = nenhuma rodada aconteceu desde que o app abriu: não há o que mostrar.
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
        AppsAll.Visibility = AppsUpgrade.Visibility;
        AppsAll.IsEnabled = !busy;
        AppsAll.Content = boxes.Count > 0 && boxes.All(c => c.IsChecked == true) ? "Desmarcar todos" : "Marcar todos";
        AppsRetry.Visibility = _offerAdmin && boxes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AppsRetry.IsEnabled = !busy;
        AppsStop.Visibility = _job.Running ? Visibility.Visible : Visibility.Collapsed;
        AppsStop.IsEnabled = !_job.StopRequested; // depois de pedido, não há mais o que clicar
        foreach (CheckBox box in boxes) box.IsEnabled = !busy;
    }

    // ---------- Windows ----------

    private async void WindowsSearch_Click(object sender, RoutedEventArgs e)
    {
        WindowsList.Children.Clear();
        WindowsState.Text = "Perguntando ao Windows Update... Pode levar até um minuto.";
        _installable = 0;
        _windowsSearching = true;
        RenderWindowsButtons();
        try
        {
            // A consulta é demorada: roda em outra thread para a janela continuar respondendo.
            IReadOnlyList<PendingUpdate> updates = await Task.Run(WindowsUpdates.Search);
            foreach (PendingUpdate update in updates)
                WindowsList.Children.Add(Ui.StatusRow(Ui.Info, update.Title,
                    (update.Downloaded ? "Já baixada; falta instalar." : "Ainda não baixada.")
                    + (update.WillInstall ? " O TuneBox instala." : " Fica para o Windows Update (driver, opcional ou pede uma resposta sua).")));
            _installable = updates.Count(u => u.WillInstall);
            WindowsState.Text = (updates.Count, _installable) switch
            {
                (0, _) => "O Windows está em dia: nenhuma atualização pendente.",
                (1, 0) => "1 atualização pendente. Ela fica para o Windows Update.",
                (var n, 0) => $"{n} atualizações pendentes. Elas ficam para o Windows Update.",
                (1, _) => "1 atualização pendente. O TuneBox pode instalar.",
                (var n, var i) when n == i => $"{n} atualizações pendentes. O TuneBox pode instalar todas.",
                (var n, var i) => $"{n} atualizações pendentes. O TuneBox pode instalar {i}; as outras ficam para o Windows Update.",
            };
        }
        // COMException: o Windows Update respondeu com erro (sem internet, serviço parado...).
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            WindowsState.Text = "Não foi possível consultar o Windows Update: " + Failure.Explain(ex);
        }
        finally
        {
            _windowsSearching = false;
            RenderWindowsButtons();
        }
    }

    private async void WindowsInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_windowsJob.Running) return;
        if (_windowsJob.Blocked) { WindowsState.Text = Jobs.BusyText; return; }
        ActionCatalog.TryGet(WindowsUpdates.ActionId, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(XamlRoot,
                _installable == 1 ? "Instalar 1 atualização do Windows?" : $"Instalar {_installable} atualizações do Windows?",
                action!.Changes,
                ActionCatalog.Label(action.Risk) + ". Depois de começar, deixe terminar: não feche o TuneBox nem desligue o PC. Salve o que estiver aberto, porque o Windows pode pedir para reiniciar no fim. Atualizar corrige falhas e brechas; não é promessa de PC mais rápido.",
                action.Undo, "Instalar"))
            return;

        // TryBegin é quem garante "uma instalação por vez".
        if (!_windowsJob.TryBegin(WindowsUpdates.ActionId, "Começando... Não feche o TuneBox.", DateTime.UtcNow))
            return;
        WindowsState.Text = "";

        AdminResult admin = await App.RunAdminAsync(WindowsUpdates.ActionId);
        string result = admin.Code == AdminCode.Done
            // A ação devolve só um código; o resumo ela grava no histórico da máquina.
            ? History.Read(History.MachinePath).FirstOrDefault(h => h.ActionId == WindowsUpdates.ActionId)?.Detail ?? "Concluído."
            : "Não foi possível instalar: " + (admin.Error ?? "motivo desconhecido");
        // Roda mesmo que o usuário tenha saído da tela: o resultado fica na ficha.
        _installable = 0; // a lista mostrada ficou velha: é preciso procurar de novo
        _windowsJob.End(result, ok: admin.Code == AdminCode.Done);
    }

    // A ficha da instalação mudou (ou a tela acabou de abrir).
    private void RenderWindows()
    {
        if (_windowsJob.Running) _progress.Start(); else _progress.Stop();
        RenderWindowsButtons();
    }

    private void RenderWindowsButtons()
    {
        bool busy = _windowsSearching || _windowsJob.Running;
        WindowsBusy.IsActive = busy;
        WindowsSearch.IsEnabled = !busy;
        WindowsInstall.IsEnabled = !busy;
        WindowsInstall.Visibility = _installable > 0 ? Visibility.Visible : Visibility.Collapsed;
        WindowsInstall.Content = _installable == 1 ? "Instalar 1 atualização" : $"Instalar {_installable} atualizações";
    }

    // Enquanto instala: a etapa é a última linha escrita no relatório.
    private void ShowWindowsProgress() => Jobs.ReportFromLog(_windowsJob);

    private async void OpenWindowsUpdate_Click(object sender, RoutedEventArgs e)
    {
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:windowsupdate"));
    }
}
