using System.Text.Json;
using Microsoft.Win32;

namespace TuneBox.Core;

// Um ajuste de privacidade da conta do usuário: um número no registro em que 1 (ou o valor não
// existir) quer dizer "ligado" e 0 quer dizer "desligado".
//   SubKey:    a chave, a partir da raiz da conta (HKEY_CURRENT_USER).
//   ValueName: o nome do valor dentro da chave.
//   Evidence:  o selo: Plausible quando o efeito é o documentado; NoProvenGain quando o Windows
//              mais novo pode ignorar o valor.
//   Glyph e Hint (2.1): o ícone e a frase curta da linha.
public sealed record PrivacySetting(string Id, string Glyph, string Name, string Hint, string What, string SubKey, string ValueName, Evidence Evidence);

// Lê e muda os ajustes de privacidade que a conta do usuário pode gravar sem administrador.
// O Recall e a telemetria do PC inteiro ficam de fora: só mudam por chaves que a conta não grava.
// Toda função recebe a raiz do registro ("user"): o App passa a da conta; os testes, uma de rascunho.
public static class Privacy
{
    private const string CurrentVersion = @"Software\Microsoft\Windows\CurrentVersion\";

    public static IReadOnlyList<PrivacySetting> Settings { get; } =
    [
        new("anuncios", "\uE789", "Identificador de anúncios", "Os aplicativos escolhem anúncios para você",
            "Um código da sua conta que os aplicativos usam para mostrar anúncios escolhidos para você. Desligado, os anúncios continuam, só deixam de ser personalizados.",
            CurrentVersion + "AdvertisingInfo", "Enabled", Evidence.Plausible),
        new("experiencias", "\uE77B", "Experiências personalizadas", "A Microsoft usa os dados deste PC",
            "Deixa a Microsoft usar os dados de diagnóstico do seu PC para montar dicas, anúncios e recomendações para você.",
            CurrentVersion + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", Evidence.Plausible),
        new("dicas", "\uEA80", "Dicas e sugestões do Windows", "Avisos enquanto você usa o PC",
            "As dicas e sugestões que o Windows mostra em avisos enquanto você usa o PC.",
            CurrentVersion + "ContentDeliveryManager", "SubscribedContent-338389Enabled", Evidence.Plausible),
        new("recomendacoes", "\uE734", "Recomendações no menu Iniciar", "Dicas e aplicativos novos",
            "As recomendações de dicas, atalhos e aplicativos novos que aparecem no menu Iniciar.",
            CurrentVersion + @"Explorer\Advanced", "Start_IrisRecommendations", Evidence.Plausible),
        new("busca-web", "\uE774", "Resultados da web na busca", "Manda ao Bing o que você digita",
            "Faz a busca do menu Iniciar mandar o que você digita para o Bing e mostrar resultados da internet.",
            CurrentVersion + "Search", "BingSearchEnabled", Evidence.NoProvenGain),
        new("copilot", "\uE99A", "Botão do Copilot", "O assistente de IA na barra de tarefas",
            "Mostra o botão do Copilot, o assistente de IA da Microsoft, na barra de tarefas.",
            CurrentVersion + @"Explorer\Advanced", "ShowCopilotButton", Evidence.NoProvenGain),
    ];

    // Os cartões da tela Privacidade: estes ajustes e os de Tweaks.PrivacyExtra, por assunto.
    public static IReadOnlyList<CardGroup> Groups { get; } =
    [
        new("Anúncios e sugestões", ["anuncios", "experiencias", "dicas", "recomendacoes", "dicas-tela-bloqueio", "apps-sugeridos"]),
        new("Busca e IA", ["busca-web", "copilot", "recall"]),
        new("Localização e rede", ["localizacao", "otimizacao-entrega"]),
    ];

    // As chaves que os ajustes tocam: é o que a cópia do registro (RegistryBackup) guarda.
    public static IReadOnlyList<string> Keys => Settings.Select(s => s.SubKey).Distinct().ToList();

    // Ligado, a não ser que o valor exista e seja 0. "is not 0" compara o tipo e o número juntos.
    public static bool IsOn(RegistryKey user, PrivacySetting setting)
    {
        using RegistryKey? key = user.OpenSubKey(setting.SubKey);
        return key?.GetValue(setting.ValueName) is not 0;
    }

    // O que o histórico guarda para desfazer: qual ajuste e o número que estava lá
    // (null = o valor não existia).
    private sealed record UndoData(string Id, int? Value);

    // "Fotografa" o ajuste antes de mexer.
    public static string Snapshot(RegistryKey user, PrivacySetting setting)
    {
        using RegistryKey? key = user.OpenSubKey(setting.SubKey);
        return JsonSerializer.Serialize(new UndoData(setting.Id, key?.GetValue(setting.ValueName) as int?));
    }

    // Liga ou desliga. Altera o registro da conta.
    public static void Set(RegistryKey user, PrivacySetting setting, bool on)
    {
        using RegistryKey key = user.CreateSubKey(setting.SubKey); // abre a chave, criando se faltar
        key.SetValue(setting.ValueName, on ? 1 : 0, RegistryValueKind.DWord);
    }

    // Devolve o ajuste ao que o histórico guardou. O texto vem de um arquivo, então só vale se
    // falar de um ajuste da lista: a chave e o nome do valor saem da lista, nunca do arquivo.
    public static void Restore(RegistryKey user, string undoData)
    {
        UndoData? data;
        try { data = JsonSerializer.Deserialize<UndoData>(undoData); }
        catch (JsonException) { data = null; }

        PrivacySetting setting = Settings.FirstOrDefault(s => s.Id == data?.Id)
            ?? throw new InvalidDataException("O registro deste ajuste no histórico não pôde ser lido.");

        using RegistryKey key = user.CreateSubKey(setting.SubKey);
        if (data!.Value is int value) key.SetValue(setting.ValueName, value, RegistryValueKind.DWord);
        else key.DeleteValue(setting.ValueName, throwOnMissingValue: false); // não existia: apaga
    }
}
