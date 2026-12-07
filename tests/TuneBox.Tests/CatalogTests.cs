using TuneBox.Core;

namespace TuneBox.Tests;

// A ficha de cada ação é o que a tela mostra antes de alterar o PC: não pode ter campo vazio.
public class CatalogTests
{
    [Fact]
    public void Toda_acao_tem_a_ficha_completa()
    {
        Assert.NotEmpty(ActionCatalog.All);
        foreach (CatalogAction a in ActionCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(a.Name), a.Id);
            Assert.False(string.IsNullOrWhiteSpace(a.What), a.Id);
            Assert.False(string.IsNullOrWhiteSpace(a.Changes), a.Id);
            Assert.False(string.IsNullOrWhiteSpace(a.Undo), a.Id);
            Assert.True(ActionCatalog.TryGet(a.Id, out CatalogAction? achada) && ReferenceEquals(a, achada), a.Id);
        }
    }

    // O ajudante só roda o que exige administrador; e tudo o que exige administrador precisa
    // ter o que rodar.
    [Fact]
    public void So_as_acoes_de_administrador_tem_codigo_para_o_ajudante()
    {
        foreach (CatalogAction a in ActionCatalog.All)
            Assert.Equal(a.RequiresAdmin, a.Run is not null);
    }

    [Fact]
    public void A_limpeza_nao_tem_volta_e_a_inicializacao_tem()
    {
        foreach (CatalogAction a in ActionCatalog.All.Where(a => a.Id.StartsWith("limpeza.")))
            Assert.False(a.Reversible, a.Id);

        Assert.True(ActionCatalog.TryGet(ActionCatalog.StartupToggle, out CatalogAction? alternar));
        Assert.True(alternar!.Reversible);
        Assert.False(alternar.RequiresAdmin);
    }

    [Fact]
    public void Cada_alvo_de_limpeza_tem_uma_acao_no_catalogo()
    {
        foreach (CleanupTarget alvo in Cleanup.Targets)
            Assert.True(ActionCatalog.TryGet(alvo.ActionId, out _), alvo.ActionId);
        Assert.True(ActionCatalog.TryGet(ActionCatalog.CleanRecycleBin, out _));
    }

    [Theory]
    [InlineData(Risk.Safe, "Seguro")]
    [InlineData(Risk.Caution, "Atenção")]
    [InlineData(Risk.Advanced, "Avançado")]
    public void Nome_do_risco(Risk risco, string esperado) => Assert.Equal(esperado, ActionCatalog.Label(risco));

    [Theory]
    [InlineData(Evidence.Measured, "Medido")]
    [InlineData(Evidence.Plausible, "Plausível")]
    [InlineData(Evidence.NoProvenGain, "Sem ganho comprovado")]
    public void Nome_do_selo(Evidence selo, string esperado) => Assert.Equal(esperado, ActionCatalog.Label(selo));
}
