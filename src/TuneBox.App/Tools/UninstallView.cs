using System.ComponentModel;
using Microsoft.UI.Xaml;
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
    private readonly TextBlock _state = Ui.State();
    private readonly RowList _list = new();
    private readonly TextBox _search;
    private bool _reading;

    public UninstallView()
    {
        _refresh.Click += (_, _) => Load();
        _search = Ui.SearchBox("Procurar aplicativo", query => Ui.Filter(_list, query));

        Content = Ui.Page(
            Ui.Intro("Um aplicativo por vez. Os da Microsoft Store e as peças que outros programas usam ficam em " +
                "\"Aplicativos instalados\", nas Configurações do Windows."),
            Ui.Bar(_search, _refresh, _busy), _state, new JobPanel(_job), new Card("Instalados neste PC", _list));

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
                _list.Children.Add(Ui.Searchable(new Row("\uE71D", app.Name, $"versão {app.Version} · {app.Id}",
                    Ui.Button("Desinstalar", () => Uninstall(app), "Desinstalar: " + app.Name)), app.Name + " " + app.Id));
            }
            Ui.Filter(_list, _search.Text); // a lista é nova: aplica de novo o que está na busca
            Ui.ShowResult(_state, installed.Apps.Count switch
                {
                    0 when installed.ExitCode == 0 => "O winget não conhece nenhum aplicativo instalado neste PC.",
                    0 => WingetErrors.ExplainList(installed.ExitCode),
                    1 => "1 aplicativo.",
                    var n => $"{n} aplicativos.",
                });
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
            (int code, _) = await Winget.UninstallAsync(app, App.IsAdmin && App.SameAccount,
                () => _job.Report($"{app.Name} está instalado só na sua conta: desinstalando por ela... Não feche o TuneBox."));
            ok = code == 0;
            result = WingetErrors.Explain(WingetStep.Uninstall, code);
            // Sem volta, então não há valor anterior a guardar: o histórico registra o que aconteceu.
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.UninstallApp,
                (code == 0 ? "Desinstalou: " : "Tentou desinstalar: ") + app.Name,
                $"Versão {app.Version} ({app.Id}). {result}"));
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            result = "não foi possível. " + Failure.Explain(ex);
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
        foreach (Button button in _list.Children.OfType<Row>().SelectMany(row => row.Children.OfType<Button>()))
            button.IsEnabled = !busy;
    }
}
