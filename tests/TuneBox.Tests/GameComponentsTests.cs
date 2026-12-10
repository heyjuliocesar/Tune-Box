using TuneBox.Core;

namespace TuneBox.Tests;

// 2.0: componentes que os jogos usam, instalados pelo winget com identificadores fixos.
public sealed class GameComponentsTests
{
    [Fact]
    public void A_lista_tem_os_quatro_componentes_com_identificadores_validos()
    {
        Assert.Equal(["Microsoft.VCRedist.2015+.x64", "Microsoft.VCRedist.2015+.x86",
            "Microsoft.DotNet.DesktopRuntime.8", "Microsoft.DirectX"], GameComponents.All.Select(c => c.Id));
        Assert.All(GameComponents.All, c => Assert.True(Winget.IsValidId(c.Id), c.Id));
        Assert.All(GameComponents.All, c => Assert.False(string.IsNullOrWhiteSpace(c.What)));
    }

    [Fact]
    public void Instala_pelo_identificador_exato_so_da_fonte_winget()
    {
        Assert.Equal(["install", "--id", "Microsoft.DirectX", "--exact", "--source", "winget", "--silent",
            "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"],
            GameComponents.InstallArguments("Microsoft.DirectX"));
        Assert.Throws<ArgumentException>(() => GameComponents.InstallArguments("--id x"));
    }

    [Theory]
    [InlineData(0, "Instalado.")]
    [InlineData(unchecked((int)0x8A15002B), "Já estava instalado, na versão mais nova.")]
    [InlineData(unchecked((int)0x8A150061), "Já estava instalado, na versão mais nova.")]
    [InlineData(5, "O winget não concluiu a instalação (código 0x00000005).")]
    public void Explica_o_codigo_de_saida(int codigo, string texto)
    {
        Assert.Equal(texto, GameComponents.DescribeExit(codigo));
    }

    [Fact]
    public void Instalar_e_acao_do_catalogo_sem_desfazer()
    {
        Assert.True(ActionCatalog.TryGet(GameComponents.ActionId, out CatalogAction? a));
        Assert.False(a!.Reversible);
        Assert.Equal(Risk.Caution, a.Risk);
    }
}
