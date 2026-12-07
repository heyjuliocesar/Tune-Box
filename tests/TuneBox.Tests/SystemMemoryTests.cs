using TuneBox.Core;

namespace TuneBox.Tests;

public class SystemMemoryTests
{
    [Fact]
    public void Le_a_memoria_do_sistema_com_valores_coerentes()
    {
        MemoryStatus memoria = SystemMemory.Read();

        Assert.True(memoria.TotalBytes > 0);
        Assert.InRange(memoria.AvailableBytes, 1UL, memoria.TotalBytes);
        Assert.Equal(memoria.TotalBytes - memoria.AvailableBytes, memoria.UsedBytes);
        Assert.InRange(memoria.UsedPercent, 0.0, 100.0);
    }
}
