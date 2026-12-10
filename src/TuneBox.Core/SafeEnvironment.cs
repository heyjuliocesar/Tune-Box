namespace TuneBox.Core;

// Segunda revisão de segurança (R2-1). O .NET e o Windows App SDK obedecem a variáveis de
// ambiente que mandam carregar uma DLL de fora (DOTNET_STARTUP_HOOKS, o "profiler"
// CORECLR_PROFILER_PATH) ou gravar um arquivo onde elas mandarem (rastreamento, despejo de
// memória). Qualquer programa da conta grava essas variáveis em HKCU\Environment, e o processo
// administrador recebe o ambiente de quem o abriu. Elas são lidas ANTES do nosso código rodar,
// então a defesa é não deixá-las chegar: o app limpa o próprio ambiente antes de pedir
// administrador e, se mesmo assim abrir como administrador com uma delas, não continua.
public static class SafeEnvironment
{
    // Os prefixos das variáveis lidas pelo .NET (DOTNET_ e o antigo COMPlus_), pelo carregador do
    // .NET (COREHOST_), pelo profiler (CORECLR_ e COR_) e pelo Windows App SDK.
    private static readonly string[] RuntimePrefixes =
        ["DOTNET_", "COMPlus_", "CORECLR_", "COREHOST_", "COR_", "MICROSOFT_WINDOWSAPPRUNTIME_"];

    // As do comando "dotnet" (o SDK), que o app não lê. O Júlio tem DOTNET_CLI_TELEMETRY_OPTOUT.
    // As MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY* o Windows App SDK do próprio app grava ao abrir,
    // antes do nosso código, por cima do valor que viesse de fora: não dá para usá-las num ataque.
    private static readonly string[] Harmless =
        ["DOTNET_CLI_", "DOTNET_NOLOGO", "DOTNET_SKIP_FIRST_TIME_EXPERIENCE", "MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY"];

    private static bool IsRuntime(string name) =>
        RuntimePrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    // As variáveis presentes que podem mudar o que o .NET carrega ou grava. Não dá para listar uma
    // a uma (são centenas de ajustes); vale tudo o que tem os prefixos, menos as do SDK.
    public static IReadOnlyList<string> Suspicious(IReadOnlyDictionary<string, string> environment) =>
        environment.Keys.Where(n => IsRuntime(n) && !Harmless.Any(h => n.StartsWith(h, StringComparison.OrdinalIgnoreCase)))
            .Order(StringComparer.OrdinalIgnoreCase).ToList();

    // O que mudar no próprio ambiente antes de pedir administrador (o processo novo herda):
    // null = apagar. Sai tudo o que é do .NET, e o PATH vira o do PC inteiro, sem as pastas da
    // conta (onde o Windows procuraria uma DLL que não achou na pasta do app nem no sistema).
    public static IReadOnlyDictionary<string, string?> ForElevation(IReadOnlyDictionary<string, string> environment, string machinePath)
    {
        var changes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in environment.Keys.Where(IsRuntime)) changes[name] = null;
        changes["PATH"] = machinePath;
        return changes;
    }

    // O ambiente deste processo, como dicionário.
    public static IReadOnlyDictionary<string, string> Current() =>
        Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string?)e.Value ?? "", StringComparer.OrdinalIgnoreCase);

    // As variáveis gravadas numa chave do registro (nome -> valor, sem expandir %...%).
    public static IReadOnlyDictionary<string, string> ReadKey(Microsoft.Win32.RegistryKey? key) =>
        key?.GetValueNames().Where(n => n.Length > 0).ToDictionary(n => n,
            n => key.GetValue(n, "", Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString() ?? "",
            StringComparer.OrdinalIgnoreCase) ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    // O que a conta grava para os processos dela, inclusive o administrador que o Windows abre:
    // HKCU\Environment e HKCU\Volatile Environment, mais o ambiente deste processo.
    public static IReadOnlyList<string> SuspiciousForElevation()
    {
        using var user = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Environment");
        using var volatileEnv = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Volatile Environment");
        var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in new[] { Current(), ReadKey(user), ReadKey(volatileEnv) })
            foreach ((string name, string value) in source) all[name] = value;
        return Suspicious(all);
    }

    // Aplica ForElevation neste processo (chamado logo antes de se reabrir como administrador).
    public static void CleanForElevation()
    {
        string machinePath = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine) ?? "";
        foreach ((string name, string? value) in ForElevation(Current(), machinePath))
            Environment.SetEnvironmentVariable(name, value);
    }
}
