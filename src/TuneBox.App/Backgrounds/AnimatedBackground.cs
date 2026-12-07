using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using TuneBox.Core;

namespace TuneBox.App.Backgrounds;

// Base de todo fundo animado. Cuida do que é igual em todos: o relógio, ligar/congelar/esconder
// e manter o desenho centralizado. Cada fundo (Hiperespaço, Partículas) herda desta classe e
// só monta os seus desenhos dentro de "Center".
//
// Como funciona: em vez de redesenhar no nosso código a cada quadro (o que ocuparia a thread
// da interface), entregamos ao "compositor" do Windows uma lista de retângulos e uma fórmula
// de movimento. O compositor roda em outra thread e usa a placa de vídeo.
//
// Regra de custo (medida no protótipo): cada desenho animado individualmente custa CPU, então
// os desenhos ficam parados dentro de poucos grupos e só os grupos são animados.
internal abstract class AnimatedBackground
{
    // O céu é montado numa régua própria, em que 1000 unidades = do centro até o canto da
    // janela. Quando a janela muda de tamanho, o conjunto inteiro é ampliado ou reduzido.
    protected const float Radius = 1000f;

    // O "relógio" é um número T que anda 1 inteiro a cada ClockSeconds. Todas as fórmulas
    // leem esse mesmo número, então parar o relógio congela o fundo inteiro de uma vez.
    private const double ClockSeconds = 60;

    private readonly FrameworkElement _host;
    private readonly ScalarKeyFrameAnimation _clockAnimation;
    private bool _running;

    protected Compositor Compositor { get; }
    protected ContainerVisual Center { get; }
    private CompositionPropertySet Clock { get; }

    protected AnimatedBackground(FrameworkElement host)
    {
        _host = host;
        Compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;

        Clock = Compositor.CreatePropertySet();
        Clock.InsertScalar("T", 0f);

        // Começa de onde T estava (this.StartingValue) e anda 1 inteiro; é isso que permite
        // parar e depois continuar do mesmo ponto. O "- Floor(...)" joga fora a parte inteira,
        // para T não crescer sem limite depois de muitas paradas.
        const string start = "this.StartingValue - Floor(this.StartingValue)";
        _clockAnimation = Compositor.CreateScalarKeyFrameAnimation();
        _clockAnimation.InsertExpressionKeyFrame(0f, start);
        _clockAnimation.InsertExpressionKeyFrame(1f, start + " + 1", Compositor.CreateLinearEasingFunction());
        _clockAnimation.Duration = TimeSpan.FromSeconds(ClockSeconds);
        _clockAnimation.IterationBehavior = AnimationIterationBehavior.Forever;

        // Um "container" no centro da janela: a posição (0,0) dentro dele é o meio da tela.
        Center = Compositor.CreateContainerVisual();
        Center.IsVisible = false; // só aparece quando Apply mandar
        ElementCompositionPreview.SetElementChildVisual(host, Center);

        host.SizeChanged += OnSizeChanged;
        Fit(host.ActualSize);
    }

    // Aplica a decisão do BackgroundPolicy: rodando, congelado ou escondido.
    public void Apply(BackgroundMode mode)
    {
        Center.IsVisible = mode != BackgroundMode.Hidden;

        bool run = mode == BackgroundMode.Running;
        if (run == _running) return;
        _running = run;

        // Parar remove a animação do compositor e T fica com o último valor: o desenho congela
        // onde estava e o compositor para de trabalhar.
        if (run)
            Clock.StartAnimation("T", _clockAnimation);
        else
            Clock.StopAnimation("T");
    }

    // Tira o fundo da tela de vez (usado ao trocar de fundo).
    public void Detach()
    {
        Apply(BackgroundMode.Hidden);
        _host.SizeChanged -= OnSizeChanged;
        ElementCompositionPreview.SetElementChildVisual(_host, null);
    }

    // Cria uma fórmula que pode usar "clock.T". As classes filhas usam isto para animar grupos.
    protected ExpressionAnimation Formula(string expression)
    {
        ExpressionAnimation animation = Compositor.CreateExpressionAnimation(expression);
        animation.SetReferenceParameter("clock", Clock);
        return animation;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) =>
        Fit(new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height));

    // Mantém o container no centro e ajusta a ampliação para 1000 unidades irem até o canto.
    private void Fit(Vector2 size)
    {
        Vector2 half = size / 2;
        float zoom = MathF.Max(half.Length(), 1f) / Radius;
        Center.Offset = new Vector3(half, 0);
        Center.Scale = new Vector3(zoom, zoom, 1);
    }
}
