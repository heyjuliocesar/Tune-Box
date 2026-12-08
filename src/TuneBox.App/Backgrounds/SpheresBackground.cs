using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;

namespace TuneBox.App.Backgrounds;

// Fundo "Esferas": sete bolas de tamanhos diferentes flutuando à direita, com a luz vindo de
// cima à esquerda. Cada bola é um círculo com um degradê redondo cujo ponto mais claro fica
// fora do centro (é isso que dá o volume) e uma sombra macia por baixo.
//
// Custo: 7 fórmulas por quadro (uma por bola).
internal sealed class SpheresBackground : AnimatedBackground
{
    // Cada bola: posição em fração da janela (x, y), raio em fração da altura, profundidade
    // (quanto maior, mais perto: anda mais com o mouse) e desvio do matiz em relação ao da área.
    private static readonly (float X, float Y, float R, float Depth, float Shift)[] Balls =
    [
        (0.60f, 0.20f, 0.075f, 0.3f, 0), (0.93f, 0.10f, 0.16f, 0.5f, 30), (0.76f, 0.52f, 0.30f, 1.0f, 0),
        (0.52f, 0.72f, 0.055f, 0.7f, 30), (0.97f, 0.78f, 0.22f, 1.6f, -14), (0.66f, 0.93f, 0.11f, 1.3f, 14),
        (0.45f, 0.30f, 0.025f, 0.4f, 0),
    ];

    public SpheresBackground(FrameworkElement host) : base(host)
    {
        AddBase();
        // Um clarão grande atrás das bolas.
        Center.Children.InsertAtTop(Glow(At(0.78f, 0.45f), new Vector2(W * 0.55f, H * 0.8f), 0, GlowBrush(0, 80, 42, 0.42f)));

        for (int i = 0; i < Balls.Length; i++)
        {
            (float x, float y, float size, float depth, float shift) = Balls[i];
            float r = size * H;

            // A bola e a sombra dela ficam num grupo; (0,0) do grupo é o centro da bola.
            ContainerVisual ball = Compositor.CreateContainerVisual();
            ball.Opacity = depth > 1.2f ? 0.75f : 1f; // as mais próximas ficam um pouco transparentes
            ball.Children.InsertAtTop(Glow(new Vector2(r * 0.1f, r * 0.55f), new Vector2(r * 1.35f, r * 1.1f), 0,
                GlowBrush(shift, 70, 4, 0.55f)));

            // O corpo: do ponto de luz (claro) até a borda (escura), que some no último trecho.
            CompositionRadialGradientBrush body = Compositor.CreateRadialGradientBrush();
            body.GradientOriginOffset = new Vector2(-0.19f, -0.21f); // o ponto de luz, acima e à esquerda do centro
            body.ColorStops.Add(Stop(0f, shift, 90, 82, 1));
            body.ColorStops.Add(Stop(0.3f, shift, 72, 56, 1));
            body.ColorStops.Add(Stop(0.75f, shift + 18, 65, 26, 1));
            body.ColorStops.Add(Stop(0.96f, shift + 28, 60, 15, 1));
            body.ColorStops.Add(Stop(1f, shift + 28, 60, 15, 0));
            ball.Children.InsertAtTop(Glow(Vector2.Zero, new Vector2(r, r), 0, body));

            // A bola sobe e desce devagar (4 vezes por minuto, cada uma no seu tempo) e se
            // desloca com a câmera conforme a profundidade.
            Vector2 at = At(x, y);
            ExpressionAnimation bob = Formula(
                "Vector3(x - cam.P.X * 85 * depth, y - cam.P.Y * 60 * depth + 17 * Sin(6.2831853 * clock.T * 4 + phase), 0)");
            bob.SetScalarParameter("x", at.X);
            bob.SetScalarParameter("y", at.Y);
            bob.SetScalarParameter("depth", depth);
            bob.SetScalarParameter("phase", i * 1.7f);
            ball.StartAnimation("Offset", bob);
            Center.Children.InsertAtTop(ball);
        }

        AddShade();
    }
}
