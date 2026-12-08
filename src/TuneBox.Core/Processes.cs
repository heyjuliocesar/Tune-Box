using System.ComponentModel;
using System.Diagnostics;

namespace TuneBox.Core;

// Um processo como o Windows informa.
//   Bytes:      a memória que ele ocupa agora.
//   SessionId:  a "sessão" a que pertence. Os serviços do Windows ficam na sessão 0; os programas
//               de quem está usando o PC ficam na sessão dessa pessoa.
//   Accessible: false quando o Windows não deixa um usuário comum abrir o processo.
//   Cpu:        tempo de processador gasto desde que ele abriu.
public sealed record ProcessLine(int Id, string Name, long Bytes, int SessionId, bool Accessible, TimeSpan Cpu);

// Todos os processos de mesmo nome juntos (um navegador são dezenas deles).
//   CanEnd: o TuneBox oferece o botão Encerrar para este grupo.
//   Ids:    os números dos processos do grupo.
public sealed record ProcessGroup(string Name, int Count, long Bytes, TimeSpan Cpu, bool CanEnd, IReadOnlyList<int> Ids);

// Quantos processos foram encerrados e quantos o Windows não deixou encerrar.
public sealed record EndResult(int Ended, int Failed);

public static class Processes
{
    // Processos que o TuneBox nunca oferece encerrar: ele mesmo e as peças do Windows que,
    // fechadas, derrubam a área de trabalho ou a sessão. HashSet = conjunto com busca rápida;
    // OrdinalIgnoreCase faz "EXPLORER" e "explorer" serem o mesmo nome.
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "TuneBox.App", "TuneBox.Helper",
        "explorer", "dwm", "csrss", "winlogon", "wininit", "services", "lsass", "smss", "svchost",
        "System", "Idle", "Registry", "Secure System", "Memory Compression",
        "fontdrvhost", "sihost", "ctfmon", "taskhostw", "conhost", "dllhost", "RuntimeBroker",
        "ShellHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "TextInputHost",
    };

    // Junta os processos pelo nome, do grupo que usa mais memória para o que usa menos.
    public static IReadOnlyList<ProcessGroup> Group(IEnumerable<ProcessLine> lines, int mySession) => lines
        .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
        .Select(g => new ProcessGroup(
            g.Key, g.Count(), g.Sum(p => p.Bytes),
            TimeSpan.FromTicks(g.Sum(p => p.Cpu.Ticks)),
            // Só se TODOS forem da sessão do usuário e abrirem sem administrador.
            CanEnd: !Protected.Contains(g.Key) && g.All(p => p.SessionId == mySession && p.Accessible),
            g.Select(p => p.Id).ToList()))
        .OrderByDescending(g => g.Bytes)
        .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
        .ToList();

    // Quanto do processador (de 0 a 100, contando todos os núcleos) o grupo usou entre duas
    // leituras: tempo de processador gasto dividido pelo tempo que passou e pelo número de núcleos.
    // ponytail: a soma é do grupo; se um processo do grupo fecha entre as leituras, a conta dá
    // negativo e vira 0 até a leitura seguinte. Guardar por processo se isso incomodar.
    public static double CpuPercent(TimeSpan before, TimeSpan now, TimeSpan elapsed, int cores)
    {
        if (elapsed <= TimeSpan.Zero || cores <= 0) return 0;
        return Math.Clamp((now - before) / elapsed / cores * 100, 0, 100);
    }

    // Lê os processos de agora. Não altera nada.
    public static IReadOnlyList<ProcessLine> Read()
    {
        var lines = new List<ProcessLine>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process) // devolve ao Windows o que o objeto segurava
            {
                try
                {
                    // O tempo de processador exige abrir o processo. Se o Windows recusa, o
                    // processo é de administrador ou do sistema: fica marcado como inacessível.
                    TimeSpan cpu = TimeSpan.Zero;
                    bool accessible = true;
                    try { cpu = process.TotalProcessorTime; }
                    catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException)
                    {
                        accessible = false;
                    }
                    lines.Add(new ProcessLine(process.Id, process.ProcessName, process.WorkingSet64,
                        process.SessionId, accessible, cpu));
                }
                catch (InvalidOperationException) { } // fechou enquanto líamos: fica de fora
            }
        }
        return lines;
    }

    // Encerra os processos pedidos. Altera o PC: o que não foi salvo neles se perde.
    // Cada um é conferido pelo nome antes: o Windows reaproveita o número de um processo que já
    // fechou, e o número guardado pela tela pode ter passado para outro programa.
    public static EndResult End(IEnumerable<int> ids, string name)
    {
        int ended = 0, failed = 0;
        foreach (int id in ids)
        {
            try
            {
                using Process process = Process.GetProcessById(id);
                if (!string.Equals(process.ProcessName, name, StringComparison.OrdinalIgnoreCase)) continue;
                process.Kill();
                ended++;
            }
            catch (ArgumentException) { }           // já não existe: não há o que encerrar
            catch (InvalidOperationException) { }   // fechou sozinho no meio do caminho
            catch (Win32Exception) { failed++; }    // o Windows não deixou (pede administrador)
        }
        return new EndResult(ended, failed);
    }
}
