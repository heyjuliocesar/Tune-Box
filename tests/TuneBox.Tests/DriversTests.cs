using TuneBox.Core;

namespace TuneBox.Tests;

// A tela Drivers só lê. Estes testes fixam o que ela mostra (quais drivers, em que ordem, com que
// nome de tipo) e para onde os botões levam. Nenhum deles consulta o Windows.
public class DriversTests
{
    // Um driver de exemplo; só o que o teste quer mudar é passado.
    private static DriverInfo D(string device, string provider, string classCode = "SYSTEM", string version = "1.0") =>
        new(device, provider, version, null, classCode);

    [Fact]
    public void So_ficam_os_drivers_que_nao_sao_da_Microsoft()
    {
        IReadOnlyList<DriverInfo> lista = Drivers.ThirdParty(
        [
            D("Placa de vídeo", "NVIDIA", "DISPLAY"),
            D("Teclado HID", "Microsoft"),
            D("Volume", "microsoft"),          // maiúsculas e minúsculas não importam
            D("Aparelho sem fabricante", ""),  // o Windows não disse de quem é: fica de fora
        ]);

        Assert.Equal(["Placa de vídeo"], lista.Select(d => d.Device));
    }

    [Fact]
    public void O_mesmo_aparelho_com_a_mesma_versao_aparece_uma_vez_so()
    {
        // Um PC com dois monitores ou várias portas USB iguais repete a mesma linha.
        IReadOnlyList<DriverInfo> lista = Drivers.ThirdParty(
        [
            D("Porta USB 3.0", "AMD", "USB", "2.0"),
            D("Porta USB 3.0", "AMD", "USB", "2.0"),
            D("Porta USB 3.0", "AMD", "USB", "2.1"), // versão diferente: é outra linha
        ]);

        Assert.Equal(2, lista.Count);
    }

    [Fact]
    public void A_lista_vem_por_tipo_e_depois_por_nome()
    {
        IReadOnlyList<DriverInfo> lista = Drivers.ThirdParty(
        [
            D("Chipset", "AMD", "SYSTEM"),
            D("Som Realtek", "Realtek", "MEDIA"),
            D("Rede Realtek", "Realtek", "NET"),
            D("Vídeo NVIDIA", "NVIDIA", "DISPLAY"),
            D("Adaptador VPN", "Famatech", "NET"),
        ]);

        Assert.Equal(["Vídeo NVIDIA", "Adaptador VPN", "Rede Realtek", "Som Realtek", "Chipset"],
            lista.Select(d => d.Device));
    }

    [Theory]
    [InlineData("DISPLAY", "Vídeo")]
    [InlineData("NET", "Rede")]
    [InlineData("MEDIA", "Som")]
    [InlineData("AUDIOPROCESSINGOBJECT", "Som")]
    [InlineData("SYSTEM", "Outros")]
    [InlineData("USB", "Outros")]
    [InlineData("", "Outros")]
    public void O_tipo_sai_da_classe_do_aparelho(string classe, string esperado)
    {
        Assert.Equal(esperado, Drivers.Kind(classe));
    }

    [Fact]
    public void A_data_do_WMI_vira_data()
    {
        // O WMI escreve datas assim: ano, mês, dia, hora... tudo junto.
        Assert.Equal(new DateTime(2026, 11, 27), Drivers.ParseDate("20261127000000.000000-000"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sem data")]
    [InlineData("20261340000000.000000-000")] // mês 13, dia 40
    public void Data_ausente_ou_estranha_vira_nada(string? texto)
    {
        Assert.Null(Drivers.ParseDate(texto));
    }

}
