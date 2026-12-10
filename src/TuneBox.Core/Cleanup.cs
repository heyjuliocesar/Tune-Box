namespace TuneBox.Core;

// O resultado de uma varredura: quantos arquivos, quantos bytes e quantos itens foram pulados
// (em uso ou sem permissão). "record struct" é um struct de C com igualdade e texto prontos.
public readonly record struct SweepResult(int Files, long Bytes, int Skipped)
{
    public static SweepResult operator +(SweepResult a, SweepResult b) =>
        new(a.Files + b.Files, a.Bytes + b.Bytes, a.Skipped + b.Skipped);
}

// Uma pasta que o TuneBox sabe limpar, ligada à ação do catálogo que a descreve.
//   Pattern: quais itens do primeiro nível da pasta entram ("*" = todos). Dentro de uma pasta que
//            passou no filtro, entra tudo.
//   Age: só entra o que não é mexido há mais que isto. null = o padrão de 24 horas.
public sealed record CleanupTarget(string ActionId, string Folder, string Pattern = "*", TimeSpan? Age = null)
{
    public TimeSpan MinAge => Age ?? Cleanup.MinAge;
}

public static class Cleanup
{
    // Só é apagado o que não é mexido há mais tempo que isto. Programas abertos costumam estar
    // usando os arquivos recentes; os antigos são sobras.
    public static readonly TimeSpan MinAge = TimeSpan.FromHours(24);

    public const string UserTemp = "limpeza.temp-usuario";
    public const string CrashDumps = "limpeza.despejos";
    public const string ShaderCache = "limpeza.cache-directx";
    public const string WindowsTemp = "limpeza.temp-windows";
    public const string Thumbnails = "limpeza.miniaturas";              // 1.7
    public const string ErrorReports = "limpeza.relatorios-erro";       // 1.7, administrador
    public const string UpdateCache = "limpeza.cache-windows-update";   // 1.7, administrador

