using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace TuneBox.Core;

// Um aplicativo com versão nova disponível, como o winget informa.
public sealed record AppUpgrade(string Name, string Id, string Current, string Available);

// O que a listagem devolve: os apps achados e o código de saída do winget (0 = deu certo).
// Um aplicativo instalado que o winget conhece.
public sealed record InstalledApp(string Name, string Id, string Version);

// O que a listagem de instalados devolve: os apps que dá para desinstalar e o código de saída.
public sealed record WingetInstalled(IReadOnlyList<InstalledApp> Apps, int ExitCode);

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
           "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"]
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
    public static IReadOnlyList<AppUpgrade> ParseUpgrades(string output) => ParseTable(output, columns: 4)
        .Select(c => new AppUpgrade(c[0], c[1], c[2], c[3]))
        .ToList();

    // Lê a tabela de "winget list": a mesma forma, mas a coluna da versão nova pode faltar
    // (na linha, ou na tabela inteira quando nenhum app tem versão nova).
    public static IReadOnlyList<InstalledApp> ParseInstalled(string output) => ParseTable(output, columns: 3)
        .Select(c => new InstalledApp(c[0], c[1], c[2]))
        .ToList();

    // O leitor das tabelas do winget. Devolve, de cada linha boa, o texto das primeiras "columns"
    // colunas (nome, identificador, versão e, se pedida, versão nova). Linha que não tem todas
    // elas, ou cujo identificador não tem cara de identificador, é ignorada.
    private static List<string[]> ParseTable(string output, int columns)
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
        if (starts.Length < columns) return [];

        var rows = new List<string[]>();
        foreach (string line in lines.Skip(dashes + 1))
        {
            if (string.IsNullOrWhiteSpace(line)) break;        // linha em branco: a primeira tabela acabou
            if (line.Length <= starts[columns - 1]) continue;  // curta demais para ter todas as colunas
            // Antes de cada coluna tem de haver um espaço; senão o texto da coluna anterior
            // "invadiu" esta e as posições não valem para esta linha.
            if (starts.Skip(1).Take(columns - 1).Any(s => !char.IsWhiteSpace(line[s - 1]))) continue;

            // Recorta a coluna i: do começo dela até o começo da próxima (ou o fim da linha).
            string Cell(int i)
            {
                int end = i + 1 < starts.Length ? Math.Min(starts[i + 1], line.Length) : line.Length;
                return line[starts[i]..end].Trim();
            }

            string[] cells = Enumerable.Range(0, columns).Select(Cell).ToArray();
            if (IsValidId(cells[1]) && cells[columns - 1].Length > 0)
                rows.Add(cells);
        }
        return rows;
    }

    // Peças que outros programas usam para funcionar (e o próprio winget). Tirar uma delas quebra
    // programas que nem aparecem na lista, então o TuneBox não oferece desinstalar.
    private static readonly string[] SharedPrefixes =
    [
        "Microsoft.VCRedist.", "Microsoft.VCLibs.", "Microsoft.DotNet.", "Microsoft.WindowsAppRuntime.",
        "Microsoft.UI.Xaml.", "Microsoft.XNARedist",
    ];
    private static readonly string[] SharedIds =
        ["Microsoft.DirectX", "Microsoft.EdgeWebView2Runtime", "Microsoft.AppInstaller", "Microsoft.Edge"];

    public static bool IsSharedComponent(string id) =>
        SharedPrefixes.Any(p => id.StartsWith(p, StringComparison.OrdinalIgnoreCase))
        || SharedIds.Contains(id, StringComparer.OrdinalIgnoreCase);

    // O que a tela Desinstalar oferece, em ordem alfabética: fora as peças compartilhadas e os
    // identificadores com mais de uma versão instalada (o winget não saberia qual das duas tirar).
    public static IReadOnlyList<InstalledApp> Uninstallable(IEnumerable<InstalledApp> apps) => apps
        .Where(a => !IsSharedComponent(a.Id))
        .GroupBy(a => a.Id, StringComparer.OrdinalIgnoreCase)
        .Where(g => g.Count() == 1)
        .Select(g => g.Single())
        .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    // Um app por vez, pelo identificador exato e conferido, como na atualização.
    public static string[] UninstallArguments(string id) => IsValidId(id)
        ? ["uninstall", "--id", id, "--exact", "--source", "winget", "--silent", "--disable-interactivity"]
        : throw new ArgumentException("Identificador de aplicativo inválido.", nameof(id));

    public static string DescribeUninstall(int code) => code == 0
        ? "Desinstalado."
        : $"O winget não concluiu a desinstalação (código 0x{code:X8}).";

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

    // 2.0: instala um componente de jogos pelo identificador (conferido em InstallArguments).
    public static async Task<int> InstallAsync(string id) =>
        (await RunAsync(GameComponents.InstallArguments(id), CancellationToken.None)).Exit;

    public static Task<int> InstallUnelevatedAsync(string id) =>
        RunUnelevatedAsync(GameComponents.InstallArguments(id), TimeSpan.FromMinutes(30));

    // Pergunta ao winget o que está instalado e ele conhece. Não altera nada.
    public static async Task<WingetInstalled> InstalledAsync(CancellationToken ct = default)
    {
        (int exit, string output) = await RunAsync(["list", "--source", "winget", "--disable-interactivity"], ct);
        return new WingetInstalled(Uninstallable(ParseInstalled(output)), exit);
    }

    // Desinstala um app e devolve o código de saída do winget. Altera o PC e não tem volta.
    // Sem cancelamento, pelo mesmo motivo da atualização.
    public static async Task<int> UninstallAsync(InstalledApp app) =>
        (await RunAsync(UninstallArguments(app.Id), CancellationToken.None)).Exit;

    // ---------- Rodar sem administrador, com o TuneBox como administrador (1.5) ----------

    // Decide se a rodada chama o winget pela conta comum. Só faz sentido com o app como
    // administrador da MESMA conta de quem está no PC: com outra conta, a área de trabalho não
    // grava na pasta temporária do administrador (a espera ia até o limite de 30 minutos).
    public static bool ViaCommonAccount(bool isAdmin, bool asAdmin, bool sameAccount) =>
        isAdmin && !asAdmin && sameAccount;

    // Atualiza um app pela conta comum. Serve para os instaladores que falham como administrador.
    // Pode abrir o pedido de administrador do Windows, se o instalador do app pedir.
    public static Task<int> UpgradeUnelevatedAsync(AppUpgrade app) =>
        RunUnelevatedAsync(UpgradeArguments(app.Id), TimeSpan.FromMinutes(30));

    // Os argumentos do cmd.exe que roda o winget e grava o código de saída em "exitFile".
    //   /d      não roda comandos automáticos do registro
    //   /v:on   liga o !errorlevel!, lido só depois de o winget terminar (%errorlevel% seria lido antes)
    //   /c      roda a linha e fecha
    // A linha é texto, então cada argumento só pode ter letras, números e . _ + -: nada de
    // aspas, espaço, & ou % que virassem outro comando.
    public static string UnelevatedCommand(string[] arguments, string exitFile)
    {
        foreach (string argument in arguments)
            if (!SafeArgument().IsMatch(argument))
                throw new ArgumentException("Argumento do winget recusado: " + argument);
        return $"/d /v:on /c \"\"{ExePath}\" {string.Join(' ', arguments)} & echo !errorlevel!> \"{exitFile}\"\"";
    }

    [GeneratedRegex(@"^[A-Za-z0-9._+\-]+$")]
    private static partial Regex SafeArgument();

    // Roda o winget pela conta comum e devolve o código de saída. Espera até "timeout".
    public static async Task<int> RunUnelevatedAsync(string[] arguments, TimeSpan timeout)
    {
        string exitFile = Path.Combine(Path.GetTempPath(), $"tunebox-winget-{Guid.NewGuid():N}.txt");
        string command = UnelevatedCommand(arguments, exitFile);
        try
        {
            await Task.Run(() => StartFromDesktop(Path.Combine(Environment.SystemDirectory, "cmd.exe"), command));

            // A área de trabalho não avisa quando o programa termina: espera o arquivo aparecer.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.Elapsed < timeout)
            {
                await Task.Delay(500);
                if (!File.Exists(exitFile)) continue;
                try
                {
                    if (int.TryParse(File.ReadAllText(exitFile).Trim(), out int code)) return code;
                }
                catch (IOException) { } // o cmd ainda está escrevendo: tenta de novo na próxima volta
            }
            throw new IOException("O winget não respondeu a tempo pela conta comum.");
        }
        finally
        {
            try { File.Delete(exitFile); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    // Pede à área de trabalho (o explorer, que roda como usuário comum) para abrir um programa.
    // É o jeito recomendado pela Microsoft de abrir algo "sem administrador" a partir de um
    // programa que roda como administrador. "dynamic" = descubra os métodos do objeto COM na hora.
    private static void StartFromDesktop(string file, string arguments)
    {
        // A lista de janelas do explorer (ShellWindows).
        Type type = Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))
            ?? throw new InvalidOperationException("A área de trabalho do Windows não respondeu.");
        dynamic windows = Activator.CreateInstance(type)!;
        // 0 = a pasta "área de trabalho"; 8 = a janela da área de trabalho; 1 = queremos o objeto dela.
        object location = 0, root = null!;
        int handle = 0;
        dynamic desktop = windows.FindWindowSW(ref location, ref root, 8, ref handle, 1)
            ?? throw new InvalidOperationException("A área de trabalho do Windows não respondeu.");
        // O último 0 = janela escondida (sem janela preta piscando).
        desktop.Document.Application.ShellExecute(file, arguments, "", "open", 0);
    }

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

        // Abrir o processo do winget leva dezenas de milissegundos: fora da linha da tela (1.6),
        // senão a janela para de desenhar enquanto isso.
        using Process process = (await Task.Run(() => Process.Start(startInfo), ct))!;
        string output = await process.StandardOutput.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        return (process.ExitCode, output);
    }
}
