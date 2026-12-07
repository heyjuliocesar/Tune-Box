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
        Assert.Equal(BackgroundKind.Hyperspace, new AppSettings().Background);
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

    [Fact]
    public void O_caminho_padrao_fica_na_pasta_de_dados_do_usuario()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.Equal(Path.Combine(local, "TuneBox", "settings.json"), SettingsStore.DefaultPath);
    }
}
