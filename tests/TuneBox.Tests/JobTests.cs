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

    // ---------- Progresso visível (1.5) ----------
    // O que roda, há quanto tempo, em que etapa, a porcentagem (só a real) e como terminou.

    [Fact]
    public void A_porcentagem_so_existe_quando_alguem_informa()
    {
        var job = new Job();
        job.TryBegin("sfc", "Começando...", Agora);
        Assert.Null(job.Percent);

        job.Report("Verificação 42% concluída", 42);
        Assert.Equal(42, job.Percent);

        job.Report("Etapa sem número"); // etapa nova sem porcentagem: o número antigo não fica
        Assert.Null(job.Percent);
    }

    [Fact]
    public void O_resultado_diz_se_terminou_bem_ou_com_erro()
    {
        var job = new Job();
        Assert.Null(job.Ok); // nada rodou ainda

        job.TryBegin("sfc", "Começando...", Agora);
        Assert.Null(job.Ok); // rodando: ainda não há resultado
        job.Report("quase", 99);
        job.End("Deu erro.", ok: false, Agora.AddSeconds(65));
        Assert.False(job.Ok);
        Assert.Null(job.Percent); // terminou: a barra some

        job.TryBegin("sfc", "De novo", Agora.AddMinutes(5));
        Assert.Null(job.Ok); // uma tarefa nova não herda o resultado da anterior
        job.End("Concluído.", ok: true, Agora.AddMinutes(6));
        Assert.True(job.Ok);
    }

    [Fact]
    public void O_titulo_diz_ha_quanto_tempo_roda_e_como_terminou()
    {
        var job = new Job();
        Assert.Equal("", job.Headline(Agora));

        job.TryBegin("sfc", "Começando...", Agora);
        Assert.Equal("Rodando há 1 min 5 s", job.Headline(Agora.AddSeconds(65)));

        job.End("Concluído.", ok: true, Agora.AddSeconds(125));
        Assert.Equal("Terminou bem, em 2 min 5 s", job.Headline(Agora.AddHours(3))); // o relógio para no fim

        job.TryBegin("sfc", "De novo", Agora);
        job.End("Deu erro.", ok: false, Agora.AddSeconds(9));
        Assert.Equal("Terminou com erro, depois de 9 s", job.Headline(Agora.AddHours(3)));
    }

    [Theory]
    [InlineData(0, "0 s")]
    [InlineData(9, "9 s")]
    [InlineData(65, "1 min 5 s")]
    [InlineData(3600, "1 h 0 min")]
    [InlineData(3725, "1 h 2 min")]
    public void Tempo_decorrido_por_extenso(int segundos, string esperado)
    {
        Assert.Equal(esperado, Format.Elapsed(TimeSpan.FromSeconds(segundos)));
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
