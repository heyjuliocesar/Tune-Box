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

    // Conta os quadros que a interface desenha, para as medições de fluidez. O evento Rendering
    // dispara uma vez por quadro; a cada segundo anotamos quantos foram e o maior intervalo entre
    // dois deles (um intervalo grande = uma travada visível). Só liga em medição, porque escutar
    // esse evento faz a interface desenhar sem parar.
    public static void CountFrames()
    {
        if (LogPath is null) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double last = 0, second = 0, worst = 0;
        int frames = 0;
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += (_, _) =>
        {
            double now = clock.Elapsed.TotalMilliseconds;
            worst = Math.Max(worst, now - last);
            last = now;
            frames++;
            if (now - second < 1000) return;
            Log($"quadros: {frames} pior: {worst:F0} ms");
            second = now; frames = 0; worst = 0;
        };
    }
}
