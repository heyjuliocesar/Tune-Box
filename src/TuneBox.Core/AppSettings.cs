using System.Text.Json;
using System.Text.Json.Serialization;

namespace TuneBox.Core;

public enum BackgroundKind { Hyperspace, Particles, RetroNeon, PixelStage, GamePanel, Off }

// As preferências do usuário. Hoje só o fundo; novas opções entram como novos campos com valor padrão.
public sealed record AppSettings(BackgroundKind Background = BackgroundKind.Hyperspace);

// Guarda as preferências num arquivo JSON (texto legível). Nada vai para o registro do Windows.
public static class SettingsStore
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TuneBox", "settings.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }, // grava "Particles" em vez do número 1
    };

    // Nunca falha: arquivo ausente, vazio, quebrado ou com valor desconhecido devolve o padrão.
    // Preferência perdida é um incômodo pequeno; app que não abre por causa dela, não.
    public static AppSettings Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    public static void Save(string path, AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(settings, Options));
    }
}
