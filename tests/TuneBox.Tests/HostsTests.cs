using TuneBox.Core;

namespace TuneBox.Tests;

// 2.0, arquivo hosts. Os testes gravam numa pasta temporária; o hosts de verdade só é lido.
public sealed class HostsTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "TuneBox.Tests", Guid.NewGuid().ToString("N"));

    public HostsTests() => Directory.CreateDirectory(_pasta);

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    [Fact]
    public void Aceita_comentarios_linhas_vazias_e_IP_com_nomes()
    {
        Assert.Empty(Hosts.Validate("# comentário\n\n127.0.0.1 localhost\n0.0.0.0 anuncio.exemplo.com outro.com # bloqueio\n::1 localhost\r\n"));
    }

    [Fact]
    public void Aponta_as_linhas_erradas_pelo_numero()
    {
        Assert.Equal([2, 3, 4], Hosts.Validate("127.0.0.1 ok\nlocalhost 127.0.0.1\n999.1.1.1 x\n10.0.0.1\n"));
    }

    [Fact]
    public void Recusa_caracteres_estranhos_nos_nomes()
    {
        Assert.Equal([1], Hosts.Validate("0.0.0.0 site.com;del"));
    }

    [Fact]
    public void Gravar_um_texto_valido_troca_o_arquivo()
    {
        string arquivo = Path.Combine(_pasta, "hosts");
        File.WriteAllText(arquivo, "# antigo\n");

        Hosts.Save(arquivo, "# novo\n0.0.0.0 x.com\n");

        Assert.Equal("# novo\n0.0.0.0 x.com\n", File.ReadAllText(arquivo));
    }

    [Fact]
    public void Gravar_um_texto_invalido_nao_mexe_no_arquivo()
    {
        string arquivo = Path.Combine(_pasta, "hosts");
        File.WriteAllText(arquivo, "# antigo\n");

        Assert.Throws<InvalidDataException>(() => Hosts.Save(arquivo, "isto não é uma linha de hosts\n"));
        Assert.Throws<InvalidDataException>(() => Hosts.Save(arquivo, new string('#', Hosts.MaxChars + 1)));

        Assert.Equal("# antigo\n", File.ReadAllText(arquivo));
    }

    [Fact]
    public void O_caminho_e_o_do_Windows()
    {
        Assert.Equal(Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts"), Hosts.FilePath);
    }

    [Fact]
    public void A_acao_de_gravar_sem_texto_pendente_nao_faz_nada()
    {
        Hosts.Pending = null;
        Assert.Throws<InvalidDataException>(() => Hosts.RunSaveElevated());
    }
}
