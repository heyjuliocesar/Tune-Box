using TuneBox.Core;

namespace TuneBox.Tests;

public class DiskHealthTests
{
    [Theory]
    [InlineData(0, HealthState.Healthy)]
    [InlineData(1, HealthState.Warning)]
    [InlineData(2, HealthState.AtRisk)]
    [InlineData(5, HealthState.Unknown)]   // "Unknown" oficial do Windows
    [InlineData(99, HealthState.Unknown)]  // código que não existe
    public void HealthFromCode_traduz_o_codigo_do_Windows(ushort codigo, HealthState esperado)
    {
        Assert.Equal(esperado, DiskHealth.HealthFromCode(codigo));
    }

    [Theory]
    [InlineData(3, DiskKind.Hdd)]
    [InlineData(4, DiskKind.Ssd)]
    [InlineData(0, DiskKind.Unknown)]
    [InlineData(5, DiskKind.Unknown)]
    public void KindFromCode_traduz_o_tipo_de_midia(ushort codigo, DiskKind esperado)
    {
        Assert.Equal(esperado, DiskHealth.KindFromCode(codigo));
    }

    [Fact]
    public void Cada_estado_tem_rotulo_e_explicacao_proprios()
    {
        HealthState[] estados = Enum.GetValues<HealthState>();

        Assert.Equal(estados.Length, estados.Select(DiskHealth.Label).Distinct().Count());
        Assert.Equal(estados.Length, estados.Select(DiskHealth.Explain).Distinct().Count());
        Assert.All(estados, e => Assert.False(string.IsNullOrWhiteSpace(DiskHealth.Explain(e))));
        Assert.Equal("Saudável", DiskHealth.Label(HealthState.Healthy));
        Assert.Equal("Em risco", DiskHealth.Label(HealthState.AtRisk));
    }

    [Fact]
    public void Read_encontra_ao_menos_um_disco_com_tamanho()
    {
        IReadOnlyList<PhysicalDisk> discos = DiskHealth.Read();

        Assert.NotEmpty(discos);
        Assert.All(discos, d => Assert.True(d.SizeBytes > 0 && d.Model.Length > 0));
    }
}
