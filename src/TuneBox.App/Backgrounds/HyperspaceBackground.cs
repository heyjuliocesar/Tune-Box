using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;

namespace TuneBox.App.Backgrounds;

// Fundo "Hiperespaço": estrelas que nascem no centro e correm em direção às bordas.
//
// As estrelas ficam paradas dentro de 10 "cascas", e só o zoom de cada casca é animado:
// ampliar a casca a partir do centro empurra todas as estrelas dela para fora e alonga o
// risco de cada uma, de uma vez. São 20 fórmulas por quadro em vez de 660.
internal sealed class HyperspaceBackground : AnimatedBackground
{
    private const int ShellCount = 10;
    private const int StarsPerShell = 22;

    // Cada casca cresce de MinZoom até MaxZoom e recomeça. As estrelas ficam entre 500 e 1000
    // unidades do centro, então com zoom 2 até a mais próxima já passou do canto da janela.
    private const float MinZoom = 0.01f;
    private const float MaxZoom = 2f;

    public HyperspaceBackground(FrameworkElement host) : base(host)
    {
        CompositionColorBrush white = Compositor.CreateColorBrush(Colors.White);
        var random = new Random(7); // semente fixa: o céu é igual em toda execução

        // "p" é o progresso da casca, de 0 (recém-nascida no centro) a 1 (saiu da tela).
        // Mod(x, 1) pega só a parte fracionária, então ao chegar em 1 ela recomeça.
        // "k" é quantas viagens a casca faz por volta do relógio (a velocidade) e "phase"
        // espalha as largadas para sempre haver cascas em todos os estágios.
        const string p = "Mod(clock.T * k + phase, 1)";

        for (int s = 0; s < ShellCount; s++)
        {
            ContainerVisual shell = Compositor.CreateContainerVisual();

            for (int i = 0; i < StarsPerShell; i++)
            {
                float angle = random.NextSingle() * MathF.Tau; // direção, em radianos (Tau = 2*pi)
                float distance = Radius * (0.5f + 0.5f * random.NextSingle());

                SpriteVisual star = Compositor.CreateSpriteVisual();
                star.Size = new Vector2(36f, 3f);                // um risco fino
                star.CenterPoint = new Vector3(18f, 1.5f, 0);    // gira em torno do próprio meio
                star.RotationAngle = angle;                      // aponta o risco para fora
                star.Offset = new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0) * distance - star.CenterPoint;
                star.Brush = white;
                shell.Children.InsertAtTop(star);
            }

            // Zoom exponencial: a casca multiplica de tamanho no mesmo ritmo o tempo todo,
            // que é como algo se aproximando em velocidade constante aparece na tela.
            ExpressionAnimation zoom = Formula(
                $"Vector3(1, 1, 0) * minZoom * Pow(maxZoom / minZoom, {p}) + Vector3(0, 0, 1)");
            zoom.SetScalarParameter("minZoom", MinZoom);
            zoom.SetScalarParameter("maxZoom", MaxZoom);

            // Brilho: a casca nasce apagada e acende.
            ExpressionAnimation opacity = Formula($"Min({p} * 4, 1)");

            // Sorteado uma vez por casca: zoom e brilho precisam do MESMO k, senão saem de
            // sincronia com o tempo e a casca apaga no meio do caminho.
            float k = random.Next(9, 15); // inteiro, para a volta do relógio não dar salto

            foreach (ExpressionAnimation formula in new[] { zoom, opacity })
            {
                formula.SetScalarParameter("k", k);
                formula.SetScalarParameter("phase", (float)s / ShellCount);
            }

            shell.StartAnimation("Scale", zoom);
            shell.StartAnimation("Opacity", opacity);
            Center.Children.InsertAtTop(shell);
        }
    }
}
