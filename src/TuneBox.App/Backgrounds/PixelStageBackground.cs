using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Windows.UI;

namespace TuneBox.App.Backgrounds;

// Fundo "Fase em pixel": um terreno de blocos em três camadas que passam em velocidades
// diferentes (as de trás mais devagar: é o que dá a sensação de profundidade), com nuvens
// quadradas e estrelas. Formas próprias, feitas só de retângulos.
//
// Cada camada é uma faixa que se repete a cada "Period" unidades. Ela desliza para a esquerda
// até andar exatamente um período e volta ao começo; como o desenho se repete, não dá para ver
// a volta. São 4 fórmulas por quadro (3 terrenos + nuvens).
internal sealed class PixelStageBackground : AnimatedBackground
{
    private const float Period = 2400f; // largura do trecho que se repete
    private const float Bottom = 1200f; // até onde os blocos descem: abaixo de qualquer janela

    public PixelStageBackground(FrameworkElement host) : base(host)
    {
        var random = new Random(23); // semente fixa: a fase é igual em toda execução

        // Estrelas: quadradinhos parados no céu.
        CompositionColorBrush white = Compositor.CreateColorBrush(Colors.White);
        for (int i = 0; i < 60; i++)
        {
            float size = random.Next(1, 3) * 4f; // 4 ou 8: tamanhos "de pixel"
            SpriteVisual star = Compositor.CreateSpriteVisual();
            star.Size = new Vector2(size, size);
            star.Offset = new Vector3(Radius * (2 * random.NextSingle() - 1), -Radius + 1150f * random.NextSingle(), 0);
            star.Opacity = 0.2f + 0.4f * random.NextSingle();
            star.Brush = white;
            Center.Children.InsertAtTop(star);
        }

        // Nuvens: cada uma são três retângulos empilhados. Andam mais devagar que tudo.
        ContainerVisual clouds = Compositor.CreateContainerVisual();
        CompositionColorBrush cloudBrush = Compositor.CreateColorBrush(ColorHelper.FromArgb(255, 58, 72, 110));
        for (int i = 0; i < 5; i++)
        {
            float x = -Radius + Period * (i + random.NextSingle() * 0.6f) / 5;
            float y = -520f + 420f * random.NextSingle();
            // Desenha a nuvem duas vezes, um período adiante, para cobrir a tela durante o deslize.
            foreach (float start in new[] { x, x + Period })
            {
                AddBlock(clouds, cloudBrush, start + 40f, y, 160f, 40f);
                AddBlock(clouds, cloudBrush, start, y + 40f, 280f, 40f);
                AddBlock(clouds, cloudBrush, start + 80f, y + 80f, 160f, 40f);
            }
        }
        clouds.Opacity = 0.6f;
        Scroll(clouds, laps: 1);
        Center.Children.InsertAtTop(clouds);

        // Terreno, do mais distante (blocos pequenos, escuro, lento) ao mais próximo.
        AddTerrain(random, block: 40f, top: 240f, laps: 2, ColorHelper.FromArgb(255, 24, 36, 63), ColorHelper.FromArgb(255, 35, 58, 99));
        AddTerrain(random, block: 60f, top: 390f, laps: 3, ColorHelper.FromArgb(255, 31, 53, 88), ColorHelper.FromArgb(255, 46, 90, 140));
        AddTerrain(random, block: 80f, top: 540f, laps: 4, ColorHelper.FromArgb(255, 40, 80, 122), ColorHelper.FromArgb(255, 63, 167, 160));
    }

    // Uma camada de terreno: colunas de blocos com alturas que sobem e descem um degrau por vez.
    private void AddTerrain(Random random, float block, float top, int laps, Color body, Color cap)
    {
        CompositionColorBrush bodyBrush = Compositor.CreateColorBrush(body);
        CompositionColorBrush capBrush = Compositor.CreateColorBrush(cap);

        int columns = (int)(Period / block); // colunas em um período
        var heights = new int[columns];      // altura de cada coluna, em blocos
        int height = 2;
        for (int i = 0; i < columns; i++)
        {
            height = Math.Clamp(height + random.Next(-1, 2), 0, 4); // -1, 0 ou +1 degrau
            heights[i] = height;
        }

        // Um período inteiro mais a largura da tela: assim a tela está sempre coberta.
        ContainerVisual layer = Compositor.CreateContainerVisual();
        int total = columns + (int)(2 * Radius / block) + 1;
        for (int i = 0; i < total; i++)
        {
            float x = -Radius + i * block;
            float y = top - heights[i % columns] * block; // "%" repete as alturas a cada período
            AddBlock(layer, bodyBrush, x, y, block, Bottom - y);
            AddBlock(layer, capBrush, x, y, block, block / 4); // a "grama": uma tira clara no topo
        }
        Scroll(layer, laps);
        Center.Children.InsertAtTop(layer);
    }

    private void AddBlock(ContainerVisual parent, CompositionBrush brush, float x, float y, float width, float height)
    {
        SpriteVisual block = Compositor.CreateSpriteVisual();
        block.Size = new Vector2(width, height);
        block.Offset = new Vector3(x, y, 0);
        block.Brush = brush;
        parent.Children.InsertAtTop(block);
    }

    // Desliza a camada para a esquerda: "laps" períodos por volta do relógio (inteiro: sem salto).
    private void Scroll(ContainerVisual layer, int laps)
    {
        ExpressionAnimation slide = Formula("Vector3(-period * Mod(clock.T * laps, 1), 0, 0)");
        slide.SetScalarParameter("period", Period);
        slide.SetScalarParameter("laps", laps);
        layer.StartAnimation("Offset", slide);
    }
}
