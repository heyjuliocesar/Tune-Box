using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App;

// O painel de progresso de uma tarefa demorada, igual em todas as telas (1.5): o que está
// rodando, há quanto tempo, em que etapa, a porcentagem (só quando é de verdade) e, no fim, se
// terminou bem ou com erro. Ele só mostra: quem sabe da tarefa é a ficha (Job, no Core).
internal sealed class JobPanel : StackPanel
{
    private readonly Job _job;
    private bool? _wasRunning; // como estava no último desenho; null = ainda não desenhou
    private readonly FontIcon _icon = new() { FontSize = 16, VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressRing _ring = new() { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _title = new() { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _headline = new() { Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] };
    private readonly ProgressBar _bar = new() { Maximum = 100, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };

    public JobPanel(Job job)
    {
        _job = job;
        Spacing = 6;
        Style = (Style)Application.Current.Resources["TuneBoxCardStyle"]; // 2.1: um cartão, como os outros
        Padding = new Thickness(22, 14, 22, 16);
        // O leitor de tela anuncia a etapa e o resultado quando mudam.
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        top.Children.Add(_ring);
        top.Children.Add(_icon);
        top.Children.Add(_title);
        Children.Add(top);
        Children.Add(_headline);
        Children.Add(_bar);
        Children.Add(_state);

        // Inscreve ao entrar na tela e desinscreve ao sair: a ficha vive mais que o painel, e uma
        // inscrição esquecida manteria o painel velho na memória.
        Loaded += (_, _) =>
        {
            _job.Changed += Render;
            Pulse.Tick += ShowTime; // uma vez por segundo, para o tempo decorrido andar
            Render();
        };
        Unloaded += (_, _) =>
        {
            _job.Changed -= Render;
            Pulse.Tick -= ShowTime;
        };
    }

    private void ShowTime() => _headline.Text = _job.Headline(DateTime.UtcNow);

    private void Render()
    {
        // Key null = nenhuma tarefa rodou desde que o app abriu: o painel nem aparece.
        Visibility = _job.Key is null ? Visibility.Collapsed : Visibility.Visible;
        if (_job.Key is null)
        {
            _wasRunning = false;
            return;
        }

        // O nome da tarefa vem do catálogo de ações, pelo identificador guardado na ficha.
        _title.Text = ActionCatalog.TryGet(_job.Key, out CatalogAction? action) ? action!.Name : _job.Key; // fora do catálogo, a chave já é o nome
        ShowTime();

        _ring.IsActive = _job.Running;
        _ring.Visibility = _job.Running ? Visibility.Visible : Visibility.Collapsed;
        _icon.Visibility = _job.Running ? Visibility.Collapsed : Visibility.Visible;
        _icon.Glyph = _job.Ok == false ? Ui.Risk : Ui.Ok;
        _icon.Foreground = Ui.BrushFor(_icon.Glyph);

        // A barra: com número de verdade, enche até ele; sem número, só mostra que está andando.
        _bar.Visibility = _job.Running ? Visibility.Visible : Visibility.Collapsed;
        _bar.IsIndeterminate = _job.Percent is null;
        _bar.Value = _job.Percent ?? 0;

        Ui.ShowResult(_state, _job.Percent is { } percent ? $"{percent}% · {_job.State}" : _job.State);

        // 2.1: ao começar e ao terminar, a tela rola até o painel. Sem isto, os botões desligados e
        // as linhas que saem empurram o foco para longe e o resultado ficava escondido.
        // TryEnqueue com prioridade baixa = depois que o foco e o desenho se acertarem.
        if (_wasRunning is { } before && before != _job.Running)
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                () => StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0 }));
        _wasRunning = _job.Running;
    }
}
