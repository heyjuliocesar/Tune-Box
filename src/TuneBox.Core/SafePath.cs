using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TuneBox.Core;

// Revisão de segurança da 2.0: o app roda como administrador e mexe em pastas que a conta comum
// controla (o Temp, %LocalAppData%\TuneBox). Lá, alguém pode trocar uma pasta por uma junção
// (atalho de pasta) e fazer o administrador apagar ou gravar em outro lugar. A defesa: abrir o
// arquivo e perguntar ao Windows o caminho REAL dele (depois de seguir todos os atalhos); só
// então apagar ou gravar, e só se esse caminho for o esperado.
public static partial class SafePath
{
    // O caminho real de uma pasta (sem barra no fim), ou null se ela não existe ou se o caminho
    // passa por uma junção ou atalho (o real é diferente do pedido).
    public static string? RealFolder(string folder)
    {
        string expected = Long(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        try
        {
            using SafeFileHandle h = Open(expected, FILE_READ_ATTRIBUTES, directory: true, followLast: true);
            string real = Final(h);
            return string.Equals(real, expected, StringComparison.OrdinalIgnoreCase) ? real : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) { return null; }
    }

    // Apaga um arquivo (ou pasta vazia) só se o caminho real dele estiver dentro de "realRoot"
    // (o que RealFolder devolveu). Atalho não é seguido nem apagado. Devolve false se não apagou.
    public static bool DeleteInside(string path, string realRoot, bool directory)
    {
        try
        {
            // Abre o próprio item, sem seguir se ele for um atalho, com direito de apagar.
            using SafeFileHandle h = Open(path, DELETE | FILE_READ_ATTRIBUTES, directory, followLast: false);
            if (!GetFileInformationByHandle(h, out BY_HANDLE_FILE_INFORMATION info)
                || (info.dwFileAttributes & (uint)FileAttributes.ReparsePoint) != 0)
                return false;
            if (!Final(h).StartsWith(realRoot + "\\", StringComparison.OrdinalIgnoreCase))
                return false; // o caminho real saiu da pasta: alguém trocou uma pasta por um atalho
            // Apaga pelo arquivo já aberto e conferido: ninguém consegue trocá-lo entre conferir e apagar.
            int delete = 1;
            return SetFileInformationByHandle(h, FileDispositionInfo, ref delete, sizeof(int));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) { return false; }
    }

    // Só para os testes: roda entre conferir a pasta e abrir o arquivo (onde um atacante tentaria a troca).
    internal static Action<string>? AfterFolderCheck;

    // Grava texto num arquivo só se o caminho real for exatamente o pedido. Se passar por uma
    // junção ou atalho, recusa com IOException e não escreve nada.
    // Segurança (R2-6): a pasta fica ABERTA, sem permitir apagar nem renomear, da conferência até
    // o fim da gravação. Enquanto isso o Windows não deixa trocar a pasta (nem as de cima dela)
    // por uma junção, então o arquivo não é criado do outro lado.
    public static void WriteText(string path, string text, Encoding encoding, bool append)
    {
        string full = Path.GetFullPath(path);
        string folder = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(folder);
        using SafeFileHandle hold = HoldFolder(folder) ?? throw Redirected();
        AfterFolderCheck?.Invoke(folder);
        using var stream = new FileStream(full, append ? FileMode.Append : FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        if (!string.Equals(Final(stream.SafeFileHandle), Long(full), StringComparison.OrdinalIgnoreCase)) throw Redirected();
        if (!append) stream.SetLength(0);
        if (stream.Length == 0) stream.Write(encoding.GetPreamble());
        stream.Write(encoding.GetBytes(text));
    }

    // Abre a pasta (sem seguir se ela for um atalho) sem dividir o direito de apagar: ninguém a
    // renomeia nem a apaga enquanto o "handle" estiver aberto. null se ela for um atalho ou se o
    // caminho real for outro.
    private static SafeFileHandle? HoldFolder(string folder)
    {
        // Só "ler atributos" não entra na regra de compartilhamento do Windows: é preciso um direito
        // de dados (listar a pasta) para o "não deixar apagar" valer.
        const uint FILE_SHARE_READ_WRITE = 0x3, FILE_LIST_DIRECTORY = 0x1;
        string expected = Long(Path.TrimEndingDirectorySeparator(folder));
        SafeFileHandle h = CreateFileW(expected, FILE_LIST_DIRECTORY | FILE_READ_ATTRIBUTES, FILE_SHARE_READ_WRITE, 0, OPEN_EXISTING,
            FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT, 0);
        if (h.IsInvalid) { h.Dispose(); return null; }
        bool ok;
        try
        {
            ok = GetFileInformationByHandle(h, out BY_HANDLE_FILE_INFORMATION info)
                && (info.dwFileAttributes & (uint)FileAttributes.ReparsePoint) == 0
                && string.Equals(Final(h), expected, StringComparison.OrdinalIgnoreCase);
        }
        catch (Win32Exception) { ok = false; }
        if (!ok)
        {
            h.Dispose();
            return null;
        }
        return h;
    }

    private static IOException Redirected() =>
        new("A pasta do TuneBox aponta para outro lugar (um atalho de pasta). Por segurança, nada foi gravado.");

    // ---------- Windows ----------

    private const uint DELETE = 0x00010000, FILE_READ_ATTRIBUTES = 0x80;
    private const uint FILE_SHARE_ALL = 0x7, OPEN_EXISTING = 3;
    private const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000, FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000;
    private const int FileDispositionInfo = 4;

    private static SafeFileHandle Open(string path, uint access, bool directory, bool followLast)
    {
        uint flags = (directory ? FILE_FLAG_BACKUP_SEMANTICS : 0) | (followLast ? 0 : FILE_FLAG_OPEN_REPARSE_POINT);
        SafeFileHandle h = CreateFileW(path, access, FILE_SHARE_ALL, 0, OPEN_EXISTING, flags, 0);
        if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        return h;
    }

    // O caminho real do que está aberto, no formato comum (C:\...), sem o prefixo \\?\.
    private static string Final(SafeFileHandle h)
    {
        var buffer = new char[1024];
        uint n = GetFinalPathNameByHandleW(h, buffer, (uint)buffer.Length, 0);
        if (n == 0 || n >= buffer.Length) throw new Win32Exception(Marshal.GetLastWin32Error());
        string s = new(buffer, 0, (int)n);
        return s.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + s[8..]
            : s.StartsWith(@"\\?\", StringComparison.Ordinal) ? s[4..] : s;
    }

    // Troca nomes curtos (JULIO~1) pelos longos, para comparar com o caminho real.
    private static string Long(string path)
    {
        var buffer = new char[1024];
        uint n = GetLongPathNameW(path, buffer, (uint)buffer.Length);
        return n == 0 || n >= buffer.Length ? path : new string(buffer, 0, (int)n);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BY_HANDLE_FILE_INFORMATION
    {
        public uint dwFileAttributes;
        public long ftCreationTime, ftLastAccessTime, ftLastWriteTime;
        public uint dwVolumeSerialNumber, nFileSizeHigh, nFileSizeLow, nNumberOfLinks, nFileIndexHigh, nFileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle h, [Out] char[] path, uint size, uint flags);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern uint GetLongPathNameW(string shortPath, [Out] char[] longPath, uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle h, out BY_HANDLE_FILE_INFORMATION info);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle h, int infoClass, ref int info, uint size);
}