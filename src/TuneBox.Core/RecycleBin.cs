using System.Runtime.InteropServices;

namespace TuneBox.Core;

// A lixeira do Windows, pelas duas funções que o próprio Explorador usa (shell32.dll).
// Não há como testar contra uma lixeira de mentira: Query só lê; Empty só é executado na
// máquina virtual antes de chegar a um PC de verdade.
public static class RecycleBin
{
    // Cópia da struct SHQUERYRBINFO do <shellapi.h>.
    [StructLayout(LayoutKind.Sequential)]
    private struct SHQUERYRBINFO
    {
        public uint cbSize;      // tamanho da própria struct, exigido pela API
        public long i64Size;     // bytes ocupados
        public long i64NumItems; // quantidade de itens
    }

    // Caminho null = lixeira de todas as unidades. As funções devolvem 0 quando dão certo.
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBinW(string? rootPath, ref SHQUERYRBINFO info);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBinW(IntPtr window, string? rootPath, uint flags);

    // Sem perguntar de novo (a confirmação é a do TuneBox), sem janela de progresso e sem som.
    private const uint NoConfirmation = 1, NoProgressUi = 2, NoSound = 4;

    // Quanto a lixeira ocupa. Skipped fica 0; null = o Windows não respondeu.
    public static SweepResult? Query()
    {
        var info = new SHQUERYRBINFO { cbSize = (uint)Marshal.SizeOf<SHQUERYRBINFO>() };
        return SHQueryRecycleBinW(null, ref info) == 0
            ? new SweepResult((int)Math.Min(info.i64NumItems, int.MaxValue), info.i64Size, 0)
            : null;
    }

    // Esvazia a lixeira e grava no histórico o que havia nela. Não tem volta.
    public static SweepResult Empty(string historyPath)
    {
        SweepResult before = Query() ?? new SweepResult();
        if (before.Files > 0)
        {
            int hr = SHEmptyRecycleBinW(IntPtr.Zero, null, NoConfirmation | NoProgressUi | NoSound);
            if (hr != 0)
                throw new IOException($"O Windows não conseguiu esvaziar a lixeira (código 0x{hr:X8}).");
        }
        History.Append(historyPath, HistoryEntry.New(ActionCatalog.CleanRecycleBin, "Limpeza: Lixeira",
            before.Files == 0 ? "A lixeira já estava vazia." : Cleanup.Describe(before)));
        return before;
    }
}
