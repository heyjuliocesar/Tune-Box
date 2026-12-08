namespace TuneBox.Core;

// Cores em HSL: matiz (h, de 0 a 360: a volta do arco-íris), saturação (s) e luz (l), as duas
// de 0 a 100. É o jeito mais fácil de tingir o fundo pela área: muda-se só o matiz e a
// saturação e a luz de cada mancha continuam as mesmas. A tela, porém, só entende RGB.
public static class Hsl
{
    // A fórmula padrão de conversão (a mesma do CSS). Devolve três bytes: vermelho, verde, azul.
    public static (byte R, byte G, byte B) ToRgb(double h, double s, double l)
    {
        h = (h % 360 + 360) % 360; // traz o matiz para 0..360, mesmo se vier negativo
        s /= 100;
        l /= 100;

        double c = (1 - Math.Abs(2 * l - 1)) * s;               // "força" da cor
        double x = c * (1 - Math.Abs(h / 60 % 2 - 1));          // o componente intermediário
        double m = l - c / 2;                                   // o que se soma aos três para dar a luz

        // O círculo de cores tem 6 fatias de 60 graus; em cada uma, um componente vale c,
        // outro vale x e o terceiro vale 0.
        (double r, double g, double b) = (int)(h / 60) switch
        {
            0 => (c, x, 0d),
            1 => (x, c, 0d),
            2 => (0d, c, x),
            3 => (0d, x, c),
            4 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        static byte Byte(double v) => (byte)Math.Round(v * 255);
        return (Byte(r + m), Byte(g + m), Byte(b + m));
    }
}
