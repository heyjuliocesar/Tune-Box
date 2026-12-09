using TuneBox.Core;

namespace TuneBox.Tests;

// Defeito 1 do QA da 1.0: sair de Reparo ou Atualizações no meio de uma tarefa e voltar deixava
// começar a mesma tarefa de novo. O Job é a "ficha" da tarefa, guardada fora da tela.
public class JobTests
{
    private static readonly DateTime Agora = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Comecar_duas_vezes_recusa_a_segunda()
    {
        var job = new Job();

        Assert.True(job.TryBegin("sfc", "Esperando...", Agora));
        Assert.False(job.TryBegin("dism", "Outra", Agora.AddMinutes(1)));

        // A recusa não mexe em nada: continua valendo a primeira.
        Assert.True(job.Running);
        Assert.Equal("sfc", job.Key);
        Assert.Equal("Esperando...", job.State);
        Assert.Equal(Agora, job.StartedUtc);
    }

    // Defeito 5 do QA da 1.4: reparo e Windows Update (e desinstalar e atualizar aplicativos)
    // tinham fichas separadas e podiam rodar juntos. Fichas "rivais" não rodam ao mesmo tempo.
    [Fact]
    public void Ficha_rival_rodando_impede_de_comecar()
    {
        var reparo = new Job();
        var windowsUpdate = new Job { Rival = reparo };
        reparo.Rival = windowsUpdate;

        Assert.True(reparo.TryBegin("sfc", "Rodando o sfc...", Agora));
        Assert.True(windowsUpdate.Blocked);
        Assert.False(windowsUpdate.TryBegin("windows-update", "Começando...", Agora));
        Assert.False(windowsUpdate.Running);

        reparo.End("Concluído.");
        Assert.False(windowsUpdate.Blocked);
        Assert.True(windowsUpdate.TryBegin("windows-update", "Começando...", Agora));
        Assert.False(reparo.TryBegin("dism", "Outra", Agora)); // vale nos dois sentidos
    }

    [Fact]
    public void Terminar_libera_e_guarda_o_texto_final()
    {
        var job = new Job();
        job.TryBegin("sfc", "Esperando...", Agora);
        job.Report("Rodando há 1 min.");

        job.End("Concluído.");

        // Quem voltar à tela depois do fim ainda vê o resultado e sabe de qual tarefa ele é.
        Assert.False(job.Running);
        Assert.Equal("Concluído.", job.State);
        Assert.Equal("sfc", job.Key);
        Assert.True(job.TryBegin("dism", "Esperando...", Agora));
    }

    [Fact]
    public void Pedir_para_parar_vale_ate_o_fim_e_some_no_proximo_comeco()
    {
        var job = new Job();
        job.TryBegin("apps", "Atualizando...", Agora);

        job.RequestStop();
        Assert.True(job.StopRequested);

        job.End("Parado a pedido.");
        job.TryBegin("apps", "Atualizando...", Agora);
        Assert.False(job.StopRequested);
    }

    [Fact]
    public void Pedir_para_parar_sem_tarefa_rodando_nao_faz_nada()
    {
        var job = new Job();

        job.RequestStop();

        Assert.False(job.StopRequested);
    }

    [Fact]
    public void Cada_mudanca_avisa_quem_esta_olhando()
    {
        var job = new Job();
        int avisos = 0;
        job.Changed += () => avisos++;

        job.TryBegin("sfc", "Esperando...", Agora);
        job.Report("Rodando...");
        job.RequestStop();
        job.End("Concluído.");

        Assert.Equal(4, avisos);
    }
}
