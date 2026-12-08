using TuneBox.Core;

namespace TuneBox.Tests;

// HSL = matiz (0 a 360, a volta do arco-íris), saturação e luz (0 a 100).
public class HslTests
{
    [Theory]
    //          matiz saturação luz   vermelho verde azul
    [InlineData(0,    100, 50,  255, 0,   0)]   // vermelho puro
    [InlineData(60,   100, 50,  255, 255, 0)]   // amarelo
    [InlineData(120,  100, 50,  0,   255, 0)]   // verde
    [InlineData(240,  100, 50,  0,   0,   255)] // azul
    [InlineData(0,    0,   100, 255, 255, 255)] // sem saturação e luz total: branco
    [InlineData(200,  80,  0,   0,   0,   0)]   // luz zero: preto, qualquer que seja o matiz
    [InlineData(215,  55,  9,   10,  21,  36)]  // o azul escuro do fundo da área Limpeza
    public void Converte_cores_conhecidas(double h, double s, double l, byte r, byte g, byte b)
    {
        Assert.Equal((r, g, b), Hsl.ToRgb(h, s, l));
    }

    [Theory]
    [InlineData(-120, 240)] // matiz negativo dá a volta para trás
    [InlineData(480, 120)]  // e acima de 360 dá a volta para a frente
    public void O_matiz_da_a_volta(double fora, double dentro)
    {
        Assert.Equal(Hsl.ToRgb(dentro, 70, 40), Hsl.ToRgb(fora, 70, 40));
    }
}
