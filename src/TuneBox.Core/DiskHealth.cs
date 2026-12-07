namespace TuneBox.Core;

public enum HealthState { Healthy, Warning, AtRisk, Unknown }

public enum DiskKind { Ssd, Hdd, Unknown }

// Um disco físico (a peça), diferente de uma unidade (C:, D:), que é uma divisão dentro dele.
public sealed record PhysicalDisk(string Model, DiskKind Kind, long SizeBytes, HealthState Health);

public static class DiskHealth
{
    // Código HealthStatus da classe MSFT_PhysicalDisk: 0 saudável, 1 aviso, 2 não saudável.
    // Qualquer outro valor (5 é o "desconhecido" oficial) é tratado como não informado.
    public static HealthState HealthFromCode(ushort code) => code switch
    {
        0 => HealthState.Healthy,
        1 => HealthState.Warning,
        2 => HealthState.AtRisk,
        _ => HealthState.Unknown,
    };

    // Código MediaType: 3 é HD (disco giratório), 4 é SSD.
    public static DiskKind KindFromCode(ushort mediaType) => mediaType switch
    {
        3 => DiskKind.Hdd,
        4 => DiskKind.Ssd,
        _ => DiskKind.Unknown,
    };

    public static string Label(HealthState state) => state switch
    {
        HealthState.Healthy => "Saudável",
        HealthState.Warning => "Atenção",
        HealthState.AtRisk => "Em risco",
        _ => "Não informado",
    };

    public static string Explain(HealthState state) => state switch
    {
        HealthState.Healthy => "O Windows não encontrou problemas neste disco.",
        HealthState.Warning => "O Windows encontrou sinais de desgaste. Faça uma cópia dos seus arquivos importantes e fique de olho.",
        HealthState.AtRisk => "Este disco pode falhar. Copie seus arquivos para outro lugar o quanto antes.",
        _ => "O Windows não informou a saúde deste disco. Isso é comum em discos externos e em alguns adaptadores.",
    };

    // Lê os discos físicos. Não precisa de administrador.
    // ponytail: só o estado geral que o Windows resume. Os números S.M.A.R.T. detalhados
    // (horas ligado, setores realocados) exigem administrador; avaliar na 1.0 se valem o UAC.
    public static IReadOnlyList<PhysicalDisk> Read() =>
        Wmi.Query(@"root\Microsoft\Windows\Storage",
            "SELECT FriendlyName, MediaType, HealthStatus, Size FROM MSFT_PhysicalDisk",
            row => new PhysicalDisk(
                Model: (row["FriendlyName"] as string ?? "Disco").Trim(),
                Kind: KindFromCode(Convert.ToUInt16(row["MediaType"] ?? 0)),
                SizeBytes: Convert.ToInt64(row["Size"] ?? 0),
                Health: HealthFromCode(Convert.ToUInt16(row["HealthStatus"] ?? 5))));
}
