using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace TuneBox.Core;

// Uma ferramenta de reparo do Windows: o programa (caminho completo), os argumentos fixos e se
// ela escreve o relatório em UTF-16 (o sfc escreve; as outras usam a página de código do console).
public sealed record RepairTool(string ActionId, string Exe, string[] Arguments, bool Utf16);

// Roda as ferramentas de reparo do próprio Windows e guarda o relatório de cada uma.
// Tudo aqui roda como administrador, pelas ações do catálogo.
public static class Repair
{
    public const string Dism = "reparo.dism";
    public const string Sfc = "reparo.sfc";
    public const string Chkdsk = "reparo.chkdsk";

    // Environment.SystemDirectory é a pasta System32 de verdade (C:\Windows\System32).
    // A unidade do sistema sai do mesmo caminho: "C:\" vira "C:".
    public static IReadOnlyList<RepairTool> Tools { get; } =
    [
        new(Dism, System32("Dism.exe"), ["/Online", "/Cleanup-Image", "/RestoreHealth"], Utf16: false),
        new(Sfc, System32("sfc.exe"), ["/scannow"], Utf16: true),
        new(Chkdsk, System32("chkdsk.exe"), [Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\'), "/scan"], Utf16: false),
    ];

    private static string System32(string file) => Path.Combine(Environment.SystemDirectory, file);

    // Os relatórios ficam ao lado do histórico das ações de administrador, na pasta que só administrador altera.
    public static string LogPath(string actionId) =>
        Path.Combine(Path.GetDirectoryName(History.MachinePath)!, "logs", actionId + ".log");

    // Roda a ferramenta até o fim, copiando para o arquivo cada pedaço que ela escreve (bytes crus,
    // sem interpretar). Devolve o código de saída. O App acompanha lendo o arquivo.
    public static int RunTool(RepairTool tool, string logPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        var startInfo = new ProcessStartInfo(tool.Exe)
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string argument in tool.Arguments) startInfo.ArgumentList.Add(argument);

        using Process process = Process.Start(startInfo)!;
        // FileShare.ReadWrite: o App pode abrir o arquivo para ler enquanto escrevemos.
        using (var log = new FileStream(logPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        {
            var buffer = new byte[4096];
            int read;
            while ((read = process.StandardOutput.BaseStream.Read(buffer, 0, buffer.Length)) > 0)
            {
                log.Write(buffer, 0, read);
                log.Flush(); // grava já, para o progresso aparecer na tela
            }
        }
        process.WaitForExit();
        return process.ExitCode;
    }

    // Lê o relatório como texto. Devolve "" se ele ainda não existe.
    public static string ReadLog(RepairTool tool, string logPath)
    {
        try
        {
            using var file = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(file, tool.Utf16 ? Encoding.Unicode : ConsoleEncoding.Value);
            return reader.ReadToEnd();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    // A página de código que os programas de console usam neste Windows (850 no Brasil).
    // O .NET só conhece essas páginas antigas depois de registrarmos o "provedor" delas.
    private static readonly Lazy<Encoding> ConsoleEncoding = new(() =>
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
    });

    // A última linha com algum texto. Conta "\r" como quebra, porque o DISM redesenha a barra de
    // progresso na mesma linha usando "\r".
    public static string LastLine(string text) =>
        text.Split('\r', '\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? "";

    // As linhas do relatório para mostrar na tela, sem a repetição do progresso. As ferramentas
    // escrevem a porcentagem dezenas de vezes (o sfc, uma linha por ponto; o DISM, redesenhando
    // a barra com "\r"). Regra: linha com "número%" é de progresso; de uma sequência delas só
    // fica a última. O arquivo do relatório continua completo; isto é só para a tela.
    public static IReadOnlyList<string> ReportLines(string text)
    {
        var lines = new List<string>();
        bool lastWasProgress = false;
        foreach (string raw in text.Split('\r', '\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            bool progress = System.Text.RegularExpressions.Regex.IsMatch(line, @"\d%");
            if (progress && lastWasProgress) lines[^1] = line; // [^1] = o último item da lista
            else lines.Add(line);
            lastWasProgress = progress;
        }
        return lines;
    }

    public static string Describe(int exitCode, bool restorePoint) =>
        (exitCode == 0 ? "Terminou sem apontar erro (código 0)." : $"Terminou com o código {exitCode}: veja o relatório.")
        + (restorePoint ? " Ponto de restauração criado antes." : " Não foi possível criar o ponto de restauração.");

    // O que roda, como administrador, para cada ação de reparo. Devolve um código (ver AdminCode).
    internal static int RunElevated(string actionId)
    {
        RepairTool tool = Tools.Single(t => t.ActionId == actionId);
        ActionCatalog.TryGet(actionId, out CatalogAction? action);
        History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);

        bool restorePoint = RestorePoint.TryCreate("TuneBox: antes de " + action!.Name);
        int code = RunTool(tool, LogPath(actionId));
        History.Append(History.MachinePath, HistoryEntry.New(actionId, "Reparo: " + action.Name,
            Describe(code, restorePoint)));
        return AdminCode.Done;
    }
}
