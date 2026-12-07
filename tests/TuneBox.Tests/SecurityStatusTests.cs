using TuneBox.Core;

namespace TuneBox.Tests;

public class SecurityStatusTests
{
    // Valores reais de productState vistos no Windows (o primeiro e o último nesta máquina).
    [Theory]
    [InlineData(397568u, true, true)]    // 0x61100 Defender ligado e atualizado
    [InlineData(393472u, false, true)]   // 0x60100 Defender desligado
    [InlineData(397584u, true, false)]   // 0x61110 Defender ligado e desatualizado
    [InlineData(266240u, true, true)]    // 0x41000 antivírus de terceiros ligado
    [InlineData(262144u, false, true)]   // 0x40000 antivírus de terceiros desligado
    [InlineData(393232u, false, false)]  // 0x60010 registrado, sem proteção ativa e desatualizado
    public void FromProductState_decodifica_ligado_e_atualizado(uint estado, bool ligado, bool atualizado)
    {
        AntivirusProduct p = SecurityStatus.FromProductState("Teste", estado);

        Assert.Equal(new AntivirusProduct("Teste", ligado, atualizado), p);
    }

    [Theory]
    [InlineData("Domain", "Domínio")]
    [InlineData("Private", "Privado")]
    [InlineData("Public", "Público")]
    [InlineData("Outro", "Outro")]
    public void ProfileName_traduz_os_perfis_do_firewall(string wmi, string esperado)
    {
        Assert.Equal(esperado, SecurityStatus.ProfileName(wmi));
    }

    [Fact]
    public void Read_le_antivirus_e_firewall_desta_maquina()
    {
        SecurityReport r = SecurityStatus.Read();

        Assert.NotNull(r.Antivirus);
        Assert.NotNull(r.Firewall);
        Assert.Equal(3, r.Firewall!.Count);
    }
}
