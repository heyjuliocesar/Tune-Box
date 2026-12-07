using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;

namespace TuneBox.App.Backgrounds;

// Fundo "Partículas": pontos claros flutuando devagar.
//
// Os pontos ficam parados dentro de 4 camadas. Cada camada gira bem devagar em torno do
// centro (metade num sentido, metade no outro) e "respira" um pouco. Como as camadas se
// cruzam, os pontos parecem flutuar soltos. São 8 fórmulas por quadro.
internal sealed class ParticlesBackground : AnimatedBackground
{
    private const int LayerCount = 4;
    private const int DotsPerLayer = 32;

    public ParticlesBackground(FrameworkElement host) : base(host)
    {
        var random = new Random(11); // semente fixa: os pontos nascem sempre no mesmo lugar

        for (int l = 0; l < LayerCount; l++)
        {
            ContainerVisual layer = Compositor.CreateContainerVisual();

            for (int i = 0; i < DotsPerLayer; i++)
            {
                // Ponto sorteado dentro de um círculo um pouco maior que a janela, para os
                // cantos nunca ficarem vazios quando a camada gira. A raiz quadrada espalha
                // os pontos por igual (sem ela, eles se amontoariam no centro).
                float angle = random.NextSingle() * MathF.Tau;
                float distance = Radius * 1.05f * MathF.Sqrt(random.NextSingle());
                float size = 3f + 5f * random.NextSingle();

                SpriteVisual dot = Compositor.CreateSpriteVisual();
                dot.Size = new Vector2(size, size);
                dot.Offset = new Vector3(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance, 0);
                dot.Opacity = 0.25f + 0.6f * random.NextSingle(); // uns mais apagados, dá profundidade
                dot.Brush = Compositor.CreateColorBrush(Colors.White);
                layer.Children.InsertAtTop(dot);
            }

            // Giro: uma volta por minuto. Camadas pares num sentido, ímpares no outro.
            // 6.2831853 é 2*pi: uma volta completa em radianos.
            ExpressionAnimation spin = Formula("6.2831853 * (clock.T * direction + phase)");
            spin.SetScalarParameter("direction", l % 2 == 0 ? 1f : -1f);
            spin.SetScalarParameter("phase", (float)l / LayerCount);

            // Respiração: a camada cresce e encolhe até 6%, cada uma no seu ritmo.
            ExpressionAnimation breathe = Formula(
                "Vector3(1, 1, 0) * (1 + 0.06 * Sin(6.2831853 * clock.T * beats)) + Vector3(0, 0, 1)");
            breathe.SetScalarParameter("beats", 3f + l); // inteiro, para a volta do relógio não dar salto

            layer.StartAnimation("RotationAngle", spin);
            layer.StartAnimation("Scale", breathe);
            Center.Children.InsertAtTop(layer);
        }
    }
}
