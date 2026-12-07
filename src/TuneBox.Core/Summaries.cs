namespace TuneBox.Core;

// A linha de "situação" que aparece no launcher, embaixo do cartão em foco.
public static class Summaries
{
    public static string Performance(MemoryStatus memory, double cpuPercent) =>
        $"RAM {Format.Percent(memory.UsedPercent)} · CPU {Format.Percent(cpuPercent)}";

    // O pior estado encontrado manda no resumo: em risco, depois desgaste, depois não informado.
    public static string Disks(IReadOnlyList<PhysicalDisk> disks)
    {
        if (disks.Count == 0) return "Nenhum disco informado pelo Windows";

        int Count(HealthState s) => disks.Count(d => d.Health == s);
        string Plural(int n) => n == 1 ? "1 disco" : $"{n} discos";

        if (Count(HealthState.AtRisk) is > 0 and var atRisk)
            return $"Atenção: {Plural(atRisk)} em risco";
        if (Count(HealthState.Warning) is > 0 and var warning)
            return $"Atenção: {Plural(warning)} com sinais de desgaste";
        if (Count(HealthState.Unknown) is > 0 and var unknown)
            return $"{Plural(disks.Count)}; saúde não informada em {unknown}";

        return disks.Count == 1 ? "1 disco, saudável" : $"{disks.Count} discos, todos saudáveis";
    }

    public static string Security(SecurityReport report)
    {
        List<string> problems = SecurityProblems(report);
        return problems.Count == 0
            ? "Antivírus e firewall ligados"
            : "Atenção: " + string.Join(" · ", problems);
    }

    public static bool SecurityNeedsAttention(SecurityReport report) => SecurityProblems(report).Count > 0;

    private static List<string> SecurityProblems(SecurityReport report)
    {
        var problems = new List<string>();

        // Antivírus: basta UM produto ligado e atualizado. Ter um segundo produto parado
        // ao lado (um verificador sob demanda, por exemplo) não é problema.
        if (report.Antivirus is null)
            problems.Add("antivírus não pôde ser lido");
        else if (report.Antivirus.Count == 0)
            problems.Add("nenhum antivírus registrado");
        else if (!report.Antivirus.Any(a => a.Enabled))
            problems.Add("antivírus desligado");
        else if (!report.Antivirus.Any(a => a.Enabled && a.UpToDate))
            problems.Add("antivírus desatualizado");

        if (report.Firewall is null)
        {
            problems.Add("firewall não pôde ser lido");
        }
        else
        {
            var off = report.Firewall.Where(p => !p.Enabled).Select(p => p.Name).ToList();
            if (off.Count > 0)
                problems.Add("firewall desligado em " + JoinNames(off));
        }

        return problems;
    }

    // Junta nomes como se fala: "A", "A e B", "A, B e C".
    private static string JoinNames(List<string> names) => names.Count <= 1
        ? string.Concat(names)
        : string.Join(", ", names.Take(names.Count - 1)) + " e " + names[^1];

    public static string Cleanup(long bytes) =>
        bytes == 0 ? "Nada para limpar agora" : $"{Format.Bytes(bytes)} podem ser liberados";

    public static string Startup(IReadOnlyList<StartupEntry> entries) => entries.Count(e => e.Enabled) switch
    {
        0 => "Nenhum programa abre junto com o Windows",
        1 => "1 programa abre junto com o Windows",
        var n => $"{n} programas abrem junto com o Windows",
    };

    // O perfil cujo alvo é igual ao estado atual; se nenhum for, os ajustes são "personalizados".
    public static string Profile(TuningState current, IReadOnlyCollection<Guid> existingPlans)
    {
        Profile? match = Tuning.Profiles.FirstOrDefault(p => Tuning.Target(p, current, existingPlans) == current);
        return match is null ? "Ajustes personalizados (nenhum dos perfis)" : "Perfil atual: " + match.Name;
    }
}
