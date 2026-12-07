using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Reparo": chama DISM, sfc e chkdsk pelo ajudante (administrador) e mostra o relatório.
public sealed partial class RepairView : UserControl
{
    private readonly List<Button> _buttons = [];
    private readonly DispatcherQueueTimer _progress; // a cada 2 s, relê o relatório enquanto a ferramenta roda

    private RepairTool? _running;
    private DateTime _startedUtc;

    public RepairView()
    {
        InitializeComponent();

        foreach (RepairTool tool in Repair.Tools)
        {
            ActionCatalog.TryGet(tool.ActionId, out CatalogAction? action);
            Tools.Children.Add(CreateRow(tool, action!));
        }

        _progress = DispatcherQueue.CreateTimer();
        _progress.Interval = TimeSpan.FromSeconds(2);
        _progress.Tick += (_, _) => ShowProgress();
        Unloaded += (_, _) => _progress.Stop();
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
        if (!await Ui.ConfirmAsync(XamlRoot, action.Name + "?",
                action.Changes,
                ActionCatalog.Label(action.Risk) + ". Depois de começar, deixe terminar: não feche o TuneBox nem desligue o PC. O Windows vai pedir permissão de administrador.",
                action.Undo, "Rodar"))
            return;

        _running = tool;
        _startedUtc = DateTime.UtcNow;
        SetBusy(true);
        Report.Text = "";
        ReportTitle.Visibility = Visibility.Collapsed;
        State.Text = "Esperando a permissão de administrador...";
        _progress.Start();
        try
        {
            int? code = await HelperLauncher.RunAsync(tool.ActionId);
            _progress.Stop();

            if (code is null)
            {
                State.Text = "Você não autorizou o administrador. Nada foi executado.";
            }
            else if (code != HelperExit.Done)
            {
                State.Text = "O ajudante não conseguiu rodar a ferramenta.";
            }
            else
            {
                // O ajudante devolve só um código; o resumo ele grava no histórico da máquina.
                HistoryEntry? done = History.Read(History.MachinePath).FirstOrDefault(h => h.ActionId == tool.ActionId);
                State.Text = done?.Detail ?? "Concluído.";
                ShowReport(tool);
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
        {
            State.Text = "Não foi possível iniciar o ajudante: " + ex.Message;
        }
        finally
        {
            _progress.Stop();
            _running = null;
            SetBusy(false);
        }
    }

    // Enquanto roda: tempo decorrido e a última linha que a ferramenta escreveu.
    private void ShowProgress()
    {
        if (_running is not { } tool) return;
        string path = Repair.LogPath(tool.ActionId);
        // Um relatório mais antigo que este começo é de uma rodada anterior: ainda não vale.
        if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < _startedUtc) return;

        TimeSpan elapsed = DateTime.UtcNow - _startedUtc;
        string last = Repair.LastLine(Repair.ReadLog(tool, path));
        State.Text = $"Rodando há {(int)elapsed.TotalMinutes} min {elapsed.Seconds} s. {last}";
    }

    // Mostra o fim do relatório (as últimas 40 linhas com texto).
    private void ShowReport(RepairTool tool)
    {
        string[] lines = Repair.ReadLog(tool, Repair.LogPath(tool.ActionId))
            .Split('\r', '\n')
            .Where(l => l.Trim().Length > 0)
            .ToArray();
        Report.Text = string.Join("\n", lines.TakeLast(40));
        ReportTitle.Visibility = lines.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetBusy(bool busy)
    {
        Busy.IsActive = busy;
        foreach (Button button in _buttons) button.IsEnabled = !busy;
    }
}
