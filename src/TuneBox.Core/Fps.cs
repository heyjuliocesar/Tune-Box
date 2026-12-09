using System.Globalization;
using System.Text.RegularExpressions;

namespace TuneBox.Core;

// O resumo de uma medição: quantos quadros, a média, o "1% mais lentos" e o pior quadro.
public sealed record FpsResult(int Frames, double Average, double Low1, double WorstMs);

// 1.8: medir os quadros por segundo de um jogo. Quem conta os quadros é o PresentMon (Intel,
// licença MIT), que vem junto com o TuneBox na pasta PresentMon. Ele lê os eventos de quadro do
// Windows (ETW) e por isso precisa de administrador. Não muda nada no jogo nem no PC.
public static class Fps
{
    // A sessão de captura tem nome próprio, para não brigar com outro PresentMon aberto.
    private const string Session = "TuneBox";

    // O caminho do PresentMon ao lado do TuneBox.App.exe.
    public static string ExePath => Path.Combine(AppContext.BaseDirectory, "PresentMon", "PresentMon.exe");

    // Os argumentos para medir "process" por "seconds" segundos, escrevendo o CSV na saída padrão.
    // O nome vira argumento de um programa rodando como administrador: só aceita nome de .exe simples
    // (sem pasta, sem ":"), como os que aparecem no Gerenciador de Tarefas.
    public static IReadOnlyList<string> Arguments(string process, int seconds)
    {
        if (!Regex.IsMatch(process, @"^[\w .()+\-]+\.exe$") || process.Contains(".."))
            throw new ArgumentException("Nome de programa inválido: " + process, nameof(process));
        return ["--process_name", process, "--output_stdout", "--no_console_stats", "--timed",
            seconds.ToString(CultureInfo.InvariantCulture), "--terminate_after_timed", "--stop_existing_session",
            "--session_name", Session];
    }

    // Do CSV, só a coluna MsBetweenPresents: quantos milissegundos entre um quadro e o seguinte.
    // A coluna é achada pelo nome, porque a ordem muda conforme as opções. "NA" e linhas vazias ficam fora.
    public static List<double> ParseCsv(IEnumerable<string> lines)
    {
        var times = new List<double>();
        int column = -1;
        foreach (string line in lines)
        {
            string[] cells = line.Split(',');
            if (column < 0) { column = Array.IndexOf(cells, "MsBetweenPresents"); if (column < 0) break; continue; }
            if (cells.Length > column && double.TryParse(cells[column], NumberStyles.Float, CultureInfo.InvariantCulture, out double ms) && ms > 0)
                times.Add(ms);
        }
        return times;
    }

    // Média = quadros / tempo total. "1% mais lentos" = o FPS do quadro que fica no ponto de 99%
    // dos tempos, do mais rápido para o mais lento (o pior 1% dos quadros é ainda mais lento que ele).
    public static FpsResult? Summarize(IReadOnlyList<double> ms)
    {
        if (ms.Count < 2) return null;
        double[] sorted = [.. ms.Order()];
        double p99 = sorted[(int)Math.Ceiling(sorted.Length * 0.99) - 1];
        return new FpsResult(ms.Count, ms.Count * 1000 / ms.Sum(), 1000 / p99, sorted[^1]);
    }
}
