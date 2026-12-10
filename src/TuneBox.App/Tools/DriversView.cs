using System.Management;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Drivers" (refeita na 1.5): procura drivers novos no Windows Update e instala de dentro
// do app, com ponto de restauração antes. Só o Windows Update: nenhum site, nenhum repositório
// de terceiros. Embaixo, a lista do que está instalado (só leitura).
// Não tem XAML: a tela é montada aqui mesmo.
internal sealed class DriversView : UserControl
{
    // A instalação usa o mesmo instalador das atualizações do Windows: divide a ficha com elas,
    // para nunca rodarem as duas ao mesmo tempo.
    private readonly Job _job = Jobs.WindowsUpdate;
    private bool _searching;
    private int _installable; // quantos drivers a última busca achou para o TuneBox instalar

    private readonly Button _find = new() { Content = "Procurar drivers novos" };
    private readonly Button _install = new()
    {
        Style = (Style)Application.Current.Resources["TuneBoxMainButtonStyle"],
        Visibility = Visibility.Collapsed,
    };
    private readonly ProgressRing _busy = new() { IsActive = false, Width = 20, Height = 20 };
    private readonly TextBlock _updateState = Ui.State(inCard: true);
    private readonly RowList _updates = new();

    private readonly TextBlock _state = Ui.State(inCard: true);
    private readonly TextBlock _backupState = Ui.State(inCard: true);
    private readonly StackPanel _list = new(); // por tipo: um título e as linhas dele
    private readonly TextBox _search;

    public DriversView()
    {
        _search = Ui.SearchBox("Procurar driver", Search);
        _find.Click += Find_Click;
        _install.Click += Install_Click;

        var open = Ui.Button("Abrir o Windows Update", async () => await Windows.System.Launcher.LaunchUriAsync(Drivers.WindowsUpdate));

        // 2.0: cópia de segurança dos drivers de terceiros.
        Button backup = null!;
        backup = Ui.Button("Copiar", async () => { backup.IsEnabled = false; await BackupAsync(); backup.IsEnabled = true; }, "Copiar os drivers");

        Content = Ui.Page(
            Ui.Intro("Driver é o programa que faz o Windows conversar com um aparelho, como a placa de vídeo. " +
                "O TuneBox usa só o Windows Update, da Microsoft; o site do fabricante pode ter versão mais nova."),
            new JobPanel(_job),
            new Card("Versões novas", Ui.Bar(_find, _install, open, _busy), _updateState, Ui.Page(_updates)),
            new Card("Cópia de segurança", Ui.Page(new RowList { Children = { new Row("\uE8C8", "Copiar os drivers",
                "Guarda numa pasta os que não vieram com o Windows, para reinstalar depois de formatar.", backup) } }), _backupState),
            new Card("Instalados neste PC", _state, Ui.Bar(_search), _list));

        Loaded += (_, _) =>
        {
            _job.Changed += RenderButtons;
            Pulse.Tick += ShowProgress; // uma vez por segundo, relê a etapa no relatório
            RenderButtons();
            Load();
        };
        Unloaded += (_, _) =>
        {
            _job.Changed -= RenderButtons;
            Pulse.Tick -= ShowProgress;
        };
    }

    private void ShowProgress() => Jobs.ReportFromLog(_job);

    private void RenderButtons()
    {
        bool busy = _searching || _job.Running;
        _busy.IsActive = busy;
        _find.IsEnabled = !busy;
        _install.IsEnabled = !busy;
        _install.Visibility = _installable > 0 ? Visibility.Visible : Visibility.Collapsed;
        _install.Content = _installable == 1 ? "Instalar 1 driver" : $"Instalar {_installable} drivers";
    }

    // Pergunta ao Windows Update se há driver novo. Só leitura.
    private async void Find_Click(object sender, RoutedEventArgs e)
    {
        _updates.Children.Clear();
        _updateState.Text = "Perguntando ao Windows Update... Pode levar até um minuto.";
        _installable = 0;
        _searching = true;
        RenderButtons();
        try
        {
            // A consulta é demorada: roda em outra thread para a janela continuar respondendo.
            IReadOnlyList<DriverUpdate> found = await Task.Run(WindowsUpdates.SearchDrivers);
            foreach (DriverUpdate driver in found)
            {
                string date = driver.Date is { } d ? d.ToString("dd/MM/yyyy") : "data não informada";
                _updates.Children.Add(Ui.StatusRow(Ui.Info, driver.Title,
                    $"{driver.Provider} · {driver.Kind} · {date}. "
                    + (driver.WillInstall ? "O TuneBox instala." : "Pede uma resposta sua na tela: fica para o Windows Update.")));
            }
            _installable = found.Count(d => d.WillInstall);
            _updateState.Text = WindowsUpdates.DescribeDrivers(found.Count, _installable);
        }
        // COMException: o Windows Update respondeu com erro (sem internet, serviço parado...).
        catch (Exception ex) when (ex is COMException or InvalidOperationException or UnauthorizedAccessException
                                       or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            _updateState.Text = "Não foi possível consultar o Windows Update: " + Failure.Explain(ex);
        }
        finally
        {
            _searching = false;
            RenderButtons();
        }
    }

