using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;

namespace TuneBox.App.Backgrounds;

// Fundo "Painel de jogo": anéis de medidor, feitos de arcos, girando devagar em sentidos
// alternados, com um anel de tracinhos como a escala de um mostrador.
//
// Cada anel é desenhado uma vez só (um ShapeVisual, que desenha formas como círculos) e depois
// apenas gira inteiro. Girar um desenho pronto é trabalho da placa de vídeo; redesenhar os arcos
// a cada quadro custaria processador. São 5 fórmulas por quadro.
internal sealed class GamePanelBackground : AnimatedBackground
{
    private readonly CompositionColorBrush _brush;

    public GamePanelBackground(FrameworkElement host) : base(host)
    {
        _brush = Compositor.CreateColorBrush(ColorHelper.FromArgb(255, 80, 220, 255));

        // Cada arco é um pedaço do círculo: (início, fim) em fração da volta, de 0 a 1.
        AddRing(300f, 10f, 0.45f, laps: 2, dashed: false, (0.00f, 0.20f), (0.50f, 0.70f));
        AddRing(450f, 4f, 0.35f, laps: -1, dashed: false, (0.05f, 0.45f), (0.55f, 0.95f));
        AddRing(600f, 16f, 0.30f, laps: 1, dashed: false, (0.10f, 0.22f), (0.43f, 0.55f), (0.76f, 0.88f));
        AddRing(730f, 24f, 0.30f, laps: -1, dashed: true, (0f, 1f));  // a escala de tracinhos
        AddRing(900f, 6f, 0.25f, laps: 1, dashed: false, (0.00f, 0.30f), (0.60f, 0.75f));
    }

    // laps: voltas por volta do relógio; negativo gira ao contrário. Inteiro, para não dar salto.
    private void AddRing(float radius, float thickness, float opacity, int laps, bool dashed,
        params (float Start, float End)[] arcs)
    {
        // O desenho precisa caber no ShapeVisual: um quadrado com folga para a espessura do traço.
        float half = radius + thickness;
        ShapeVisual ring = Compositor.CreateShapeVisual();
        ring.Size = new Vector2(half * 2, half * 2);
        ring.Offset = new Vector3(-half, -half, 0);      // centraliza o quadrado no meio da tela
        ring.CenterPoint = new Vector3(half, half, 0);   // gira em torno do próprio meio
        ring.Opacity = opacity;

        foreach ((float start, float end) in arcs)
        {
            CompositionEllipseGeometry circle = Compositor.CreateEllipseGeometry();
            circle.Center = new Vector2(half, half);
            circle.Radius = new Vector2(radius, radius);
            circle.TrimStart = start; // "trim" = aparar: só o trecho entre início e fim é desenhado
            circle.TrimEnd = end;

            CompositionSpriteShape arc = Compositor.CreateSpriteShape(circle);
            arc.StrokeBrush = _brush;
            arc.StrokeThickness = thickness;
            if (dashed)
            {
                // Comprimento do traço e do vão ao longo do círculo: tracinho fino, vão largo.
                arc.StrokeDashArray.Add(4f);
                arc.StrokeDashArray.Add(36f);
            }
            ring.Shapes.Add(arc);
        }

        // 6.2831853 é 2*pi: uma volta completa em radianos.
        ExpressionAnimation spin = Formula("6.2831853 * clock.T * laps");
        spin.SetScalarParameter("laps", laps);
        ring.StartAnimation("RotationAngle", spin);
        Center.Children.InsertAtTop(ring);
    }
}
