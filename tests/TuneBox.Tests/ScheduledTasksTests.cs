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

    // ---------- 2.1: tarefas de outros programas, como administrador ----------

    private static readonly TaskInfo Minha = new(@"\Raycast\Abrir", "Abrir", @"C:\r.exe", Enabled: true, CanChange: true);
    private static readonly TaskInfo DoBrave = new(@"\BraveUpdate", "BraveUpdate", @"C:\b.exe", Enabled: true, CanChange: false);

    [Fact]
    public void A_tarefa_que_a_conta_muda_grava_no_historico_da_conta_e_a_de_administrador_no_protegido()
    {
        Assert.Equal(ActionCatalog.TaskToggle, ScheduledTasks.ToggleActionId(Minha));
        Assert.Equal(ScheduledTasks.AdminActionId, ScheduledTasks.ToggleActionId(DoBrave));

        Assert.False(History.UndoNeedsAdmin(HistoryEntry.New(ActionCatalog.TaskToggle, "t", "d", ScheduledTasks.Snapshot(Minha))));
        Assert.True(History.UndoNeedsAdmin(HistoryEntry.New(ScheduledTasks.AdminActionId, "t", "d", ScheduledTasks.Snapshot(DoBrave))));
    }

    // O ataque: um programa comum escreve no Histórico da conta um "Desfazer" de uma tarefa que só
    // administrador muda (para desligar, por exemplo, a atualização do navegador).
    [Fact]
    public void Desfazer_plantado_no_historico_da_conta_nao_alcanca_tarefa_de_administrador()
    {
        string dados = ScheduledTasks.Snapshot(DoBrave);

        // Com o nome da ação comum, a tarefa é recusada por não ser da conta.
        Assert.False(ScheduledTasks.MayUndo(ScheduledTasks.ParseUndo(dados), [Minha, DoBrave]));
        // Com o nome da ação de administrador, o registro nem ganha o botão Desfazer.
        HistoryEntry plantado = HistoryEntry.New(ScheduledTasks.AdminActionId, "t", "d", dados);
        Assert.False(History.TrustedForUndo(plantado, machineIds: new HashSet<Guid>()));
        Assert.True(History.TrustedForUndo(plantado, machineIds: new HashSet<Guid> { plantado.Id }));
    }

    // A ação de administrador confere tudo de novo: só uma tarefa que aparece na lista lida agora,
    // com o endereço exato. As do Windows nunca aparecem nela.
    [Theory]
    [InlineData(@"\BraveUpdate", true)]
    [InlineData(@"\braveupdate", true)]
    [InlineData(@"\NaoExiste", false)]
    [InlineData(@"\Microsoft\Windows\WindowsUpdate\Scheduled Start", false)]
    [InlineData(@"\.\Microsoft\Windows\WindowsUpdate\Scheduled Start", false)]
    [InlineData(@"\x\..\Microsoft\Windows\WindowsUpdate\Scheduled Start", false)]
    public void A_acao_de_administrador_so_aceita_tarefa_da_lista(string caminho, bool aceita)
    {
        var mudancas = new List<(string, bool)>();
        ScheduledTasks.Pending = new TaskUndo(caminho, Enabled: false);

        AdminResult r = ActionCatalog.Try(() => ScheduledTasks.RunElevated(() => [Minha, DoBrave], (c, l) => mudancas.Add((c, l))));

        Assert.Equal(aceita ? AdminCode.Done : AdminCode.Failed, r.Code);
        Assert.Equal(aceita ? 1 : 0, mudancas.Count);
        Assert.Null(ScheduledTasks.Pending); // usado uma vez e esvaziado
    }

    [Fact]
    public void Sem_pedido_a_acao_de_administrador_nao_faz_nada()
    {
        ScheduledTasks.Pending = null;
        AdminResult r = ActionCatalog.Try(() => ScheduledTasks.RunElevated(() => [DoBrave], (_, _) => Assert.Fail("mexeu")));
        Assert.Equal(AdminCode.Failed, r.Code);
    }

    [Fact]
    public void A_acao_de_administrador_esta_no_catalogo_e_tem_desfazer()
    {
        Assert.True(ActionCatalog.TryGet(ScheduledTasks.AdminActionId, out CatalogAction? acao));
        Assert.True(acao!.RequiresAdmin && acao.Reversible);
        Assert.Equal(AdminCode.NeedsAdmin, ActionCatalog.RunAdmin(ScheduledTasks.AdminActionId, elevated: false).Code);
    }

    [Theory]
    [InlineData("NVIDIA App SelfUpdate_{B2FE1952-0186-46C3-BAEC-A80AA35AC5B8}", "NVIDIA App SelfUpdate")]
    [InlineData("BraveSoftwareUpdateTaskMachineCore{1F3A0B52-0186-46C3-BAEC-A80AA35AC5B8}", "BraveSoftwareUpdateTaskMachineCore")]
    [InlineData("OneDrive Standalone Update Task-S-1-5-21-2797242948-168175785-2329746602-1000", "OneDrive Standalone Update Task")]
    [InlineData("{1F3A0B52-0186-46C3-BAEC-A80AA35AC5B8}", "{1F3A0B52-0186-46C3-BAEC-A80AA35AC5B8}")] // só o código: fica
    [InlineData("Raycast Open at Login", "Raycast Open at Login")]
    public void O_nome_na_tela_perde_o_codigo_do_fim(string nome, string esperado) =>
        Assert.Equal(esperado, ScheduledTasks.ShortName(nome));

    // A confirmação diz, com o nome do programa, o que para de funcionar.
    [Theory]
    [InlineData("BraveSoftwareUpdateTaskMachineCore{1}", @"C:\Program Files (x86)\BraveSoftware\Update\BraveUpdate.exe", "O Brave deixa de se atualizar sozinho")]
    [InlineData("GoogleUpdaterTaskSystem143", @"C:\Program Files (x86)\Google\GoogleUpdater\updater.exe", "Os programas do Google (como o Chrome) deixam de se atualizar sozinhos")]
    [InlineData("MicrosoftEdgeUpdateTaskMachineUA", @"C:\Program Files (x86)\Microsoft\EdgeUpdate\MicrosoftEdgeUpdate.exe", "O Edge deixa de se atualizar sozinho")]
    [InlineData("NvTmRep_CrashReport1_{B2FE}", @"C:\Program Files\NVIDIA Corporation\NvBackend\NvTmRep.exe", "Os programas da NVIDIA deixam de enviar relatórios ao fabricante")]
    [InlineData("NVIDIA App SelfUpdate_{B2FE}", @"C:\Program Files\NVIDIA Corporation\x.exe", "Os programas da NVIDIA deixam de se atualizar sozinhos")]
    [InlineData("Raycast Open at Login", @"C:\r.exe", "Raycast Open at Login deixa de rodar sozinho")]
    public void Diz_o_que_para_de_funcionar(string nome, string programa, string comeco)
    {
        Assert.StartsWith(comeco, ScheduledTasks.WhatStops(new TaskInfo("\\" + nome, nome, programa, true, false)));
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
