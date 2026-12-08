using System.Security.Principal;
using TuneBox.Core;

namespace TuneBox.Tests;

public class ScheduledTasksTests
{
    // Uma conta de usuário de mentira e os grupos a que ela pertence. "Usuários" (BU) entra;
    // "Administradores" (BA) não, porque o TuneBox roda sem administrador.
    private static readonly SecurityIdentifier Eu = new("S-1-5-21-1111111111-2222222222-3333333333-1001");
    private static readonly SecurityIdentifier[] MinhasIdentidades =
        [Eu, new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), new SecurityIdentifier(WellKnownSidType.WorldSid, null)];

    // ---------- Quais tarefas aparecem ----------

    [Theory]
    [InlineData(@"\Driver Booster Update", @"C:\Program Files (x86)\IObit\AutoUpdate.exe", true)]
    [InlineData(@"\Raycast\Raycast Open at Login", @"C:\ProgramData\Raycast\Launcher.exe", true)]
    [InlineData(@"\Microsoft\Windows\Defrag\ScheduledDefrag", @"C:\Windows\System32\defrag.exe", false)] // do Windows
    [InlineData(@"\microsoft\Office\Atualizar", @"C:\Office\update.exe", false)]                          // maiúsculas não enganam
    [InlineData(@"\SoftLanding\S-1-5-21\Tarefa", "", false)] // não roda um programa: é uma peça interna do Windows
    [InlineData(@"\MicrosoftEdgeUpdate", @"C:\Edge\update.exe", true)] // só a PASTA \Microsoft\ é escondida
    public void Aparece_a_tarefa_de_fora_da_pasta_Microsoft_que_roda_um_programa(string caminho, string comando, bool esperado)
    {
        Assert.Equal(esperado, ScheduledTasks.IsVisible(caminho, comando));
    }

    // ---------- Quem pode alterar ----------
    // As permissões abaixo são as que o Agendador do PC do Júlio devolveu em 08/12/2026, com o
    // número da conta trocado. FA = controle total; FR = só leitura; BA = Administradores;
    // SY = o sistema; BU = Usuários; WD = todos.

    [Fact]
    public void Tarefa_em_que_a_minha_conta_tem_controle_total_pode_ser_alterada()
    {
        string permissoes = $"D:(A;ID;0x1f019f;;;BA)(A;ID;0x1f019f;;;SY)(A;ID;FA;;;{Eu})(A;;FR;;;{Eu})";
        Assert.True(ScheduledTasks.CanWrite(permissoes, MinhasIdentidades));
    }

    [Fact]
    public void Tarefa_que_so_administrador_altera_nao_pode()
    {
        string permissoes = $"D:(A;ID;0x1f019f;;;BA)(A;ID;0x1f019f;;;SY)(A;ID;FA;;;BA)(A;;FR;;;{Eu})";
        Assert.False(ScheduledTasks.CanWrite(permissoes, MinhasIdentidades));
    }

    [Fact]
    public void Tarefa_que_os_usuarios_so_podem_ler_nao_pode()
    {
        Assert.False(ScheduledTasks.CanWrite("D:(A;ID;0x1f019f;;;BA)(A;ID;0x1f019f;;;SY)(A;ID;FA;;;BA)(A;;FR;;;BU)", MinhasIdentidades));
        // 0x1200a9 = ler e executar.
        Assert.False(ScheduledTasks.CanWrite("D:AI(A;;FR;;;BU)(A;;0x1200a9;;;AU)(A;ID;FA;;;BA)", MinhasIdentidades));
    }

    [Fact]
    public void Permissao_dada_a_um_grupo_meu_vale()
    {
        Assert.True(ScheduledTasks.CanWrite("D:(A;;FA;;;BU)", MinhasIdentidades));
    }

    // Uma regra de "negar" que vem antes de uma de "permitir" ganha.
    [Fact]
    public void Negar_antes_de_permitir_bloqueia()
    {
        Assert.False(ScheduledTasks.CanWrite($"D:(D;;FA;;;{Eu})(A;;FA;;;{Eu})", MinhasIdentidades));
    }

    [Theory]
    [InlineData("")]
    [InlineData("isto não é uma lista de permissões")]
    [InlineData("O:BAG:BA")] // sem a lista de permissões
    public void Permissoes_que_nao_da_para_ler_contam_como_nao_pode(string permissoes)
    {
        Assert.False(ScheduledTasks.CanWrite(permissoes, MinhasIdentidades));
    }

    [Fact]
    public void As_identidades_de_verdade_incluem_a_minha_conta_e_nao_os_administradores()
    {
        IReadOnlyList<SecurityIdentifier> identidades = ScheduledTasks.MyIdentities();

        Assert.Contains(WindowsIdentity.GetCurrent().User!, identidades);
        // Os testes rodam sem administrador: o grupo não pode entrar na conta de "quem pode alterar".
        if (!Environment.IsPrivilegedProcess)
            Assert.DoesNotContain(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), identidades);
    }

    // ---------- O registro para desfazer ----------

    [Fact]
    public void O_registro_para_desfazer_guarda_o_caminho_e_o_estado_de_antes()
    {
        var tarefa = new TaskInfo(@"\Raycast\Raycast Open at Login", "Raycast Open at Login", @"C:\x.exe", Enabled: true, CanChange: true);

        TaskUndo lido = ScheduledTasks.ParseUndo(ScheduledTasks.Snapshot(tarefa));

        Assert.Equal(new TaskUndo(@"\Raycast\Raycast Open at Login", Enabled: true), lido);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("""{"Path":"","Enabled":true}""")]                         // sem caminho
    [InlineData("""{"Path":"sem-barra","Enabled":true}""")]                // caminho de tarefa começa com "\"
    [InlineData("""{"Path":"\\Microsoft\\Windows\\X","Enabled":true}""")]  // o TuneBox não mexe nas do Windows
    public void Registro_estragado_e_recusado(string texto)
    {
        Assert.Throws<InvalidDataException>(() => ScheduledTasks.ParseUndo(texto));
    }

    [Theory]
    [InlineData(false, "Atenção")] // desligar pode parar as atualizações de um programa
    [InlineData(true, "Seguro")]
    public void O_aviso_de_risco_depende_de_ligar_ou_desligar(bool ligando, string comeco)
    {
        Assert.StartsWith(comeco, ScheduledTasks.RiskNote(ligando));
    }

    // ---------- A leitura de verdade (só lê) ----------

    [Fact]
    public void A_leitura_de_verdade_so_devolve_tarefas_que_aparecem()
    {
        foreach (TaskInfo tarefa in ScheduledTasks.Read())
        {
            Assert.True(ScheduledTasks.IsVisible(tarefa.Path, tarefa.Command), tarefa.Path);
            Assert.False(string.IsNullOrWhiteSpace(tarefa.Name), tarefa.Path);
        }
    }
}
