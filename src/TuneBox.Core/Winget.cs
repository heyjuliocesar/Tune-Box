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
    //   silent: true = o desinstalador "silencioso" do programa; false = o normal, que pode abrir uma
    //   janela (só com --interactive o winget usa esse: tirar o --silent não basta).
    public static string[] UninstallArguments(string id, bool silent = true) => IsValidId(id)
        ? ["uninstall", "--id", id, "--exact", "--source", "winget", silent ? "--silent" : "--interactive", "--disable-interactivity"]
        : throw new ArgumentException("Identificador de aplicativo inválido.", nameof(id));

    // 2.1.1: o MSI que sabe instalar "só para mim" ou "para todos" vem no modo "só para mim" e se
    // recusa quando o programa já está instalado para todos. ALLUSERS=1 pede "para todos" (provado
    // na VM; "--scope machine" não resolve). O texto é fixo: nada do que veio do winget entra aqui.
    public static string[] UpgradeForAllArguments(string id) => [.. UpgradeArguments(id), "--custom", "ALLUSERS=1"];

    // Só baixa o instalador e confere a impressão digital dele. Não instala.
    public static string[] DownloadArguments(string id, string folder) => IsValidId(id)
        ? ["download", "--id", id, "--exact", "--source", "winget", "--download-directory", folder,
           "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"]
        : throw new ArgumentException("Identificador de aplicativo inválido.", nameof(id));

    // Um driver: enquanto é reinstalado, o que depende dele para (o ViGEmBus faz o controle virtual).
    public static bool IsDriver(AppUpgrade app) =>
        new[] { "driver", "ViGEm", "HidHide", "vJoy" }.Any(w => (app.Name + " " + app.Id).Contains(w, StringComparison.OrdinalIgnoreCase));

    // ---------- Chamadas de verdade ----------

    // Pergunta ao winget quais apps têm versão nova. Usa a internet. Não altera nada.
    public static async Task<WingetList> ListAsync(CancellationToken ct = default)
    {
        (int exit, string output) = await RunAsync(ListArguments, ct);
        return new WingetList(ParseUpgrades(output), exit);
    }

    // Atualiza um app. Altera o PC. Ver AdminFirstAsync.
    // Sem cancelamento de propósito: interromper um instalador no meio pode deixar o app quebrado.
    public static async Task<(int Code, bool Common)> UpgradeAsync(AppUpgrade app, bool isAdmin, bool canUseCommon, Action onCommon)
    {
        (int code, bool common) = await InstallerAsync(UpgradeArguments(app.Id), canUseCommon, onCommon);
        code = await RetryForAllUsersAsync(code, isAdmin,
            async () => (await RunAsync(["list", "--id", app.Id, "--exact", "--source", "winget", "--scope", "machine", "--disable-interactivity"],
                CancellationToken.None)).Exit == 0,
            async () => (await RunAsync(UpgradeForAllArguments(app.Id), CancellationToken.None)).Exit);
        return (code, common);
    }

    // O MSI falhou: se o programa está instalado para todos, tenta uma vez no modo "para todos".
    public static async Task<int> RetryForAllUsersAsync(int code, bool isAdmin, Func<Task<bool>> installedForAll, Func<Task<int>> retry) =>
        code == WingetErrors.MsiFailed && isAdmin && await installedForAll() ? await retry() : code;

    // 2.1.1: desinstala e instala a versão nova, quando o winget não sabe passar de uma para a outra.
    // Altera o PC e não tem volta. "onStep" recebe cada etapa, para a tela mostrar.
    public static async Task<(ReinstallStage Stopped, int Code)> ReinstallAsync(AppUpgrade app, bool isAdmin, bool canUseCommon, Action<string> onStep)
    {
        // O instalador baixado só serve para conferir: nunca é aberto. Como administrador, fica na
        // pasta protegida do TuneBox, onde a conta comum não mexe.
        string root = Path.GetTempPath();
        if (isAdmin) History.ProtectFolder(root = Path.GetDirectoryName(History.MachinePath)!);
        string folder = Path.Combine(root, "baixado-" + Guid.NewGuid().ToString("N"));
        void Common() => onStep("rodando pela sua conta comum");
        try
        {
            return await ReinstallStepsAsync(
                async () => { onStep("conferindo o instalador novo"); return (await RunAsync(DownloadArguments(app.Id, folder), CancellationToken.None)).Exit; },
                async () => { onStep("desinstalando a versão atual"); return (await UninstallAsync(app.Id, canUseCommon, Common)).Code; },
                async () => { onStep("instalando a versão nova"); return (await InstallAsync(app.Id, canUseCommon, Common)).Code; });
        }
        finally
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // sobra um arquivo; não muda o resultado
        }
    }

    // A ordem das etapas, separada das chamadas de verdade para os testes. Só remove o aplicativo
    // depois que o instalador novo foi baixado e conferido; só instala se a remoção terminou.
    public static async Task<(ReinstallStage Stopped, int Code)> ReinstallStepsAsync(Func<Task<int>> download,
        Func<Task<int>> uninstall, Func<Task<int>> install)
    {
        int code = await download();
        // Alguns pacotes proíbem baixar à parte: aí não há como conferir antes.
        if (code != 0 && code != WingetErrors.DownloadProhibited) return (ReinstallStage.Download, code);
        code = await uninstall();
        // "Não achei" = já foi removido numa tentativa anterior: segue para instalar.
        if (code != 0 && code != WingetErrors.NotFound) return (ReinstallStage.Uninstall, code);
        code = await install();
        return (WingetErrors.Succeeded(WingetStep.Install, code) ? ReinstallStage.Done : ReinstallStage.Install, code);
    }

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

    // Desinstala um app. Altera o PC e não tem volta. Sem cancelamento, pelo mesmo motivo da atualização.
    // 2.1.1: o winget se recusa a desinstalar, como administrador, o que está instalado só na conta:
    // passa pelo mesmo caminho da atualização.
    public static Task<(int Code, bool Common)> UninstallAsync(InstalledApp app, bool canUseCommon, Action onCommon) =>
        UninstallAsync(app.Id, canUseCommon, onCommon);

    private static Task<(int Code, bool Common)> UninstallAsync(string id, bool canUseCommon, Action onCommon) => QuietThenNormalAsync(
        () => InstallerAsync(UninstallArguments(id), canUseCommon, onCommon),
        () => InstallerAsync(UninstallArguments(id, silent: false), canUseCommon, onCommon));

    // Alguns programas registram um modo silencioso que o próprio desinstalador não aceita (Proton
    // Pass, visto na VM). Se o silencioso para com erro, roda uma vez o normal, que pode abrir uma
    // janela do programa: é a mesma coisa que desinstalar pelas Configurações do Windows.
    public static async Task<(int Code, bool Common)> QuietThenNormalAsync(Func<Task<(int Code, bool Common)>> quiet,
        Func<Task<(int Code, bool Common)>> normal)
    {
        (int Code, bool Common) result = await quiet();
        return result.Code == WingetErrors.UninstallerFailed ? await normal() : result;
    }

    // ---------- Rodar sem administrador, com o TuneBox como administrador (1.5) ----------

    // 2.1: o instalador roda direto, com a permissão que o TuneBox já tem: um só pedido do Windows,
    // ao abrir. Antes ele ia pela conta comum, e cada instalador abria o seu próprio pedido.
    // Só quem responde "não rodo como administrador" vai pela conta comum, e onCommon avisa na tela.
    // São dois os códigos: o instalador proíbe, ou o pacote está instalado só para a conta (2.1.1).
    //   canUseCommon: o app é administrador da MESMA conta de quem está no PC. Com outra conta, a
    //                 área de trabalho não grava na pasta temporária do administrador (1.6).
    // Recebe as duas chamadas como funções (Func<Task<int>>) para o teste trocar por falsas.
    public static async Task<(int Code, bool Common)> AdminFirstAsync(bool canUseCommon, Func<Task<int>> direct,
        Func<Task<int>> common, Action onCommon)
    {
        int code = await direct();
        if (code is not (WingetErrors.RefusesAdmin or WingetErrors.UserPackage) || !canUseCommon) return (code, false);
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
