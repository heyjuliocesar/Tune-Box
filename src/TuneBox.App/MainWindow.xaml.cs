using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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
    private readonly AccessibilitySettings _accessibility = new();     // alto contraste ligado?

    private AnimatedBackground? _background;
    private BackgroundKind _backgroundKind;   // qual fundo está criado agora
    private BackgroundMode _backgroundMode = BackgroundMode.Hidden;
    private Area _colorArea = Areas.All[0];   // a área que dá a cor ao fundo
    private Vector2 _mouse;                   // onde o mouse está, de -0,5 a 0,5 (0 = meio da janela)
    private bool _visible = true;             // falso com a janela minimizada ou escondida
    private bool _titleBarHighContrast; // com qual valor as cores da barra de título foram aplicadas

    // Onde o usuário está. Home: _inside falso. Lista de uma área: só _area. Ferramenta: _openTool
    // (com _area dizendo de qual área ela veio; Histórico e Configurações não vêm de nenhuma).
    private bool _inside;
    private Area? _area;
    private ToolInfo? _openTool;

    public MainWindow()
    {
        InitializeComponent(); // monta os controles descritos no XAML
        Title = "TuneBox";
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1100, 700));
        SetUpTitleBar();
        AppWindow.Closing += OnClosing;

        Launcher.AreaRequested += OpenArea;
        // A área em foco na home dá a cor do fundo e puxa a "câmera" um pouco para o lado dela.
        Launcher.AreaSelected += area =>
        {
            _colorArea = area;
            _background?.SetHue(area.Hue);
            AimCamera();
        };

        // A camada de dentro começa escondida, transparente e um pouco menor (ver Swap). As
        // duas camadas crescem e encolhem a partir do meio da janela.
        ToolLayer.Opacity = 0;
        ToolLayer.Scale = new Vector3(InsideAway, InsideAway, 1);
        Root.SizeChanged += (_, e) => Launcher.CenterPoint = ToolLayer.CenterPoint =
            new Vector3((float)e.NewSize.Width / 2, (float)e.NewSize.Height / 2, 0);

        CreateBackground();
        // Trocar o fundo ou o movimento nas Configurações vale na hora.
        Prefs.Changed += () =>
        {
            if (Prefs.Current.Background != _backgroundKind) CreateBackground();
            UpdateBackground();
        };
        // O mouse desloca as camadas do fundo. "handledEventsToo: true" = avisar mesmo quando
        // um botão por cima já tratou o movimento.
        Root.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnPointerMoved), handledEventsToo: true);

        // O pulso: uma vez por segundo, na própria thread da interface.
        // As leituras feitas aqui (memória e processador) levam microssegundos.
        _pulseTimer = DispatcherQueue.CreateTimer();
        _pulseTimer.Interval = TimeSpan.FromSeconds(1);
        _pulseTimer.Tick += (_, _) => OnPulse();
        _pulseTimer.Start();

        VisibilityChanged += OnVisibilityChanged; // minimizou / restaurou

        LogFirstFrame();
        ShowAdminState();
        Diag.CountFrames();
    }

    // ---------- Administrador ----------

    // Diz na barra de título quando o app está sem administrador e, se ele abriu como
    // administrador com OUTRA conta, avisa: os ajustes "da sua conta" seriam os dessa outra.
    private void ShowAdminState()
    {
        if (!App.IsAdmin)
        {
            TitleText.Text = "TuneBox (sem administrador)";
            return;
        }
        string me = Environment.UserName, session = Elevation.SessionUser();
        if (Elevation.SameAccount(me, session)) return;

        // O aviso precisa da janela pronta (XamlRoot), por isso espera o Loaded.
        Root.Loaded += async (_, _) => await new ContentDialog
        {
            XamlRoot = Root.XamlRoot,
            Title = "O TuneBox abriu com outra conta",
            Content = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Text = $"Quem está usando o PC é {session}, mas o TuneBox está rodando como {me}, a conta de administrador cuja senha foi digitada. " +
                       $"Privacidade, Inicialização, Perfis e o Histórico vão valer para {me}, não para {session}. " +
                       "As limpezas, o reparo e as atualizações do Windows valem para o PC inteiro e funcionam normalmente.",
            },
            CloseButtonText = "Entendi",
        }.ShowAsync();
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
        Pulse.Raise();
        // O mesmo ponto percebe mudanças de bateria e de alto contraste.
        UpdateBackground();
        if (_accessibility.HighContrast != _titleBarHighContrast) ApplyTitleBarColors();
    }

    // Janela minimizada não é visível: para o pulso e o fundo. Ao voltar, atualiza na hora e religa.
    private void OnVisibilityChanged(object sender, WindowVisibilityChangedEventArgs e)
    {
        _visible = e.Visible;
        UpdateBackground();
        if (e.Visible)
        {
            OnPulse();
            _pulseTimer.Start();
        }
        else
        {
            _pulseTimer.Stop();
        }
        Diag.CountFrames(e.Visible); // só em medição: o contador também para minimizado
        Diag.Log(e.Visible ? "pulso: ligado" : "pulso: parado");
    }

    // ---------- Fundo ----------

    private void CreateBackground()
    {
        _background?.Detach();
        _backgroundKind = Prefs.Current.Background;
        // Um fundo novo = uma classe nova em Backgrounds, uma linha aqui e uma em SettingsView.
        _background = _backgroundKind switch
        {
            BackgroundKind.LightStage => new LightStageBackground(BackgroundHost),
            BackgroundKind.Spheres => new SpheresBackground(BackgroundHost),
            BackgroundKind.Aurora => new AuroraBackground(BackgroundHost),
            BackgroundKind.Hyperspace => new HyperspaceBackground(BackgroundHost),
            BackgroundKind.Particles => new ParticlesBackground(BackgroundHost),
            BackgroundKind.RetroNeon => new RetroNeonBackground(BackgroundHost),
            BackgroundKind.PixelStage => new PixelStageBackground(BackgroundHost),
            BackgroundKind.GamePanel => new GamePanelBackground(BackgroundHost),
            _ => null,
        };
        _backgroundMode = BackgroundMode.Hidden; // um fundo novo nasce escondido
        _background?.SetHue(_colorArea.Hue);
        AimCamera();
        Diag.Log($"fundo: {_backgroundKind}");
    }

    // Pergunta ao BackgroundPolicy (no Core) o que fazer e aplica. A regra em si não mora aqui.
    private void UpdateBackground()
    {
        BackgroundMode mode = BackgroundPolicy.Decide(_backgroundKind, _visible,
            Ui.CanAnimate, IsOnBattery(), _accessibility.HighContrast);
        if (mode == _backgroundMode) return;

        _backgroundMode = mode;
        _background?.Apply(mode);
        Diag.Log($"fundo: {mode}");
    }

    // O mouse andou: guarda a posição dele como fração da janela e reaponta a câmera.
    // Com o fundo parado ou escondido não faz nada, para a janela sem foco não trabalhar.
    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_backgroundMode != BackgroundMode.Running) return;
        Point p = e.GetCurrentPoint(Root).Position;
        _mouse = new Vector2((float)(p.X / Root.ActualWidth - 0.5), (float)(p.Y / Root.ActualHeight - 0.5));
        AimCamera();
    }

    // A "câmera" do fundo olha para onde o mouse está, mais um desvio conforme a área em foco
    // (a primeira puxa para a esquerda, a última para a direita). É isso que dá profundidade.
    private void AimCamera()
    {
        int index = Areas.All.ToList().IndexOf(_colorArea);
        _background?.Look(_mouse + new Vector2((index - 1.5f) * 0.22f, 0));
    }

    // ---------- Navegação: home, lista de uma área, ferramenta ----------

    // Abrir uma área, a partir da home. Área com uma ferramenta só (Perfis) abre direto nela;
    // as outras abrem a lista das suas ferramentas.
    private void OpenArea(Area area)
    {
        if (_inside) return;
        _area = area;
        Swap(inside: true);
        if (area.ToolIds.Count == 1) ShowTool(ToolCatalog.Get(area.ToolIds[0]));
        else ShowList(area, focusToolId: null);
    }

    // O Histórico e as Configurações abrem como uma ferramenta, a partir dos botões do canto.
    private void HistoryButton_Click(object sender, RoutedEventArgs e) => OpenCorner(ToolCatalog.History);
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenCorner(ToolCatalog.Settings);

    private void OpenCorner(ToolInfo tool)
    {
        if (_inside) return;
        Swap(inside: true);
        ShowTool(tool);
    }

    // Quanto cada camada fica maior ou menor quando está fora da tela: a home sai crescendo
    // (como se viesse para a frente e passasse por quem olha) e o conteúdo entra de um pouco menor.
    private const float HomeAway = 1.3f, InsideAway = 0.92f;

    // A troca entre a home e a camada de dentro. Abrir leva 450 ms e voltar 250 ms; sem
    // movimento (ver Motion, no Core) o tempo é 0 e a troca é imediata.
    // Uma "Transition" anima sozinha toda mudança da propriedade: aqui basta dizer o valor final.
    // "async void" só é aceitável em tratadores de evento e funções como esta, que ninguém
    // espera: permite usar "await" para esperar a animação sem congelar a janela.
    private async void Swap(bool inside)
    {
        _inside = inside;
        int ms = Motion.Milliseconds(opening: inside, Ui.CanAnimate);
        TimeSpan time = TimeSpan.FromMilliseconds(ms);

        foreach (FrameworkElement layer in new FrameworkElement[] { Launcher, ToolLayer })
        {
            layer.OpacityTransition = ms > 0 ? new ScalarTransition { Duration = time } : null;
            layer.ScaleTransition = ms > 0 ? new Vector3Transition { Duration = time } : null;
            layer.Visibility = Visibility.Visible;
            // Só a camada que está entrando responde ao mouse durante a troca.
            layer.IsHitTestVisible = (layer == ToolLayer) == inside;
        }
        Veil.OpacityTransition = ms > 0 ? new ScalarTransition { Duration = time } : null;
        Veil.Opacity = inside ? 1 : 0;
        float home = inside ? HomeAway : 1, content = inside ? 1 : InsideAway;
        Launcher.Opacity = inside ? 0 : 1;
        Launcher.Scale = new Vector3(home, home, 1);
        ToolLayer.Opacity = inside ? 1 : 0;
        ToolLayer.Scale = new Vector3(content, content, 1);
        // Os botões do canto só valem na home.
        HistoryButton.Visibility = SettingsButton.Visibility = inside ? Visibility.Collapsed : Visibility.Visible;

        if (ms > 0) await Task.Delay(ms);
        if (_inside != inside) return; // o usuário já pediu o caminho contrário: deixa com ele

        // A animação acabou: a camada que saiu é tirada de vez (some também para o teclado
        // e para o leitor de tela).
        if (inside)
        {
            Launcher.Visibility = Visibility.Collapsed;
        }
        else
        {
            ToolLayer.Visibility = Visibility.Collapsed;
            ToolContent.Content = null; // a tela da ferramenta sai e se desinscreve do pulso
        }
    }

    // A largura máxima de uma tela de uma coluna (o botão fica perto do texto) e de duas.
    private const double ColumnWidth = 760, WideWidth = 1116;

    // Mostra a lista das ferramentas de uma área, com o foco na linha pedida.
    private void ShowList(Area area, string? focusToolId)
    {
        _openTool = null;
        var list = new AreaView(area, focusToolId);
        list.ToolRequested += ShowTool;

        ToolTitle.Text = area.Name;
        ToolHeader.MaxWidth = ToolContent.MaxWidth = ColumnWidth;
        ToolContent.Content = list;                  // a tela anterior sai e se desinscreve do pulso
        Diag.Log($"tela: area {area.Id}");
    }

    private void ShowTool(ToolInfo tool)
    {
        _openTool = tool;
        ToolTitle.Text = tool.Title;
        ToolHeader.MaxWidth = ToolContent.MaxWidth = tool.Wide ? WideWidth : ColumnWidth;
        ToolContent.Content = tool.CreateView();
        BackButton.Focus(FocusState.Programmatic);
        Diag.Log($"tela: {tool.Id}");
    }

    // Voltar (o botão ou Esc) sobe um nível: da ferramenta para a lista da área, e daí para a home.
    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_inside) return;
        string? left = _openTool?.Id; // de qual ferramenta o usuário está saindo (null = da lista)

        // "is { ToolIds.Count: > 1 }" = não é null e tem mais de uma ferramenta, ou seja, tem lista.
        if (left is not null && _area is { ToolIds.Count: > 1 })
        {
            ShowList(_area, left); // o foco volta para a linha da mesma ferramenta
        }
        else
        {
            _openTool = null;
            Swap(inside: false);
            Launcher.FocusArea(_area?.Id); // o foco volta para o ícone da mesma área
            _area = null;
            Diag.Log("tela: launcher");
        }
        // Saiu de uma ferramenta: ela pode ter mudado alguma coisa, então relê as situações.
        if (left is not null) ToolStatus.Refresh(left);
    }

    // ---------- API do Windows ----------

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

    // O usuário pediu para fechar a janela. Se uma tarefa demorada está rodando, segura o
    // fechamento e pergunta antes (defeito 2 do QA da 1.4: fechava sem avisar).
    private bool _closeConfirmed;

    private async void OnClosing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        Job? running = Jobs.All.FirstOrDefault(j => j.Running);
        if (running is null || _closeConfirmed) return;

        args.Cancel = true; // não fecha agora; quem decide é a resposta abaixo
        if (await Ui.ConfirmAsync(Root.XamlRoot, "Fechar com uma tarefa rodando?",
                "O TuneBox fecha no meio desta tarefa: " + running.State,
                "A tarefa pode parar pela metade ou continuar sem o TuneBox, e o resultado não vai para o histórico.",
                "Não tem como desfazer. Para não arriscar, espere a tarefa terminar.", "Fechar mesmo assim"))
        {
            _closeConfirmed = true;
            Close();
        }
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
