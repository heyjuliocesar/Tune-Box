namespace TuneBox.App;

// Registro de diagnóstico usado só pelas medições do protótipo (scripts/medir.ps1).
// Fica desligado no uso normal: só grava se a variável de ambiente TUNEBOX_MEDIR
// tiver o caminho de um arquivo de log.
internal static class Diag
{
    private static readonly string? LogPath = Environment.GetEnvironmentVariable("TUNEBOX_MEDIR");

    public static void Log(string message)
    {
        if (LogPath is null) return;
        try
        {
            File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff} {message}\n");
        }
        catch (IOException)
        {
            // O script de medição pode estar lendo o arquivo neste instante. Perder uma linha
            // de diagnóstico é aceitável; derrubar o app por causa dela não é.
        }
    }
}
