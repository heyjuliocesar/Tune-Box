using TuneBox.Core;

namespace TuneBox.Tests;

// Cada teste usa uma pasta temporária própria, apagada no fim (IDisposable = "limpeza ao terminar").
public sealed class AppSettingsTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));
    private string Arquivo => Path.Combine(_pasta, "sub", "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, recursive: true);
    }

    [Fact]
    public void Arquivo_ausente_devolve_o_padrao()
    {
        Assert.Equal(new AppSettings(), SettingsStore.Load(Arquivo));
        Assert.Equal(BackgroundKind.LightStage, new AppSettings().Background); // o Palco de luz
        Assert.False(new AppSettings().ReducedMotion);
    }

    // O Júlio quer ver o Palco de luz ao abrir a 1.1, mesmo tendo escolhido outro fundo na 1.0.
    // O arquivo da 1.0 não tem o campo Version: é assim que ele é reconhecido.
    [Fact]
    public void Preferencia_gravada_pela_1_0_volta_uma_vez_para_o_Palco_de_luz()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, "{\"Background\":\"Particles\"}");

        AppSettings lido = SettingsStore.Load(Arquivo);
        Assert.Equal(BackgroundKind.LightStage, lido.Background);

        // "Uma vez": se depois disso o usuário escolher um fundo antigo, a escolha fica.
        SettingsStore.Save(Arquivo, lido with { Background = BackgroundKind.Particles });
        Assert.Equal(BackgroundKind.Particles, SettingsStore.Load(Arquivo).Background);
    }

    [Fact]
    public void Movimento_reduzido_e_gravado_e_lido()
    {
        SettingsStore.Save(Arquivo, new AppSettings(ReducedMotion: true));

        Assert.True(SettingsStore.Load(Arquivo).ReducedMotion);
    }

    // ---------- Perfil personalizado (1.2) ----------

    [Fact]
    public void Perfil_personalizado_e_gravado_e_lido()
    {
        var meu = new TuningState(false, true, false, Tuning.HighPerformance, GameMode: false);

        SettingsStore.Save(Arquivo, new AppSettings(CustomProfile: meu));

        Assert.Equal(meu, SettingsStore.Load(Arquivo).CustomProfile);
    }

    [Fact]
    public void Arquivo_da_1_1_sem_perfil_personalizado_continua_valendo()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, "{\"Background\":\"Aurora\",\"ReducedMotion\":true,\"Version\":2}");

        Assert.Equal(new AppSettings(BackgroundKind.Aurora, ReducedMotion: true), SettingsStore.Load(Arquivo));
    }

    [Fact]
    public void Perfil_personalizado_sem_plano_de_energia_e_ignorado_e_o_resto_fica()
    {
        // O arquivo é texto e pode ter sido editado à mão: um plano "zerado" não é um plano.
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, "{\"Background\":\"Aurora\",\"Version\":2,\"CustomProfile\":" +
            "{\"WindowAnimations\":true,\"ContentAnimations\":true,\"Transparency\":true," +
            "\"PowerPlan\":\"00000000-0000-0000-0000-000000000000\",\"GameMode\":true}}");

        Assert.Equal(new AppSettings(BackgroundKind.Aurora), SettingsStore.Load(Arquivo));
    }

    // Arquivo da versão atual em que falta um campo: o que falta vem com o valor padrão.
    [Fact]
    public void Campo_ausente_vem_com_o_valor_padrao()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, "{\"Version\":2}");

        Assert.Equal(new AppSettings(), SettingsStore.Load(Arquivo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ isto nao e json")]
    [InlineData("{\"Background\":\"FundoQueNaoExiste\"}")]
    [InlineData("null")]
    public void Arquivo_invalido_devolve_o_padrao(string conteudo)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, conteudo);

        Assert.Equal(new AppSettings(), SettingsStore.Load(Arquivo));
    }

    [Fact]
    public void Gravar_cria_a_pasta_e_ler_devolve_o_mesmo()
    {
        var escolhido = new AppSettings(BackgroundKind.Particles);

        SettingsStore.Save(Arquivo, escolhido);

        Assert.Equal(escolhido, SettingsStore.Load(Arquivo));
        Assert.Contains("Particles", File.ReadAllText(Arquivo)); // gravado por nome, legível por gente
    }

    // Os fundos que vieram depois dos dois primeiros (três na 1.0, três na 1.1): cada um é
    // gravado pelo nome, lido de volta e tratado pela regra do fundo como qualquer fundo animado
    // (roda com foco, some na bateria).
    [Theory]
    [InlineData("RetroNeon")]
    [InlineData("PixelStage")]
    [InlineData("GamePanel")]
    [InlineData("LightStage")]
    [InlineData("Spheres")]
    [InlineData("Aurora")]
    public void Os_fundos_novos_sao_gravados_pelo_nome_e_seguem_a_regra(string nome)
    {
        SettingsStore.Save(Arquivo, new AppSettings(Enum.Parse<BackgroundKind>(nome)));
        Assert.Contains($"\"{nome}\"", File.ReadAllText(Arquivo));

        BackgroundKind fundo = SettingsStore.Load(Arquivo).Background;

        Assert.Equal(nome, fundo.ToString());
        Assert.Equal(BackgroundMode.Running, BackgroundPolicy.Decide(fundo, true, true, false, false));
        Assert.Equal(BackgroundMode.Hidden, BackgroundPolicy.Decide(fundo, true, true, true, false));
    }

    [Fact]
    public void O_caminho_padrao_fica_na_pasta_de_dados_do_usuario()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.Equal(Path.Combine(local, "TuneBox", "settings.json"), SettingsStore.DefaultPath);
    }
}
