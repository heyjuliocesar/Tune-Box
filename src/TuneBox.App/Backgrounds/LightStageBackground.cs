using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;

namespace TuneBox.App.Backgrounds;

// Fundo "Palco de luz" (o padrão da 1.1): dois feixes de luz vindos do alto à esquerda, dois
// clarões e poeira subindo devagar, como num palco. Tudo é mancha de luz (elipse com degradê
// que some nas bordas), tingida pela cor da área em foco.
//
// Custo: 5 fórmulas por quadro (uma para os feixes e uma para cada camada de poeira).
internal sealed class LightStageBackground : AnimatedBackground
{
    private const int DustLayers = 4;
    private const int DotsPerLayer = 12;
    private const float Tile = 1400f; // altura do "ladrilho" de poeira, maior que a janela

    // Relógio de 5 minutos: a poeira sobe um ladrilho inteiro por volta, bem devagar.
    public LightStageBackground(FrameworkElement host) : base(host, clockSeconds: 300)
    {
        AddBase();

        // Os dois feixes ficam num grupo preso ao "refletor", fora da tela, no alto à esquerda.
        // Girar o grupo balança os dois juntos; a câmera (mouse) também os inclina um pouco.
        Vector2 lamp = At(0.14f, -0.05f);
        ContainerVisual beams = Compositor.CreateContainerVisual();
        beams.Offset = new Vector3(lamp, 0);
        beams.Children.InsertAtTop(Glow(At(0.16f, -0.04f) - lamp, new Vector2(W * 0.62f, H * 0.20f), 0.74f, GlowBrush(12, 40, 82, 0.34f)));
        beams.Children.InsertAtTop(Glow(At(0.12f, -0.06f) - lamp, new Vector2(W * 0.40f, H * 0.07f), 0.86f, GlowBrush(12, 35, 90, 0.30f)));
        // Vai e volta 10 vezes por volta do relógio (a cada 30 s). 6.2831853 é 2*pi.
        beams.StartAnimation("RotationAngle", Formula("0.035 * Sin(6.2831853 * clock.T * 10) - cam.P.X * 0.09"));
        Center.Children.InsertAtTop(beams);

        // Dois clarões parados: um vindo do chão e um à direita, num matiz vizinho.
        Center.Children.InsertAtTop(Glow(At(0.45f, 1.02f), new Vector2(W * 0.70f, H * 0.30f), 0, GlowBrush(0, 60, 55, 0.30f)));
        Center.Children.InsertAtTop(Glow(At(0.85f, 0.35f), new Vector2(W * 0.40f, H * 0.55f), 0, GlowBrush(-25, 70, 38, 0.30f)));

        // A poeira: grãos pequenos e nítidos, e alguns grandes e apagados (parecem desfocados).
        // Dois pincéis servem para todos os grãos.
        CompositionRadialGradientBrush small = GlowBrush(0, 50, 88, 0.6f);
        CompositionRadialGradientBrush large = GlowBrush(0, 50, 88, 0.22f);
        var random = new Random(7); // semente fixa: os grãos nascem sempre no mesmo lugar

        for (int l = 0; l < DustLayers; l++)
        {
            ContainerVisual layer = Compositor.CreateContainerVisual();
            for (int i = 0; i < DotsPerLayer; i++)
            {
                // Elevar ao cubo faz quase todos os grãos saírem pequenos e poucos saírem grandes.
                float r = 2.5f + 30f * MathF.Pow(random.NextSingle(), 3);
                var at = new Vector2((random.NextSingle() - 0.5f) * 2 * Radius, (random.NextSingle() - 0.5f) * Tile);
                // Cada grão é desenhado duas vezes, um ladrilho abaixo do outro: quando a
                // camada termina de subir um ladrilho, a cópia está exatamente onde o original
                // começou, e o recomeço não aparece.
                foreach (float copy in new[] { 0f, Tile })
                    layer.Children.InsertAtTop(Glow(at + new Vector2(0, copy), new Vector2(r, r), 0, r > 12 ? large : small));
            }

            // A camada balança para os lados, sobe sem parar e se desloca com a câmera.
            // Mod(x, 1) pega só a parte fracionária: sobe um ladrilho e recomeça.
            ExpressionAnimation drift = Formula(
                "Vector3(37 * Sin(6.2831853 * (clock.T * waves + phase)) - cam.P.X * depth, " +
                "-tile * Mod(clock.T * laps, 1) - cam.P.Y * depth * 0.7, 0)");
            drift.SetScalarParameter("waves", 9f + l);        // inteiro, para a volta do relógio não dar salto
            drift.SetScalarParameter("phase", l / (float)DustLayers);
            drift.SetScalarParameter("laps", 1f + l % 2);     // metade das camadas sobe no dobro da velocidade
            drift.SetScalarParameter("depth", 35f * (l + 1)); // as camadas "da frente" andam mais com o mouse
            drift.SetScalarParameter("tile", Tile);
            layer.StartAnimation("Offset", drift);
            Center.Children.InsertAtTop(layer);
        }

        AddShade();
    }
}
