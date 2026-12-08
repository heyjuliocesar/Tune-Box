using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.Tests;

// Os perfis são testados numa chave de rascunho do registro. As animações e o plano de energia
// do PC de verdade são só LIDOS aqui; nenhum teste os altera.
[Collection("registro")] // não roda junto com StartupAppsTests: as duas usam a mesma chave-mãe de rascunho
public sealed class TuningTests : IDisposable
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string GameBar = @"Software\Microsoft\GameBar";

    private readonly string _nomeChave = @"Software\TuneBox.Tests\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey _usuario;

    public TuningTests() => _usuario = Registry.CurrentUser.CreateSubKey(_nomeChave);

    public void Dispose()
    {
        _usuario.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_nomeChave, throwOnMissingSubKey: false);
        using RegistryKey? mae = Registry.CurrentUser.OpenSubKey(@"Software\TuneBox.Tests");
        if (mae is { SubKeyCount: 0, ValueCount: 0 })
            Registry.CurrentUser.DeleteSubKey(@"Software\TuneBox.Tests", throwOnMissingSubKey: false);
    }

    private static readonly TuningState Tudo = new(true, true, true, Tuning.Balanced, true);

    private int? Valor(string chave, string nome)
    {
        using RegistryKey? k = _usuario.OpenSubKey(chave);
        return (int?)k?.GetValue(nome);
    }

    [Fact]
    public void Sao_quatro_perfis_com_os_ajustes_do_plano()
    {
        var esperado = new (string Id, bool Janelas, bool Conteudo, bool Transparencia, Guid Plano)[]
        {
            ("fps-maximo", false, false, false, Tuning.HighPerformance),
            ("fps-com-animacao", true, false, false, Tuning.HighPerformance),
            ("dia-a-dia", true, true, false, Tuning.Balanced),
            ("visual-completo", true, true, true, Tuning.Balanced),
        };

        Assert.Equal(esperado, Tuning.Profiles.Select(p =>
            (p.Id, p.WindowAnimations, p.ContentAnimations, p.Transparency, p.PowerPlan)));
        Assert.All(Tuning.Profiles, p => Assert.False(string.IsNullOrWhiteSpace(p.Name + p.Description)));
    }

    [Fact]
    public void O_alvo_de_um_perfil_sempre_liga_o_Modo_de_Jogo()
    {
        var atual = Tudo with { GameMode = false };
        Profile fps = Tuning.Profiles[0];

        TuningState alvo = Tuning.Target(fps, atual, [Tuning.Balanced, Tuning.HighPerformance]);

        Assert.Equal(new TuningState(false, false, false, Tuning.HighPerformance, true), alvo);
    }

    // Notebooks novos costumam ter só o plano Equilibrado. O TuneBox não cria planos.
    [Fact]
    public void Se_o_PC_nao_tem_o_plano_do_perfil_o_plano_atual_fica()
    {
        var proprio = Guid.NewGuid();
        var atual = Tudo with { PowerPlan = proprio };

        TuningState alvo = Tuning.Target(Tuning.Profiles[0], atual, [Tuning.Balanced, proprio]);

        Assert.Equal(proprio, alvo.PowerPlan);
    }

    [Fact]
    public void A_previa_lista_so_o_que_muda()
    {
        var de = Tudo;
        var para = new TuningState(false, true, false, Tuning.HighPerformance, true);

        Assert.Equal(
        [
            "Animações das janelas: ligadas → desligadas",
            "Transparência: ligada → desligada",
            "Plano de energia: Equilibrado → Alto desempenho",
        ], Tuning.Changes(de, para));
        Assert.Empty(Tuning.Changes(de, de));
    }

    [Fact]
    public void Plano_desconhecido_aparece_como_outro_plano()
    {
        Assert.Equal("Equilibrado", Tuning.PlanName(Tuning.Balanced));
        Assert.Equal("Alto desempenho", Tuning.PlanName(Tuning.HighPerformance));
        Assert.Equal("outro plano", Tuning.PlanName(Guid.NewGuid()));
    }

    [Fact]
    public void Sem_valor_no_registro_transparencia_e_Modo_de_Jogo_contam_como_ligados()
    {
        TuningState lido = Tuning.Read(_usuario);

        Assert.True(lido.Transparency);
        Assert.True(lido.GameMode);
    }

    [Fact]
    public void Le_transparencia_e_Modo_de_Jogo_desligados()
    {
        using (RegistryKey k = _usuario.CreateSubKey(Personalize)) k.SetValue("EnableTransparency", 0);
        using (RegistryKey k = _usuario.CreateSubKey(GameBar)) k.SetValue("AutoGameModeEnabled", 0);

        TuningState lido = Tuning.Read(_usuario);

        Assert.False(lido.Transparency);
        Assert.False(lido.GameMode);
    }

    [Fact]
    public void Aplicar_grava_so_o_que_mudou()
    {
        TuningState atual = Tuning.Read(_usuario); // animações e energia: valores reais, só lidos
        // Só a transparência muda; animações e energia ficam iguais, então nada do PC real é tocado.
        Tuning.Apply(_usuario, atual, atual with { Transparency = false });

        Assert.Equal(0, Valor(Personalize, "EnableTransparency"));
        Assert.Null(Valor(GameBar, "AutoGameModeEnabled")); // não mudou: não foi criado
        Assert.False(Tuning.Read(_usuario).Transparency);
    }

    [Fact]
    public void Aplicar_o_mesmo_estado_nao_grava_nada()
    {
        TuningState atual = Tuning.Read(_usuario);

        Tuning.Apply(_usuario, atual, atual);

        Assert.Equal(0, _usuario.SubKeyCount);
    }

    [Fact]
    public void Desfazer_devolve_os_valores_fotografados()
    {
        using (RegistryKey k = _usuario.CreateSubKey(GameBar)) k.SetValue("AutoGameModeEnabled", 0);
        TuningState antes = Tuning.Read(_usuario);
        string fotografia = Tuning.Serialize(antes);

        Tuning.Apply(_usuario, antes, antes with { GameMode = true, Transparency = false });
        Tuning.Apply(_usuario, Tuning.Read(_usuario), Tuning.Parse(fotografia));

        Assert.Equal(antes, Tuning.Read(_usuario));
        Assert.Equal(0, Valor(GameBar, "AutoGameModeEnabled"));
        Assert.Equal(1, Valor(Personalize, "EnableTransparency"));
    }

    [Theory]
    [InlineData("isto nao e json")]
    [InlineData("null")]
    [InlineData("{}")]                                                   // faltam os campos
    [InlineData("{\"WindowAnimations\":true,\"ContentAnimations\":true,\"Transparency\":true,\"PowerPlan\":\"nao-e-guid\",\"GameMode\":true}")]
    [InlineData("{\"WindowAnimations\":true,\"ContentAnimations\":true,\"Transparency\":true,\"PowerPlan\":\"00000000-0000-0000-0000-000000000000\",\"GameMode\":true}")]
    public void Fotografia_invalida_e_recusada(string dados)
    {
        Assert.Throws<InvalidDataException>(() => Tuning.Parse(dados));
    }

    [Fact]
    public void Descreve_o_estado_atual_em_cinco_linhas()
    {
        Assert.Equal(
        [
            "Animações das janelas: desligadas",
            "Animações dentro das janelas: ligadas",
            "Transparência: desligada",
            "Plano de energia: Alto desempenho",
            "Modo de Jogo: ligado",
        ], Tuning.Describe(new TuningState(false, true, false, Tuning.HighPerformance, true)));
    }

    // ---------- Perfil personalizado (1.2) ----------

    [Fact]
    public void O_alvo_do_personalizado_e_exatamente_o_que_o_usuario_escolheu()
    {
        // Diferente dos quatro perfis prontos, o personalizado pode até desligar o Modo de Jogo.
        var escolhido = new TuningState(false, true, false, Tuning.HighPerformance, GameMode: false);

        TuningState alvo = Tuning.Target(escolhido, Tudo, [Tuning.Balanced, Tuning.HighPerformance]);

        Assert.Equal(escolhido, alvo);
    }

    [Fact]
    public void Personalizado_com_plano_que_o_PC_nao_tem_mantem_o_plano_atual()
    {
        var escolhido = new TuningState(false, false, false, Tuning.HighPerformance, true);

        TuningState alvo = Tuning.Target(escolhido, Tudo, [Tuning.Balanced]); // notebook só com o Equilibrado

        Assert.Equal(escolhido with { PowerPlan = Tuning.Balanced }, alvo);
    }

    [Fact]
    public void Economia_de_energia_tem_nome()
    {
        Assert.Equal("Economia de energia", Tuning.PlanName(Tuning.PowerSaver));
    }

    [Fact]
    public void Os_planos_oferecidos_sao_os_que_o_PC_tem_numa_ordem_fixa()
    {
        Guid outro = Guid.NewGuid(); // plano criado pelo fabricante do notebook, por exemplo

        // O PC devolve os planos em qualquer ordem; a tela mostra sempre na mesma.
        Assert.Equal([Tuning.Balanced, Tuning.HighPerformance, Tuning.PowerSaver],
            Tuning.PlanChoices([Tuning.PowerSaver, outro, Tuning.HighPerformance, Tuning.Balanced], Tuning.Balanced));
        // Plano que o PC não tem não é oferecido.
        Assert.Equal([Tuning.Balanced], Tuning.PlanChoices([Tuning.Balanced], Tuning.Balanced));
        // O plano em uso entra mesmo sem nome conhecido, para "deixar como está" ser possível.
        Assert.Equal([Tuning.Balanced, outro], Tuning.PlanChoices([outro, Tuning.Balanced], outro));
    }

    [Fact]
    public void Resumo_diz_Personalizado_quando_o_PC_esta_no_perfil_do_usuario()
    {
        Guid[] planos = [Tuning.Balanced, Tuning.HighPerformance];
        var meu = new TuningState(true, true, true, Tuning.Balanced, GameMode: false);

        Assert.Equal("Perfil atual: Personalizado", Summaries.Profile(meu, planos, custom: meu));
        // Outro estado: nem os quatro, nem o do usuário.
        Assert.Equal("Ajustes personalizados (nenhum dos perfis)",
            Summaries.Profile(meu with { Transparency = false }, planos, custom: meu));
        // Personalizado igual a um perfil pronto: vale o nome do pronto.
        var igualAoVisual = new TuningState(true, true, true, Tuning.Balanced, true);
        Assert.Equal("Perfil atual: Visual completo", Summaries.Profile(igualAoVisual, planos, custom: igualAoVisual));
    }

    [Fact]
    public void Resumo_diz_qual_perfil_esta_valendo_ou_que_e_personalizado()
    {
        Guid[] planos = [Tuning.Balanced, Tuning.HighPerformance];

        Assert.Equal("Perfil atual: FPS máximo",
            Summaries.Profile(new TuningState(false, false, false, Tuning.HighPerformance, true), planos));
        Assert.Equal("Perfil atual: Visual completo",
            Summaries.Profile(new TuningState(true, true, true, Tuning.Balanced, true), planos));
        // Combinação que não é nenhum dos quatro (Modo de Jogo desligado, por exemplo).
        Assert.Equal("Ajustes personalizados (nenhum dos perfis)",
            Summaries.Profile(new TuningState(true, true, true, Tuning.Balanced, false), planos));
    }
}
