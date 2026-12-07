using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;

namespace TuneBox.App.Backgrounds;

// Fundo "Retrô neon": um chão quadriculado em perspectiva, correndo em direção a quem olha,
// com um sol baixo no horizonte.
//
// O truque do chão: as linhas deitadas ficam paradas, cada uma "ratio" vezes mais longe do
// horizonte que a anterior (1, 1.3, 1.69...). Esticar o conjunto inteiro na vertical de 1 até
// "ratio" leva cada linha exatamente ao lugar da próxima; aí o esticão recomeça em 1 e ninguém
// percebe o salto. Resultado: o chão inteiro anda com UMA fórmula por quadro.
internal sealed class RetroNeonBackground : AnimatedBackground
{
    private const float Horizon = 120f;   // altura do horizonte: um pouco abaixo do meio da tela
    private const float Ratio = 1.3f;     // quanto cada linha fica mais longe que a anterior
    private const float StepsPerTurn = 45f; // linhas que passam por volta do relógio (inteiro: sem salto)

    public RetroNeonBackground(FrameworkElement host) : base(host)
    {
        CompositionColorBrush pink = Compositor.CreateColorBrush(ColorHelper.FromArgb(255, 255, 61, 203));
        CompositionColorBrush cyan = Compositor.CreateColorBrush(ColorHelper.FromArgb(255, 64, 224, 255));

        // O sol: um círculo com degradê, cortado na linha do horizonte. Um ShapeVisual só desenha
        // dentro do próprio tamanho, então o que passaria do horizonte para baixo some sozinho.
        const float sunRadius = 260f, sunVisible = 280f;
        CompositionLinearGradientBrush glow = Compositor.CreateLinearGradientBrush();
        glow.StartPoint = new Vector2(0, 0);
        glow.EndPoint = new Vector2(0, 1); // de cima para baixo
        glow.ColorStops.Add(Compositor.CreateColorGradientStop(0f, ColorHelper.FromArgb(255, 255, 214, 92)));
        glow.ColorStops.Add(Compositor.CreateColorGradientStop(1f, ColorHelper.FromArgb(255, 255, 61, 203)));

        CompositionEllipseGeometry circle = Compositor.CreateEllipseGeometry();
        circle.Center = new Vector2(sunRadius, sunRadius);
        circle.Radius = new Vector2(sunRadius, sunRadius);
        CompositionSpriteShape disc = Compositor.CreateSpriteShape(circle);
        disc.FillBrush = glow;

        ShapeVisual sun = Compositor.CreateShapeVisual();
        sun.Size = new Vector2(sunRadius * 2, sunVisible);
        sun.Offset = new Vector3(-sunRadius, Horizon - sunVisible, 0);
        sun.Opacity = 0.3f; // apagado, para não brigar com os textos
        sun.Shapes.Add(disc);
        Center.Children.InsertAtTop(sun);

        // O chão: tudo o que está aqui dentro usa o horizonte como ponto (0,0).
        ContainerVisual floor = Compositor.CreateContainerVisual();
        floor.Offset = new Vector3(0, Horizon, 0);
        floor.Opacity = 0.5f;

        // Linhas que saem do ponto de fuga e abrem em leque (paradas). Cada uma é um retângulo
        // fino girado em torno da própria ponta. Atan2 dá o ângulo de uma direção (x, y).
        for (int i = -14; i <= 14; i++)
        {
            SpriteVisual ray = Compositor.CreateSpriteVisual();
            ray.Size = new Vector2(2600f, 3f);
            ray.CenterPoint = new Vector3(0, 1.5f, 0);
            ray.Offset = -ray.CenterPoint;
            ray.RotationAngle = MathF.Atan2(600f, i * 260f); // passa por x = i*260 quando y = 600
            ray.Brush = pink;
            floor.Children.InsertAtTop(ray);
        }

        // Linhas deitadas: mais grossas quanto mais perto (longe do horizonte), como na vida real.
        ContainerVisual rows = Compositor.CreateContainerVisual();
        for (int i = 8; i < 30; i++)
        {
            float y = MathF.Pow(Ratio, i);     // de 8 até uns 2000: passa do canto da janela
            float thickness = 0.012f * y;
            SpriteVisual row = Compositor.CreateSpriteVisual();
            row.Size = new Vector2(4000f, thickness);
            row.Offset = new Vector3(-2000f, y - thickness / 2, 0);
            row.Brush = pink;
            rows.Children.InsertAtTop(row);
        }
        // Mod(x, 1) pega só a parte fracionária: o esticão vai de 1 até "ratio" e recomeça.
        ExpressionAnimation stretch = Formula("Vector3(1, Pow(ratio, Mod(clock.T * steps, 1)), 1)");
        stretch.SetScalarParameter("ratio", Ratio);
        stretch.SetScalarParameter("steps", StepsPerTurn);
        rows.StartAnimation("Scale", stretch);
        floor.Children.InsertAtTop(rows);
        Center.Children.InsertAtTop(floor);

        // A linha do horizonte, por cima de tudo.
        SpriteVisual horizon = Compositor.CreateSpriteVisual();
        horizon.Size = new Vector2(4000f, 4f);
        horizon.Offset = new Vector3(-2000f, Horizon - 2f, 0);
        horizon.Opacity = 0.7f;
        horizon.Brush = cyan;
        Center.Children.InsertAtTop(horizon);
    }
}
