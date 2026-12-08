using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;

namespace TuneBox.App.Backgrounds;

// Fundo "Aurora": cinco faixas de luz inclinadas, em matizes vizinhos ao da área, que derivam
// devagar e se cruzam. A última é fina e mais clara, como um risco de luz.
//
// Custo: 10 fórmulas por quadro (posição e inclinação de cada faixa).
internal sealed class AuroraBackground : AnimatedBackground
{
    // Cada faixa: posição em fração da janela, desvio do matiz e opacidade.
    private static readonly (float X, float Y, float Shift, float Alpha)[] Bands =
    [
        (0.30f, 0.78f, 0, 0.34f), (0.66f, 0.52f, 26, 0.42f), (0.86f, 0.30f, -34, 0.34f),
        (0.58f, 0.66f, 44, 0.22f), (0.76f, 0.46f, 8, 0.5f),
    ];

    // Relógio de 2 minutos: as faixas levam de 30 a 60 s para ir e voltar.
    public AuroraBackground(FrameworkElement host) : base(host, clockSeconds: 120)
    {
        AddBase();

        for (int i = 0; i < Bands.Length; i++)
        {
            (float x, float y, float shift, float alpha) = Bands[i];
            bool thin = i == Bands.Length - 1;
            var radius = new Vector2(W * (thin ? 0.42f : 0.55f), H * (thin ? 0.055f : 0.17f));

            // A faixa fica dentro de um grupo: o grupo anda, a faixa gira em torno do próprio meio.
            SpriteVisual band = Glow(Vector2.Zero, radius, -0.38f, GlowBrush(shift, 85, thin ? 72 : 52, alpha));
            ContainerVisual holder = Compositor.CreateContainerVisual();
            holder.Children.InsertAtTop(band);

            Vector2 at = At(x, y);
            ExpressionAnimation drift = Formula(
                "Vector3(x + 119 * Sin(6.2831853 * clock.T * 3 + i * 2) - cam.P.X * 46 * i, " +
                "y + 53 * Cos(6.2831853 * clock.T * 4 + i) - cam.P.Y * 30 * i, 0)");
            drift.SetScalarParameter("x", at.X);
            drift.SetScalarParameter("y", at.Y);
            drift.SetScalarParameter("i", i); // também serve de profundidade: as últimas andam mais com o mouse
            holder.StartAnimation("Offset", drift);

            ExpressionAnimation tilt = Formula("-0.38 + 0.09 * Sin(6.2831853 * clock.T * 2 + i)");
            tilt.SetScalarParameter("i", i);
            band.StartAnimation("RotationAngle", tilt);

            Center.Children.InsertAtTop(holder);
        }

        AddShade();
    }
}
