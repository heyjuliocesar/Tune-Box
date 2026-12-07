using System.Globalization;

namespace TuneBox.Core;

// Transforma números em texto para a tela, no padrão brasileiro (vírgula decimal).
public static class Format
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private const double MiB = 1024.0 * 1024;
    private const double GiB = MiB * 1024;
    private const double TiB = GiB * 1024;

    // Tamanho em MB, GB ou TB. Usa múltiplos de 1024, como o Explorador de Arquivos do Windows,
    // para os números baterem com o que o usuário já vê no sistema.
    public static string Bytes(long bytes)
    {
        if (bytes >= TiB) return string.Format(PtBr, "{0:F1} TB", bytes / TiB);
        if (bytes >= GiB) return string.Format(PtBr, "{0:F1} GB", bytes / GiB);
        return string.Format(PtBr, "{0:F0} MB", bytes / MiB);
    }

    public static string Percent(double value) => string.Format(PtBr, "{0:F0}%", value);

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
