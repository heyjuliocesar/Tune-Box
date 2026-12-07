using System.ComponentModel;
using System.Runtime.InteropServices;

namespace TuneBox.Core;

// Retrato da memória RAM do sistema num instante. "record struct" = estrutura só de dados.
public readonly record struct MemoryStatus(ulong TotalBytes, ulong AvailableBytes)
{
    public ulong UsedBytes => TotalBytes - AvailableBytes;
    public double UsedPercent => 100.0 * UsedBytes / TotalBytes;
}

public static class SystemMemory
{
    // Lê a RAM total e a disponível chamando GlobalMemoryStatusEx, a mesma função da API do
    // Windows que você chamaria em C. A chamada só copia números que o Windows já mantém,
    // por isso é praticamente instantânea.
    public static MemoryStatus Read()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref status))
            throw new Win32Exception(); // pega o código de erro do Windows (GetLastError)
        return new MemoryStatus(status.ullTotalPhys, status.ullAvailPhys);
    }

    // Cópia fiel da struct MEMORYSTATUSEX do <windows.h>. Sequential = campos na mesma ordem do C.
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    // DllImport = "esta função existe na kernel32.dll". É a ponte do C# para código nativo.
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
}
