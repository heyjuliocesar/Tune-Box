using TuneBox.Core;

namespace TuneBox.Tests;

public class ElevationTests
{
    [Fact]
    public void Aberto_sem_administrador_o_app_se_reabre_pedindo()
    {
        Assert.Equal(Launch.Relaunch, Elevation.Decide([], elevated: false));
    }

    [Fact]
    public void Ja_como_administrador_segue_em_frente()
    {
        Assert.Equal(Launch.Continue, Elevation.Decide([], elevated: true));
    }

    // --sem-admin é o modo de teste e de fotos: abre sem pedir nada.
    [Fact]
    public void Com_sem_admin_nao_pede_administrador()
    {
        Assert.Equal(Launch.Continue, Elevation.Decide(["--sem-admin"], elevated: false));
        Assert.Equal(Launch.Continue, Elevation.Decide(["outra-coisa", "--sem-admin"], elevated: false));
    }

    [Fact]
    public void Um_argumento_parecido_nao_vale()
    {
        Assert.Equal(Launch.Relaunch, Elevation.Decide(["--sem-admin-x"], elevated: false));
    }

    // Conta comum que digita a senha de outro administrador: o app passa a mexer nos ajustes
    // dessa outra conta. A comparação serve para avisar.
    [Theory]
    [InlineData("julio", "julio", true)]
    [InlineData("Julio", "julio", true)]   // o Windows não diferencia maiúsculas em nomes de conta
    [InlineData("admin", "julio", false)]
    [InlineData("julio", "", true)]        // não deu para saber quem está na sessão: não alarma
    public void Compara_a_conta_do_processo_com_a_da_sessao(string processo, string sessao, bool mesma)
    {
        Assert.Equal(mesma, Elevation.SameAccount(processo, sessao));
    }
}
