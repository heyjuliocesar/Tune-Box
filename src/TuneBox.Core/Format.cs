using System.Globalization;

namespace TuneBox.Core;

// Transforma números em texto para a tela, no padrão brasileiro (vírgula decimal).
public static class Format
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private const double MiB = 1024.0 * 1024;
    private const double GiB = MiB * 1024;
    private const double TiB = GiB * 1024;

    // Tamanho em KB, MB, GB ou TB. Usa múltiplos de 1024, como o Explorador de Arquivos do Windows,
    // para os números baterem com o que o usuário já vê no sistema.
    public static string Bytes(long bytes)
    {
        if (bytes >= TiB) return string.Format(PtBr, "{0:F1} TB", bytes / TiB);
        if (bytes >= GiB) return string.Format(PtBr, "{0:F1} GB", bytes / GiB);
        if (bytes >= MiB || bytes <= 0) return string.Format(PtBr, "{0:F0} MB", bytes / MiB);
        // Abaixo de 1 MB mostra em KB, no mínimo 1: "0 KB" pareceria que não há nada.
        return $"{Math.Max(1, bytes / 1024)} KB";
    }

    public static string Percent(double value) => string.Format(PtBr, "{0:F0}%", value);

    // Quantidade com ponto de milhar: 19659 vira "19.659".
    public static string Count(int n) => n.ToString("N0", PtBr);

    // Tempo de uma tarefa: "9 s", "1 min 5 s", "1 h 2 min".
    public static string Elapsed(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min"
        : t.TotalMinutes >= 1 ? $"{t.Minutes} min {t.Seconds} s"
        : $"{Math.Max(0, t.Seconds)} s";

    // Tempo ligado, mostrando só as duas maiores unidades: ninguém precisa dos segundos.
    public static string Uptime(TimeSpan t)
    {
        if (t.Days > 0)
        {
            string dias = t.Days == 1 ? "1 dia" : $"{t.Days} dias";
            return t.Hours > 0 ? $"{dias} e {t.Hours} h" : dias;
        }
        if (t.Hours > 0) return $"{t.Hours} h e {t.Minutes} min";
        if (t.Minutes > 0) return $"{t.Minutes} min";
        return "menos de 1 min";
    }
}
