using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Desinstalar": os aplicativos que o winget conhece, um botão Desinstalar em cada um.
// Não tem XAML: é montada aqui mesmo.
//
// A desinstalação pode levar minutos. O estado dela mora em Jobs.AppUninstall, fora da tela:
// sair e voltar não deixa começar outra enquanto a primeira roda.
internal sealed class UninstallView : UserControl
{
    private readonly Job _job = Jobs.AppUninstall;
    private readonly Button _refresh = new() { Content = "Ler a lista de novo" };
    private readonly ProgressRing _busy = new() { IsActive = false, Width = 20, Height = 20 };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _list = new() { Spacing = 12 };
    private readonly TextBox _search;
    private bool _reading;

    public UninstallView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        _refresh.Click += (_, _) => Load();
        _search = Ui.SearchBox("Procurar aplicativo", query => Ui.Filter(_list, query));

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        bar.Children.Add(_refresh);
        bar.Children.Add(_busy);

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Os aplicativos instalados que o winget, o instalador de pacotes do Windows, conhece. Ficam de " +
                   "fora as peças que outros programas usam (Visual C++, .NET e parecidas) e os aplicativos da " +
                   "Microsoft Store: para esses, use \"Aplicativos instalados\", nas Configurações do Windows. " +
                   "Um aplicativo por vez.",
        });
        page.Children.Add(bar);
        page.Children.Add(_search);
        page.Children.Add(_state);
        page.Children.Add(new JobPanel(_job));
        page.Children.Add(_list);
        Content = page;

        Loaded += (_, _) =>
        {
            _job.Changed += Render;
            Load();
        };
        Unloaded += (_, _) => _job.Changed -= Render;
    }

    // Pergunta ao winget o que está instalado. Só leitura.
    private async void Load()
    {
        if (_reading) return;
        if (!Winget.IsInstalled)
        {
            _state.Text = "O winget não foi encontrado neste PC. Ele vem com o \"Instalador de Aplicativo\", da Microsoft Store.";
            return;
        }

        _reading = true;
        _list.Children.Clear();
        _state.Text = "Perguntando ao winget... Pode levar alguns segundos.";
        Render();
        try
        {
            WingetInstalled installed = await Winget.InstalledAsync();
            int added = 0;
            foreach (InstalledApp app in installed.Apps)
            {
                await Ui.Breathe(++added); // em lotes, para a janela não travar
                var button = new Button { Content = "Desinstalar" };
                AutomationProperties.SetName(button, "Desinstalar: " + app.Name);
                button.Click += (_, _) => Uninstall(app);
                _list.Children.Add(Ui.Searchable(
                    Ui.ActionRow(app.Name, $"versão {app.Version} · {app.Id}", button), app.Name + " " + app.Id));
            }
            Ui.Filter(_list, _search.Text); // a lista é nova: aplica de novo o que está na busca
            _state.Text = installed.Apps.Count switch
                {
                    0 when installed.ExitCode == 0 => "O winget não conhece nenhum aplicativo instalado neste PC.",
                    0 => $"O winget não respondeu como esperado (código 0x{installed.ExitCode:X8}).",
                    1 => "1 aplicativo.",
                    var n => $"{n} aplicativos.",
                };
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            _state.Text = "Não foi possível consultar o winget: " + Failure.Explain(ex);
        }
        finally
        {
            _reading = false;
            Render();
        }
    }

    private async void Uninstall(InstalledApp app)
    {
        if (_job.Blocked) { _state.Text = Jobs.BusyText; return; }
        ActionCatalog.TryGet(ActionCatalog.UninstallApp, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(XamlRoot, $"Desinstalar {app.Name}?",
                action!.Changes + $"\nAplicativo: {app.Name}, versão {app.Version}.",
                ActionCatalog.Label(action.Risk) + ". Feche o aplicativo antes. Se você guarda algo dentro dele (saves de jogo, projetos, senhas), faça uma cópia antes.",
                action.Undo, "Desinstalar"))
            return;

        // TryBegin é quem garante "um por vez": devolve false se já houver uma desinstalação rodando.
        if (!_job.TryBegin(ActionCatalog.UninstallApp, $"Desinstalando {app.Name}... Não feche o TuneBox.", DateTime.UtcNow))
            return;

        string result;
        bool ok = false;
        try
        {
            int code = await Winget.UninstallAsync(app);
            ok = code == 0;
            result = Winget.DescribeUninstall(code);
            // Sem volta, então não há valor anterior a guardar: o histórico registra o que aconteceu.
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.UninstallApp,
                (code == 0 ? "Desinstalou: " : "Tentou desinstalar: ") + app.Name,
                $"Versão {app.Version} ({app.Id}). {result}"));
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            result = "não foi possível (" + Failure.Explain(ex) + ")";
        }
        // Roda mesmo que o usuário tenha saído da tela: o resultado fica guardado na ficha.
        _job.End($"{app.Name}: {result}", ok);
        if (IsLoaded) Load(); // a lista mudou
    }

    // Mostra o texto da desinstalação (em andamento ou a última) e acerta os botões.
    private void Render()
    {
        bool busy = _reading || _job.Running;
        _busy.IsActive = busy;
        _refresh.IsEnabled = !busy;
        foreach (Button button in _list.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Button>()))
            button.IsEnabled = !busy;
    }
}
