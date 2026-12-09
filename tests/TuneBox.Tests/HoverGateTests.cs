using TuneBox.Core;

namespace TuneBox.Tests;

// O mouse no launcher (1.6): só conta quando o ponteiro se mexe de verdade. Assim a fileira
// animando por baixo de um ponteiro parado não rouba o foco do teclado (defeito 2 da 1.0).
public class HoverGateTests
{
    [Fact]
    public void A_primeira_leitura_so_guarda_a_posicao()
    {
        // O app pode abrir com o ponteiro já parado sobre a fileira: isso não é "mexer".
        var gate = new HoverGate();

        Assert.False(gate.Moved(100, 100));
    }

    [Fact]
    public void Ponteiro_parado_nao_conta()
    {
        var gate = new HoverGate();
        gate.Moved(100, 100);

        // O ícone cresceu e deslocou os vizinhos, mas na janela o ponteiro continua no mesmo lugar.
        Assert.False(gate.Moved(100, 100));
    }

    [Fact]
    public void Tremida_de_um_pixel_nao_conta()
    {
        var gate = new HoverGate();
        gate.Moved(100, 100);

        Assert.False(gate.Moved(101, 100));
        Assert.False(gate.Moved(100, 101));
    }

    [Fact]
    public void Mexer_tres_pixels_ou_mais_conta()
    {
        var gate = new HoverGate();
        gate.Moved(100, 100);

        Assert.True(gate.Moved(105, 100));
    }

    [Fact]
    public void Movimento_lento_soma_desde_a_ultima_vez_que_contou()
    {
        // Um pixel por vez também é mexer: a distância é medida desde a última vez que contou.
        var gate = new HoverGate();
        gate.Moved(100, 100);

        Assert.False(gate.Moved(101, 100));
        Assert.False(gate.Moved(102, 100));
        Assert.True(gate.Moved(103, 100));
        Assert.False(gate.Moved(103, 100)); // e parou de novo
    }

    [Fact]
    public void Esquecer_faz_a_proxima_leitura_so_guardar()
    {
        // O ponteiro saiu da janela: quando voltar, a primeira leitura não conta.
        var gate = new HoverGate();
        gate.Moved(100, 100);
        gate.Forget();

        Assert.False(gate.Moved(300, 300));
        Assert.True(gate.Moved(310, 300));
    }
}
