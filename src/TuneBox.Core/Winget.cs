using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace TuneBox.Core;

// Um aplicativo com versão nova disponível, como o winget informa.
public sealed record AppUpgrade(string Name, string Id, string Current, string Available);

// O que a listagem devolve: os apps achados e o código de saída do winget (0 = deu certo).
public sealed record WingetList(IReadOnlyList<AppUpgrade> Apps, int ExitCode);

// Conversa com o winget, o instalador de pacotes que já vem no Windows 11.
// O winget é um programa de linha de comando: nós o iniciamos, lemos o texto que ele escreve
// e interpretamos esse texto.
public static partial class Winget
{
    // Caminho completo, como manda o plano: nunca "winget" solto, para o Windows não sair
    // procurando um programa com esse nome em outras pastas.
    public static string ExePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Microsoft", "WindowsApps", "winget.exe");

    public static bool IsInstalled => File.Exists(ExePath);

    // Só a fonte "winget" (catálogo comunitário). A fonte da Microsoft Store exigiria aceitar um
    // contrato em nome do usuário. "--disable-interactivity" impede o winget de ficar esperando
    // uma resposta digitada que ninguém vai dar.
    public static string[] ListArguments => ["upgrade", "--source", "winget", "--disable-interactivity"];

    // Um app por vez, pelo identificador exato. O identificador veio de um texto que lemos, então
    // é conferido antes: se não tiver cara de identificador, a função se recusa (ArgumentException).
    public static string[] UpgradeArguments(string id) => IsValidId(id)
        ? ["upgrade", "--id", id, "--exact", "--source", "winget", "--silent",
           "--accept-package-agreements", "--disable-interactivity"]
        : throw new ArgumentException("Identificador de aplicativo inválido.", nameof(id));

    // Identificador do winget: começa com letra ou número e segue com letras, números, ponto,
    // "+", "_" ou hífen. Não pode começar com hífen (seria lido como uma opção) nem ter espaço.
    // [GeneratedRegex] faz o compilador montar a expressão regular já na compilação.
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9.+_-]{1,127}$")]
    private static partial Regex IdPattern();

    public static bool IsValidId(string id) => IdPattern().IsMatch(id);

    [GeneratedRegex(@"\S+")]
    private static partial Regex Word();

    // Lê a tabela que "winget upgrade" escreve. Exemplo:
    //   Name            Id        Version  Available
    //   --------------------------------------------
    //   Git             Git.Git   2.45.0   2.47.1
    //   1 upgrades available.
    // As colunas são achadas pela POSIÇÃO de cada palavra do cabeçalho, não pelo nome: assim
    // funciona com o Windows em qualquer idioma. Linha que não encaixa na tabela é ignorada.
    public static IReadOnlyList<AppUpgrade> ParseUpgrades(string output)
    {
        // O winget pode desenhar uma animação usando "\r" (voltar ao começo da linha).
        // De cada linha, vale só o que vem depois do último "\r".
        string[] lines = output.Split('\n').Select(line =>
        {
            line = line.TrimEnd('\r');
            int cr = line.LastIndexOf('\r');
            return cr >= 0 ? line[(cr + 1)..] : line;
        }).ToArray();

        // A linha só de traços separa o cabeçalho (logo acima) dos dados (logo abaixo).
        int dashes = Array.FindIndex(lines, l => l.Trim().Length >= 3 && l.Trim().All(c => c == '-'));
        if (dashes < 1) return [];

        int[] starts = Word().Matches(lines[dashes - 1]).Select(m => m.Index).ToArray();
        if (starts.Length < 4) return []; // esperado: nome, id, versão, disponível (e talvez origem)

        var upgrades = new List<AppUpgrade>();
        foreach (string line in lines.Skip(dashes + 1))
        {
            if (string.IsNullOrWhiteSpace(line)) break;   // linha em branco: a primeira tabela acabou
            if (line.Length <= starts[3]) continue;        // curta demais para ter as quatro colunas
            // Antes de cada coluna tem de haver um espaço; senão o texto da coluna anterior
            // "invadiu" esta e as posições não valem para esta linha.
            if (starts.Skip(1).Take(3).Any(s => !char.IsWhiteSpace(line[s - 1]))) continue;

            // Recorta a coluna i: do começo dela até o começo da próxima (ou o fim da linha).
            string Cell(int i)
            {
                int end = i + 1 < starts.Length ? Math.Min(starts[i + 1], line.Length) : line.Length;
                return line[starts[i]..end].Trim();
            }

            string id = Cell(1);
            if (IsValidId(id))
                upgrades.Add(new AppUpgrade(Cell(0), id, Cell(2), Cell(3)));
        }
        return upgrades;
    }

    public static string DescribeExit(int code) => code == 0
        ? "Atualizado."
        : $"O winget não concluiu a atualização (código 0x{code:X8}).";

    // ---------- Chamadas de verdade ----------

    // Pergunta ao winget quais apps têm versão nova. Usa a internet. Não altera nada.
    public static async Task<WingetList> ListAsync(CancellationToken ct = default)
    {
        (int exit, string output) = await RunAsync(ListArguments, ct);
        return new WingetList(ParseUpgrades(output), exit);
    }

    // Atualiza um app e devolve o código de saída do winget. Altera o PC.
    // Sem cancelamento de propósito: interromper um instalador no meio pode deixar o app quebrado.
    public static async Task<int> UpgradeAsync(AppUpgrade app) =>
        (await RunAsync(UpgradeArguments(app.Id), CancellationToken.None)).Exit;

    private static async Task<(int Exit, string Output)> RunAsync(string[] arguments, CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo(ExePath)
        {
            RedirectStandardOutput = true,          // queremos ler o que ele escreve
            UseShellExecute = false,                // inicia o programa direto, sem passar pelo shell
            CreateNoWindow = true,                  // sem janela preta piscando
            StandardOutputEncoding = Encoding.UTF8, // o winget escreve em UTF-8 (acentos)
        };
        // ArgumentList entrega cada argumento separado ao programa: não existe "linha de comando"
        // para alguém injetar um comando a mais.
        foreach (string argument in arguments) startInfo.ArgumentList.Add(argument);

        using Process process = Process.Start(startInfo)!;
        string output = await process.StandardOutput.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        return (process.ExitCode, output);
    }
}
