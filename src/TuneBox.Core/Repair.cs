using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;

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
        // O exame do disco não abre programa nenhum (Exe vazio): é pedido direto ao Windows, por
        // ScanVolume. Até a 1.4 era o chkdsk.exe com /scan; no PC do Júlio o Windows recusa abrir
        // o chkdsk.exe até no Terminal de administrador (visto em 08/12/2026), e este caminho,
        // o mesmo do comando Repair-Volume -Scan, funciona. O relatório é escrito por nós, em UTF-16.
        new(Chkdsk, "", [], Utf16: true),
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

    // A última porcentagem que a ferramenta escreveu (o DISM e o sfc escrevem "42%" ou "20.5%").
    // Null se não escreveu nenhuma ou se o número passa de 100: o TuneBox não inventa porcentagem.
    public static int? LastPercent(string text)
    {
        // (\d+) pega a parte inteira; (?:[.,]\d+)? aceita casas decimais, que são ignoradas.
        Match last = Regex.Matches(text, @"(\d+)(?:[.,]\d+)?%").LastOrDefault(Match.Empty);
        return last.Success && int.TryParse(last.Groups[1].Value, out int percent) && percent <= 100 ? percent : null;
    }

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

    // ---------- Exame do disco ----------

    // Pede ao Windows o exame de um volume com o PC funcionando (o que o chkdsk /scan faz) e
    // devolve o resultado como número (ver DescribeScan). Exige administrador e leva alguns
    // minutos. O Windows pode consertar na hora erros pequenos que encontrar.
    // Não há como testar sem administrador: os testes cobrem só DescribeScan.
    public static uint ScanVolume(char driveLetter)
    {
        // MSFT_Volume é a classe do Windows para volumes ("C:", "D:"...); Repair é o método dela.
        var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
        using var searcher = new ManagementObjectSearcher(scope,
            new ObjectQuery($"SELECT * FROM MSFT_Volume WHERE DriveLetter='{driveLetter}'"));
        foreach (ManagementObject volume in searcher.Get())
        {
            using (volume)
            {
                using ManagementBaseObject parameters = volume.GetMethodParameters("Repair");
                parameters["Scan"] = true;               // só o exame com o PC funcionando
                parameters["OfflineScanAndFix"] = false; // nada de desmontar o disco
                parameters["SpotFix"] = false;
                using ManagementBaseObject result = volume.InvokeMethod("Repair", parameters, null);
                uint returned = Convert.ToUInt32(result["ReturnValue"]);
                if (returned != 0)
                    throw new InvalidOperationException($"O Windows recusou o exame do disco (código {returned}).");
                return Convert.ToUInt32(result["Output"]);
            }
        }
        throw new InvalidOperationException($"O Windows não encontrou o volume {driveLetter}:.");
    }

    // O resultado do exame em palavras, e se o disco ficou sem pendência. Os números são os do
    // Windows (lista "Volume.RepairStatus" do módulo Storage).
    public static (bool Ok, string Text) DescribeScan(uint result)
    {
        const string offline = " com o disco parado: reinicie o PC e o Windows faz isso ao ligar.";
        return result switch
        {
            0 or 4 => (true, "Nenhum erro encontrado."),
            1 or 2 or 5 => (true, "O Windows achou erros e já consertou, com o PC funcionando."),
            6 => (false, "O Windows consertou parte dos erros. O resto precisa de um conserto" + offline),
            7 or 13 => (false, "O Windows achou erros que precisam de um conserto" + offline),
            _ => (false, $"O exame não terminou (resultado {result} do Windows). Tente de novo mais tarde."),
        };
    }

    // Faz o exame do disco do sistema escrevendo o relatório, e devolve a frase do resultado.
    private static string RunScan(string logPath)
    {
        char drive = Environment.SystemDirectory[0]; // "C:\Windows\System32" -> 'C'
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        File.WriteAllText(logPath, $"Examinando o volume {drive}: pelo Windows (o mesmo exame do chkdsk /scan). Leva alguns minutos...\n",
            Encoding.Unicode);
        string text = DescribeScan(ScanVolume(drive)).Text;
        File.AppendAllText(logPath, text + "\n", Encoding.Unicode);
        return text;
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
        string detail = tool.Exe.Length == 0
            ? RunScan(LogPath(actionId)) + (restorePoint ? " Ponto de restauração criado antes." : " Não foi possível criar o ponto de restauração.")
            : Describe(RunTool(tool, LogPath(actionId)), restorePoint);
        History.Append(History.MachinePath, HistoryEntry.New(actionId, "Reparo: " + action.Name, detail));
        return AdminCode.Done;
    }
}
