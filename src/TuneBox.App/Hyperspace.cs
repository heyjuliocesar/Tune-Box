using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI.ViewManagement;

namespace TuneBox.App;

// Fundo "Hiperespaço": estrelas que nascem no centro e correm em direção às bordas.
//
// Como funciona: em vez de redesenhar as estrelas no nosso código a cada quadro (o que
// ocuparia a thread da interface), entregamos ao "compositor" do Windows uma lista de
// retângulos e uma fórmula de movimento. O compositor roda em outra thread e usa a placa
// de vídeo, então a animação continua lisa mesmo se a interface estiver ocupada.
//
// Para ficar barato, as estrelas não se movem uma a uma. Elas ficam paradas dentro de
// algumas "cascas", e só o zoom de cada casca é animado: ampliar a casca a partir do centro
// empurra todas as estrelas dela para fora e alonga o risco de cada uma, de uma vez.
// (A primeira versão animava cada estrela: 660 fórmulas por quadro e 38% de um núcleo.)
internal sealed class Hyperspace
{
    private const int ShellCount = 10;
    private const int StarsPerShell = 22;

    // O céu é montado numa régua própria, em que 1000 unidades = do centro até o canto da
    // janela. Quando a janela muda de tamanho, o conjunto inteiro é ampliado ou reduzido
    // para o canto continuar em 1000 (ver SizeChanged, no fim do construtor).
    private const float Radius = 1000f;

    // Cada casca cresce de MinZoom até MaxZoom e recomeça. As estrelas ficam entre 500 e 1000
    // unidades do centro, então com zoom 2 até a mais próxima já passou do canto da janela.
    private const float MinZoom = 0.01f;
    private const float MaxZoom = 2f;

    // O "relógio" é um número T que vai de 0 a 1 em ClockSeconds e recomeça.
    // Todas as cascas leem esse mesmo número, então pausar o relógio pausa tudo de uma vez.
    private const double ClockSeconds = 60;

    private readonly CompositionPropertySet _clock;
    private readonly ScalarKeyFrameAnimation _clockAnimation;
    private readonly UISettings _uiSettings = new();
    private bool _running;

    public Hyperspace(FrameworkElement host)
    {
        Compositor compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;

        _clock = compositor.CreatePropertySet();
        _clock.InsertScalar("T", 0f);

        _clockAnimation = compositor.CreateScalarKeyFrameAnimation();
        // Começa de onde T estava (this.StartingValue) e anda 1 inteiro. É isso que permite
        // parar o relógio e depois continuar do mesmo ponto. O "- Floor(...)" joga fora a parte
        // inteira, para T não crescer sem limite depois de muitas paradas.
        const string start = "this.StartingValue - Floor(this.StartingValue)";
        _clockAnimation.InsertExpressionKeyFrame(0f, start);
        _clockAnimation.InsertExpressionKeyFrame(1f, start + " + 1", compositor.CreateLinearEasingFunction());
        _clockAnimation.Duration = TimeSpan.FromSeconds(ClockSeconds);
        _clockAnimation.IterationBehavior = AnimationIterationBehavior.Forever;

        // Um "container" posicionado no centro da janela; as cascas são filhas dele,
        // então a posição (0,0) dentro de uma casca é o centro da tela.
        ContainerVisual center = compositor.CreateContainerVisual();
        CompositionColorBrush white = compositor.CreateColorBrush(Colors.White);
        var random = new Random(7); // semente fixa: o céu é igual em toda execução

        // "p" é o progresso da casca, de 0 (recém-nascida no centro) a 1 (saiu da tela).
        // Mod(x, 1) pega só a parte fracionária, então ao chegar em 1 ela recomeça.
        // "k" é quantas viagens a casca faz por ciclo do relógio (a velocidade) e "phase"
        // espalha as largadas para sempre haver cascas em todos os estágios.
        const string p = "Mod(clock.T * k + phase, 1)";

        for (int s = 0; s < ShellCount; s++)
        {
            ContainerVisual shell = compositor.CreateContainerVisual();

            for (int i = 0; i < StarsPerShell; i++)
            {
                float angle = random.NextSingle() * MathF.Tau;         // direção, em radianos (Tau = 2*pi)
                float distance = Radius * (0.5f + 0.5f * random.NextSingle());

                SpriteVisual star = compositor.CreateSpriteVisual();
                star.Size = new Vector2(36f, 3f);                       // um risco fino
                star.CenterPoint = new Vector3(18f, 1.5f, 0);           // gira em torno do próprio meio
                star.RotationAngle = angle;                             // aponta o risco para fora
                star.Offset = new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0) * distance
                              - star.CenterPoint;
                star.Brush = white;
                shell.Children.InsertAtTop(star);
            }

            // Zoom exponencial: a casca multiplica de tamanho no mesmo ritmo o tempo todo,
            // que é como algo se aproximando em velocidade constante aparece na tela.
            ExpressionAnimation zoom = compositor.CreateExpressionAnimation(
                $"Vector3(1, 1, 0) * minZoom * Pow(maxZoom / minZoom, {p}) + Vector3(0, 0, 1)");
            zoom.SetScalarParameter("minZoom", MinZoom);
            zoom.SetScalarParameter("maxZoom", MaxZoom);

            // Brilho: a casca nasce apagada e acende.
            ExpressionAnimation opacity = compositor.CreateExpressionAnimation($"Min({p} * 4, 1)");

            // Sorteado uma vez por casca: zoom e brilho precisam do MESMO k, senão saem de
            // sincronia com o tempo e a casca apaga no meio do caminho.
            float k = random.Next(9, 15); // inteiro, para o recomeço do relógio não dar salto

            foreach (ExpressionAnimation expression in new[] { zoom, opacity })
            {
                expression.SetReferenceParameter("clock", _clock);
                expression.SetScalarParameter("k", k);
                expression.SetScalarParameter("phase", (float)s / ShellCount);
            }

            shell.StartAnimation("Scale", zoom);
            shell.StartAnimation("Opacity", opacity);
            center.Children.InsertAtTop(shell);
        }

        ElementCompositionPreview.SetElementChildVisual(host, center);

        // Quando a janela muda de tamanho: mantém o container no centro e ajusta a ampliação
        // para que 1000 unidades continuem indo do centro até o canto.
        host.SizeChanged += (_, e) =>
        {
            var half = new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height) / 2;
            center.Offset = new Vector3(half, 0);
            center.Scale = new Vector3(half.Length() / Radius, half.Length() / Radius, 1);
        };
    }

    // Liga ou pausa o fundo. Mesmo pedindo "ligar", ele fica parado se o Windows estiver com
    // "Efeitos de animação" desligado (Configurações > Acessibilidade > Efeitos visuais);
    // nesse caso as estrelas aparecem como um céu parado.
    public void SetRunning(bool wanted)
    {
        bool run = wanted && _uiSettings.AnimationsEnabled;
        if (run == _running) return;
        _running = run;

        // Parar remove a animação do compositor, e T fica com o último valor (as estrelas
        // congelam onde estavam). Só "pausar" a animação deixava o compositor acordado,
        // gastando de 5% a 8% de um núcleo sem desenhar nada novo.
        if (run)
            _clock.StartAnimation("T", _clockAnimation);
        else
            _clock.StopAnimation("T");

        Diag.Log(run ? "fundo: rodando" : "fundo: pausado");
    }
}
