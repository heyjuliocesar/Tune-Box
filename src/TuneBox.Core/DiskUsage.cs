namespace TuneBox.Core;

// Uma linha da tela Espaço: uma subpasta (ou os arquivos soltos do lugar) e quanto ela ocupa.
//   IsFolder = dá para entrar nela (a linha dos arquivos soltos não é pasta).
//   Denied   = o Windows não deixou ler a pasta, ou alguma pasta dentro dela: o número mostrado
//              é só o que deu para somar.
public sealed record FolderSize(string Name, string Path, long Bytes, int Files, bool IsFolder, bool Denied);

// Mede quanto cada subpasta de um lugar ocupa. Só lê: nada aqui apaga ou muda arquivo.
public static class DiskUsage
{
    public const string LooseFiles = "(arquivos soltos nesta pasta)";

    // O Windows marca com este bit o arquivo que só será baixado quando alguém abrir
    // (FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS, do <winnt.h>); o .NET não tem nome para ele.
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;

    // Devolve uma linha por subpasta de "root", mais uma para os arquivos soltos (se houver),
    // da maior para a menor.
    //   ct: quando o usuário cancela, a contagem para e volta o que já estava pronto.
    //   onItem: chamada a cada linha que fica pronta, para a tela ir mostrando.
    // Lança DirectoryNotFoundException ou UnauthorizedAccessException se "root" não abrir.
    public static IReadOnlyList<FolderSize> Measure(string root, CancellationToken ct = default,
        Action<FolderSize>? onItem = null)
    {
        var lines = new List<FolderSize>();
        void Add(FolderSize line)
        {
            lines.Add(line);
            onItem?.Invoke(line);
        }

        long looseBytes = 0;
        int looseFiles = 0;
        foreach (FileSystemInfo item in new DirectoryInfo(root).EnumerateFileSystemInfos())
        {
            if (ct.IsCancellationRequested) break;

            if (item is DirectoryInfo dir)
            {
                if (IsLink(dir)) continue;
                (long bytes, int files, bool denied) = Size(dir, ct);
                // Cancelada no meio, a soma desta pasta está incompleta: não vira linha.
                if (!ct.IsCancellationRequested) Add(new FolderSize(dir.Name, dir.FullName, bytes, files, true, denied));
            }
            else if (item is FileInfo file && IsOnDisk(file))
            {
                looseBytes += file.Length;
                looseFiles++;
            }
        }
        if (looseFiles > 0 && !ct.IsCancellationRequested)
            Add(new FolderSize(LooseFiles, root, looseBytes, looseFiles, false, false));

        return lines.OrderByDescending(l => l.Bytes).ThenBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Soma tudo o que há dentro de uma pasta, em qualquer profundidade (a função chama a si mesma
    // para cada subpasta).
    // ponytail: soma o tamanho dos arquivos, não o espaço arredondado que cada um ocupa no disco,
    // e conta duas vezes um arquivo com dois nomes (hard link). Trocar por GetCompressedFileSize
    // se a diferença para o Explorador incomodar.
    private static (long Bytes, int Files, bool Denied) Size(DirectoryInfo folder, CancellationToken ct)
    {
        long bytes = 0;
        int files = 0;
        bool denied = false;
        try
        {
            foreach (FileSystemInfo item in folder.EnumerateFileSystemInfos())
            {
                if (ct.IsCancellationRequested) break;

                if (item is DirectoryInfo dir)
                {
                    if (IsLink(dir)) continue;
                    (long b, int f, bool d) = Size(dir, ct);
                    bytes += b;
                    files += f;
                    denied |= d;
                }
                else if (item is FileInfo file && IsOnDisk(file))
                {
                    bytes += file.Length; // já veio junto com a listagem: não consulta o disco de novo
                    files++;
                }
            }
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)
        {
            denied = true; // pasta protegida ou que sumiu no meio: fica o que deu para somar
        }
        return (bytes, files, denied);
    }

    // Atalho de pasta (junção ou link simbólico): aponta para outro lugar, então não entramos.
    // Só pergunta o destino (LinkTarget, que consulta o disco) quando a pasta tem a marca de
    // "ponto de nova análise"; as pastas do OneDrive têm a marca, mas não têm destino, e contam.
    private static bool IsLink(DirectoryInfo dir) =>
        dir.Attributes.HasFlag(FileAttributes.ReparsePoint) && dir.LinkTarget is not null;

    // Arquivo que está só na nuvem aparece na pasta, mas não ocupa o disco.
    private static bool IsOnDisk(FileInfo file) =>
        (file.Attributes & (FileAttributes.Offline | RecallOnDataAccess)) == 0;
}
