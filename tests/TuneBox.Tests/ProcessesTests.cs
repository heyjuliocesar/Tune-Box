using System.Diagnostics;
using TuneBox.Core;

namespace TuneBox.Tests;

public class ProcessesTests
{
    private const int MinhaSessao = 1;

    // Atalho para montar um processo de mentira. Sessão 1 e "acessível" são o caso comum.
    // "pai" é o número do processo que abriu este (0 = nenhum); "inicio" é o minuto em que abriu.
    private static ProcessLine P(int id, string nome, long bytes, int sessao = MinhaSessao, bool acessivel = true,
        double cpuSegundos = 0, int pai = 0, int? inicio = null) =>
        new(id, nome, bytes, sessao, acessivel, TimeSpan.FromSeconds(cpuSegundos), pai,
            inicio is { } minuto ? new DateTime(2026, 12, 8, 12, minuto, 0) : null);

    // ---------- Um programa é o processo que o usuário abriu mais os que ele abriu (1.5) ----------
    // Defeito 1 do QA da 1.4: juntar pelo nome misturava o msedgewebview2 de programas diferentes.

    [Fact]
    public void Processos_filhos_entram_no_programa_que_os_abriu()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
        [
            P(1, "PCManager", 100), P(2, "msedgewebview2", 50, pai: 1), P(3, "msedgewebview2", 20, pai: 2),
            P(4, "Raycast", 80), P(5, "msedgewebview2", 30, pai: 4),
        ], MinhaSessao);

        Assert.Equal(["PCManager", "Raycast"], grupos.Select(g => g.Name));
        ProcessGroup pcManager = grupos[0];
        Assert.Equal(3, pcManager.Count);
        Assert.Equal(170, pcManager.Bytes);
        Assert.Equal([1, 2, 3], pcManager.Members.Select(m => m.Id));
        Assert.Equal([4, 5], grupos[1].Members.Select(m => m.Id));
    }

    [Fact]
    public void Duas_copias_do_mesmo_programa_contam_como_um()
    {
        ProcessGroup notepad = Processes.Group([P(1, "notepad", 10), P(2, "notepad", 10)], MinhaSessao).Single();

        Assert.Equal(2, notepad.Count);
    }

    // O explorer abre quase tudo. Se ele adotasse os filhos, tudo viraria "explorer", sem Encerrar.
    [Fact]
    public void Filho_de_um_processo_protegido_e_um_programa_proprio()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(1, "explorer", 100), P(2, "notepad", 10, pai: 1)], MinhaSessao);

        Assert.True(grupos.Single(g => g.Name == "notepad").CanEnd);
        Assert.Equal(1, grupos.Single(g => g.Name == "explorer").Count);
    }

    // A busca do Windows (SearchHost) abre um msedgewebview2 que é peça dela: fica com ela, sem Encerrar.
    [Fact]
    public void Filho_de_uma_peca_do_Windows_fica_com_ela()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(1, "SearchHost", 100), P(2, "msedgewebview2", 10, pai: 1)], MinhaSessao);

        ProcessGroup busca = grupos.Single();
        Assert.Equal("SearchHost", busca.Name);
        Assert.False(busca.CanEnd);
    }

    // O sihost e o explorer abrem os programas do usuário: não podem "adotar" o que abrem,
    // senão o programa some dentro de uma peça do Windows e perde o Encerrar (visto em 08/12/2026).
    [Theory]
    [InlineData("sihost")]
    [InlineData("explorer")]
    [InlineData("RuntimeBroker")]
    public void Programa_aberto_por_um_lancador_do_Windows_e_um_programa_proprio(string lancador)
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(1, lancador, 100), P(2, "claude", 10, pai: 1)], MinhaSessao);

        Assert.True(grupos.Single(g => g.Name == "claude").CanEnd);
    }

    // O conhost (a janela preta) é do Windows: fica fora do programa que o abriu, sem Encerrar.
    [Fact]
    public void Processo_protegido_nao_entra_no_programa_do_pai()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(1, "cmd", 10), P(2, "conhost", 5, pai: 1)], MinhaSessao);

        Assert.Equal([1], grupos.Single(g => g.Name == "cmd").Members.Select(m => m.Id));
        Assert.False(grupos.Single(g => g.Name == "conhost").CanEnd);
    }

    [Fact]
    public void Pai_de_outra_sessao_nao_adota()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(1, "servico", 10, sessao: 0), P(2, "notepad", 10, pai: 1)], MinhaSessao);

        Assert.True(grupos.Single(g => g.Name == "notepad").CanEnd);
    }

    // O Windows reaproveita o número de um processo que fechou. Um "pai" que abriu DEPOIS do
    // filho não é o pai de verdade: só herdou o número.
    [Fact]
    public void Pai_que_abriu_depois_do_filho_nao_e_o_pai()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(1, "outro", 10, inicio: 30), P(2, "notepad", 10, pai: 1, inicio: 10)], MinhaSessao);

        Assert.Equal(["notepad", "outro"], grupos.Select(g => g.Name).Order());
    }

    [Fact]
    public void A_leitura_de_verdade_sabe_quem_abriu_a_cobaia()
    {
        using Process cobaia = AbrirCobaia();
        try
        {
            ProcessLine linha = Processes.Read().Single(p => p.Id == cobaia.Id);

            Assert.Equal(Environment.ProcessId, linha.ParentId);
            Assert.NotNull(linha.Started);
        }
        finally
        {
            cobaia.Kill();
        }
    }

    [Fact]
    public void Agrupa_pelo_nome_e_soma_memoria_e_processador()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(10, "chrome", 100, cpuSegundos: 2), P(11, "chrome", 50, cpuSegundos: 3), P(12, "notepad", 30)], MinhaSessao);

        ProcessGroup chrome = grupos.Single(g => g.Name == "chrome");
        Assert.Equal(2, chrome.Count);
        Assert.Equal(150, chrome.Bytes);
        Assert.Equal(TimeSpan.FromSeconds(5), chrome.Cpu);
        Assert.Equal([10, 11], chrome.Members.Select(m => m.Id));
    }

    [Fact]
    public void Ordena_do_que_usa_mais_memoria_para_o_que_usa_menos()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(1, "pequeno", 10), P(2, "grande", 900), P(3, "medio", 100)], MinhaSessao);

        Assert.Equal(["grande", "medio", "pequeno"], grupos.Select(g => g.Name));
    }

    [Fact]
    public void Programa_comum_da_minha_sessao_pode_ser_encerrado()
    {
        Assert.True(Processes.Group([P(1, "notepad", 10)], MinhaSessao).Single().CanEnd);
    }

    [Fact]
    public void Processo_de_outra_sessao_nao_pode_ser_encerrado()
    {
        // Sessão 0 é a dos serviços do Windows.
        Assert.False(Processes.Group([P(1, "servico", 10, sessao: 0)], MinhaSessao).Single().CanEnd);
    }

    [Fact]
    public void Processo_que_nao_abre_sem_administrador_nao_pode_ser_encerrado()
    {
        Assert.False(Processes.Group([P(1, "elevado", 10, acessivel: false)], MinhaSessao).Single().CanEnd);
    }

    // Basta um processo do grupo não poder para o grupo inteiro não ter o botão.
    [Fact]
    public void Grupo_com_um_processo_inacessivel_nao_pode_ser_encerrado()
    {
        Assert.False(Processes.Group([P(1, "app", 10), P(2, "app", 10, acessivel: false)], MinhaSessao).Single().CanEnd);
    }

    [Theory]
    [InlineData("TuneBox.App")] // o próprio TuneBox
    [InlineData("explorer")]    // a barra de tarefas e a área de trabalho
    [InlineData("EXPLORER")]    // maiúsculas não enganam
    [InlineData("dwm")]
    [InlineData("csrss")]
    [InlineData("svchost")]
    [InlineData("ApplicationFrameHost")] // fechá-lo derruba os apps da Microsoft Store abertos (defeito 4 do QA da 1.4)
    public void Processo_protegido_nao_pode_ser_encerrado(string nome)
    {
        Assert.False(Processes.Group([P(1, nome, 10)], MinhaSessao).Single().CanEnd);
    }

    [Theory]
    [InlineData(0.0, 1.0, 1.0, 4, 25.0)]  // 1 s de processador em 1 s, com 4 núcleos = 25%
    [InlineData(0.0, 4.0, 1.0, 4, 100.0)] // os 4 núcleos cheios
    [InlineData(0.0, 9.0, 1.0, 4, 100.0)] // nunca passa de 100
    [InlineData(5.0, 3.0, 1.0, 4, 0.0)]   // um processo do grupo fechou: a soma caiu, vale 0
    [InlineData(0.0, 1.0, 0.0, 4, 0.0)]   // sem tempo decorrido não há o que dividir
    public void Uso_do_processador_entre_duas_leituras(double antes, double agora, double decorrido, int nucleos, double esperado)
    {
        Assert.Equal(esperado, Processes.CpuPercent(TimeSpan.FromSeconds(antes), TimeSpan.FromSeconds(agora),
            TimeSpan.FromSeconds(decorrido), nucleos), 3);
    }

    [Fact]
    public void A_leitura_de_verdade_acha_o_proprio_teste()
    {
        using Process eu = Process.GetCurrentProcess();
        ProcessLine linha = Processes.Read().Single(p => p.Id == eu.Id);

        Assert.Equal(eu.ProcessName, linha.Name);
        Assert.Equal(eu.SessionId, linha.SessionId);
        Assert.True(linha.Accessible);
        Assert.True(linha.Bytes > 0);
    }

    // Um programa inofensivo do Windows que fica 60 s parado: é ele que os testes encerram.
    private static Process AbrirCobaia() => Process.Start(new ProcessStartInfo(
        Path.Combine(Environment.SystemDirectory, "ping.exe"), ["-n", "60", "127.0.0.1"])
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
    })!;

    [Fact]
    public void Encerra_o_processo_pedido()
    {
        using Process cobaia = AbrirCobaia();

        EndResult resultado = Processes.End([P(cobaia.Id, cobaia.ProcessName, 0)]);

        Assert.Equal(new EndResult(Ended: 1, Failed: 0), resultado);
        Assert.True(cobaia.WaitForExit(5000));
    }

    // O número de um processo é reaproveitado pelo Windows depois que ele fecha. Se o nome não
    // é mais o que a tela mostrou, o processo é outro: não se toca nele.
    [Fact]
    public void Nao_encerra_quando_o_nome_nao_confere()
    {
        using Process cobaia = AbrirCobaia();
        try
        {
            EndResult resultado = Processes.End([P(cobaia.Id, "outro-nome", 0)]);

            Assert.Equal(new EndResult(Ended: 0, Failed: 0), resultado);
            Assert.False(cobaia.HasExited);
        }
        finally
        {
            cobaia.Kill();
        }
    }

    [Fact]
    public void Processo_que_ja_fechou_nao_conta_como_falha()
    {
        Process cobaia = AbrirCobaia();
        int id = cobaia.Id;
        string nome = cobaia.ProcessName;
        cobaia.Kill();
        cobaia.WaitForExit();
        cobaia.Dispose();

        Assert.Equal(new EndResult(Ended: 0, Failed: 0), Processes.End([P(id, nome, 0)]));
    }
}
