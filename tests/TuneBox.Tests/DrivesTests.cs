using TuneBox.Core;

namespace TuneBox.Tests;

public class DrivesTests
{
    [Fact]
    public void DriveSpace_calcula_usado_e_porcentagem()
    {
        var d = new DriveSpace("C:\\", "Sistema", TotalBytes: 100, FreeBytes: 25);

        Assert.Equal(75, d.UsedBytes);
        Assert.Equal(75.0, d.UsedPercent);
    }

    [Fact]
    public void DriveSpace_com_total_zero_nao_divide_por_zero()
    {
        Assert.Equal(0.0, new DriveSpace("X:\\", "", 0, 0).UsedPercent);
    }

    [Fact]
    public void ReadFixed_inclui_a_unidade_do_sistema()
    {
        string sistema = Path.GetPathRoot(Environment.SystemDirectory)!;

        Assert.Contains(Drives.ReadFixed(), d => d.Name == sistema && d.TotalBytes > 0);
    }
}
