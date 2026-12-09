using System.Globalization;

namespace TuneBox.Core;

// Um driver instalado: o programa que faz o Windows conversar com um aparelho (placa de vídeo,
// rede, som...). ClassCode é a classe que o Windows dá ao aparelho ("DISPLAY", "NET", "MEDIA").
public sealed record DriverInfo(string Device, string Provider, string Version, DateTime? Date, string ClassCode);

// Tela "Drivers": a leitura do que está instalado. A busca e a instalação de driver novo ficam
// em WindowsUpdates (1.5), só pelo Windows Update (regra 6 do projeto).
public static class Drivers
{
    // Onde ficam os drivers dentro do Windows Update ("Atualizações opcionais").
    public static readonly Uri WindowsUpdate = new("ms-settings:windowsupdate-optionalupdates");

    // O tipo mostrado na tela, a partir da classe do aparelho.
    public static string Kind(string classCode) => classCode.ToUpperInvariant() switch
    {
        "DISPLAY" => "Vídeo",
        "NET" => "Rede",
        "MEDIA" or "AUDIOPROCESSINGOBJECT" or "AUDIOENDPOINT" => "Som",
        _ => "Outros",
    };

    private static readonly string[] KindOrder = ["Vídeo", "Rede", "Som", "Outros"];

    // O que a tela mostra: só os drivers de outros fabricantes (os da Microsoft vêm com o
    // Windows e são atualizados por ele), sem linhas repetidas, por tipo e depois por nome.
    public static IReadOnlyList<DriverInfo> ThirdParty(IEnumerable<DriverInfo> all) => all
        .Where(d => d.Provider.Length > 0 && !d.Provider.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase))
        .DistinctBy(d => (d.Device, d.Version))
        .OrderBy(d => Array.IndexOf(KindOrder, Kind(d.ClassCode)))
        .ThenBy(d => d.Device, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    // O WMI escreve datas como "20261127000000.000000-000": os 8 primeiros caracteres são ano,
    // mês e dia. Qualquer coisa fora disso vira null (a tela mostra "data não informada").
    public static DateTime? ParseDate(string? wmiDate) =>
        wmiDate is { Length: >= 8 } && DateTime.TryParseExact(wmiDate[..8], "yyyyMMdd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)
            ? date
            : null;

    // Lê os drivers instalados. Não precisa de administrador; leva alguns segundos.
    // Lança ManagementException se o Windows recusar a consulta.
    public static IReadOnlyList<DriverInfo> Read() =>
        Wmi.Query(@"root\cimv2",
            "SELECT DeviceName, DriverProviderName, DriverVersion, DriverDate, DeviceClass FROM Win32_PnPSignedDriver",
            row => new DriverInfo(
                Device: (row["DeviceName"] as string ?? "").Trim(),
                Provider: (row["DriverProviderName"] as string ?? "").Trim(),
                Version: row["DriverVersion"] as string ?? "",
                Date: ParseDate(row["DriverDate"] as string),
                ClassCode: row["DeviceClass"] as string ?? ""));
}
