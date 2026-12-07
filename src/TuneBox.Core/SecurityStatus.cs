using System.Management;

namespace TuneBox.Core;

public sealed record AntivirusProduct(string Name, bool Enabled, bool UpToDate);

public sealed record FirewallProfile(string Name, bool Enabled);

// Uma lista nula significa "não foi possível ler"; lista vazia significa "o Windows não tem nenhum".
public sealed record SecurityReport(
    IReadOnlyList<AntivirusProduct>? Antivirus,
    IReadOnlyList<FirewallProfile>? Firewall);

// Só leitura: o TuneBox mostra o estado do antivírus e do firewall e nunca os altera.
public static class SecurityStatus
{
    // O Windows guarda o estado do antivírus num único número (productState). A Microsoft não
    // documenta o formato; a leitura abaixo é a usada na prática e bate com os valores vistos
    // nesta máquina. Escrito em hexadecimal, o número tem dígitos com significados separados:
    //   0x61100  ->  o 4º dígito a partir da direita (1) = proteção ligada
    //                o 2º dígito a partir da direita (0) = definições atualizadas
    public static AntivirusProduct FromProductState(string name, uint productState)
    {
        bool enabled = ((productState >> 12) & 0xF) == 1;
        bool upToDate = ((productState >> 4) & 0xF) == 0;
        return new AntivirusProduct(name, enabled, upToDate);
    }

    public static string ProfileName(string wmiName) => wmiName switch
    {
        "Domain" => "Domínio",
        "Private" => "Privado",
        "Public" => "Público",
        _ => wmiName,
    };

    // Lê as duas partes separadamente: se uma falhar, a outra ainda é mostrada.
    public static SecurityReport Read() => new(
        TryRead(() => Wmi.Query(@"root\SecurityCenter2",
            "SELECT displayName, productState FROM AntiVirusProduct",
            row => FromProductState(
                row["displayName"] as string ?? "Antivírus",
                Convert.ToUInt32(row["productState"] ?? 0)))),
        TryRead(() => Wmi.Query(@"root\StandardCimv2",
            "SELECT Name, Enabled FROM MSFT_NetFirewallProfile",
            row => new FirewallProfile(
                ProfileName(row["Name"] as string ?? ""),
                Convert.ToUInt16(row["Enabled"] ?? 0) == 1))));

    private static IReadOnlyList<T>? TryRead<T>(Func<List<T>> read)
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is ManagementException or UnauthorizedAccessException
                                      or System.Runtime.InteropServices.COMException)
        {
            return null; // o chamador mostra "não foi possível ler"
        }
    }
}
