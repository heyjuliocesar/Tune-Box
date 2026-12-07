using TuneBox.Core;

namespace TuneBox.Tests;

public class CpuUsageTests
{
    // Lembrete: no Windows o tempo de "kernel" já inclui o tempo ocioso.
    [Theory]
    [InlineData(50, 70, 30, 50.0)]    // de 100 unidades, 50 ociosas
    [InlineData(100, 100, 0, 0.0)]    // tudo ocioso
    [InlineData(0, 60, 40, 100.0)]    // nada ocioso
    [InlineData(0, 0, 0, 0.0)]        // nenhum tempo passou
    public void Percent_calcula_o_uso_entre_duas_leituras(ulong idle, ulong kernel, ulong user, double esperado)
    {
        var antes = new CpuTimes(1000, 5000, 3000);
        var depois = new CpuTimes(1000 + idle, 5000 + kernel, 3000 + user);

        Assert.Equal(esperado, CpuUsage.Percent(antes, depois), precision: 3);
    }

    [Fact]
    public void Read_devolve_tempos_coerentes_do_Windows()
    {
        CpuTimes t = CpuUsage.Read();

        Assert.True(t.Kernel >= t.Idle);
        Assert.True(t.Kernel + t.User > 0);
    }
}
