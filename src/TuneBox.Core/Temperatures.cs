using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Text.Json;

namespace TuneBox.Core;

public sealed record GpuTemp(string Name, int Celsius);

// 1.9: as temperaturas que dá para ler sem instalar nada.
//   Placa de vídeo: o nvidia-smi, que vem com o driver da NVIDIA. Outras marcas ainda não.
//   Processador: as "zonas térmicas" que o Windows publica. Muitos PCs (como os Ryzen de mesa) não
//   têm nenhuma; ler o sensor do processador direto exigiria instalar um driver, e o TuneBox não faz isso.
public static class Temperatures
{
    private static string NvidiaSmi => Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");

    // Uma placa por linha: "nome, temperatura". Linha sem número (erro, "[N/A]") fica de fora.
    public static List<GpuTemp> ParseNvidiaSmi(string output) =>
        [.. output.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(','))
            .Where(c => c.Length == 2 && double.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            .Select(c => new GpuTemp(c[0].Trim(), (int)Math.Round(double.Parse(c[1], CultureInfo.InvariantCulture))))];

    // Lê as placas NVIDIA. Sem o nvidia-smi, ou se ele falhar, devolve lista vazia.
    public static List<GpuTemp> ReadGpus()
    {
        if (!File.Exists(NvidiaSmi)) return [];
        try
        {
            using Process p = Process.Start(new ProcessStartInfo(NvidiaSmi,
                ["--query-gpu=name,temperature.gpu", "--format=csv,noheader,nounits"])
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
            Task<string> output = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(5000)) { p.Kill(); return []; }
            return ParseNvidiaSmi(output.Result);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { return []; }
    }

    // O contador do Windows dá a temperatura em décimos de kelvin.
    public static int ZoneCelsius(uint tenthsOfKelvin) => (int)Math.Round(tenthsOfKelvin / 10.0 - 273.15);

    // A zona térmica mais quente, ou null se o Windows não publicar nenhuma.
    public static int? ReadCpu()
    {
        try
        {
            List<int> zones = Wmi.Query(@"root\cimv2",
                "SELECT HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation",
                row => ZoneCelsius(Convert.ToUInt32(row["HighPrecisionTemperature"])));
            return zones.Count > 0 ? zones.Max() : null;
        }
        catch (ManagementException) { return null; }
    }

    // As linhas que a tela Desempenho mostra.
    public static List<string> Describe(IReadOnlyList<GpuTemp> gpus, int? cpu)
    {
        List<string> lines = gpus.Count > 0
            ? [.. gpus.Select(g => $"Placa de vídeo ({g.Name}): {g.Celsius} °C")]
            : ["Placa de vídeo: o TuneBox só lê placas NVIDIA por enquanto"];
        lines.Add(cpu is { } c ? $"Processador: {c} °C (sensor da placa-mãe)" : "Processador: o Windows não informa neste PC");
        return lines;
    }
}

// Uma medição de FPS guardada: o benchmark é comparar medições do mesmo jogo.
//   Profile: o perfil que estava valendo (o texto da linha "Perfis" do launcher).
//   GpuMaxC: a temperatura mais alta da placa de vídeo durante a medição (null = não deu para ler).
public sealed record FpsRecord(DateTime When, string Game, string Profile, double Average, double Low1,
    double WorstMs, int? GpuMaxC);

public static class FpsLog
{
    // %LocalAppData%\TuneBox\fps.jsonl, ao lado do histórico. Uma medição por linha.
    public static string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(History.UserPath)!, "fps.jsonl");

    public static void Append(string path, FpsRecord record)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.AppendAllText(path, JsonSerializer.Serialize(record) + "\n");
    }

    // Linha estragada é pulada, como no histórico.
    public static List<FpsRecord> Read(string path)
    {
        if (!File.Exists(path)) return [];
        var all = new List<FpsRecord>();
        foreach (string line in File.ReadLines(path))
        {
            try { if (JsonSerializer.Deserialize<FpsRecord>(line) is { } r) all.Add(r); }
            catch (JsonException) { }
        }
        return all;
    }

    // A última medição de um jogo (o nome do .exe, sem diferença de maiúsculas).
    public static FpsRecord? Last(IEnumerable<FpsRecord> all, string game) =>
        all.LastOrDefault(r => string.Equals(r.Game, game, StringComparison.OrdinalIgnoreCase));

    public static string Compare(FpsRecord? before, FpsRecord now)
    {
        if (before is null) return "Primeira medição deste jogo. Meça de novo depois de trocar de perfil para comparar.";
        double change = (now.Average - before.Average) / before.Average * 100;
        string diff = Math.Round(change) == 0 ? "praticamente igual"
            : $"{Math.Abs(change).ToString("0", CultureInfo.InvariantCulture)}% a {(change > 0 ? "mais" : "menos")}";
        return $"Medição anterior deste jogo ({before.When.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)}, " +
               $"{before.Profile}): {before.Average:0} FPS de média. Agora: {now.Average:0} FPS, {diff}.";
    }
}
