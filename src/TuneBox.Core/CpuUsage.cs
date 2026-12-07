using System.ComponentModel;
using System.Runtime.InteropServices;

namespace TuneBox.Core;

// Contadores de tempo do processador desde que o Windows ligou, somando todos os núcleos.
// A unidade é a do Windows (intervalos de 100 nanossegundos), mas aqui só importa a proporção.
// Atenção: o tempo de Kernel já INCLUI o tempo ocioso (Idle). É assim que o Windows entrega.
public readonly record struct CpuTimes(ulong Idle, ulong Kernel, ulong User);

public static class CpuUsage
{
    // Lê os contadores agora. Sozinha, uma leitura não diz nada: o uso é a diferença entre duas.
    public static CpuTimes Read()
    {
        if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
            throw new Win32Exception();
        return new CpuTimes(idle, kernel, user);
    }

    // Uso do processador, de 0 a 100, no intervalo entre duas leituras.
    // Conta: do tempo total que passou (kernel + usuário), quanto NÃO foi ocioso.
    public static double Percent(CpuTimes before, CpuTimes after)
    {
        double idle = after.Idle - before.Idle;
        double total = (after.Kernel - before.Kernel) + (after.User - before.User);
        if (total <= 0) return 0; // nenhuma leitura nova: evita dividir por zero
        return Math.Clamp(100.0 * (1.0 - idle / total), 0, 100);
    }

    // Função da API do Windows. FILETIME é uma struct de 64 bits, por isso cabe num ulong.
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);
}
