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

    // A instalação das atualizações do Windows, feita por uma ação de administrador. Também mora fora da tela.
    private readonly Job _windowsJob = Jobs.WindowsUpdate;
    private bool _windowsSearching;
    private int _installable;                                    // quantas a última busca achou para instalar
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _progress; // a cada 2 s, relê o relatório

    public UpdatesView()
    {
        InitializeComponent();
        Ui.HideWhenEmpty(AppsState, WindowsState);
        // Um painel de progresso para cada parte, logo acima do cartão dela.
        StackPanel page = Root; // o painel de fora da tela, nomeado no XAML
        page.Children.Insert(page.Children.IndexOf(AppsCard), new JobPanel(_job));
        page.Children.Insert(page.Children.IndexOf(WindowsCard), new JobPanel(_windowsJob));
        // 2.0: os componentes de jogos ficam logo depois da lista de aplicativos.
        page.Children.Insert(page.Children.IndexOf(AppsCard) + 1, new GameComponentsPanel());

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
        AppsState.Text = "Perguntando ao winget... Pode levar alguns segundos.";
        _searching = true;
        RenderButtons();
        try
        {
            WingetList list = await Winget.ListAsync();
            foreach (AppUpgrade app in list.Apps)
            {
                // Nada vem marcado: o TuneBox só atualiza o que o usuário escolher. Tag guarda o app.
                var box = new CheckBox { Tag = app };
                // Marcar ou desmarcar muda o texto do botão "Marcar todos".
                box.Checked += (_, _) => RenderButtons();
                box.Unchecked += (_, _) => RenderButtons();
                AppsList.Children.Add(new Row("\uE71D", app.Name, $"{app.Current} → {app.Available}", box));
            }

            Ui.ShowResult(AppsState, list.Apps.Count switch
            {
                0 when list.ExitCode == 0 => "Nenhum aplicativo com versão nova: está tudo em dia.",
                0 => WingetErrors.ExplainList(list.ExitCode),
                1 => "1 aplicativo com versão nova. Marque para atualizar: o TuneBox baixa e instala sozinho.",
                var n => $"{n} aplicativos com versão nova. Marque os que quer (ou \"Marcar todos\"): o TuneBox baixa e instala sozinho, um por vez.",
            });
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

    // As caixas de marcar da lista, uma por linha.
    private List<CheckBox> Boxes => AppsList.Children.OfType<Row>().Select(r => r.Box).OfType<CheckBox>().ToList();

    // Marca todos; se já estiverem todos marcados, desmarca todos.
    private void AppsAll_Click(object sender, RoutedEventArgs e)
    {
        List<CheckBox> boxes = Boxes;
        bool all = boxes.All(c => c.IsChecked == true);
        foreach (CheckBox box in boxes) box.IsChecked = !all;
    }

    // Uma rodada de atualização. Cada instalador roda com a permissão que o TuneBox já tem; só o
    // que recusa administrador roda pela conta comum, com aviso (ver Winget.AdminFirstAsync).
    private async void AppsUpgrade_Click(object sender, RoutedEventArgs e)
    {
        List<CheckBox> chosen = Boxes.Where(c => c.IsChecked == true).ToList();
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
                action!.Changes + (App.IsAdmin
                    ? " Os instaladores rodam como administrador, sem novos pedidos do Windows. Se algum não aceitar, ele roda pela sua conta comum e o TuneBox avisa."
                    : " O TuneBox está sem administrador: o Windows pode pedir permissão para cada instalador.") + "\n" + list,
                ActionCatalog.Label(action.Risk) + ". Feche antes os aplicativos marcados, para não perder trabalho aberto. Atualizar corrige falhas e brechas; não é promessa de PC mais rápido.",
                action.Undo, "Atualizar"))
            return;

        // TryBegin é quem garante "uma rodada por vez": devolve false se já houver uma em andamento.
        if (!_job.TryBegin(ActionCatalog.UpgradeApps, "Preparando...", DateTime.UtcNow))
            return;

        AppsState.Text = "";
        // As falhas vêm primeiro no resultado: são elas que pedem alguma coisa de quem lê.
        var lines = new List<string>();
        var failed = new List<string>();
        try
        {
            for (int i = 0; i < chosen.Count && !_job.StopRequested; i++)
            {
                CheckBox box = chosen[i];
                var app = (AppUpgrade)box.Tag;
                // A porcentagem é a dos aplicativos já terminados: é um número de verdade.
                _job.Report($"Atualizando {app.Name} ({i + 1} de {chosen.Count})... Não feche o TuneBox.",
                    i * 100 / chosen.Count);

                string result;
                bool ok = false;
                try
                {
                    (int code, bool common) = await Winget.UpgradeAsync(app, App.IsAdmin, App.IsAdmin && App.SameAccount,
                        () => _job.Report($"{app.Name} não aceita administrador: rodando pela sua conta comum...", i * 100 / chosen.Count));
                    ok = WingetErrors.Succeeded(WingetStep.Update, code);
                    result = WingetErrors.Explain(WingetStep.Update, code) + (ok && common ? " Rodou pela sua conta comum." : "");
                    Row row = AppsList.Children.OfType<Row>().First(r => r.Box == box);
                    if (ok) AppsList.Children.Remove(row); // atualizado: sai da lista
                    else if (code == WingetErrors.OtherTechnology) OfferReinstall(row, app);
                    History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.UpgradeApps,
                        (ok ? "Atualizou: " : "Tentou atualizar: ") + app.Name,
                        $"{app.Current} → {app.Available}. {result}"));
                }
                catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
                {
                    result = "não foi possível. " + Failure.Explain(ex);
                }
                (ok ? lines : failed).Add($"{app.Name}: {result}");
            }
            if (_job.StopRequested) lines.Add("Parado a pedido. Os aplicativos restantes não foram tocados.");
        }
        finally
        {
            // Roda mesmo que o usuário tenha saído da tela: o resultado fica guardado na ficha.
            _job.End(string.Join("\n\n", failed.Append(string.Join("\n", lines)).Where(t => t.Length > 0)), failed.Count == 0);
        }
    }

    // 2.1.1: o winget não passa deste instalador para o novo. A linha ganha o botão Reinstalar.
    private void OfferReinstall(Row row, AppUpgrade app)
    {
        row.Detail.Text = $"{app.Current} → {app.Available} · só reinstalando";
        if (row.Texts.Children.OfType<Button>().Any()) return; // já tem o botão de uma tentativa anterior
        Button button = Ui.Button("Reinstalar", () => Reinstall(row, app), "Reinstalar: " + app.Name);
        button.Margin = new Thickness(0, 6, 0, 0);
        button.Tapped += (_, e) => e.Handled = true; // senão o clique também marcaria a caixa da linha
        row.Texts.Children.Add(button);
    }

    private async void Reinstall(Row row, AppUpgrade app)
    {
        if (_job.Blocked) { AppsState.Text = Jobs.BusyText; return; }
        ActionCatalog.TryGet(ActionCatalog.ReinstallApp, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(XamlRoot, $"Reinstalar {app.Name}?",
                action!.Changes + $"\nAplicativo: {app.Name}, {app.Current} → {app.Available}.",
                ActionCatalog.Label(action.Risk) + ". Feche o aplicativo e guarde uma cópia do que for importante nele." + (Winget.IsDriver(app)
                    ? " Isto é um driver: o que depende dele (como o controle virtual dos jogos) para de funcionar até terminar. Feche os jogos antes. O Windows pode pedir para reiniciar."
                    : ""),
                action.Undo, "Reinstalar"))
            return;
        if (!_job.TryBegin(ActionCatalog.ReinstallApp, "Preparando...", DateTime.UtcNow)) return;

        AppsState.Text = "";
        string result;
        bool ok = false;
        try
        {
            (ReinstallStage stopped, int code) = await Winget.ReinstallAsync(app, App.IsAdmin, App.IsAdmin && App.SameAccount,
                step => _job.Report($"{app.Name}: {step}... Não feche o TuneBox."));
            ok = stopped == ReinstallStage.Done;
            result = WingetErrors.ExplainReinstall(stopped, code);
            if (ok) AppsList.Children.Remove(row);
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.ReinstallApp,
                (ok ? "Reinstalou: " : "Tentou reinstalar: ") + app.Name, $"{app.Current} → {app.Available}. {result}"));
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            result = "não foi possível. " + Failure.Explain(ex);
        }
        _job.End($"{app.Name}: {result}", ok);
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
        List<CheckBox> boxes = Boxes;

        AppsBusy.IsActive = busy;
        AppsSearch.IsEnabled = !busy;
        AppsUpgrade.IsEnabled = !busy;
        AppsUpgrade.Visibility = boxes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AppsAll.Visibility = AppsUpgrade.Visibility;
        AppsAll.IsEnabled = !busy;
        AppsAll.Content = boxes.Count > 0 && boxes.All(c => c.IsChecked == true) ? "Desmarcar todos" : "Marcar todos";
        AppsStop.Visibility = _job.Running && _job.Key != ActionCatalog.ReinstallApp ? Visibility.Visible : Visibility.Collapsed;
        AppsStop.IsEnabled = !_job.StopRequested; // depois de pedido, não há mais o que clicar
        foreach (CheckBox box in boxes) box.IsEnabled = !busy;
        foreach (Button button in AppsList.Children.OfType<Row>().SelectMany(r => r.Texts.Children.OfType<Button>())) button.IsEnabled = !busy;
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
