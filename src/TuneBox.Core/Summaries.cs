namespace TuneBox.Core;

// A linha de "situação" que aparece no launcher, embaixo do cartão em foco.
public static class Summaries
{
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

    // O espaço livre do disco onde o Windows está (é o que costuma encher). windowsFolder é a
    // pasta do Windows ("C:\Windows"); o disco dela é o que começa igual ("C:\").
    public static string Space(IReadOnlyList<DriveSpace> drives, string windowsFolder)
    {
        DriveSpace? system = drives.FirstOrDefault(d =>
            windowsFolder.StartsWith(d.Name, StringComparison.OrdinalIgnoreCase));
        return system is null
            ? "Abra para ver o que ocupa espaço"
            : $"{system.Name.TrimEnd('\\')} {Format.Bytes(system.FreeBytes)} livres de {Format.Bytes(system.TotalBytes)}";
    }

    // O perfil cujo alvo é igual ao estado atual; se nenhum for, os ajustes são "personalizados".
    public static string Profile(TuningState current, IReadOnlyCollection<Guid> existingPlans,
        TuningState? custom = null)
    {
        Profile? match = Tuning.Profiles.FirstOrDefault(p => Tuning.Target(p, current, existingPlans) == current);
        if (match is not null) return "Perfil atual: " + match.Name;

        // "custom" é o perfil personalizado que o usuário guardou (null = não guardou nenhum).
        return custom is not null && Tuning.Target(custom, current, existingPlans) == current
            ? "Perfil atual: Personalizado"
            : "Ajustes personalizados (nenhum dos perfis)";
    }

    // Quantos dos ajustes de privacidade estão ligados.
    // 2.0: o DNS da primeira placa conectada: automático, um dos serviços da lista ou um fixo qualquer.
    public static string Dns(IReadOnlyList<DnsSetting> adapters)
    {
        if (adapters.Count == 0) return "Nenhuma placa de rede conectada";
        string[] servers = Network.SplitServers(adapters[0].V4);
        if (servers.Length == 0) return "DNS automático (o da sua rede)";
        DnsProvider? known = Network.Providers.FirstOrDefault(p => p.V4[0] == servers[0]);
        return known is not null ? "DNS: " + known.Name : "DNS fixo: " + string.Join(", ", servers);
    }

    // 2.0: quantos ajustes da tela Aparência e uso estão ligados.
    public static string Appearance(int on) => on switch
    {
        0 => "Nenhum ajuste de aparência ligado",
        1 => "1 ajuste de aparência ligado",
        _ => $"{on} ajustes de aparência ligados",
    };

    public static string Privacy(int total, int on) =>
        on == 0 ? $"{total} ajustes de privacidade, todos desligados"
        : on == total ? $"{total} ajustes de privacidade, todos ligados"
        : $"{on} de {total} ajustes de privacidade ligados";
}
