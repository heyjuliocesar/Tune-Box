using System.Management;
using System.Numerics;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App;

// O launcher: a fileira de cartões e o resumo do cartão em foco.
public sealed partial class LauncherView : UserControl
{
    // A linha de "situação" de cada ferramenta: texto e ícone. A chave é o Id da ferramenta.
    private readonly Dictionary<string, (string Text, string Glyph)> _status = new();
    private readonly Dictionary<string, Button> _cards = new();
    private ToolInfo _selected = ToolCatalog.All[0];

    // Avisa a janela principal que o usuário pediu para abrir uma ferramenta.
    // O segundo parâmetro é o cartão, de onde a animação de abrir começa.
    internal event Action<ToolInfo, FrameworkElement>? ToolRequested;

    public LauncherView()
    {
        InitializeComponent();

        foreach (ToolInfo tool in ToolCatalog.All)
        {
            _status[tool.Id] = ("Lendo...", Ui.Info);
            Button card = CreateCard(tool);
            _cards[tool.Id] = card;
            CardRow.Children.Add(card);
        }
        // Atualizações usa a internet, então nada é consultado antes de o usuário pedir.
        _status["atualizacoes"] = ("Abra para procurar atualizações", Ui.Info);
        // Reparo não tem o que ler: só roda quando o usuário pede.
        _status["reparo"] = ("Use quando o Windows estiver com erros", Ui.Info);

        Loaded += (_, _) =>
        {
            Pulse.Tick += OnPulse;
            OnPulse();
            FocusCard(_selected.Id);
            RefreshStatus();
        };
        Unloaded += (_, _) => Pulse.Tick -= OnPulse;
    }

    // Põe o foco do teclado num cartão (ao abrir o app e ao voltar de uma ferramenta).
    internal void FocusCard(string toolId)
    {
        // O Histórico não tem cartão na fileira: ao voltar dele, o foco vai para o último cartão escolhido.
        if (!_cards.ContainsKey(toolId)) toolId = _selected.Id;
        _cards[toolId].Focus(FocusState.Programmatic);
        Select((ToolInfo)_cards[toolId].Tag);
    }

    // Relê o que é lento (discos, segurança, inicialização e limpeza) fora da thread da interface.
    // leftTool é a ferramenta de onde o usuário acabou de voltar (null ao abrir o app).
    // "async void" porque ninguém espera o resultado; a tela se atualiza quando a leitura chega.
    internal async void RefreshStatus(string? leftTool = null)
    {
        _status["disco"] = await Task.Run(() =>
        {
            try
            {
                IReadOnlyList<PhysicalDisk> disks = DiskHealth.Read();
                bool attention = disks.Any(d => d.Health is HealthState.Warning or HealthState.AtRisk);
                return (Summaries.Disks(disks), attention ? Ui.Warn : Ui.Ok);
            }
            catch (Exception e) when (e is ManagementException or UnauthorizedAccessException)
            {
                return ("Não foi possível ler os discos", Ui.Unknown);
            }
        });
        ShowSelected();

        _status["seguranca"] = await Task.Run(() =>
        {
            SecurityReport report = SecurityStatus.Read();
            return (Summaries.Security(report), Summaries.SecurityNeedsAttention(report) ? Ui.Warn : Ui.Ok);
        });
        ShowSelected();

        _status["inicializacao"] = await Task.Run(() =>
        {
            try { return (Summaries.Startup(StartupApps.Read(Places.Startup)), Ui.Info); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                return ("Não foi possível ler a inicialização", Ui.Unknown);
            }
        });
        ShowSelected();

        // Leitura rápida (algumas chamadas ao Windows), mas fora da thread da interface mesmo assim.
        _status["perfis"] = await Task.Run(() =>
            (Summaries.Profile(Tuning.Read(Microsoft.Win32.Registry.CurrentUser), Tuning.PowerPlans()), Ui.Info));
        ShowSelected();

        // Medir a limpeza percorre milhares de arquivos: só ao abrir o app e ao voltar da Limpeza.
        if (leftTool is null or "limpeza")
        {
            _status["limpeza"] = await Task.Run(() =>
            {
                DateTime cutoff = DateTime.UtcNow - Cleanup.MinAge;
                long bytes = (RecycleBin.Query()?.Bytes ?? 0) + Cleanup.Targets
                    .Where(t => t.ActionId != Cleanup.WindowsTemp) // esta só abre para administrador
                    .Sum(t => Cleanup.Sweep(t.Folder, cutoff, delete: false).Bytes);
                return (Summaries.Cleanup(bytes), Ui.Info);
            });
            ShowSelected();
        }
    }

    private Button CreateCard(ToolInfo tool)
    {
        var content = new StackPanel { Spacing = 18 };
        content.Children.Add(new FontIcon { Glyph = tool.Glyph, FontSize = 52 });
        content.Children.Add(new TextBlock
        {
            Text = tool.Title,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        var card = new Button
        {
            Style = (Style)Application.Current.Resources["TuneBoxCardStyle"],
            Content = content,
            Tag = tool,
            // CenterPoint é o ponto em torno do qual o cartão cresce: o meio dele (176 x 220).
            CenterPoint = new Vector3(88, 110, 0),
            // ScaleTransition faz a mudança de tamanho ser animada, sem escrever a animação.
            ScaleTransition = new Vector3Transition(),
        };
        // Nome e descrição para o leitor de tela.
        AutomationProperties.SetName(card, tool.Title);
        AutomationProperties.SetHelpText(card, tool.What);

        card.GotFocus += (_, _) =>
        {
            card.Scale = new Vector3(1.12f); // o cartão em foco fica 12% maior
            Select(tool);
        };
        card.LostFocus += (_, _) => card.Scale = Vector3.One;
        // Passar o mouse NÃO muda o foco (defeito 2 do QA da 1.0): quando a fileira rolava, o
        // cartão que parava embaixo do ponteiro tomava o foco das setas. O mouse só destaca o
        // cartão (efeito padrão do botão); clicar é que escolhe e abre.
        card.Click += (_, _) => ToolRequested?.Invoke(tool, card);
        return card;
    }

    private void Select(ToolInfo tool)
    {
        _selected = tool;
        DetailTitle.Text = tool.Title;
        DetailWhat.Text = tool.What;
        DetailRisk.Text = tool.Risk;
        // Cadeado para o que só lê; triângulo de aviso para o que pode alterar o PC.
        DetailRiskIcon.Glyph = tool.Alters ? Ui.Warn : "";
        ShowSelected();
    }

    private void ShowSelected()
    {
        (string text, string glyph) = _status[_selected.Id];
        DetailStatus.Text = text;
        DetailStatusIcon.Glyph = glyph;
        DetailStatusIcon.Foreground = Ui.BrushFor(glyph);
    }

    // A cada segundo: atualiza a situação do cartão Desempenho, se o launcher estiver na tela.
    private void OnPulse()
    {
        if (Visibility != Visibility.Visible) return;
        _status["desempenho"] = (Summaries.Performance(Live.Memory, Live.Cpu), Ui.Info);
        if (_selected.Id == "desempenho") ShowSelected();
    }
}
