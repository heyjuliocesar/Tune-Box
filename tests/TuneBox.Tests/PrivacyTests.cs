using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.Tests;

// Os interruptores de privacidade são testados numa chave de rascunho do registro.
// Os ajustes de verdade da conta só são LIDOS (no último teste); nenhum teste os altera.
[Collection("registro")] // não roda junto com os outros testes que usam a mesma chave-mãe de rascunho
public sealed class PrivacyTests : IDisposable
{
    private readonly string _nomeChave = @"Software\TuneBox.Tests\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey _usuario;

    public PrivacyTests() => _usuario = Registry.CurrentUser.CreateSubKey(_nomeChave);

    public void Dispose()
    {
        _usuario.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_nomeChave, throwOnMissingSubKey: false);
        using RegistryKey? mae = Registry.CurrentUser.OpenSubKey(@"Software\TuneBox.Tests");
        if (mae is { SubKeyCount: 0, ValueCount: 0 })
            Registry.CurrentUser.DeleteSubKey(@"Software\TuneBox.Tests", throwOnMissingSubKey: false);
    }

    private static PrivacySetting Anuncios => Privacy.Settings.Single(s => s.Id == "anuncios");

    private object? Valor(PrivacySetting ajuste)
    {
        using RegistryKey? k = _usuario.OpenSubKey(ajuste.SubKey);
        return k?.GetValue(ajuste.ValueName);
    }

    private void Gravar(PrivacySetting ajuste, int valor)
    {
        using RegistryKey k = _usuario.CreateSubKey(ajuste.SubKey);
        k.SetValue(ajuste.ValueName, valor, RegistryValueKind.DWord);
    }

    [Fact]
    public void Sao_os_seis_ajustes_do_desenho_com_a_ficha_completa()
    {
        Assert.Equal(["anuncios", "experiencias", "dicas", "recomendacoes", "busca-web", "copilot"],
            Privacy.Settings.Select(s => s.Id));
        Assert.All(Privacy.Settings, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Name), s.Id);
            Assert.False(string.IsNullOrWhiteSpace(s.What), s.Id);
            Assert.False(string.IsNullOrWhiteSpace(s.ValueName), s.Id);
            // Só chaves comuns da conta: nunca uma chave de política, que a conta não pode gravar.
            Assert.StartsWith(@"Software\Microsoft\", s.SubKey);
            Assert.DoesNotContain("Policies", s.SubKey);
        });
    }

    [Fact]
    public void Valor_ausente_quer_dizer_ligado()
    {
        Assert.True(Privacy.IsOn(_usuario, Anuncios));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Le_o_valor_gravado(int valor, bool esperado)
    {
        Gravar(Anuncios, valor);
        Assert.Equal(esperado, Privacy.IsOn(_usuario, Anuncios));
    }

    [Fact]
    public void Desligar_grava_zero_e_ligar_grava_um()
    {
        Privacy.Set(_usuario, Anuncios, on: false);
        Assert.Equal(0, Valor(Anuncios));
        Assert.False(Privacy.IsOn(_usuario, Anuncios));

        Privacy.Set(_usuario, Anuncios, on: true);
        Assert.Equal(1, Valor(Anuncios));
    }

    [Fact]
    public void Mexer_num_ajuste_nao_toca_nos_outros()
    {
        PrivacySetting copilot = Privacy.Settings.Single(s => s.Id == "copilot");
        PrivacySetting recomendacoes = Privacy.Settings.Single(s => s.Id == "recomendacoes"); // mesma chave do Copilot
        Gravar(recomendacoes, 1);

        Privacy.Set(_usuario, copilot, on: false);

        Assert.Equal(1, Valor(recomendacoes));
    }

    [Fact]
    public void Desfazer_devolve_o_valor_que_existia()
    {
        Gravar(Anuncios, 1);
        string antes = Privacy.Snapshot(_usuario, Anuncios);
        Privacy.Set(_usuario, Anuncios, on: false);

        Privacy.Restore(_usuario, antes);

        Assert.Equal(1, Valor(Anuncios));
    }

    // Se o valor não existia, desfazer apaga o que o TuneBox criou: o registro volta a ser o que era.
    [Fact]
    public void Desfazer_apaga_o_valor_que_nao_existia()
    {
        string antes = Privacy.Snapshot(_usuario, Anuncios);
        Privacy.Set(_usuario, Anuncios, on: false);

        Privacy.Restore(_usuario, antes);

        Assert.Null(Valor(Anuncios));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"Id":"ajuste-que-nao-existe","Value":0}""")] // só os ajustes da lista podem ser gravados
    public void Registro_estragado_e_recusado_sem_gravar_nada(string texto)
    {
        Assert.Throws<InvalidDataException>(() => Privacy.Restore(_usuario, texto));
        Assert.Equal(0, _usuario.SubKeyCount);
    }

    [Theory]
    [InlineData(6, 0, "6 ajustes de privacidade, todos desligados")]
    [InlineData(6, 6, "6 ajustes de privacidade, todos ligados")]
    [InlineData(6, 2, "2 de 6 ajustes de privacidade ligados")]
    public void A_linha_de_situacao_conta_os_ligados(int total, int ligados, string esperado)
    {
        Assert.Equal(esperado, Summaries.Privacy(total, ligados));
    }

    // Só leitura, nos ajustes de verdade da conta: ler não pode quebrar em nenhum deles.
    [Fact]
    public void A_leitura_de_verdade_funciona_em_todos_os_ajustes()
    {
        foreach (PrivacySetting ajuste in Privacy.Settings)
            _ = Privacy.IsOn(Registry.CurrentUser, ajuste);
    }
}
