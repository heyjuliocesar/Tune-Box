using Microsoft.Win32;

namespace TuneBox.Core;

// 2.0, na Limpeza: desligar a hibernação apaga o hiberfil.sys, o arquivo em que o Windows guarda a
// memória para hibernar e para o "início rápido". Ligar de novo o recria. Pede administrador.
public static class Hibernation
{
    public const string DisableId = "hibernacao.desligar";
    public const string EnableId = "hibernacao.ligar";

    public static string FilePath { get; } = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!, "hiberfil.sys");

    // Ligada, desligada, ou null quando o Windows não informa. "machine" é a raiz do PC
    // (Registry.LocalMachine no App; uma chave de rascunho nos testes).
    public static bool? IsEnabled(RegistryKey machine)
    {
        using RegistryKey? key = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power");
        return key?.GetValue("HibernateEnabled") is int v ? v != 0 : null;
    }

    // O tamanho do arquivo, ou 0 se ele não existe. Ler o tamanho não precisa de administrador.
    public static long FileSize()
    {
        try { var f = new FileInfo(FilePath); return f.Exists ? f.Length : 0; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; }
    }

    public static SystemCommand Command(bool enable) =>
        new(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), ["/hibernate", enable ? "on" : "off"]);

    public static string Warning(long bytes) =>
        $"Apaga o arquivo hiberfil.sys ({Format.Bytes(bytes)}) da raiz do disco do Windows. Com ele somem a hibernação " +
        "e o início rápido: o PC continua dormindo (suspensão) normalmente, mas ligar do zero pode demorar alguns segundos a mais. " +
        "Pede administrador.";

    internal static IEnumerable<CatalogAction> CatalogActions()
    {
        yield return new(DisableId, "Desligar a hibernação",
            "Libera o espaço do arquivo de hibernação, do tamanho de boa parte da memória do PC.",
            Warning(FileSize()),
            Risk.Caution, Evidence.Measured, RequiresAdmin: true, Reversible: true,
            "Ligue a hibernação de novo nesta tela ou use Desfazer no Histórico: o Windows recria o arquivo e o início rápido volta.",
            () => { Network.Run([Command(enable: false)]); return AdminCode.Done; });
        yield return new(EnableId, "Ligar a hibernação",
            "Volta a hibernação e o início rápido do Windows.",
            "Recria o arquivo hiberfil.sys na raiz do disco do Windows, que ocupa boa parte do tamanho da memória do PC. Pede administrador.",
            Risk.Safe, Evidence.Measured, RequiresAdmin: true, Reversible: true,
            "Desligue de novo nesta tela.",
            () => { Network.Run([Command(enable: true)]); return AdminCode.Done; });
    }
}
