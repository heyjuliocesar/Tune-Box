using TuneBox.Core;

namespace TuneBox.Tests;

// O winget de verdade não é chamado aqui: os testes leem respostas de exemplo (inventadas, no
// mesmo formato das reais) e conferem os argumentos que seriam passados.
public class WingetTests
{
    private const string Ingles = """
        Name                                          Id                    Version                       Available
        -------------------------------------------------------------------------------------------------------------
        Docker Desktop                                Docker.DockerDesktop  4.101.0                       4.102.0
        Git                                           Git.Git               2.45.0                        2.47.1
        Visual C++ 2015-2022 Redistributable (x64)    Microsoft.VCRedist.2015+.x64  14.38.33130.0         14.40.33810.0
        yt-dlp                                        yt-dlp.yt-dlp         2026.07.04                    2026.12.06
        4 upgrades available.
        1 package(s) have version numbers that cannot be determined. Use --include-unknown to see all results.
        """;

    [Fact]
    public void Le_a_tabela_pelas_posicoes_do_cabecalho()
    {
        Assert.Equal(
        [
            new AppUpgrade("Docker Desktop", "Docker.DockerDesktop", "4.101.0", "4.102.0"),
            new AppUpgrade("Git", "Git.Git", "2.45.0", "2.47.1"),
            new AppUpgrade("yt-dlp", "yt-dlp.yt-dlp", "2026.07.04", "2026.12.06"),
        ], Winget.ParseUpgrades(Ingles));
        // A linha do Visual C++ está desalinhada de propósito (o id invade a coluna da versão):
        // o que não encaixa na tabela é ignorado, nunca "adivinhado".
    }

    [Fact]
    public void Funciona_em_portugues_com_a_coluna_Origem_e_fim_de_linha_do_Windows()
    {
        string saida =
            "Nome            ID              Versão   Disponível  Origem\r\n" +
            "------------------------------------------------------------\r\n" +
            "Bloco de Notas  Fulano.Notas    1.0      1.1         winget\r\n" +
            "Navegador Azul  Azul.Navegador  120.0.1  121.0       winget\r\n" +
            "2 atualizações disponíveis.\r\n";

        Assert.Equal(
        [
            new AppUpgrade("Bloco de Notas", "Fulano.Notas", "1.0", "1.1"),
            new AppUpgrade("Navegador Azul", "Azul.Navegador", "120.0.1", "121.0"),
        ], Winget.ParseUpgrades(saida));
    }

