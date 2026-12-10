using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;
using Windows.Management.Deployment;

namespace TuneBox.App.Tools;

// Tela "Apps pré-instalados": os aplicativos que vieram com o Windows e que o TuneBox aceita
// remover (a lista fechada está em Preinstalled, no Core). Não tem XAML: é montada aqui mesmo.
//
// Quem lista e remove é o gerenciador de pacotes do próprio Windows (PackageManager). Ele só
// existe para programas feitos para o Windows 10 em diante, e por isso mora no App, não no Core.
internal sealed class PreinstalledView : UserControl
{
    private readonly Job _job = Jobs.AppUninstall; // a mesma ficha da tela Desinstalar: uma remoção por vez
    private readonly ProgressRing _busy = new() { IsActive = false, Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _list = new() { Spacing = 12 };

    public PreinstalledView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Aplicativos que vieram com o Windows e que podem sair sem quebrar nada. Aparecem só os que estão " +
                   "instalados na sua conta. O TuneBox não oferece remover o Edge, a Microsoft Store, o Fotos, a " +
                   "Calculadora nem as peças do sistema. Para ter um deles de volta, instale pela Microsoft Store.",
        });
        page.Children.Add(_busy);
        page.Children.Add(_state);
        page.Children.Add(new JobPanel(_job));
        page.Children.Add(_list);
        Content = page;

        Loaded += (_, _) =>
        {
            _job.Changed += Render;
            Load(null);
        };
        Unloaded += (_, _) => _job.Changed -= Render;
    }

    // Pergunta ao Windows quais pacotes a conta tem e mostra os que estão na lista. Só leitura.
    // "message", quando vem, é mostrada no fim no lugar da contagem.
    private async void Load(string? message = null)
    {
        _list.Children.Clear();
        _state.Text = "Lendo...";
        try
        {
            IReadOnlyList<PreinstalledApp> apps = await Task.Run(() => Preinstalled.Match(
                // "" = os pacotes da conta de quem está usando o PC (não pede administrador).
                new PackageManager().FindPackagesForUser("")
                    .Select(p => new InstalledPackage(p.Id.Name, p.Id.FullName))
                    .ToList()));

            foreach (PreinstalledApp app in apps)
            {
                var button = new Button { Content = "Remover" };
                AutomationProperties.SetName(button, "Remover: " + app.Title);
                button.Click += (_, _) => Remove(app);
                _list.Children.Add(Ui.ActionRow(app.Title, app.What, button));
            }
            _state.Text = message ?? apps.Count switch
            {
                0 => "Nenhum dos aplicativos da lista está instalado na sua conta.",
                1 => "1 aplicativo.",
                var n => $"{n} aplicativos.",
            };
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            _state.Text = "Não foi possível ler os aplicativos: " + Failure.Explain(e);
        }
        Render();
    }

    private async void Remove(PreinstalledApp app)
    {
        if (_job.Blocked) { _state.Text = Jobs.BusyText; return; }
        ActionCatalog.TryGet(ActionCatalog.RemovePreinstalled, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(XamlRoot, $"Remover {app.Title}?",
                action!.Changes + $"\nAplicativo: {app.Title}. {app.What}",
                ActionCatalog.Label(action.Risk) + ". Feche o aplicativo antes. O que ele guardou só neste PC é apagado junto.",
                action.Undo, "Remover"))
            return;

        // TryBegin é quem garante "um por vez".
        if (!_job.TryBegin(ActionCatalog.RemovePreinstalled, $"Removendo {app.Title}...", DateTime.UtcNow))
            return;

        string result;
        bool ok = false;
        try
        {
            DeploymentResult outcome = await new PackageManager().RemovePackageAsync(app.FullName);
            // ErrorText vazio = deu certo.
            ok = string.IsNullOrEmpty(outcome.ErrorText);
            result = ok ? "Removido." : "O Windows não removeu: " + outcome.ErrorText;
            // Sem volta, então não há valor anterior a guardar: o histórico registra o que aconteceu.
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.RemovePreinstalled,
                (ok ? "Removeu: " : "Tentou remover: ") + app.Title, $"{app.FullName}. {result}"));
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or IOException or InvalidOperationException)
        {
            result = "não foi possível (" + Failure.Explain(e) + ")";
        }
        // Roda mesmo que o usuário tenha saído da tela: o resultado fica guardado na ficha.
        _job.End($"{app.Title}: {result}", ok);
        if (IsLoaded) Load(); // a lista mudou; o resultado fica no painel de progresso
    }

    // Enquanto uma remoção roda (desta tela ou da tela Desinstalar), os botões ficam desligados.
    private void Render()
    {
        _busy.IsActive = _job.Running;
        foreach (Button button in _list.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Button>()))
            button.IsEnabled = !_job.Running;
    }
}
