using System.Diagnostics;
using TuneBox.Core;

namespace TuneBox.Tests;

public class ProcessesTests
{
    private const int MinhaSessao = 1;

    // Atalho para montar um processo de mentira. Sessão 1 e "acessível" são o caso comum.
    private static ProcessLine P(int id, string nome, long bytes, int sessao = MinhaSessao, bool acessivel = true,
        double cpuSegundos = 0) => new(id, nome, bytes, sessao, acessivel, TimeSpan.FromSeconds(cpuSegundos));

    [Fact]
    public void Agrupa_pelo_nome_e_soma_memoria_e_processador()
    {
        IReadOnlyList<ProcessGroup> grupos = Processes.Group(
            [P(10, "chrome", 100, cpuSegundos: 2), P(11, "chrome", 50, cpuSegundos: 3), P(12, "notepad", 30)], MinhaSessao);

        ProcessGroup chrome = grupos.Single(g => g.Name == "chrome");
        Assert.Equal(2, chrome.Count);
        Assert.Equal(150, chrome.Bytes);
        Assert.Equal(TimeSpan.FromSeconds(5), chrome.Cpu);
        Assert.Equal([10, 11], chrome.Ids);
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

        EndResult resultado = Processes.End([cobaia.Id], cobaia.ProcessName);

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
            EndResult resultado = Processes.End([cobaia.Id], "outro-nome");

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

        Assert.Equal(new EndResult(Ended: 0, Failed: 0), Processes.End([id], nome));
    }
}
