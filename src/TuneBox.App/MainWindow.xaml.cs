using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using TuneBox.App.Backgrounds;
using TuneBox.Core;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace TuneBox.App;

// A janela principal: a "casca" que segura o fundo, o launcher e a ferramenta aberta.
// "partial" porque a outra metade da classe é gerada a partir do MainWindow.xaml
// (é de lá que vêm Root, Launcher, ToolLayer, BackButton e os demais nomes).
public sealed partial class MainWindow : Window
{
    private readonly DispatcherQueueTimer _pulseTimer;
    private readonly UISettings _uiSettings = new();                   // animações do Windows ligadas?
    private readonly AccessibilitySettings _accessibility = new();     // alto contraste ligado?

    private AppSettings _settings = SettingsStore.Load(SettingsStore.DefaultPath);
    private AnimatedBackground? _background;
    private BackgroundMode _backgroundMode = BackgroundMode.Hidden;
    private bool _titleBarHighContrast; // com qual valor as cores da barra de título foram aplicadas

    // Onde o usuário está. Home: os dois null. Lista de uma área: só _area. Ferramenta: _openTool
    // (com _area dizendo de qual área ela veio; o Histórico não vem de nenhuma).
    private Area? _area;
    private ToolInfo? _openTool;
    private bool _opening;       // true enquanto a animação de abrir roda

