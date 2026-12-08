using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace TuneBox.Core;

// Os papéis de parede. Os três primeiros são os da 1.1 (Palco de luz, Esferas, Aurora), tingidos
// pela cor da área; os outros cinco são os da 1.0. No arquivo vai o nome, não o número.
public enum BackgroundKind { LightStage, Spheres, Aurora, Hyperspace, Particles, RetroNeon, PixelStage, GamePanel, Off }

// As preferências do usuário; novas opções entram como novos campos com valor padrão.
// Version é a versão do FORMATO do arquivo (não a do app): o arquivo da 1.0 não tinha esse campo.
public sealed record AppSettings(BackgroundKind Background = BackgroundKind.LightStage,
    bool ReducedMotion = false, int Version = SettingsStore.CurrentVersion, TuningState? CustomProfile = null);

// Guarda as preferências num arquivo JSON (texto legível). Nada vai para o registro do Windows.
public static class SettingsStore
{
    public const int CurrentVersion = 2;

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
            // JsonNode é o arquivo "aberto" como uma árvore, para dar para perguntar se um campo existe.
            JsonNode? node = JsonNode.Parse(File.ReadAllText(path));
            AppSettings settings = node.Deserialize<AppSettings>(Options) ?? new AppSettings();

            // O perfil personalizado só vale com um plano de energia de verdade (o arquivo é
            // texto e pode ter sido editado à mão). Sem isso é como se não houvesse perfil.
            if (settings.CustomProfile is { } custom && custom.PowerPlan == Guid.Empty)
                settings = settings with { CustomProfile = null };

            // Arquivo gravado pela 1.0 (sem Version): o fundo escolhido lá é esquecido uma vez,
            // para o Palco de luz aparecer ao abrir a versão nova. Quando o usuário escolher
            // outro, o arquivo é gravado já com Version e a escolha passa a valer.
            return node?["Version"] is null
                ? settings with { Background = BackgroundKind.LightStage, Version = CurrentVersion }
                : settings;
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
