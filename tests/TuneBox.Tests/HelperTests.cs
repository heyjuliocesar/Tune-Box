using System.Diagnostics;
using TuneBox.Core;

namespace TuneBox.Tests;

// Provam a regra de segurança central: o ajudante só executa identificadores do catálogo.
public class HelperTests
{
    // [Theory] roda o mesmo teste uma vez para cada [InlineData].
    [Theory]
    [InlineData("acao-que-nao-existe")]
    [InlineData("cmd.exe /c whoami")]                 // comando
    [InlineData(@"C:\Windows\System32\cmd.exe")]      // caminho
    [InlineData(@"HKLM\SOFTWARE\Microsoft")]          // chave de registro
    [InlineData("teste.esta-elevado; calc.exe")]      // id válido com algo grudado
    [InlineData("TESTE.ESTA-ELEVADO")]                // maiúsculas: a comparação é exata
    [InlineData(" teste.esta-elevado")]
    [InlineData("")]
    public void Recusa_identificador_fora_do_catalogo(string id)
    {
        Assert.Equal(HelperExit.Refused, Helper.Program.Main([id]));
    }

    [Fact]
    public void Recusa_quando_nao_recebe_exatamente_um_argumento()
    {
        Assert.Equal(HelperExit.Refused, Helper.Program.Main([]));
        Assert.Equal(HelperExit.Refused, Helper.Program.Main([ActionCatalog.TestIsElevated, "extra"]));
    }

    // Ações do catálogo que não exigem administrador rodam no App, como usuário comum.
    // O ajudante não as executa, para nada rodar com mais poder do que precisa.
    [Theory]
    [InlineData("limpeza.temp-usuario")]
    [InlineData("limpeza.lixeira")]
    [InlineData("inicializacao.alternar")]
    [InlineData("apps.atualizar")]
    [InlineData("perfil.aplicar")]
    [InlineData("processos.encerrar")]
    [InlineData("apps.desinstalar")]
    [InlineData("tarefas.alternar")]
    [InlineData("privacidade.alternar")]
    [InlineData("apps.remover-pre-instalado")]
    public void Recusa_acao_do_catalogo_que_nao_exige_administrador(string id)
    {
        Assert.True(ActionCatalog.TryGet(id, out _)); // existe no catálogo...
        Assert.Equal(HelperExit.Refused, Helper.Program.Main([id])); // ...mas não é do ajudante
    }

    [Fact]
    public void Executa_a_acao_de_teste_e_devolve_se_esta_elevado()
    {
        int esperado = Environment.IsPrivilegedProcess ? HelperExit.Yes : HelperExit.No;
        Assert.Equal(esperado, Helper.Program.Main([ActionCatalog.TestIsElevated]));
    }

    // O mesmo, mas rodando o TuneBox.Helper.exe de verdade, como o App faz.
    [Fact]
    public void O_executavel_do_ajudante_recusa_identificador_fora_do_catalogo()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "TuneBox.Helper.exe");
        using Process helper = Process.Start(exe, ["cmd.exe /c whoami"]);
        helper.WaitForExit();
        Assert.Equal(HelperExit.Refused, helper.ExitCode);
    }
}