    public MainWindow()
    {
        InitializeComponent(); // monta os controles descritos no XAML
        Title = "TuneBox";
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1100, 700));
        SetUpTitleBar();

        Launcher.AreaRequested += OpenArea;

        // Marca no menu o fundo gravado e cria o fundo.
        // OfType filtra a lista: fica só com os itens que são RadioMenuFlyoutItem.
        foreach (RadioMenuFlyoutItem item in BackgroundMenu.Items.OfType<RadioMenuFlyoutItem>())
            item.IsChecked = (string)item.Tag == _settings.Background.ToString();
        CreateBackground();

        // O pulso: uma vez por segundo, na própria thread da interface.
        // As leituras feitas aqui (memória e processador) levam microssegundos.
        _pulseTimer = DispatcherQueue.CreateTimer();
        _pulseTimer.Interval = TimeSpan.FromSeconds(1);
        _pulseTimer.Tick += (_, _) => OnPulse();
        _pulseTimer.Start();

        VisibilityChanged += OnVisibilityChanged; // minimizou / restaurou
        Activated += OnActivated;                 // ganhou / perdeu o foco

        LogFirstFrame();
    }

    // ---------- Barra de título ----------

    // Tira a faixa branca do Windows: o conteúdo do app passa a ocupar a janela inteira e a
    // nossa faixa do alto (TitleBarArea, no XAML) faz o papel de barra de título.
    private void SetUpTitleBar()
    {
        ExtendsContentIntoTitleBar = true; // o nosso conteúdo sobe até a borda de cima
        SetTitleBar(TitleBarArea);         // arrastar a janela = arrastar esta área
        // "Tall" deixa os botões de minimizar, maximizar e fechar com 48 pixels de altura.
        AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;

        // O ícone da janela e da barra de tarefas. O arquivo é copiado para a pasta do app
        // na compilação (ver o .csproj); sem ele a janela só fica com o ícone padrão.
        string icon = Path.Combine(AppContext.BaseDirectory, "Assets", "TuneBox.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);

        ApplyTitleBarColors();

        // Os botões do Windows ficam por cima do nosso conteúdo, no canto direito. RightInset
        // é a largura deles em pixels da tela; dividir pela escala dá a medida usada no XAML
        // (com a tela em 150%, 1 unidade do XAML vale 1,5 pixel).
        Root.Loaded += (_, _) =>
        {
            void Fit() => CaptionButtonsColumn.Width =
                new GridLength(AppWindow.TitleBar.RightInset / Root.XamlRoot.RasterizationScale + 8);
            Fit();
            Root.XamlRoot.Changed += (_, _) => Fit(); // a escala mudou (outro monitor, por exemplo)
        };
    }

    // As cores dos botões de minimizar, maximizar e fechar. O app é sempre escuro, então eles
    // ficam transparentes com o desenho branco. No alto contraste, null devolve a decisão ao
    // Windows, que usa as cores escolhidas pelo usuário.
    //
    // É chamada ao abrir e, depois, pelo pulso de 1 segundo quando o alto contraste muda. (O
    // aviso próprio do Windows para isso, HighContrastChanged, não funciona num app sem pacote:
    // inscrever-se nele derruba o app com o erro 0x80070490. Verificado em 08/12/2026.)
    private void ApplyTitleBarColors()
    {
        var bar = AppWindow.TitleBar;
        _titleBarHighContrast = _accessibility.HighContrast;
        bool own = !_titleBarHighContrast;
        Windows.UI.Color? Pick(byte alpha, byte gray) => own ? Windows.UI.Color.FromArgb(alpha, gray, gray, gray) : null;

        bar.ButtonBackgroundColor = Pick(0, 0);            // transparente
        bar.ButtonInactiveBackgroundColor = Pick(0, 0);
        bar.ButtonForegroundColor = Pick(255, 255);        // desenho branco
        bar.ButtonInactiveForegroundColor = Pick(255, 140); // cinza quando a janela não está em foco
        bar.ButtonHoverBackgroundColor = Pick(36, 255);    // leve clarão ao passar o mouse
        bar.ButtonHoverForegroundColor = Pick(255, 255);
        bar.ButtonPressedBackgroundColor = Pick(56, 255);
        bar.ButtonPressedForegroundColor = Pick(255, 255);
    }

    // ---------- Pulso ----------

    private void OnPulse()
    {
        Live.Update();
        Pulse.Raise();
        // Rede de segurança: se o app abrir sem receber o foco (iniciado por outro programa,
        // por exemplo), o WinUI avisa "ativado" mesmo assim e nunca avisa "desativado".
        // Conferir o foco real aqui corrige o fundo em no máximo 1 segundo. De quebra, o mesmo
        // ponto percebe mudanças de bateria, de animações e de alto contraste.
        UpdateBackground(GetForegroundWindow() == WinRT.Interop.WindowNative.GetWindowHandle(this));
        if (_accessibility.HighContrast != _titleBarHighContrast) ApplyTitleBarColors();
    }

    // Janela minimizada não é visível: para o pulso. Ao voltar, atualiza na hora e religa.
    private void OnVisibilityChanged(object sender, WindowVisibilityChangedEventArgs e)
    {
        if (e.Visible)
        {
            OnPulse();
            _pulseTimer.Start();
        }
        else
        {
            _pulseTimer.Stop();
        }
        Diag.Log(e.Visible ? "pulso: ligado" : "pulso: parado");
    }

    private void OnActivated(object sender, WindowActivatedEventArgs e) =>
        UpdateBackground(e.WindowActivationState != WindowActivationState.Deactivated);

    // ---------- Fundo ----------

    private void CreateBackground()
    {
        _background?.Detach();
        _background = _settings.Background switch
        {
            BackgroundKind.Hyperspace => new HyperspaceBackground(BackgroundHost),
            BackgroundKind.Particles => new ParticlesBackground(BackgroundHost),
            BackgroundKind.RetroNeon => new RetroNeonBackground(BackgroundHost),
            BackgroundKind.PixelStage => new PixelStageBackground(BackgroundHost),
            BackgroundKind.GamePanel => new GamePanelBackground(BackgroundHost),
            _ => null,
        };
        _backgroundMode = BackgroundMode.Hidden; // um fundo novo nasce escondido
    }

    // Pergunta ao BackgroundPolicy (no Core) o que fazer e aplica. A regra em si não mora aqui.
    private void UpdateBackground(bool focused)
    {
        BackgroundMode mode = BackgroundPolicy.Decide(_settings.Background, focused,
            _uiSettings.AnimationsEnabled, IsOnBattery(), _accessibility.HighContrast);
        if (mode == _backgroundMode) return;

        _backgroundMode = mode;
        _background?.Apply(mode);
        Diag.Log($"fundo: {mode}");
    }

    private void BackgroundMenu_Click(object sender, RoutedEventArgs e)
    {
        // A Tag de cada item do menu é o nome do valor do enum (ver o XAML).
        var kind = Enum.Parse<BackgroundKind>((string)((FrameworkElement)sender).Tag);
        if (kind == _settings.Background) return;

        _settings = _settings with { Background = kind }; // "with" copia o record trocando um campo
        try
        {
            SettingsStore.Save(SettingsStore.DefaultPath, _settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Não conseguiu gravar: o fundo troca agora, só não será lembrado na próxima abertura.
            Diag.Log("configuração: não gravou (" + ex.Message + ")");
        }

        CreateBackground();
        UpdateBackground(focused: true); // o usuário acabou de clicar aqui
    }

    // ---------- Navegação: home, lista de uma área, ferramenta ----------

    // Abrir uma área, a partir da home. Área com uma ferramenta só (Perfis) abre direto nela;
    // as outras abrem a lista das suas ferramentas.
    private void OpenArea(Area area, FrameworkElement tile) => LeaveHome(tile, () =>
    {
        _area = area;
        if (area.ToolIds.Count == 1) ShowTool(ToolCatalog.Get(area.ToolIds[0]));
        else ShowList(area, focusToolId: null);
    });

    // O Histórico abre como uma ferramenta; a animação parte do próprio botão.
    private void HistoryButton_Click(object sender, RoutedEventArgs e) =>
        LeaveHome(HistoryButton, () => ShowTool(ToolCatalog.History));

    // Sai da home: roda a animação a partir de "from" e chama "show", que põe o conteúdo na tela.
    // "Action" é o tipo de uma função sem parâmetros e sem retorno (como void (*)(void) em C).
    // "async void" só é aceitável em tratadores de evento como este: permite usar "await"
    // para esperar a animação sem congelar a janela.
    private async void LeaveHome(FrameworkElement from, Action show)
    {
        if (_opening || ToolLayer.Visibility == Visibility.Visible) return;
        _opening = true;

        if (_uiSettings.AnimationsEnabled)
            await ZoomFromAsync(from);

        Launcher.Visibility = Visibility.Collapsed;
        HistoryButton.Visibility = Visibility.Collapsed; // o Histórico só abre a partir da home
        ToolLayer.Visibility = Visibility.Visible;
        show();
        ZoomLayer.Visibility = Visibility.Collapsed;
        _opening = false;
    }

    // Mostra a lista das ferramentas de uma área, com o foco na linha pedida.
    private void ShowList(Area area, string? focusToolId)
    {
        _openTool = null;
        var list = new AreaView(area, focusToolId);
        list.ToolRequested += ShowTool;

        ToolTitle.Text = area.Name;
        ToolPanel.Visibility = Visibility.Collapsed; // a lista fica direto sobre o fundo
        ToolContent.Content = list;                  // a tela anterior sai e se desinscreve do pulso
        Diag.Log($"tela: area {area.Id}");
    }

    private void ShowTool(ToolInfo tool)
    {
        _openTool = tool;
        ToolTitle.Text = tool.Title;
        ToolPanel.Visibility = Visibility.Visible;
        ToolContent.Content = tool.CreateView();
        BackButton.Focus(FocusState.Programmatic);
        Diag.Log($"tela: {tool.Id}");
    }

    // Voltar (o botão ou Esc) sobe um nível: da ferramenta para a lista da área, e daí para a home.
    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (ToolLayer.Visibility != Visibility.Visible) return;
        string? left = _openTool?.Id; // de qual ferramenta o usuário está saindo (null = da lista)

        // "is { ToolIds.Count: > 1 }" = não é null e tem mais de uma ferramenta, ou seja, tem lista.
        if (left is not null && _area is { ToolIds.Count: > 1 })
        {
            ShowList(_area, left); // o foco volta para a linha da mesma ferramenta
        }
        else
        {
            _openTool = null;
            ToolContent.Content = null;
            ToolLayer.Visibility = Visibility.Collapsed;
            Launcher.Visibility = Visibility.Visible;
            Launcher.FocusArea(_area?.Id); // o foco volta para o ícone da mesma área
            _area = null;
            HistoryButton.Visibility = Visibility.Visible;
            Diag.Log("tela: launcher");
        }
        // Saiu de uma ferramenta: ela pode ter mudado alguma coisa, então relê as situações.
        if (left is not null) ToolStatus.Refresh(left);
    }

    // Faz o retângulo ZoomLayer crescer da posição do cartão até ocupar a janela, em 450 ms.
    // Devolve uma Task que termina quando a animação acaba, para o chamador poder dar "await".
    private Task ZoomFromAsync(FrameworkElement card)
    {
        // Onde o cartão está, em coordenadas da janela.
        Rect from = card.TransformToVisual(Root).TransformBounds(new Rect(0, 0, card.ActualWidth, card.ActualHeight));

        // ZoomLayer tem o tamanho da janela; começamos com ele encolhido e deslocado para
        // coincidir com o cartão, e animamos até escala 1 e deslocamento 0.
        ZoomTransform.ScaleX = from.Width / Root.ActualWidth;
        ZoomTransform.ScaleY = from.Height / Root.ActualHeight;
        ZoomTransform.TranslateX = from.X;
        ZoomTransform.TranslateY = from.Y;
        ZoomLayer.Visibility = Visibility.Visible;

        var storyboard = new Storyboard();
        void Animate(string property, double to)
        {
            var animation = new DoubleAnimation
            {
                To = to,
                Duration = TimeSpan.FromMilliseconds(450),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, // rápido no início, suave no fim
            };
            Storyboard.SetTarget(animation, ZoomTransform);
            Storyboard.SetTargetProperty(animation, property);
            storyboard.Children.Add(animation);
        }
        Animate("ScaleX", 1);
        Animate("ScaleY", 1);
        Animate("TranslateX", 0);
        Animate("TranslateY", 0);

        var finished = new TaskCompletionSource();
        storyboard.Completed += (_, _) =>
        {
            storyboard.Stop(); // solta os valores, para a próxima abertura poder defini-los de novo
            finished.SetResult();
        };
        storyboard.Begin();
        return finished.Task;
    }

    // ---------- API do Windows ----------

    // Devolve a janela que está com o foco agora.
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    // Cópia da struct SYSTEM_POWER_STATUS do <windows.h>.
    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus; // 0 = na bateria, 1 = na tomada, 255 = desconhecido
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    private static bool IsOnBattery() =>
        GetSystemPowerStatus(out SYSTEM_POWER_STATUS status) && status.ACLineStatus == 0;

    // Só para as medições: anota quanto tempo passou do início do processo até o primeiro quadro desenhado.
    private void LogFirstFrame()
    {
        void OnRendered(object? sender, RenderedEventArgs e)
        {
            CompositionTarget.Rendered -= OnRendered;
            double ms = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
            Diag.Log($"primeiro quadro: {ms:F0} ms");
        }
        CompositionTarget.Rendered += OnRendered;
    }
}