    // As pastas são montadas aqui, a partir das pastas padrão do Windows. De propósito não usamos
    // a variável de ambiente TEMP: ela pode ser trocada por qualquer programa (até para "C:\").
    public static IReadOnlyList<CleanupTarget> Targets { get; } =
    [
        new(UserTemp, Path.Combine(Local, "Temp")),
        new(CrashDumps, Path.Combine(Local, "CrashDumps")),
        new(ShaderCache, Path.Combine(Local, "D3DSCache")),
        new(WindowsTemp, Path.Combine(Windows, "Temp")),
        // As miniaturas que o Explorador guarda das fotos e vídeos. Ele as refaz sozinho, então não
        // precisam esperar 24 horas; a que está em uso é pulada. O cache de ícones (iconcache) fica.
        new(Thumbnails, Path.Combine(Local, @"Microsoft\Windows\Explorer"), "thumbcache_*.db", TimeSpan.Zero),
        // Os relatórios de erro já enviados (ReportArchive) ou na fila (ReportQueue). As outras
        // pastas do WER, como a de configuração, ficam.
        new(ErrorReports, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            @"Microsoft\Windows\WER"), "Report*"),
        // Os arquivos que o Windows Update baixou. O serviço não é parado: o que ele estiver usando
        // é pulado, e o que faltar ele baixa de novo.
        new(UpdateCache, Path.Combine(Windows, @"SoftwareDistribution\Download")),
    ];

    private static string Windows => Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    // Percorre a pasta "root" e tudo dentro dela. Com delete = false só mede; com true, apaga.
    // É a MESMA função nos dois casos, para a prévia mostrar exatamente o que a limpeza faria.
    //   cutoffUtc: só entra o que foi mexido pela última vez antes deste instante.
    //   ct: "ficha de cancelamento"; quando o usuário clica Cancelar, a varredura para.
    //   pattern: o filtro do primeiro nível ("*" = tudo). As subpastas são varridas inteiras.
    //   realRoot: com delete = true, o caminho real da pasta (SafePath.RealFolder); só se apaga o
    //   que continua dentro dele, mesmo que alguém troque uma subpasta por um atalho no meio.
    public static SweepResult Sweep(string root, DateTime cutoffUtc, bool delete, CancellationToken ct = default,
        string pattern = "*", string? realRoot = null)
    {
        // Na primeira chamada, descobre o caminho real. Se a própria pasta passar por um atalho (o
        // Temp da conta trocado por uma junção, por exemplo), é null e nada é apagado.
        if (delete && (realRoot ??= SafePath.RealFolder(root)) is null)
            return Directory.Exists(root) ? new SweepResult(0, 0, 1) : new SweepResult();
        var total = new SweepResult();
        IEnumerable<FileSystemInfo> items;
        try
        {
            // ToList lê a lista inteira antes: apagar durante a leitura confundiria a enumeração.
            items = new DirectoryInfo(root).EnumerateFileSystemInfos(pattern).ToList();
        }
        catch (DirectoryNotFoundException) { return total; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return total with { Skipped = 1 }; // pasta que não deu para abrir conta como um item pulado
        }

        foreach (FileSystemInfo item in items)
        {
            if (ct.IsCancellationRequested) break;

            // Atalho de pasta (junção ou link simbólico): não entra e não apaga. Se entrasse, uma
            // junção apontando para Documentos faria o TuneBox apagar Documentos.
            if (item.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;

            if (item is DirectoryInfo dir)
            {
                // A data da pasta é lida ANTES de mexer dentro dela, porque apagar arquivos a atualiza.
                bool old = dir.LastWriteTimeUtc < cutoffUtc;
                total += Sweep(dir.FullName, cutoffUtc, delete, ct, realRoot: realRoot);
                if (delete && old && !ct.IsCancellationRequested)
                {
                    // Só apaga pasta vazia; se sobrou algo, falha e fica.
                    SafePath.DeleteInside(dir.FullName, realRoot!, directory: true);
                }
            }
            else if (item is FileInfo file && file.LastWriteTimeUtc < cutoffUtc)
            {
                long size = file.Length;
                try
                {
                    if (delete && !SafePath.DeleteInside(file.FullName, realRoot!, directory: false))
                        throw new IOException(); // em uso, protegido ou fora da pasta: conta como pulado
                    total += new SweepResult(1, size, 0);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    total += new SweepResult(0, 0, 1); // em uso ou protegido: fica onde está
                }
            }
        }
        return total;
    }

    // Limpa um alvo e grava o resultado no histórico. Usada pelo App (ações do usuário) e pelo
    // ajudante (ação de administrador); só muda o arquivo de histórico.
    public static SweepResult Run(CleanupTarget target, string historyPath, DateTime nowUtc, CancellationToken ct = default)
    {
        SweepResult result = Sweep(target.Folder, nowUtc - target.MinAge, delete: true, ct, target.Pattern);
        ActionCatalog.TryGet(target.ActionId, out CatalogAction? action);
        History.Append(historyPath, HistoryEntry.New(target.ActionId,
            "Limpeza: " + (action?.Name ?? target.ActionId), Describe(result)));
        return result;
    }

    // Mede um alvo sem apagar nada: a mesma varredura da limpeza, com delete = false.
    public static SweepResult Measure(CleanupTarget target, DateTime nowUtc, CancellationToken ct = default) =>
        Sweep(target.Folder, nowUtc - target.MinAge, delete: false, ct, target.Pattern);

    // O que roda, como administrador, para as limpezas de pastas do sistema. Devolve um código de saída.
    internal static int RunElevated(string actionId)
    {
        CleanupTarget target = Targets.Single(t => t.ActionId == actionId);
        History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);
        Run(target, History.MachinePath, DateTime.UtcNow);
        return AdminCode.Done;
    }

    public static string Describe(SweepResult r)
    {
        string kept = r.Skipped switch
        {
            0 => "",
            1 => " 1 item em uso foi mantido.",
            _ => $" {Format.Count(r.Skipped)} itens em uso foram mantidos.",
        };
        if (r.Files == 0)
            return r.Skipped == 0 ? "Nada para apagar." : "Nada foi apagado." + kept;

        string files = r.Files == 1 ? "1 arquivo" : $"{Format.Count(r.Files)} arquivos";
        return $"Apagou {files} ({Format.Bytes(r.Bytes)})." + kept;
    }
}
