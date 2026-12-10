using TuneBox.Core;

namespace TuneBox.Tests;

// 2.1: as listas e os ajustes aparecem em cartões, agrupados por assunto. Um item esquecido fora dos
// grupos sumiria da tela: estes testes garantem que cada um está em exatamente um cartão.
public class CardsTests
{
    [Fact]
    public void Os_cartoes_de_cada_area_guardam_as_mesmas_ferramentas_da_home()
    {
        foreach (Area area in Areas.All.Where(a => a.ToolIds.Count > 1))
            Assert.Equal(area.ToolIds.Order(), area.Groups.SelectMany(g => g.Ids).Order());
    }

    [Fact]
    public void A_Limpeza_esta_como_no_desenho_aprovado()
    {
        Area limpeza = Areas.All[1];
        Assert.Equal(["Liberar espaço", "O que abre sozinho"], limpeza.Groups.Select(g => g.Title));
        Assert.Equal(["limpeza", "desinstalar", "pre-instalados"], limpeza.Groups[0].Ids);
        Assert.Equal(["inicializacao", "tarefas"], limpeza.Groups[1].Ids);
    }

    [Fact]
    public void Cada_ajuste_de_aparencia_esta_em_um_cartao_so()
    {
        Assert.Equal(Tweaks.Appearance.Select(t => t.Id).Order(), Tweaks.AppearanceGroups.SelectMany(g => g.Ids).Order());
    }

    [Fact]
    public void Cada_ajuste_de_privacidade_esta_em_um_cartao_so()
    {
        IEnumerable<string> todos = Privacy.Settings.Select(s => s.Id).Concat(Tweaks.PrivacyExtra.Select(t => t.Id));
        Assert.Equal(todos.Order(), Privacy.Groups.SelectMany(g => g.Ids).Order());
    }

    [Fact]
    public void Cada_ajuste_tem_icone_e_texto_curto()
    {
        var todos = Tweaks.All.Select(t => (t.Id, t.Name, t.Hint, t.Glyph))
            .Concat(Privacy.Settings.Select(s => (s.Id, s.Name, s.Hint, s.Glyph)));
        Assert.All(todos, t =>
        {
            Assert.Equal(1, t.Glyph.Length);
            Assert.InRange(t.Name.Length, 5, 40);
            Assert.InRange(t.Hint.Length, 5, 48);
        });
    }

    // O ajuste do PC inteiro precisa dizer isso na própria linha.
    [Fact]
    public void O_ajuste_do_PC_inteiro_avisa_na_linha()
    {
        Assert.All(Tweaks.All.Where(t => t.Hive == Hive.Machine), t => Assert.Contains("PC todo", t.Hint));
    }
}
