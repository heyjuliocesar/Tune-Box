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

    // A janela padrão (1100 x 700) medida nessa régua. Os fundos da 1.1 foram desenhados em
    // frações da janela (como na prévia), e At() converte a fração para a régua.
    protected const float W = 1700f, H = 1070f;
    protected static Vector2 At(float x, float y) => new((x - 0.5f) * W, (y - 0.5f) * H);

    private readonly FrameworkElement _host;
    private readonly ScalarKeyFrameAnimation _clockAnimation;
    private bool _running;

    // As cores que acompanham a área em foco. De cada uma guardamos a "receita": o desvio do
    // matiz em relação ao da área, a saturação, a luz e a opacidade (ver Hsl, no Core).
    private readonly List<(CompositionObject Target, float Shift, float S, float L, float Alpha)> _tints = new();

    protected Compositor Compositor { get; }
    protected ContainerVisual Center { get; }
    private CompositionPropertySet Clock { get; }
    private CompositionPropertySet Camera { get; } // P = para onde a "câmera" olha (ver Look)

    // O "relógio" é um número T que anda 1 inteiro a cada clockSeconds. Todas as fórmulas
    // leem esse mesmo número, então parar o relógio congela o fundo inteiro de uma vez.
    // Um fundo com movimentos bem lentos pede um relógio mais longo.
    protected AnimatedBackground(FrameworkElement host, double clockSeconds = 60)
    {
        _host = host;
        Compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;

        Clock = Compositor.CreatePropertySet();
        Clock.InsertScalar("T", 0f);
        Camera = Compositor.CreatePropertySet();
        Camera.InsertVector2("P", Vector2.Zero);

        // Começa de onde T estava (this.StartingValue) e anda 1 inteiro; é isso que permite
        // parar e depois continuar do mesmo ponto. O "- Floor(...)" joga fora a parte inteira,
        // para T não crescer sem limite depois de muitas paradas.
        const string start = "this.StartingValue - Floor(this.StartingValue)";
        _clockAnimation = Compositor.CreateScalarKeyFrameAnimation();
        _clockAnimation.InsertExpressionKeyFrame(0f, start);
        _clockAnimation.InsertExpressionKeyFrame(1f, start + " + 1", Compositor.CreateLinearEasingFunction());
        _clockAnimation.Duration = TimeSpan.FromSeconds(clockSeconds);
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

    // Cria uma fórmula que pode usar "clock.T" e "cam.P". As classes filhas usam isto para animar grupos.
    protected ExpressionAnimation Formula(string expression)
    {
        ExpressionAnimation animation = Compositor.CreateExpressionAnimation(expression);
        animation.SetReferenceParameter("clock", Clock);
        animation.SetReferenceParameter("cam", Camera);
        return animation;
    }

    // ---------- Cor da área e câmera (usadas pelos fundos da 1.1) ----------

    // Tinge o fundo com o matiz da área em foco. Com o fundo rodando, cada cor vai até a nova
    // em 0,9 s; parado ou escondido, troca na hora (1 ms é o menor tempo que o compositor aceita).
    // São animações curtas, que acabam sozinhas: depois delas o compositor volta a descansar.
    public void SetHue(float hue)
    {
        foreach ((CompositionObject target, float shift, float s, float l, float alpha) in _tints)
        {
            (byte r, byte g, byte b) = Hsl.ToRgb(hue + shift, s, l);
            ColorKeyFrameAnimation animation = Compositor.CreateColorKeyFrameAnimation();
            animation.InsertKeyFrame(1f, Windows.UI.Color.FromArgb((byte)(alpha * 255), r, g, b));
            animation.Duration = TimeSpan.FromMilliseconds(_running ? 900 : 1);
            target.StartAnimation("Color", animation);
        }
    }

    // Aponta a câmera: target vai de -0,5 a 0,5 em cada eixo (0 = meio da janela). As camadas
    // que usam "cam.P" na fórmula se deslocam ao contrário, e as mais "próximas" andam mais.
    public void Look(Vector2 target)
    {
        Vector2KeyFrameAnimation animation = Compositor.CreateVector2KeyFrameAnimation();
        animation.InsertKeyFrame(1f, target);
        animation.Duration = TimeSpan.FromMilliseconds(_running ? 700 : 1);
        Camera.StartAnimation("P", animation);
    }

    // Um ponto de um degradê cuja cor acompanha a área. Nasce transparente; SetHue põe a cor.
    protected CompositionColorGradientStop Stop(float offset, float shift, float s, float l, float alpha)
    {
        CompositionColorGradientStop stop = Compositor.CreateColorGradientStop(offset, Microsoft.UI.Colors.Transparent);
        _tints.Add((stop, shift, s, l, alpha));
        return stop;
    }

    // O pincel de uma mancha de luz: um degradê redondo, forte no meio e que some nas bordas.
    // Por ser "relativo" ao desenho que o usa, o mesmo pincel serve para manchas de vários tamanhos.
    protected CompositionRadialGradientBrush GlowBrush(float shift, float s, float l, float alpha)
    {
        CompositionRadialGradientBrush brush = Compositor.CreateRadialGradientBrush();
        brush.ColorStops.Add(Stop(0f, shift, s, l, alpha));
        brush.ColorStops.Add(Stop(0.45f, shift, s, l, alpha * 0.45f));
        brush.ColorStops.Add(Stop(1f, shift, s, l, 0f)); // a mesma cor, transparente
        return brush;
    }

    // Uma mancha de luz: elipse com centro em "center", raios "radius" e girada "angle" radianos.
    protected SpriteVisual Glow(Vector2 center, Vector2 radius, float angle, CompositionBrush brush)
    {
        SpriteVisual glow = Compositor.CreateSpriteVisual();
        glow.Size = radius * 2;
        glow.Offset = new Vector3(center - radius, 0);
        glow.CenterPoint = new Vector3(radius, 0); // gira em torno do próprio meio
        glow.RotationAngle = angle;
        glow.Brush = brush;
        return glow;
    }

    // A cor de base, que cobre a janela inteira: um degradê escuro no matiz da área, do canto
    // de cima à esquerda ao de baixo à direita.
    protected void AddBase()
    {
        CompositionLinearGradientBrush brush = Compositor.CreateLinearGradientBrush();
        brush.StartPoint = new Vector2(0, 0);
        brush.EndPoint = new Vector2(1, 1);
        brush.ColorStops.Add(Stop(0f, 20, 45, 6, 1));
        brush.ColorStops.Add(Stop(0.6f, 0, 55, 9, 1));
        brush.ColorStops.Add(Stop(1f, -20, 60, 5, 1));

        SpriteVisual sheet = Compositor.CreateSpriteVisual();
        sheet.Size = new Vector2(2 * Radius, 2 * Radius);
        sheet.Offset = new Vector3(-Radius, -Radius, 0);
        sheet.Brush = brush;
        Center.Children.InsertAtTop(sheet);
    }

    // Uma sombra no lado esquerdo, por cima de tudo, para o texto continuar legível sobre
    // qualquer cor. Vai de quase preto na borda esquerda a transparente perto dos 70% da largura.
    protected void AddShade()
    {
        CompositionLinearGradientBrush brush = Compositor.CreateLinearGradientBrush();
        brush.StartPoint = new Vector2(0, 0);
        brush.EndPoint = new Vector2(1, 0);
        brush.ColorStops.Add(Compositor.CreateColorGradientStop(0f, Windows.UI.Color.FromArgb(200, 3, 4, 8)));
        brush.ColorStops.Add(Compositor.CreateColorGradientStop(1f, Windows.UI.Color.FromArgb(0, 3, 4, 8)));

        SpriteVisual shade = Compositor.CreateSpriteVisual();
        shade.Size = new Vector2(Radius + 0.2f * W, 2 * Radius);
        shade.Offset = new Vector3(-Radius, -Radius, 0);
        shade.Brush = brush;
        Center.Children.InsertAtTop(shade);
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
