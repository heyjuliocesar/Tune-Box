using TuneBox.Core;

namespace TuneBox.Tests;

// A home da 1.1 mostra quatro áreas no lugar de oito cartões. Estes testes fixam quais são,
// em que ordem e o que cada uma guarda.
public class AreasTests
{
    [Fact]
    public void Sao_as_areas_nesta_ordem()
    {
        Assert.Equal(["Meu PC", "Limpeza", "Perfis", "Aparência e uso", "Manutenção", "Rede e reparos"], Areas.All.Select(a => a.Name));
    }

    [Fact]
    public void Cada_ferramenta_aparece_em_exatamente_uma_area()
    {
        string[] ferramentas = Areas.All.SelectMany(a => a.ToolIds).ToArray();

        // Ordenadas, as duas listas têm de ser iguais: nenhuma ferramenta sobrando, faltando ou repetida.
        Assert.Equal(
            new[] { "aparencia", "atalhos", "atualizacoes", "desinstalar", "disco", "dns", "drivers", "espaco", "hosts", "inicializacao", "limpeza", "perfis", "pre-instalados", "privacidade", "processos", "reparo", "reparos-rede", "seguranca", "tarefas" },
            ferramentas.Order());
    }

    [Fact]
    public void As_ferramentas_de_cada_area_sao_as_do_desenho_aprovado()
    {
        Assert.Equal(["processos", "disco", "espaco", "seguranca"], Areas.All[0].ToolIds);
        Assert.Equal(["limpeza", "inicializacao", "desinstalar", "pre-instalados", "tarefas"], Areas.All[1].ToolIds);
        Assert.Equal(["perfis", "privacidade"], Areas.All[2].ToolIds);
        Assert.Equal(["aparencia"], Areas.All[3].ToolIds);
        Assert.Equal(["atualizacoes", "drivers", "reparo"], Areas.All[4].ToolIds);
        Assert.Equal(["dns", "reparos-rede", "hosts", "atalhos"], Areas.All[5].ToolIds);
    }

    [Fact]
    public void Cada_area_tem_cor_explicacao_e_risco_proprios()
    {
        // Hue é a cor do papel de parede, em graus do círculo de cores (0 a 359).
        Assert.Equal([172, 215, 268, 95, 24, 330], Areas.All.Select(a => a.Hue));
        Assert.All(Areas.All, a =>
        {
            Assert.False(string.IsNullOrWhiteSpace(a.Id));
            Assert.False(string.IsNullOrWhiteSpace(a.Glyph));
            Assert.False(string.IsNullOrWhiteSpace(a.What));
            Assert.False(string.IsNullOrWhiteSpace(a.Risk));
        });
        Assert.Equal(Areas.All.Count, Areas.All.Select(a => a.Id).Distinct().Count());
    }
}
