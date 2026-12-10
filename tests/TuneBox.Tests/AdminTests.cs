using TuneBox.Core;

namespace TuneBox.Tests;

// Até a 1.4 estes testes eram do ajudante (HelperTests). Desde a 1.5 o App roda como
// administrador e o ajudante saiu, mas a regra de segurança central continua: só se executa um
// identificador do catálogo, nunca um comando, um caminho ou uma chave.
public class AdminTests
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
        Assert.Equal(AdminCode.Refused, ActionCatalog.RunAdmin(id, elevated: true).Code);
    }

    // Ações do catálogo que não exigem administrador têm o seu próprio caminho nas telas (com
    // parâmetros conferidos lá). Por RunAdmin elas não passam.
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
        Assert.Equal(AdminCode.Refused, ActionCatalog.RunAdmin(id, elevated: true).Code); // ...mas não é daqui
    }

    [Fact]
    public void Executa_a_acao_de_teste_e_devolve_se_esta_elevado()
    {
        int esperado = Environment.IsPrivilegedProcess ? AdminCode.Yes : AdminCode.No;
        Assert.Equal(esperado, ActionCatalog.RunAdmin(ActionCatalog.TestIsElevated, elevated: true).Code);
    }

    // Aberto com --sem-admin (ou com o pedido do Windows recusado), o app não tenta rodar o que
    // exige administrador: responde na hora, com o motivo. "elevated: false" garante que este
    // teste nunca roda a ferramenta de verdade, mesmo num terminal de administrador.
    [Theory]
    [InlineData("reparo.dism")]
    [InlineData("reparo.sfc")]
    [InlineData("reparo.chkdsk")]
    [InlineData("windows.atualizar")]
    [InlineData("limpeza.temp-windows")]
    [InlineData("sistema.ponto-de-restauracao")]
    public void Sem_administrador_nao_roda_e_diz_o_motivo(string id)
    {
        AdminResult r = ActionCatalog.RunAdmin(id, elevated: false);

        Assert.Equal(AdminCode.NeedsAdmin, r.Code);
        Assert.Contains("administrador", r.Error);
    }

    // O defeito do Reparo na 1.4: a ação quebrava e a tela só dizia "não conseguiu". Agora o
    // motivo do erro volta junto.
    [Fact]
    public void Quando_a_acao_quebra_o_motivo_volta_junto()
    {
        AdminResult r = ActionCatalog.Try(() => throw new FileNotFoundException("Faltou a biblioteca X."));

        Assert.Equal(AdminCode.Failed, r.Code);
        // Desde o QA da 2.0 na VM: o motivo volta explicado em português, não o texto do Windows.
        Assert.Equal("Um arquivo ou pasta que a ação usa não existe mais.", r.Error);
    }

    [Fact]
    public void Quando_a_acao_termina_o_codigo_dela_volta_sem_erro()
    {
        AdminResult r = ActionCatalog.Try(() => AdminCode.Done);

        Assert.Equal(AdminCode.Done, r.Code);
        Assert.Null(r.Error);
    }
}
