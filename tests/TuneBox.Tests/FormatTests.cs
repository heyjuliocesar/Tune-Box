using TuneBox.Core;

namespace TuneBox.Tests;

public class FormatTests
{
    private const long MiB = 1024 * 1024;
    private const long GiB = 1024 * MiB;

    [Theory]
    [InlineData(0, "0 MB")]
    [InlineData(1, "1 KB")]            // menos de 1 KB arredonda para cima: "0 KB" pareceria vazio
    [InlineData(300 * 1024, "300 KB")]
    [InlineData(512 * MiB, "512 MB")]
    [InlineData(GiB, "1,0 GB")]
    [InlineData(GiB + GiB / 2, "1,5 GB")]
    [InlineData(931 * GiB, "931,0 GB")]
    [InlineData(1024 * GiB, "1,0 TB")]
    public void Bytes_usa_a_unidade_certa_e_virgula_decimal(long bytes, string esperado)
    {
        Assert.Equal(esperado, Format.Bytes(bytes));
    }

    [Theory]
    [InlineData(47.6, "48%")]
    [InlineData(0.2, "0%")]
    [InlineData(100, "100%")]
    public void Percent_arredonda_para_inteiro(double valor, string esperado)
    {
        Assert.Equal(esperado, Format.Percent(valor));
    }

    [Theory]
    [InlineData(2, 3, 10, 0, "2 dias e 3 h")]
    [InlineData(1, 0, 5, 0, "1 dia")]
    [InlineData(0, 5, 12, 0, "5 h e 12 min")]
    [InlineData(0, 0, 12, 0, "12 min")]
    [InlineData(0, 0, 0, 30, "menos de 1 min")]
    public void Uptime_escolhe_as_duas_maiores_unidades(int d, int h, int m, int s, string esperado)
    {
        Assert.Equal(esperado, Format.Uptime(new TimeSpan(d, h, m, s)));
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(999, "999")]
    [InlineData(19659, "19.659")]
    public void Count_usa_ponto_de_milhar(int n, string esperado)
    {
        Assert.Equal(esperado, Format.Count(n));
    }
}
