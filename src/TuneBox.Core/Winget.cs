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
    // O atalho que o Windows põe na pasta da conta. Revisão de segurança: essa pasta é da conta
    // comum; qualquer programa sem administrador troca o arquivo, e o TuneBox (administrador)
    // rodaria o que estivesse lá. Por isso ele nunca é rodado direto.
    public static string AliasPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Microsoft", "WindowsApps", "winget.exe");

    // O winget de verdade: o destino do atalho, aceito só dentro de C:\Program Files\WindowsApps
    // (onde só o Windows grava). Sem isso, "" e o app diz que o winget não está instalado.
    public static string ExePath { get; } = Resolve();

    public static bool IsInstalled => ExePath.Length > 0 && File.Exists(ExePath);

    private static string Resolve()
    {
        string? target = ReadAppExecLink(AliasPath);
        return target is not null && IsTrustedTarget(target, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))
            ? target : "";
    }

    // Só o winget.exe da pasta do Instalador de Aplicativos da Microsoft, dentro de WindowsApps.
    public static bool IsTrustedTarget(string target, string programFiles)
    {
        string full = Path.GetFullPath(target);
        string apps = Path.Combine(programFiles, "WindowsApps") + "\\";
        if (!string.Equals(full, target, StringComparison.OrdinalIgnoreCase)
            || !full.StartsWith(apps, StringComparison.OrdinalIgnoreCase)) return false;
        string[] parts = full[apps.Length..].Split('\\');
        return parts.Length == 2
            && parts[0].StartsWith("Microsoft.DesktopAppInstaller_", StringComparison.OrdinalIgnoreCase)
            && parts[0].EndsWith("__8wekyb3d8bbwe", StringComparison.OrdinalIgnoreCase)
            && parts[1].Equals("winget.exe", StringComparison.OrdinalIgnoreCase);
    }

    // Os dados de um atalho de aplicativo (IO_REPARSE_TAG_APPEXECLINK), sem o cabeçalho: versão
    // (4 bytes) e textos UTF-16 terminados em zero; o terceiro é o programa. null se não der.
    public static string? AppExecLinkTarget(byte[] data)
    {
        if (data.Length < 6 || BitConverter.ToInt32(data, 0) != 3) return null;
        string[] texts = Encoding.Unicode.GetString(data, 4, (data.Length - 4) & ~1).Split('\0');
        return texts.Length >= 3 && texts[2].Length > 0 ? texts[2] : null;
    }

    private static string? ReadAppExecLink(string path)
    {
        const uint FILE_READ_ATTRIBUTES = 0x80, OPEN_EXISTING = 3, FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000,
            FILE_FLAG_BACKUP_SEMANTICS = 0x02000000, FSCTL_GET_REPARSE_POINT = 0x000900A8, APPEXECLINK = 0x8000001B;
        using Microsoft.Win32.SafeHandles.SafeFileHandle h = CreateFileW(path, FILE_READ_ATTRIBUTES, 7, 0, OPEN_EXISTING,
            FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS, 0);
        if (h.IsInvalid) return null;
        var buffer = new byte[16 * 1024];
        if (!DeviceIoControl(h, FSCTL_GET_REPARSE_POINT, 0, 0, buffer, buffer.Length, out int size, 0) || size < 8) return null;
        // Cabeçalho: marca (4 bytes), tamanho dos dados (2) e 2 reservados.
        if (BitConverter.ToUInt32(buffer, 0) != APPEXECLINK) return null;
        int length = Math.Min(BitConverter.ToUInt16(buffer, 4), size - 8);
        return AppExecLinkTarget(buffer[8..(8 + length)]);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, nint security,
        uint creation, uint flags, nint template);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint code, nint inBuffer, int inSize,
        byte[] outBuffer, int outSize, out int returned, nint overlapped);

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

    public static string DescribeExit(int code) => code switch
    {
        0 => "Atualizado.",
        RefusesAdmin => "Este instalador não aceita rodar como administrador. Atualize pelo próprio aplicativo.",
        _ => $"O winget não concluiu a atualização (código 0x{code:X8}).",
    };

    // ---------- Chamadas de verdade ----------

    // Pergunta ao winget quais apps têm versão nova. Usa a internet. Não altera nada.
    public static async Task<WingetList> ListAsync(CancellationToken ct = default)
    {
        (int exit, string output) = await RunAsync(ListArguments, ct);
        return new WingetList(ParseUpgrades(output), exit);
    }

    // Atualiza um app. Altera o PC. Ver AdminFirstAsync.
    // Sem cancelamento de propósito: interromper um instalador no meio pode deixar o app quebrado.
    public static Task<(int Code, bool Common)> UpgradeAsync(AppUpgrade app, bool canUseCommon, Action onCommon) =>
        InstallerAsync(UpgradeArguments(app.Id), canUseCommon, onCommon);

    // 2.0: instala um componente de jogos pelo identificador (conferido em InstallArguments).
    public static Task<(int Code, bool Common)> InstallAsync(string id, bool canUseCommon, Action onCommon) =>
        InstallerAsync(GameComponents.InstallArguments(id), canUseCommon, onCommon);

    private static Task<(int Code, bool Common)> InstallerAsync(string[] arguments, bool canUseCommon, Action onCommon) =>
        AdminFirstAsync(canUseCommon,
            async () => (await RunAsync(arguments, CancellationToken.None)).Exit,
            () => RunUnelevatedAsync(arguments, TimeSpan.FromMinutes(30)), onCommon);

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

    // O código com que o winget avisa que o instalador proíbe rodar como administrador
    // (APPINSTALLER_CLI_ERROR_INSTALLER_PROHIBITS_ELEVATION; confira com "winget error 0x8A150056").
    // "unchecked" = o número não cabe num int com sinal; queremos os mesmos bits, como em C.
    private const int RefusesAdmin = unchecked((int)0x8A150056);

    // 2.1: o instalador roda direto, com a permissão que o TuneBox já tem: um só pedido do Windows,
    // ao abrir. Antes ele ia pela conta comum, e cada instalador abria o seu próprio pedido.
    // Só quem responde "não rodo como administrador" vai pela conta comum, e onCommon avisa na tela.
    //   canUseCommon: o app é administrador da MESMA conta de quem está no PC. Com outra conta, a
    //                 área de trabalho não grava na pasta temporária do administrador (1.6).
    // Recebe as duas chamadas como funções (Func<Task<int>>) para o teste trocar por falsas.
    public static async Task<(int Code, bool Common)> AdminFirstAsync(bool canUseCommon, Func<Task<int>> direct,
        Func<Task<int>> common, Action onCommon)
    {
        int code = await direct();
        if (code != RefusesAdmin || !canUseCommon) return (code, false);
        onCommon();
        return (await common(), true);
    }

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
        try
        {
            return await RunFromDesktopAsync(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                UnelevatedCommand(arguments, exitFile), exitFile, timeout);
        }
        catch (IOException e) when (e.Message == DesktopTimeout)
        {
            throw new IOException("O winget não respondeu a tempo pela conta comum.");
        }
    }

    private const string DesktopTimeout = "O programa aberto pela conta comum não respondeu a tempo.";

    // Abre "file" pela área de trabalho (conta comum) e espera ele gravar o código de saída em
    // "exitFile". Usado pelo winget e pela cópia dos drivers.
    internal static async Task<int> RunFromDesktopAsync(string file, string arguments, string exitFile, TimeSpan timeout)
    {
        try
        {
            await Task.Run(() => StartFromDesktop(file, arguments));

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
            throw new IOException(DesktopTimeout);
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
