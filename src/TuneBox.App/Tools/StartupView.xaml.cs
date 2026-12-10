using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Inicialização": lista o que abre junto com o Windows e liga/desliga as entradas do usuário.
public sealed partial class StartupView : UserControl
{
    // true enquanto a própria tela mexe nos interruptores (ao carregar ou ao voltar atrás),
    // para o evento "Toggled" não achar que foi o usuário.
    private bool _settingUp;
    private readonly TextBox _search;

    public StartupView()
    {
        InitializeComponent();
        Ui.HideWhenEmpty(State);
        // A caixa de busca entra logo acima do texto de situação.
        _search = Ui.SearchBox("Procurar programa", ApplySearch);
        StackPanel page = Root; // o painel de fora da tela, nomeado no XAML
        page.Children.Insert(page.Children.IndexOf(State), _search);
        Loaded += (_, _) => Load();
    }

    // "async void": o Load espera (await) entre os lotes de linhas, sem travar a janela.
    private async void Load()
    {
        IReadOnlyList<StartupEntry> entries;
        try
        {
            entries = StartupApps.Read(Places.Startup);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            State.Text = "Não foi possível ler os programas da inicialização.";
            return;
        }

        _settingUp = true;
        UserList.Children.Clear();
        MachineList.Children.Clear();
        int added = 0;
        foreach (StartupEntry entry in entries)
        {
            (entry.CanChange ? UserList : MachineList).Children.Add(CreateRow(entry));
            await Ui.Breathe(++added); // em lotes, para a janela não travar
        }
        _settingUp = false;
        ApplySearch(_search.Text);

        if (UserList.Children.Count == 0)
            UserList.Children.Add(Hint("Nenhum programa seu abre junto com o Windows."));
        if (MachineList.Children.Count == 0)
            MachineList.Children.Add(Hint("Nenhum."));
    }

    private void ApplySearch(string query)
    {
        Ui.Filter(UserList, query);
        Ui.Filter(MachineList, query);
    }

    private static TextBlock Hint(string text) =>
        new() { Text = text, Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] };

    // O nome mostrado: entradas da pasta Inicializar são atalhos, então tiramos o ".lnk" do fim.
    private static string DisplayName(StartupEntry entry) =>
        entry.Source is StartupSource.UserFolder or StartupSource.MachineFolder
            ? Path.GetFileNameWithoutExtension(entry.Name)
            : entry.Name;

    // Uma linha: nome à esquerda, interruptor à direita.
    private FrameworkElement CreateRow(StartupEntry entry)
    {
        string name = DisplayName(entry);

        var toggle = new ToggleSwitch
        {
            IsOn = entry.Enabled,
            OnContent = "Ligado",
            OffContent = "Desligado",
            IsEnabled = entry.CanChange,
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(toggle, $"Abrir {name} junto com o Windows");
        if (entry.CanChange)
            toggle.Toggled += (_, _) => OnToggled(toggle, entry, name);

        // O comando (um caminho de arquivo) fica atrás de "ver detalhes".
        Grid row = Ui.ActionRow(name, entry.Command, toggle, details: true);
        return Ui.Searchable(row, name + " " + entry.Command);
    }

    private async void OnToggled(ToggleSwitch toggle, StartupEntry entry, string name)
    {
        if (_settingUp) return;
        bool wanted = toggle.IsOn;

        ActionCatalog.TryGet(ActionCatalog.StartupToggle, out CatalogAction? action);
        bool confirmed = await Ui.ConfirmAsync(XamlRoot,
            wanted ? $"Ligar {name} na inicialização?" : $"Desligar {name} na inicialização?",
            action!.Changes,
            // A frase depende de ligar ou desligar (ver StartupApps.RiskNote).
            ActionCatalog.Label(action.Risk) + ". " + StartupApps.RiskNote(enabling: wanted),
            action.Undo,
            wanted ? "Ligar" : "Desligar");

        string? error = null;
        if (confirmed)
        {
            try
            {
                // Ordem importa: fotografa o valor atual, grava no histórico e SÓ ENTÃO altera.
                // Se algo falhar no meio, o histórico já tem como voltar.
                RegistryBackup.Save(Places.Startup.User, StartupApps.Keys, "inicializacao"); // 1.7: cópia das chaves em %LocalAppData%\TuneBox\registro antes de mexer.
                string undo = StartupApps.Snapshot(Places.Startup, entry);
                await History.RecordThenRunAsync(History.UserPath, HistoryEntry.New(ActionCatalog.StartupToggle,
                    (wanted ? "Ligou na inicialização: " : "Desligou da inicialização: ") + name,
                    entry.Command, undo),
                    () => { StartupApps.SetEnabled(Places.Startup, entry, wanted, DateTime.UtcNow); return Task.FromResult(true); });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
            {
                error = "Não foi possível alterar: " + Failure.Explain(e);
            }
        }

        if (!confirmed || error is not null)
        {
            // Nada mudou: devolve o interruptor à posição anterior, avisando ao nosso próprio
            // tratador que desta vez não foi o usuário quem mexeu.
            _settingUp = true;
            toggle.IsOn = !wanted;
            _settingUp = false;
        }
        State.Text = error ?? (confirmed
            ? (wanted ? $"{name} volta a abrir junto com o Windows." : $"{name} não abre mais junto com o Windows.")
            : "");
    }

    private async void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        // Abre a página "Aplicativos > Inicialização" das Configurações do Windows.
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:startupapps"));
    }
}
