using Microsoft.UI.Xaml.Controls;
using TuneBox.App.Tools;
using TuneBox.Core;

namespace TuneBox.App;

// A ficha de uma ferramenta do launcher. Glyph é o código do ícone na fonte de ícones do
// Windows 11 (Segoe Fluent Icons), escrito como "\uXXXX". CreateView é uma função que cria a
// tela da ferramenta só na hora de abrir. Alters diz se a ferramenta pode alterar o PC.
internal sealed record ToolInfo(string Id, string Title, string Glyph, string What, string Risk,
    Func<UserControl> CreateView, bool Alters = false);

// As ferramentas, na ordem em que aparecem na fileira.
internal static class ToolCatalog
{
    private const string ReadOnly = "Só leitura: não altera nada no PC.";

    public static readonly IReadOnlyList<ToolInfo> All =
    [
        new("desempenho", "Desempenho", "",
            "Mostra quanto da memória, do processador e dos discos está em uso agora.",
            ReadOnly, () => new PerformanceView()),
        new("disco", "Disco", "",
            "Mostra cada disco do PC e o que o Windows diz sobre a saúde dele.",
            ReadOnly, () => new DiskView()),
        new("seguranca", "Segurança", "",
            "Mostra se o antivírus e o firewall do Windows estão ligados.",
            ReadOnly, () => new SecurityView()),
        new("limpeza", "Limpeza", "",
            "Apaga arquivos temporários, sobras de erros e a lixeira para liberar espaço.",
            "Apaga arquivos de vez. Mostra antes o que vai apagar e pede sua confirmação.",
            () => new CleanupView(), Alters: true),
        new("inicializacao", "Inicialização", "",
            "Escolhe quais programas abrem sozinhos quando o Windows liga.",
            "Muda o que abre com o Windows. Dá para desfazer pelo Histórico.",
            () => new StartupView(), Alters: true),
        new("atualizacoes", "Atualizações", "",
            "Procura versões novas dos seus aplicativos e mostra o que o Windows Update tem pendente.",
            "Só atualiza os aplicativos que você marcar. Usa a internet só quando você clica em Procurar.",
            () => new UpdatesView(), Alters: true),
        new("perfis", "Perfis", "",
            "Troca de uma vez as animações, a transparência e o plano de energia: mais FPS ou mais visual.",
            "Muda ajustes do Windows. Mostra antes o que muda e dá para desfazer pelo Histórico.",
            () => new ProfilesView(), Alters: true),
        new("reparo", "Reparo", "",
            "Roda as ferramentas de conserto do próprio Windows (DISM, sfc e chkdsk) e guarda o relatório.",
            "Pede administrador e pode demorar bastante. Só roda depois da sua confirmação.",
            () => new RepairView(), Alters: true),
    ];

    // O Histórico não fica na fileira: tem um botão próprio, sempre visível no canto da janela.
    public static readonly ToolInfo History = new("historico", "Histórico", "",
        "Lista tudo o que o TuneBox alterou neste PC.",
        "Só desfaz o que o próprio TuneBox mudou.",
        () => new HistoryView(), Alters: true);
}

// Os lugares de verdade onde o Windows guarda os programas da inicialização.
// Criado uma vez só e reaproveitado pelas telas.
internal static class Places
{
    public static readonly StartupPlaces Startup = StartupPlaces.Real();
}

// As tarefas demoradas que continuam rodando quando o usuário sai da tela (ver Job, no Core).
// "static readonly" = criadas uma vez e vivas enquanto o app estiver aberto. É por morarem aqui,
// e não dentro da tela, que voltar à tela não deixa começar a mesma tarefa de novo.
internal static class Jobs
{
    public static readonly Job Repair = new();     // DISM, sfc ou chkdsk: um por vez
    public static readonly Job AppUpgrade = new(); // a rodada de atualização de aplicativos
}

// O "pulso" do app: um evento que dispara uma vez por segundo enquanto a janela está visível.
// Quem precisa se atualizar (launcher, tela de Desempenho) se inscreve aqui, em vez de cada
// um ter o próprio timer. Um "event" em C# é uma lista de funções a chamar quando algo acontece.
internal static class Pulse
{
    public static event Action? Tick;

    public static void Raise() => Tick?.Invoke();
}

// Últimas leituras rápidas do sistema, atualizadas a cada pulso e compartilhadas pelas telas.
internal static class Live
{
    private static CpuTimes _lastCpu = CpuUsage.Read();

    public static MemoryStatus Memory { get; private set; } = SystemMemory.Read();

    // Uso do processador no último segundo. Começa em 0 porque precisa de duas leituras.
    public static double Cpu { get; private set; }

    public static void Update()
    {
        Memory = SystemMemory.Read();
        CpuTimes now = CpuUsage.Read();
        Cpu = CpuUsage.Percent(_lastCpu, now);
        _lastCpu = now;
    }
}
