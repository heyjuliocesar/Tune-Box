namespace TuneBox.Core;

// 2.0, na tela Drivers: cópia de segurança dos drivers de terceiros (os que não vieram com o
// Windows), pelo pnputil, o programa do próprio Windows. Nada é baixado.
// A ação de administrador exporta para uma pasta FIXA; a tela copia de lá para a pasta que o
// usuário escolheu. Assim nenhum caminho vindo de fora chega à ação de administrador.
public static class DriverBackup
{
    public const string ActionId = "drivers.backup";

    public static string StagingFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TuneBox", "drivers-exportados");

    public static SystemCommand ExportCommand { get; } =
        new(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), ["/export-driver", "*", StagingFolder]);

    // Quantos pacotes (pastas com um .inf) e quantos bytes há na pasta.
    public static (int Packages, long Bytes) Count(string folder)
    {
        if (!Directory.Exists(folder)) return (0, 0);
        int packages = Directory.GetFiles(folder, "*.inf", SearchOption.AllDirectories)
            .Select(Path.GetDirectoryName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        long bytes = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        return (packages, bytes);
    }

    // Os pacotes de terceiros instalados: o Windows dá a cada um um arquivo oemN.inf na pasta INF.
    public static int InstalledPackages(string infFolder) =>
        Directory.Exists(infFolder) ? Directory.GetFiles(infFolder, "oem*.inf").Count(f => f.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)) : 0;

    public static int InstalledPackages() =>
        InstalledPackages(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF"));

    public static void CopyTree(string from, string to)
    {
        foreach (string dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }

    // A conferência: a cópia tem um pacote para cada driver de terceiros instalado?
    public static (bool Ok, string Text) Verdict(int copied, int installed, long bytes) =>
        installed == 0 ? (true, "Este PC não tem drivers de terceiros: não há o que copiar.")
        : copied >= installed ? (true, $"Os {installed} pacotes de driver foram copiados ({Format.Bytes(bytes)}).")
        : (false, $"Faltaram {installed - copied} de {installed} pacotes: o Windows não deixou exportar alguns. Os {copied} copiados estão na pasta.");

    // Revisão de segurança: C:\ProgramData deixa a conta comum criar pastas. Antes de exportar, a
    // pasta mãe (C:\ProgramData\TuneBox) é trancada (ProtectFolder recusa se ela for um atalho), e
    // a exportação começa vazia: ninguém sem administrador troca os drivers antes da cópia.
    public static void PrepareStaging(string staging)
    {
        History.ProtectFolder(Path.GetDirectoryName(staging)!);
        if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); // só a exportação de agora
        Directory.CreateDirectory(staging);
    }

    private static int RunElevated()
    {
        PrepareStaging(StagingFolder);
        Network.Run([ExportCommand]);
        return AdminCode.Done;
    }

    internal static CatalogAction CatalogAction() => new(ActionId, "Copiar os drivers",
        "Guarda uma cópia dos drivers que não vieram com o Windows (vídeo, som, rede, placa-mãe), para reinstalar depois de formatar ou se um driver novo der problema.",
        "O pnputil, do próprio Windows, exporta os drivers de terceiros instalados; depois o TuneBox copia para a pasta que você escolher. Só cria arquivos: nenhum driver é instalado, removido ou baixado. Pede administrador.",
        Risk.Safe, Evidence.Measured, RequiresAdmin: true, Reversible: true,
        "Não há o que desfazer no PC. Para tirar a cópia, apague a pasta.",
        RunElevated);
}
