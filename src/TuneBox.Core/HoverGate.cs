namespace TuneBox.Core;

// Decide se o ponteiro do mouse se mexeu de verdade (1.6). O launcher só deixa o mouse escolher
// uma área quando ele se mexe: a fileira animando por baixo de um ponteiro parado faz o Windows
// avisar "o mouse entrou neste ícone", e isso não pode roubar o foco do teclado (defeito 2 da 1.0).
// As posições são medidas em relação à tela inteira do launcher, não ao ícone: o ícone se mexe,
// a tela não.
public sealed class HoverGate
{
    private const double Step = 3; // pixels: menos que isso é tremida da mão (ou do script)
    private double _x, _y;         // a última posição que contou (ou a primeira guardada)
    private bool _known;           // false = ainda não há posição guardada

    // Recebe a posição de agora. Devolve true só se ela andou Step pixels ou mais desde a última
    // vez que contou. A primeira leitura só guarda a posição.
    public bool Moved(double x, double y)
    {
        if (!_known)
        {
            (_x, _y, _known) = (x, y, true);
            return false;
        }
        if (Math.Max(Math.Abs(x - _x), Math.Abs(y - _y)) < Step) return false;
        (_x, _y) = (x, y);
        return true;
    }

    // O ponteiro saiu da tela: a próxima leitura volta a ser "a primeira".
    public void Forget() => _known = false;
}
