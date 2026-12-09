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
    // 1.6: on = false desliga com a janela minimizada (ligado, o contador mantinha o app
    // desenhando e gastando uns 5% de um núcleo, o que sujava a medição de "minimizado").
    private static readonly System.Diagnostics.Stopwatch Clock = new();
    private static double _last, _second, _worst;
    private static int _frames;
    private static bool _counting;

    public static void CountFrames(bool on = true)
    {
        if (LogPath is null || on == _counting) return;
        _counting = on;
        if (on)
        {
            Clock.Restart();
            _last = _second = _worst = 0; _frames = 0; // a volta não conta o tempo minimizado
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnFrame;
        }
        else
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnFrame;
        }
    }

    private static void OnFrame(object? sender, object e)
    {
        double now = Clock.Elapsed.TotalMilliseconds;
        _worst = Math.Max(_worst, now - _last);
        _last = now;
        _frames++;
        if (now - _second < 1000) return;
        Log($"quadros: {_frames} pior: {_worst:F0} ms");
        _second = now; _frames = 0; _worst = 0;
    }
}
