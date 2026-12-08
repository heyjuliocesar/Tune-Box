using TuneBox.Core;

namespace TuneBox.Tests;

// As ferramentas de reparo de verdade (DISM, sfc, chkdsk) NUNCA são executadas nos testes.
// O que se testa é a tabela de comandos e o mecanismo de rodar um programa gravando o relatório,
// usando o inofensivo "cmd /c echo".
public sealed class RepairTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    public RepairTests() => Directory.CreateDirectory(_pasta);

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    [Fact]
    public void Os_comandos_sao_fixos_e_com_caminho_completo()
    {
        string sys = Environment.SystemDirectory;
        string unidade = Path.GetPathRoot(sys)!.TrimEnd('\\'); // "C:"

        var esperado = new (string, string, string)[]
        {
            ("reparo.dism", Path.Combine(sys, "Dism.exe"), "/Online /Cleanup-Image /RestoreHealth"),
            ("reparo.sfc", Path.Combine(sys, "sfc.exe"), "/scannow"),
            ("reparo.chkdsk", Path.Combine(sys, "chkdsk.exe"), unidade + " /scan"),
        };

        Assert.Equal(esperado, Repair.Tools.Select(t => (t.ActionId, t.Exe, string.Join(" ", t.Arguments))));
        Assert.All(Repair.Tools, t => Assert.True(Path.IsPathFullyQualified(t.Exe)));
    }

    [Fact]
    public void Cada_ferramenta_tem_uma_acao_de_administrador_sem_volta_no_catalogo()
    {
        foreach (RepairTool tool in Repair.Tools)
        {
            Assert.True(ActionCatalog.TryGet(tool.ActionId, out CatalogAction? acao), tool.ActionId);
            Assert.True(acao!.RequiresAdmin);
            Assert.False(acao.Reversible);
        }
    }

    [Fact]
    public void Rodar_grava_o_que_o_programa_escreve_e_devolve_o_codigo_de_saida()
    {
        string relatorio = Path.Combine(_pasta, "sub", "saida.log");
        var falso = new RepairTool("teste", Cmd, ["/c", "echo relatorio de teste& exit 3"], Utf16: false);

        int codigo = Repair.RunTool(falso, relatorio);

        Assert.Equal(3, codigo);
        Assert.Contains("relatorio de teste", Repair.ReadLog(falso, relatorio));
    }

    [Fact]
    public void Relatorio_que_ainda_nao_existe_e_texto_vazio()
    {
        var falso = new RepairTool("teste", Cmd, [], Utf16: false);

        Assert.Equal("", Repair.ReadLog(falso, Path.Combine(_pasta, "nao-existe.log")));
    }

    // O DISM redesenha a barra de progresso na mesma linha usando "\r".
    [Theory]
    [InlineData("", "")]
    [InlineData("linha um\r\nlinha dois\r\n\r\n", "linha dois")]
    [InlineData("Iniciando\r\n[==      10.0%      ]\r[=====   50.0%      ]", "[=====   50.0%      ]")]
    [InlineData("   \r\n  \n", "")]
    public void Ultima_linha_do_relatorio(string texto, string esperado)
    {
        Assert.Equal(esperado, Repair.LastLine(texto));
    }

    [Theory]
    [InlineData(0, true, "Terminou sem apontar erro (código 0). Ponto de restauração criado antes.")]
    [InlineData(2, false, "Terminou com o código 2: veja o relatório. Não foi possível criar o ponto de restauração.")]
    public void Descreve_o_resultado(int codigo, bool ponto, string esperado)
    {
        Assert.Equal(esperado, Repair.Describe(codigo, ponto));
    }

    // Visto no PC do Júlio em 08/12/2026: o relatório do DISM trazia dezenas de barras de
    // progresso iguais e o do sfc, "Verification 83% complete." linha após linha. De cada
    // sequência de linhas de porcentagem só interessa a última.
    [Fact]
    public void O_relatorio_guarda_so_a_ultima_linha_de_cada_sequencia_de_progresso()
    {
        string texto = "Beginning verification phase of system scan.\r\n" +
                       "Verification 98% complete.\r\nVerification 99% complete.\r\nVerification 100% complete.\r\n" +
                       "Windows Resource Protection did not find any integrity violations.\r\n";

        Assert.Equal(
            ["Beginning verification phase of system scan.", "Verification 100% complete.",
             "Windows Resource Protection did not find any integrity violations."],
            Repair.ReportLines(texto));
    }

    // O DISM redesenha a barra na mesma linha com "\r": cada redesenho conta como progresso.
    [Fact]
    public void O_relatorio_junta_as_barras_redesenhadas_do_DISM()
    {
        string texto = "Image Version: 10.0\r\n\r\n[====      20.0%      ] \r[=======   67.5%      ] \r\n" +
                       "[==========100.0%==========] \r\nThe operation completed successfully.\r\n";

        Assert.Equal(
            ["Image Version: 10.0", "[==========100.0%==========]", "The operation completed successfully."],
            Repair.ReportLines(texto));
    }

    [Fact]
    public void Relatorio_vazio_nao_tem_linhas()
    {
        Assert.Empty(Repair.ReportLines(""));
    }
}
