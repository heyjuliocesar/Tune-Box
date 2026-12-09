using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TuneBox.Core;

// Um processo como o Windows informa.
//   Bytes:      a memória que ele ocupa agora.
//   SessionId:  a "sessão" a que pertence. Os serviços do Windows ficam na sessão 0; os programas
//               de quem está usando o PC ficam na sessão dessa pessoa.
//   Accessible: false quando o Windows não deixa um usuário comum abrir o processo.
//   Cpu:        tempo de processador gasto desde que ele abriu.
//   ParentId:   o número do processo que abriu este (0 = não se sabe).
//   Started:    quando ele abriu (null = o Windows não deixou ler).
public sealed record ProcessLine(int Id, string Name, long Bytes, int SessionId, bool Accessible, TimeSpan Cpu,
    int ParentId = 0, DateTime? Started = null);

// Um programa: o processo que o usuário abriu mais todos os que ele abriu (um navegador são
// dezenas deles). Cópias do mesmo programa ficam juntas.
//   Name:    o nome do processo que abriu os outros.
//   CanEnd:  o TuneBox oferece o botão Encerrar para este programa.
//   Members: os processos do programa.
public sealed record ProcessGroup(string Name, int Count, long Bytes, TimeSpan Cpu, bool CanEnd,
    IReadOnlyList<ProcessLine> Members);

// Quantos processos foram encerrados e quantos o Windows não deixou encerrar.
public sealed record EndResult(int Ended, int Failed);

