using Microsoft.UI.Xaml.Controls;
using TuneBox.App.Tools;
using TuneBox.Core;

namespace TuneBox.App;

// A ficha de uma ferramenta do launcher. Glyph é o código do ícone na fonte de ícones do
// Windows 11 (Segoe Fluent Icons). CreateView é uma função que cria a tela da ferramenta
// só na hora de abrir.
internal sealed record ToolInfo(string Id, string Title, string Glyph, string What, string Risk,
    Func<UserControl> CreateView);

// As ferramentas da versão 0.1, na ordem em que aparecem na fileira.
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
    ];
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