    // Em alguns terminais o winget desenha uma animação de espera antes da tabela, usando o
    // "retorno de carro" (\r) para voltar ao começo da linha.
    [Fact]
    public void Ignora_a_animacao_de_espera_antes_do_cabecalho()
    {
        string saida = "\r   - \r   \\ \r   | \r                    \r" + Ingles.ReplaceLineEndings("\r\n");

        Assert.Equal(3, Winget.ParseUpgrades(saida).Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("No installed package found matching input criteria.")]
    [InlineData("Nenhuma atualização disponível.\r\n")]
    [InlineData("-----\n")]                     // linha de traços sem cabeçalho antes
    public void Sem_tabela_devolve_lista_vazia(string saida)
    {
        Assert.Empty(Winget.ParseUpgrades(saida));
    }

    [Fact]
    public void So_a_primeira_tabela_conta()
    {
        string saida = Ingles + """

            The following packages have an upgrade available, but require explicit targeting for upgrade:
            Name     Id             Version  Available
            ------------------------------------------
            Fixado   Fulano.Fixado  1.0      2.0
            """;

        Assert.DoesNotContain(Winget.ParseUpgrades(saida), a => a.Id == "Fulano.Fixado");
    }

    [Fact]
    public void Linha_com_identificador_cortado_e_ignorada()
    {
        string saida = """
            Name        Id            Version  Available
            ---------------------------------------------
            App Longo   Fulano.App…   1.0      2.0
            App Bom     Fulano.Bom    1.0      2.0
            """;

        Assert.Equal([new AppUpgrade("App Bom", "Fulano.Bom", "1.0", "2.0")], Winget.ParseUpgrades(saida));
    }

    [Theory]
    [InlineData("Git.Git", true)]
    [InlineData("yt-dlp.yt-dlp", true)]
    [InlineData("Microsoft.VCRedist.2015+.x64", true)]
    [InlineData("7zip.7zip", true)]
    [InlineData("", false)]
    [InlineData("G", false)]                        // curto demais para ser um id de verdade
    [InlineData("Git Git", false)]                  // espaço
    [InlineData("Git.Git;calc", false)]
    [InlineData("Git.Git\"", false)]
    [InlineData("--source", false)]                 // começa com hífen: seria lido como opção
    [InlineData("-x", false)]
    [InlineData("Fulano.App…", false)]
    [InlineData("../../x", false)]
    public void Confere_o_identificador(string id, bool valido)
    {
        Assert.Equal(valido, Winget.IsValidId(id));
    }

    [Fact]
    public void Identificador_longo_demais_e_recusado()
    {
        Assert.False(Winget.IsValidId(new string('a', 200)));
    }

    [Fact]
    public void Argumentos_de_atualizar_sao_exatos_e_um_app_por_vez()
    {
        Assert.Equal(
            ["upgrade", "--id", "Git.Git", "--exact", "--source", "winget", "--silent",
             "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"],
            Winget.UpgradeArguments("Git.Git"));
    }

    // ---------- Rodar o winget sem administrador (1.5) ----------
    // Alguns instaladores só funcionam na conta comum. Com o TuneBox como administrador, o jeito
    // de abrir um programa "comum" é pedir à área de trabalho (o explorer) que o abra. Ela não
    // devolve o código de saída, então um cmd roda o winget e grava o código num arquivo.

    [Fact]
    public void A_linha_do_cmd_roda_o_winget_e_grava_o_codigo_de_saida()
    {
        string linha = Winget.UnelevatedCommand(["upgrade", "--id", "Git.Git"], @"C:\Pasta com espaço\saida.txt");

        Assert.Equal("/d /v:on /c \"\"" + Winget.ExePath + "\" upgrade --id Git.Git & echo !errorlevel!> \"C:\\Pasta com espaço\\saida.txt\"\"",
            linha);
    }

    // A linha do cmd é texto: um argumento com aspas, & ou espaço poderia virar outro comando.
    [Theory]
    [InlineData("Git.Git & calc.exe")]
    [InlineData("a\"b")]
    [InlineData("a|b")]
    [InlineData("a>b")]
    [InlineData("%TEMP%")]
    public void A_linha_do_cmd_recusa_argumento_perigoso(string argumento)
    {
        Assert.Throws<ArgumentException>(() => Winget.UnelevatedCommand(["upgrade", argumento], @"C:\saida.txt"));
    }

    // Leitura de verdade, sem alterar nada: pergunta a versão do winget pelo caminho "comum".
    [Fact]
    public async Task O_winget_roda_pela_area_de_trabalho_e_devolve_o_codigo()
    {
        if (!Winget.IsInstalled) return; // PC sem winget: nada a provar

        Assert.Equal(0, await Winget.RunUnelevatedAsync(["--version"], TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void Argumentos_de_atualizar_recusam_identificador_invalido()
    {
        Assert.Throws<ArgumentException>(() => Winget.UpgradeArguments("Git.Git --override calc.exe"));
    }

    [Fact]
    public void Argumentos_de_listar_usam_so_a_fonte_winget_e_nao_aceitam_contratos()
    {
        string[] args = Winget.ListArguments;

        Assert.Equal(["upgrade", "--source", "winget", "--disable-interactivity"], args);
        Assert.DoesNotContain(args, a => a.Contains("accept"));
    }

    [Fact]
    public void O_caminho_do_winget_e_completo()
    {
        Assert.True(Path.IsPathFullyQualified(Winget.AliasPath));
        Assert.EndsWith(@"Microsoft\WindowsApps\winget.exe", Winget.AliasPath);
        // Revisão de segurança: o que roda é o destino do atalho, nunca o atalho da pasta da conta.
        Assert.True(Winget.ExePath == "" || Path.IsPathFullyQualified(Winget.ExePath));
        Assert.NotEqual(Winget.AliasPath, Winget.ExePath, StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0, "Atualizado.")]
    [InlineData(-1978335189, "O winget não concluiu a atualização (código 0x8A15002B).")]
    public void Descreve_o_codigo_de_saida(int codigo, string esperado)
    {
        Assert.Equal(esperado, Winget.DescribeExit(codigo));
    }

    // 2.1: o winget roda direto, como administrador (um só pedido do Windows, ao abrir o TuneBox).
    // Só quando o instalador responde "não rodo como administrador" ele roda pela conta comum.
    private const int RecusaAdmin = unchecked((int)0x8A150056);

    [Theory]
    [InlineData(0, true, 0, false)]                       // deu certo: não roda de novo
    [InlineData(5, true, 5, false)]                       // outro erro: não adianta trocar de conta
    [InlineData(RecusaAdmin, true, 0, true)]              // recusou administrador: conta comum
    [InlineData(RecusaAdmin, false, RecusaAdmin, false)]  // administrador de OUTRA conta: a área de trabalho é de outra pessoa
    public async Task So_troca_para_a_conta_comum_quando_o_instalador_recusa_administrador(
        int direto, bool podeComum, int esperado, bool foiPelaComum)
    {
        int avisos = 0, chamadasComuns = 0;
        (int code, bool common) = await Winget.AdminFirstAsync(podeComum, () => Task.FromResult(direto),
            () => { chamadasComuns++; return Task.FromResult(0); }, () => avisos++);

        Assert.Equal((esperado, foiPelaComum), (code, common));
        Assert.Equal(foiPelaComum ? 1 : 0, chamadasComuns);
        Assert.Equal(foiPelaComum ? 1 : 0, avisos); // a tela avisa antes de trocar de conta
    }

    [Fact]
    public void Explica_o_instalador_que_recusa_administrador()
    {
        Assert.Contains("não aceita rodar como administrador", Winget.DescribeExit(RecusaAdmin));
    }
}
