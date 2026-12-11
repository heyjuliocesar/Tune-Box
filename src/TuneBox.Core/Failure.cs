using System.ComponentModel;
using System.Runtime.InteropServices;

namespace TuneBox.Core;

// A frase que a tela mostra quando algo falha. O texto do Windows vem em inglês e é técnico
// ("Attempted to perform an unauthorized operation."): nunca é a mensagem principal.
public static class Failure
{
    // HResult que o .NET põe num "new IOException(frase)" sem código: são as frases do próprio TuneBox.
    private const int OurIOException = unchecked((int)0x80131620);

    public static string Explain(Exception e) => e switch
    {
        // Frases escritas pelo TuneBox, já em português.
        InvalidOperationException or InvalidDataException or ArgumentException => e.Message,
        IOException when e.GetType() == typeof(IOException) && e.HResult == OurIOException => e.Message,

        UnauthorizedAccessException or System.Security.SecurityException =>
            "O Windows não deu permissão para esta mudança, nem ao TuneBox aberto como administrador.",
        FileNotFoundException or DirectoryNotFoundException => "Um arquivo ou pasta que a ação usa não existe mais.",
        // 0x80070020 = arquivo em uso por outro programa.
        IOException when e.HResult == unchecked((int)0x80070020) => "Um arquivo está em uso por outro programa. Feche esse programa e tente de novo.",
        IOException => $"O Windows não conseguiu ler ou gravar um arquivo ou pasta. Reinicie o PC e tente de novo (código 0x{e.HResult:X8}).",
        Win32Exception w => $"O Windows recusou o pedido. Reinicie o PC e tente de novo (código {w.NativeErrorCode}).",
        COMException => $"Um serviço do Windows não respondeu como esperado. Confira a internet, espere alguns minutos e tente de novo (código 0x{e.HResult:X8}).",
        TimeoutException => "O Windows demorou demais para responder. Tente de novo daqui a pouco.",
        _ => "Aconteceu um erro inesperado no TuneBox.",
    };
}
