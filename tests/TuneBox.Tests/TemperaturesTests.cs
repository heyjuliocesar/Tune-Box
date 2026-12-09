using TuneBox.Core;

namespace TuneBox.Tests;

// 1.9: temperaturas e o benchmark (as medições de FPS guardadas e comparadas).
public sealed class TemperaturesTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, recursive: true);
    }

    // A saída do nvidia-smi com "--format=csv,noheader,nounits": uma placa por linha.
    [Fact]
    public void Le_a_saida_do_nvidia_smi()
    {
        string saida = "NVIDIA GeForce GTX 1650 SUPER, 46.20\r\nNVIDIA GeForce RTX 4090, 71\r\n\r\n";

        Assert.Equal([new GpuTemp("NVIDIA GeForce GTX 1650 SUPER", 46), new GpuTemp("NVIDIA GeForce RTX 4090", 71)],
            Temperatures.ParseNvidiaSmi(saida));
    }

    [Theory]
    [InlineData("")]
    [InlineData("NVIDIA-SMI has failed because it couldn't communicate with the NVIDIA driver.")]
    [InlineData("Placa, [N/A]")]
    public void Saida_estranha_do_nvidia_smi_nao_vira_temperatura(string saida)
    {
        Assert.Empty(Temperatures.ParseNvidiaSmi(saida));
    }

    // O contador de zonas térmicas do Windows dá décimos de kelvin.
    [Theory]
    [InlineData(3232u, 50)]
    [InlineData(2732u, 0)]
    public void Zona_termica_em_graus(uint decimosDeKelvin, int celsius)
    {
        Assert.Equal(celsius, Temperatures.ZoneCelsius(decimosDeKelvin));
    }

    [Fact]
    public void Descreve_o_que_tem_e_diz_o_que_o_Windows_nao_informa()
    {
        Assert.Equal(["Placa de vídeo (GTX 1650): 46 °C", "Processador: o Windows não informa neste PC"],
            Temperatures.Describe([new GpuTemp("GTX 1650", 46)], cpu: null));
        Assert.Equal(["Placa de vídeo: o TuneBox só lê placas NVIDIA por enquanto", "Processador: 52 °C (sensor da placa-mãe)"],
            Temperatures.Describe([], cpu: 52));
    }

    // ---------- benchmark: as medições de FPS guardadas ----------

    private static FpsRecord Medida(string jogo, double media, string perfil = "Perfil atual: Dia a dia", int dia = 9) =>
        new(new DateTime(2026, 12, dia, 14, 5, 0), jogo, perfil, media, media * 0.7, 30, 70);

    [Fact]
    public void Guarda_e_le_as_medicoes()
    {
        string arquivo = Path.Combine(_pasta, "fps.jsonl");
        FpsLog.Append(arquivo, Medida("jogo.exe", 120));
        FpsLog.Append(arquivo, Medida("outro.exe", 60));
        File.AppendAllText(arquivo, "linha estragada\n");

        Assert.Equal([Medida("jogo.exe", 120), Medida("outro.exe", 60)], FpsLog.Read(arquivo));
        Assert.Empty(FpsLog.Read(Path.Combine(_pasta, "nao-existe.jsonl")));
    }

    [Fact]
    public void Compara_com_a_medicao_anterior_do_mesmo_jogo()
    {
        FpsRecord antes = Medida("jogo.exe", 120, dia: 8);
        FpsRecord agora = Medida("jogo.exe", 135, "Perfil atual: FPS máximo");

        Assert.Equal("Medição anterior deste jogo (08/12 14:05, Perfil atual: Dia a dia): 120 FPS de média. Agora: 135 FPS, 13% a mais.",
            FpsLog.Compare(antes, agora));
        Assert.Equal("Medição anterior deste jogo (08/12 14:05, Perfil atual: Dia a dia): 120 FPS de média. Agora: 108 FPS, 10% a menos.",
            FpsLog.Compare(antes, Medida("jogo.exe", 108)));
        Assert.Equal("Primeira medição deste jogo. Meça de novo depois de trocar de perfil para comparar.",
            FpsLog.Compare(null, agora));
    }

    [Fact]
    public void A_anterior_e_a_ultima_do_mesmo_jogo()
    {
        FpsRecord[] todas = [Medida("jogo.exe", 100, dia: 7), Medida("jogo.exe", 110, dia: 8), Medida("outro.exe", 50, dia: 9)];

        Assert.Equal(todas[1], FpsLog.Last(todas, "JOGO.exe"));
        Assert.Null(FpsLog.Last(todas, "novo.exe"));
    }
}
