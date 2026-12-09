using TuneBox.Core;

namespace TuneBox.Tests;

// Só a parte que decide e descreve. Instalar de verdade altera o PC: fica para a máquina virtual.
public class WindowsUpdatesTests
{
    [Theory]
    // título, é driver, é opcional, pede resposta do usuário → o TuneBox instala?
    [InlineData("2026-12 Atualização Cumulativa para Windows 11 (KB5099999)", false, false, false, true)]
    [InlineData("Atualização de Inteligência de Segurança para Microsoft Defender", false, false, false, true)]
    [InlineData("NVIDIA - Display - 32.0.16.2147", true, false, false, false)]                    // driver: fica na tela Drivers
    [InlineData("Atualização opcional de qualidade", false, true, false, false)]                    // opcional
    [InlineData("Atualização que mostra uma janela", false, false, true, false)]                    // ninguém estaria lá para responder
    [InlineData("2026-12 Cumulative Update Preview for Windows 11 (KB5088888)", false, false, false, false)] // prévia
    [InlineData("2026-12 Prévia da Atualização Cumulativa (KB5088888)", false, false, false, false)]
    public void Instala_so_o_que_e_de_programa_obrigatorio_e_silencioso(string titulo, bool driver, bool opcional, bool pedeResposta, bool esperado)
    {
        Assert.Equal(esperado, WindowsUpdates.Installable(titulo, driver, opcional, pedeResposta));
    }

    // ---------- Drivers pelo Windows Update (1.5) ----------

    [Theory]
    [InlineData(0, 0, "O Windows Update não tem driver novo para este PC.")]
    [InlineData(1, 1, "O Windows Update tem 1 driver novo para este PC.")]
    [InlineData(3, 3, "O Windows Update tem 3 drivers novos para este PC.")]
    [InlineData(3, 2, "O Windows Update tem 3 drivers novos para este PC. O TuneBox instala 2; os outros pedem resposta na tela e ficam para o Windows Update.")]
    public void Diz_claramente_se_ha_driver_novo(int achados, int instalaveis, string esperado)
    {
        Assert.Equal(esperado, WindowsUpdates.DescribeDrivers(achados, instalaveis));
    }

    [Fact]
    public void Instalar_drivers_e_uma_acao_de_administrador_do_catalogo_com_ponto_de_restauracao()
    {
        Assert.True(ActionCatalog.TryGet(WindowsUpdates.DriversActionId, out CatalogAction? acao));
        Assert.True(acao!.RequiresAdmin);
        Assert.False(acao.Reversible);
        Assert.Contains("ponto de restauração", acao.Undo);
        Assert.Contains("Windows Update", acao.Changes);
        // Sem administrador ela não roda e diz o motivo (não toca no PC).
        Assert.Equal(AdminCode.NeedsAdmin, ActionCatalog.RunAdmin(WindowsUpdates.DriversActionId, elevated: false).Code);
    }

    [Fact]
    public void Descreve_quando_tudo_deu_certo_e_pede_reinicio()
    {
        Assert.Equal(
            "3 atualizações instaladas. Reinicie o PC para terminar: o TuneBox não reinicia sozinho. Ponto de restauração criado antes.",
            WindowsUpdates.Describe(installed: 3, failed: 0, restart: true, restorePoint: true));
    }

    [Fact]
    public void Descreve_falhas_e_a_falta_do_ponto_de_restauracao()
    {
        Assert.Equal(
            "1 atualização instalada; 2 não puderam ser instaladas (veja o relatório). Não foi possível criar o ponto de restauração.",
            WindowsUpdates.Describe(installed: 1, failed: 2, restart: false, restorePoint: false));
    }

    [Fact]
    public void Descreve_quando_nao_havia_o_que_instalar()
    {
        Assert.Equal("Não havia atualização para o TuneBox instalar.",
            WindowsUpdates.Describe(installed: 0, failed: 0, restart: false, restorePoint: false));
    }

    // A ação é do ajudante (administrador) e não tem volta pelo TuneBox.
    [Fact]
    public void A_acao_do_catalogo_e_do_ajudante_e_nao_e_reversivel()
    {
        Assert.True(ActionCatalog.TryGet(WindowsUpdates.ActionId, out CatalogAction? acao));
        Assert.True(acao!.RequiresAdmin);
        Assert.False(acao.Reversible);
        Assert.Equal(Risk.Caution, acao.Risk);
    }

    [Fact]
    public void O_relatorio_fica_na_pasta_do_ajudante()
    {
        Assert.Equal(Path.Combine(Path.GetDirectoryName(History.MachinePath)!, "logs", "windows.atualizar.log"),
            WindowsUpdates.LogPath);
    }
}
