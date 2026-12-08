using System.Globalization;

namespace TuneBox.Core;

// Um driver instalado: o programa que faz o Windows conversar com um aparelho (placa de vídeo,
// rede, som...). ClassCode é a classe que o Windows dá ao aparelho ("DISPLAY", "NET", "MEDIA").
public sealed record DriverInfo(string Device, string Provider, string Version, DateTime? Date, string ClassCode);

// A página oficial de drivers de um fabricante.
public sealed record DriverSource(string Name, Uri Url);

// Tela "Drivers": só lê e aponta a fonte oficial. O TuneBox não baixa nem instala driver
// (regra 6 do projeto: drivers só do Windows Update e do fabricante).
public static class Drivers
{
    // Os fabricantes que o TuneBox sabe para onde levar. O endereço é fixo, escrito aqui: o botão
    // nunca abre um endereço vindo de outro lugar. Aliases são os começos de nome que o Windows
    // usa para o mesmo fabricante.
    private static readonly (DriverSource Source, string[] Aliases)[] Known =
    [
        (new("NVIDIA", new Uri("https://www.nvidia.com/pt-br/drivers/")), ["NVIDIA"]),
        (new("AMD", new Uri("https://www.amd.com/pt/support/download/drivers.html")), ["AMD", "Advanced Micro Devices"]),
        (new("Intel", new Uri("https://www.intel.com/content/www/us/en/download-center/home.html")), ["Intel"]),
        (new("Realtek", new Uri("https://www.realtek.com/Download/Index")), ["Realtek"]),
    ];

    public static IReadOnlyList<DriverSource> Sources { get; } = Known.Select(k => k.Source).ToList();

    // Onde ficam os drivers dentro do Windows Update ("Atualizações opcionais").
    public static readonly Uri WindowsUpdate = new("ms-settings:windowsupdate-optionalupdates");

    // A fonte oficial de um fabricante, ou null se o TuneBox não o conhece. O nome tem de
    // COMEÇAR por um dos apelidos e a palavra tem de acabar ali: "Intel(R) Corporation" é a
    // Intel, "Intelligent Devices" não é.
    public static DriverSource? Source(string provider)
    {
        foreach ((DriverSource source, string[] aliases) in Known)
        {
            foreach (string alias in aliases)
            {
                if (provider.StartsWith(alias, StringComparison.OrdinalIgnoreCase)
                    && (provider.Length == alias.Length || !char.IsLetter(provider[alias.Length])))
                    return source;
            }
        }
        return null;
    }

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