    // Instala os drivers achados. É uma ação de administrador do catálogo: ela mesma refaz a
    // busca, cria o ponto de restauração e instala um driver por vez.
    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_job.Running) return;
        if (_job.Blocked) { _updateState.Text = Jobs.BusyText; return; }
        ActionCatalog.TryGet(WindowsUpdates.DriversActionId, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(XamlRoot,
                _installable == 1 ? "Instalar 1 driver?" : $"Instalar {_installable} drivers?",
                action!.Changes,
                ActionCatalog.Label(action.Risk) + ". Depois de começar, deixe terminar: não feche o TuneBox nem desligue o PC. Salve o que estiver aberto, porque o Windows pode pedir para reiniciar no fim. Driver novo corrige falhas; não é promessa de PC mais rápido.",
                action.Undo, "Instalar"))
            return;

        // TryBegin é quem garante "uma instalação por vez".
        if (!_job.TryBegin(WindowsUpdates.DriversActionId, "Começando... Não feche o TuneBox.", DateTime.UtcNow))
            return;
        _updateState.Text = "";

        AdminResult admin = await App.RunAdminAsync(WindowsUpdates.DriversActionId);
        string result = admin.Code == AdminCode.Done
            // A ação devolve só um código; o resumo ela grava no histórico da máquina.
            ? History.Read(History.MachinePath).FirstOrDefault(h => h.ActionId == WindowsUpdates.DriversActionId)?.Detail ?? "Concluído."
            : "Não foi possível instalar: " + (admin.Error ?? "motivo desconhecido");
        _installable = 0;           // a lista mostrada ficou velha: é preciso procurar de novo
        _updates.Children.Clear();
        _job.End(result, ok: admin.Code == AdminCode.Done);
    }

    // A lista do que está instalado, de outros fabricantes. Só leitura.
    private async void Load()
    {
        if (_list.Children.Count > 0) return; // já lida nesta visita
        _state.Text = "Lendo os drivers (leva alguns segundos)...";

        // A consulta ao Windows demora: roda em outra thread e o "await" libera a interface.
        IReadOnlyList<DriverInfo>? drivers = await Task.Run(() =>
        {
            try { return Drivers.ThirdParty(Drivers.Read()); }
            catch (Exception e) when (e is ManagementException or UnauthorizedAccessException) { return null; }
        });

        if (drivers is null)
        {
            _state.Text = "Não foi possível ler os drivers.";
            return;
        }
        _state.Text = drivers.Count == 1
            ? "1 driver de outro fabricante (os da Microsoft não aparecem)."
            : $"{drivers.Count} drivers de outros fabricantes (os da Microsoft não aparecem).";

        // Uma parte por tipo de aparelho.
        foreach (IGrouping<string, DriverInfo> group in drivers.GroupBy(d => Drivers.Kind(d.ClassCode)))
        {
            var rows = new RowList();
            foreach (DriverInfo driver in group)
            {
                string date = driver.Date is { } d ? d.ToString("dd/MM/yyyy") : "data não informada";
                rows.Children.Add(Ui.Searchable(new Row("\uE772", driver.Device,
                    $"{driver.Provider} · versão {driver.Version} · {date}"), driver.Device + " " + driver.Provider));
            }
            var heading = Ui.Note(group.Key);
            heading.Margin = new Thickness(22, 14, 22, 2);
            var part = new StackPanel();
            part.Children.Add(heading);
            part.Children.Add(rows);
            _list.Children.Add(part);
        }
    }

    // A busca esconde as linhas que não combinam e o tipo que ficou sem nenhuma.
    private void Search(string query)
    {
        foreach (StackPanel part in _list.Children.Cast<StackPanel>())
            part.Visibility = Ui.Filter((RowList)part.Children[1], query) > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // Confirma, exporta para a pasta fixa (administrador), copia para a pasta escolhida e confere.
    private async Task BackupAsync()
    {
        string? result = null;
        string? done = await AdminActions.ConfirmAndRunAsync(this, DriverBackup.ActionId, "Copiar os drivers?",
            extra: "Depois de confirmar, você escolhe a pasta de destino.",
            beforeRun: () => _backupState.Text = "Exportando os drivers (pode levar um minuto)...");
        if (done is null) return;
        if (!Directory.Exists(DriverBackup.StagingFolder)) { _backupState.Text = done; return; }

        var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(XamlRoot.ContentIslandEnvironment.AppWindowId);
        var folder = await picker.PickSingleFolderAsync();
        if (folder is null) { _backupState.Text = "Nenhuma pasta escolhida: a cópia ficou em " + DriverBackup.StagingFolder + "."; return; }

        string target = Path.Combine(folder.Path, $"TuneBox drivers {DateTime.Now:yyyy-MM-dd}");
        _backupState.Text = "Copiando para " + target + "...";
        try
        {
            // Segurança (R2-4): a cópia roda pela conta comum, não como administrador.
            bool copiedOk = await DriverBackup.CopyAsUserAsync(target);
            result = await Task.Run(() =>
            {
                (int copied, long bytes) = DriverBackup.Count(target);
                return (copiedOk ? "" : "A cópia não terminou: a sua conta não conseguiu gravar em toda a pasta. ")
                    + DriverBackup.Verdict(copied, DriverBackup.InstalledPackages(), bytes).Text + " Pasta: " + target + ".";
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            result = "Não foi possível copiar para " + target + ": " + Failure.Explain(e);
        }
        _backupState.Text = result;
    }
}
