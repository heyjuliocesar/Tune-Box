using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Reparo": chama DISM, sfc e chkdsk (ações de administrador do catálogo) e mostra o relatório.
//
// A tela não guarda se algo está rodando: quem guarda é Jobs.Repair, que vive fora dela. Sair e
// voltar cria uma tela nova, e a tela nova se desenha a partir dessa ficha (função Render).
public sealed partial class RepairView : UserControl
{
    private readonly Job _job = Jobs.Repair;
    private readonly List<Button> _buttons = [];
    private readonly DispatcherQueueTimer _progress; // a cada 2 s, relê o relatório enquanto a ferramenta roda

    public RepairView()
    {
        InitializeComponent();
        Ui.HideWhenEmpty(State);

        foreach (RepairTool tool in Repair.Tools)
        {
            ActionCatalog.TryGet(tool.ActionId, out CatalogAction? action);
            Tools.Children.Add(CreateRow(tool, action!));
        }

        // O painel de progresso fica logo abaixo das ferramentas.
        StackPanel page = Root; // o painel de fora da tela, nomeado no XAML
        page.Children.Insert(page.Children.IndexOf(Tools) + 1, new JobPanel(_job));

        _progress = DispatcherQueue.CreateTimer();
        _progress.Interval = TimeSpan.FromSeconds(2);
        _progress.Tick += (_, _) => ShowProgress();

        // Enquanto a tela existe, ela ouve a ficha. Ao sair, para de ouvir; a tarefa continua.
        Loaded += (_, _) =>
        {
            _job.Changed += Render;
            Render();
        };
        Unloaded += (_, _) =>
        {
            _job.Changed -= Render;
            _progress.Stop();
        };
    }

    private FrameworkElement CreateRow(RepairTool tool, CatalogAction action)
    {
        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(new TextBlock
        {
            Text = action.Name,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            TextWrapping = TextWrapping.Wrap,
        });
        texts.Children.Add(new TextBlock
        {
            Text = action.What,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });

        var button = new Button { Content = "Rodar", VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(button, "Rodar: " + action.Name);
        button.Click += (_, _) => Run(tool, action);
        _buttons.Add(button);

        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(button, 1);
        row.Children.Add(texts);
        row.Children.Add(button);
        return row;
    }

    private async void Run(RepairTool tool, CatalogAction action)
    {
        if (_job.Blocked) { State.Text = Jobs.BusyText; return; }
        if (_job.Running) return;
        if (!await Ui.ConfirmAsync(XamlRoot, action.Name + "?",
                action.Changes,
                ActionCatalog.Label(action.Risk) + ". Depois de começar, deixe terminar: não feche o TuneBox nem desligue o PC.",
                action.Undo, "Rodar"))
            return;

        // TryBegin é quem garante "um por vez": devolve false se outra ferramenta já estiver rodando.
        if (!_job.TryBegin(tool.ActionId, "Começando...", DateTime.UtcNow))
            return;

        AdminResult admin = await App.RunAdminAsync(tool.ActionId);
        string result = admin.Code == AdminCode.Done
            // A ação devolve só um código; o resumo ela grava no histórico da máquina.
            ? History.Read(History.MachinePath).FirstOrDefault(h => h.ActionId == tool.ActionId)?.Detail ?? "Concluído."
            // Deu errado: a tela diz o motivo, em vez de só "não conseguiu" (defeito da 1.4).
            : "Não foi possível rodar a ferramenta: " + (admin.Error ?? "motivo desconhecido");
        // Esta linha roda mesmo que o usuário tenha saído da tela: o resultado fica na ficha.
        _job.End(result, ok: admin.Code == AdminCode.Done);
    }

    // Desenha a tela a partir da ficha. Chamada ao abrir a tela e a cada mudança da ficha.
    private void Render()
    {
        foreach (Button button in _buttons) button.IsEnabled = !_job.Running;
        if (_job.Running) State.Text = ""; // o aviso de "outra tarefa rodando" já não vale

        if (_job.Running)
        {
            Report.Text = "";
            ReportTitle.Visibility = Visibility.Collapsed;
            _progress.Start();
        }
        else
        {
            _progress.Stop();
            ShowReport();
        }
    }

    // O relatório da tarefa atual (ou da última): null se ela ainda não escreveu nada.
    // Um arquivo mais antigo que o começo é de uma rodada anterior e não vale.
    private (RepairTool Tool, string Path)? CurrentLog()
    {
        RepairTool? tool = Repair.Tools.FirstOrDefault(t => t.ActionId == _job.Key);
        if (tool is null) return null;
        string path = Repair.LogPath(tool.ActionId);
        if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < _job.StartedUtc) return null;
        return (tool, path);
    }

    // Enquanto roda: tempo decorrido e a última linha que a ferramenta escreveu.
    private void ShowProgress()
    {
        if (!_job.Running || CurrentLog() is not { } log) return;

        // A etapa é a última linha que a ferramenta escreveu; a porcentagem, só se estiver nela.
        string last = Repair.LastLine(Repair.ReadLog(log.Tool, log.Path));
        _job.Report(last, Repair.LastPercent(last));
    }

    // Mostra o fim do relatório (as últimas 40 linhas, já sem o progresso repetido).
    private void ShowReport()
    {
        IReadOnlyList<string> lines = CurrentLog() is { } log
            ? Repair.ReportLines(Repair.ReadLog(log.Tool, log.Path))
            : [];
        Report.Text = string.Join("\n", lines.TakeLast(40));
        ReportTitle.Visibility = lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
