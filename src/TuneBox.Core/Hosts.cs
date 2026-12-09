using System.Net;
using System.Text.RegularExpressions;

namespace TuneBox.Core;

// 2.0: o arquivo hosts, a lista em que o Windows olha antes de perguntar ao DNS. Cada linha é
// "endereço nome [nome...]", um comentário (#) ou nada. Gravar pede administrador.
public static partial class Hosts
{
    public const string SaveActionId = "rede.hosts-salvar";
    public const int MaxChars = 256 * 1024;

    public static string FilePath { get; } = Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");

    // A pasta das cópias feitas antes de gravar.
    public static string BackupFolder { get; } = Path.Combine(Path.GetDirectoryName(History.UserPath)!, "hosts");

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex HostName();

    // Os números das linhas que não são de hosts (1 = a primeira). Lista vazia = texto bom.
    public static IReadOnlyList<int> Validate(string text)
    {
        var bad = new List<int>();
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash];
            string[] parts = line.Split([' ', '\t', '\r'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue; // vazia ou só comentário
            bool ok = parts.Length >= 2 && IPAddress.TryParse(parts[0], out _) && parts.Skip(1).All(HostName().IsMatch);
            if (!ok) bad.Add(i + 1);
        }
        return bad;
    }

    // Grava o texto, só se todo ele for válido. O arquivo de antes só é trocado no fim.
    public static void Save(string path, string text)
    {
        if (text.Length > MaxChars || text.Contains('\0') || Validate(text).Count > 0)
            throw new InvalidDataException("O texto do hosts tem linhas inválidas; nada foi gravado.");
        File.WriteAllText(path, text);
    }

    // O texto a gravar. A tela põe aqui e logo chama RunAdmin(SaveActionId); a ação lê uma vez e
    // esvazia. São só dados, conferidos linha por linha; o caminho é fixo.
    public static string? Pending { get; set; }

    public static int RunSaveElevated()
    {
        string text = Pending ?? throw new InvalidDataException("Nada a gravar.");
        Pending = null;
        Save(FilePath, text);
        return AdminCode.Done;
    }

    internal static CatalogAction CatalogAction() => new(SaveActionId, "Gravar o arquivo hosts",
        "Grava a lista de endereços que o Windows consulta antes do DNS. Serve para bloquear um site ou apontar um nome para outro endereço.",
        @"Troca o conteúdo de C:\Windows\System32\drivers\etc\hosts pelo texto da tela. Antes, o TuneBox guarda uma cópia do arquivo em %LocalAppData%\TuneBox\hosts. Pede administrador.",
        Risk.Caution, Evidence.Plausible, RequiresAdmin: true, Reversible: true,
        "Use Desfazer no Histórico: o arquivo volta ao texto de antes. A cópia também fica na pasta hosts do TuneBox.",
        RunSaveElevated);
}
