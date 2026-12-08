using TuneBox.Core;

namespace TuneBox.Tests;

// A parte do winget usada pela tela Desinstalar: ler "winget list" e montar o pedido de desinstalação.
public class WingetUninstallTests
{
    // Um pedaço do que "winget list --source winget" escreveu no PC do Júlio em 08/12/2026.
    // A coluna "Available" só é preenchida nos apps que têm versão nova.
    private const string Lista =
        "Name                                 Id                              Version        Available\n" +
        "---------------------------------------------------------------------------------------------\n" +
        "Android SDK Platform-Tools           Google.PlatformTools            37.0.3         37.0.4\n" +
        "CPUID CPU-Z 3.02                     CPUID.CPU-Z                     3.02\n" +
        "Deno                                 DenoLand.Deno                   2.9.8          \n" +
        "Microsoft Visual C++ 2005 Redistrib… Microsoft.VCRedist.2005.x86     8.0.61187\n";

    [Fact]
    public void Le_a_tabela_de_apps_instalados()
    {
        IReadOnlyList<InstalledApp> apps = Winget.ParseInstalled(Lista);

        Assert.Equal(4, apps.Count);
        Assert.Equal(new InstalledApp("Android SDK Platform-Tools", "Google.PlatformTools", "37.0.3"), apps[0]);
        Assert.Equal(new InstalledApp("CPUID CPU-Z 3.02", "CPUID.CPU-Z", "3.02"), apps[1]); // linha sem a 4ª coluna
        Assert.Equal(new InstalledApp("Deno", "DenoLand.Deno", "2.9.8"), apps[2]);
    }

    // Quando nenhum app tem versão nova, o winget nem escreve a coluna "Available".
    [Fact]
    public void Le_a_tabela_que_so_tem_tres_colunas()
    {
        const string tres =
            "Name   Id        Version\n" +
            "------------------------\n" +
            "Git    Git.Git   2.47.1\n";

        Assert.Equal([new InstalledApp("Git", "Git.Git", "2.47.1")], Winget.ParseInstalled(tres));
    }

    [Fact]
    public void Texto_que_nao_e_tabela_da_lista_vazia()
    {
        Assert.Empty(Winget.ParseInstalled("No installed package found matching input criteria."));
        Assert.Empty(Winget.ParseInstalled(""));
    }

    // A leitura das atualizações continua igual depois de dividir o leitor de tabela com a lista.
    [Fact]
    public void A_leitura_das_atualizacoes_ignora_os_apps_sem_versao_nova()
    {
        AppUpgrade unico = Assert.Single(Winget.ParseUpgrades(Lista));
        Assert.Equal(new AppUpgrade("Android SDK Platform-Tools", "Google.PlatformTools", "37.0.3", "37.0.4"), unico);
    }

    [Theory]
    [InlineData("Microsoft.VCRedist.2015+.x64")]
    [InlineData("Microsoft.VCLibs.Desktop.14")]
    [InlineData("Microsoft.DotNet.DesktopRuntime.10")]
    [InlineData("Microsoft.WindowsAppRuntime.1.8")]
    [InlineData("Microsoft.UI.Xaml.2.8")]
    [InlineData("Microsoft.DirectX")]
    [InlineData("Microsoft.EdgeWebView2Runtime")]
    [InlineData("Microsoft.AppInstaller")] // é o próprio winget
    [InlineData("Microsoft.Edge")]
    [InlineData("microsoft.vcredist.2015+.x64")] // maiúsculas não enganam
    public void Peca_que_outros_programas_usam(string id) => Assert.True(Winget.IsSharedComponent(id));

    [Theory]
    [InlineData("Microsoft.VisualStudioCode")]
    [InlineData("Microsoft.PowerToys")]
    [InlineData("Microsoft.EdgeSomethingElse")] // só o nome exato do Edge conta
    [InlineData("Git.Git")]
    public void App_comum_nao_e_peca_compartilhada(string id) => Assert.False(Winget.IsSharedComponent(id));

    [Fact]
    public void So_oferece_desinstalar_o_que_nao_e_peca_compartilhada_e_tem_uma_versao_so()
    {
        InstalledApp git = new("Git", "Git.Git", "2.47.1");
        InstalledApp[] apps =
        [
            new("Zeta", "Zeta.App", "1"),
            git,
            new("Visual C++", "Microsoft.VCRedist.2015+.x64", "14"),
            // Duas versões com o mesmo identificador: o winget não saberia qual tirar.
            new("XNA 4.0", "Microsoft.XNARedist", "4.0.20823.0"),
            new("XNA 4.0 Refresh", "Microsoft.XNARedist", "4.0.30901.0"),
        ];

        // Em ordem alfabética pelo nome.
        Assert.Equal([git, apps[0]], Winget.Uninstallable(apps));
    }

    [Fact]
    public void Argumentos_da_desinstalacao()
    {
        Assert.Equal(
            ["uninstall", "--id", "Git.Git", "--exact", "--source", "winget", "--silent", "--disable-interactivity"],
            Winget.UninstallArguments("Git.Git"));
    }

    [Theory]
    [InlineData("--all")]             // seria lido como uma opção do winget
    [InlineData("Git.Git --purge")]   // espaço: tentativa de grudar outra opção
    [InlineData("")]
    public void Recusa_identificador_invalido_na_desinstalacao(string id)
    {
        Assert.Throws<ArgumentException>(() => Winget.UninstallArguments(id));
    }

    [Theory]
    [InlineData(0, "Desinstalado.")]
    [InlineData(unchecked((int)0x8A150030), "O winget não concluiu a desinstalação (código 0x8A150030).")]
    public void Descreve_o_resultado_da_desinstalacao(int codigo, string esperado)
    {
        Assert.Equal(esperado, Winget.DescribeUninstall(codigo));
    }
}
