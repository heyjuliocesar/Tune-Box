using TuneBox.Core;

namespace TuneBox.Tests;

// 1.8: a medição de FPS. O PresentMon (Intel) conta os quadros; aqui se testa o que o TuneBox faz
// com a saída dele: ler o CSV e resumir.
public sealed class FpsTests
{
    // As colunas como o PresentMon 2.6 escreve (README-ConsoleApplication.md), encurtadas.
    private const string Cabecalho = "Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,CPUStartTime,MsBetweenPresents,MsInPresentAPI,DisplayedTime";

    [Fact]
    public void Le_o_intervalo_entre_quadros_pelo_nome_da_coluna()
    {
        string[] csv =
        [
            Cabecalho,
            "jogo.exe,1234,0x1,DXGI,0,0,1,Hardware: Independent Flip,0.0,16.5,0.1,16.6",
            "jogo.exe,1234,0x1,DXGI,0,0,1,Hardware: Independent Flip,16.5,NA,0.1,NA",   // sem valor: fica de fora
            "jogo.exe,1234,0x1,DXGI,0,0,1,Hardware: Independent Flip,33.0,17.25,0.1,16.6",
            "",
        ];

        Assert.Equal([16.5, 17.25], Fps.ParseCsv(csv));
    }

    [Fact]
    public void Sem_a_coluna_nao_devolve_nada()
    {
        Assert.Empty(Fps.ParseCsv(["Application,ProcessID", "jogo.exe,1"]));
        Assert.Empty(Fps.ParseCsv([]));
    }

    // 100 quadros: 99 de 10 ms e 1 de 50 ms. Média = 100 quadros em 1,04 s.
    // "1% mais lentos" = o FPS do quadro no ponto de 99% dos tempos (o pior 1% fica abaixo dele).
    [Fact]
    public void Resume_media_um_por_cento_e_pior_quadro()
    {
        List<double> tempos = [.. Enumerable.Repeat(10.0, 99), 50.0];

        FpsResult r = Fps.Summarize(tempos)!;

        Assert.Equal(100, r.Frames);
        Assert.Equal(96.15, r.Average, 2);
        Assert.Equal(100, r.Low1, 2);    // 99% dos quadros levam 10 ms ou menos
        Assert.Equal(50, r.WorstMs);
    }

    [Fact]
    public void Um_por_cento_pega_os_quadros_lentos_quando_sao_mais_de_um_por_cento()
    {
        List<double> tempos = [.. Enumerable.Repeat(10.0, 95), .. Enumerable.Repeat(40.0, 5)];

        Assert.Equal(25, Fps.Summarize(tempos)!.Low1, 2);
    }

    [Fact]
    public void Poucos_quadros_nao_dao_resultado()
    {
        Assert.Null(Fps.Summarize([]));
        Assert.Null(Fps.Summarize([16.0]));
    }

    [Fact]
    public void Argumentos_medem_um_programa_por_um_tempo_e_saem_sozinhos()
    {
        Assert.Equal(
            ["--process_name", "jogo.exe", "--output_stdout", "--no_console_stats", "--timed", "30",
             "--terminate_after_timed", "--stop_existing_session", "--session_name", "TuneBox"],
            Fps.Arguments("jogo.exe", 30));
    }

    // O nome vira argumento de um programa rodando como administrador: só nome de arquivo .exe simples.
    [Theory]
    [InlineData("jogo")]
    [InlineData(@"..\jogo.exe")]
    [InlineData("jogo.exe --output_file C:\\x.csv")]
    [InlineData("")]
    public void Recusa_nome_de_programa_estranho(string nome)
    {
        Assert.Throws<ArgumentException>(() => Fps.Arguments(nome, 30));
    }

    [Fact]
    public void A_ferramenta_fica_na_area_Perfis()
    {
        Assert.Contains("fps", Areas.All.Single(a => a.Id == "perfis").ToolIds);
    }
}