public static class Processes
{
    // Processos que o TuneBox nunca oferece encerrar: ele mesmo e as peças do Windows que,
    // fechadas, derrubam a área de trabalho ou a sessão. HashSet = conjunto com busca rápida;
    // OrdinalIgnoreCase faz "EXPLORER" e "explorer" serem o mesmo nome.
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "TuneBox.App", "ApplicationFrameHost", // este último hospeda os apps da Microsoft Store abertos
        "explorer", "dwm", "csrss", "winlogon", "wininit", "services", "lsass", "smss", "svchost",
        "System", "Idle", "Registry", "Secure System", "Memory Compression",
        "fontdrvhost", "sihost", "ctfmon", "taskhostw", "conhost", "dllhost", "RuntimeBroker",
        "ShellHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "TextInputHost",
    };

    // As peças protegidas que "adotam" os processos que abrem: os filhos delas são parte delas
    // (o msedgewebview2 da busca do Windows, o DISM que o TuneBox roda). As outras protegidas
    // (explorer, sihost...) são lançadores: o que elas abrem é um programa do usuário.
    private static readonly HashSet<string> Adopters = new(StringComparer.OrdinalIgnoreCase)
    {
        "TuneBox.App", "SearchHost", "StartMenuExperienceHost", "ShellExperienceHost", "ShellHost", "TextInputHost",
    };

    // Junta os processos por programa, do que usa mais memória para o que usa menos.
    // Até a 1.4 juntava pelo nome, e o Encerrar de "msedgewebview2" fechava a peça de vários
    // programas diferentes de uma vez.
    public static IReadOnlyList<ProcessGroup> Group(IEnumerable<ProcessLine> lines, int mySession)
    {
        List<ProcessLine> all = lines.ToList();
        // Dicionário número -> processo, para achar o pai de cada um.
        var byId = new Dictionary<int, ProcessLine>();
        foreach (ProcessLine line in all) byId[line.Id] = line;

        return all
            .GroupBy(p => Root(p, byId).Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProcessGroup(
                g.Key, g.Count(), g.Sum(p => p.Bytes),
                TimeSpan.FromTicks(g.Sum(p => p.Cpu.Ticks)),
                // Só se TODOS forem da sessão do usuário e abrirem sem administrador.
                CanEnd: !Protected.Contains(g.Key) && g.All(p => p.SessionId == mySession && p.Accessible),
                g.ToList()))
            .OrderByDescending(g => g.Bytes)
            .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Sobe de pai em pai até o processo que "é o programa". Para de subir quando:
    //   - o processo é protegido (peça do Windows: conta sozinha);
    //   - o pai não existe mais ou é de outra sessão;
    //   - o pai é uma peça protegida que só lança programas (explorer, sihost): o filho é um
    //     programa próprio. Filho de uma peça que adota (a busca, por exemplo) fica com ela;
    //   - o pai abriu DEPOIS do filho (o Windows reaproveitou o número de um pai que já fechou).
    private static ProcessLine Root(ProcessLine process, Dictionary<int, ProcessLine> byId)
    {
        // O limite de voltas evita um laço sem fim se os números formarem um círculo.
        for (int steps = 0; steps < byId.Count; steps++)
        {
            if (Protected.Contains(process.Name)) break;
            if (!byId.TryGetValue(process.ParentId, out ProcessLine? parent)) break;
            if (parent.Id == process.Id || parent.SessionId != process.SessionId) break;
            if (Protected.Contains(parent.Name) && !Adopters.Contains(parent.Name)) break;
            if (parent.Started > process.Started) break; // com um dos dois null a comparação dá false
            process = parent;
        }
        return process;
    }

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
        Dictionary<int, int> parents = ReadParents();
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
                    DateTime? started = null;
                    bool accessible = true;
                    try
                    {
                        cpu = process.TotalProcessorTime;
                        started = process.StartTime;
                    }
                    catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException)
                    {
                        accessible = false;
                    }
                    lines.Add(new ProcessLine(process.Id, process.ProcessName, process.WorkingSet64,
                        process.SessionId, accessible, cpu, parents.GetValueOrDefault(process.Id), started));
                }
                catch (InvalidOperationException) { } // fechou enquanto líamos: fica de fora
            }
        }
        return lines;
    }

    // Quem abriu cada processo: número do processo -> número do pai. O .NET não informa isso;
    // quem informa é a "fotografia" dos processos que o Windows tira (a mesma que o Gerenciador
    // de Tarefas usa). É só leitura e não exige administrador.
    private static Dictionary<int, int> ReadParents()
    {
        var parents = new Dictionary<int, int>();
        nint snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snapshot == -1) return parents; // o Windows recusou: segue sem saber os pais
        try
        {
            // dwSize diz ao Windows o tamanho da estrutura, como o sizeof que se passa em C.
            var entry = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
            for (bool more = Process32FirstW(snapshot, ref entry); more; more = Process32NextW(snapshot, ref entry))
                parents[(int)entry.th32ProcessID] = (int)entry.th32ParentProcessID;
        }
        finally
        {
            CloseHandle(snapshot);
        }
        return parents;
    }

    private const uint TH32CS_SNAPPROCESS = 2;

    // A estrutura do Windows, campo por campo e na mesma ordem (como uma struct de C).
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PROCESSENTRY32W
    {
        public uint dwSize, cntUsage, th32ProcessID;
        public nint th32DefaultHeapID;
        public uint th32ModuleID, cntThreads, th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint CreateToolhelp32Snapshot(uint flags, uint processId);
    [DllImport("kernel32.dll")]
    private static extern bool Process32FirstW(nint snapshot, ref PROCESSENTRY32W entry);
    [DllImport("kernel32.dll")]
    private static extern bool Process32NextW(nint snapshot, ref PROCESSENTRY32W entry);
    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);

    // Encerra os processos pedidos. Altera o PC: o que não foi salvo neles se perde.
    // Cada um é conferido pelo nome antes: o Windows reaproveita o número de um processo que já
    // fechou, e o número guardado pela tela pode ter passado para outro programa.
    public static EndResult End(IEnumerable<ProcessLine> members)
    {
        int ended = 0, failed = 0;
        foreach (ProcessLine member in members)
        {
            try
            {
                using Process process = Process.GetProcessById(member.Id);
                if (!string.Equals(process.ProcessName, member.Name, StringComparison.OrdinalIgnoreCase)) continue;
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
