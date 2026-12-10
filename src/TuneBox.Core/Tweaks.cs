using System.Text.Json;
using Microsoft.Win32;

namespace TuneBox.Core;

// De qual raiz do registro o ajuste é: da conta (HKEY_CURRENT_USER, sem administrador) ou do PC
// inteiro (HKEY_LOCAL_MACHINE, só com administrador).
public enum Hive { User, Machine }

// Um valor do registro que um ajuste toca.
//   Applied: o que o TuneBox grava ao aplicar.   Default: o padrão do Windows.
//   null em qualquer um dos dois = "o valor não existe" (apagar).
//   KeyToRemove: quando o valor some, apaga esta chave inteira (o menu clássico precisa disso:
//   o que o liga é a chave existir, não o valor).
public sealed record TweakValue(string SubKey, string Name, RegistryValueKind Kind, object? Applied, object? Default,
    string? KeyToRemove = null);

// Um ajuste de liga/desliga. Os valores vieram das referências (ver THIRD-PARTY.md); o código é nosso.
//   RestartsExplorer: só vale depois de reiniciar o Explorador (a barra e a área de trabalho).
//   SignOut: só vale depois de sair da conta e entrar de novo.
//   Glyph e Hint (2.1): o ícone e a frase curta da linha; What, completo, aparece na confirmação.
public sealed record Tweak(string Id, string Glyph, string Name, string Hint, string What, Hive Hive, IReadOnlyList<TweakValue> Values,
    Evidence Evidence = Evidence.Plausible, bool RestartsExplorer = false, bool SignOut = false);

public static class Tweaks
{
    private const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    private const RegistryValueKind DWord = RegistryValueKind.DWord, Text = RegistryValueKind.String;

    // Ação do catálogo que o histórico usa para os ajustes da conta (sem administrador).
    public const string ToggleActionId = "ajuste.alternar";
    // Ação de administrador que desfaz um ajuste do PC a partir do que o histórico guardou.
    public const string UndoActionId = "ajuste.desfazer";

    public static IReadOnlyList<Tweak> Appearance { get; } =
    [
        new("barra-esquerda", "\uE8E4", "Ícones à esquerda", "Como era no Windows 10",
            "Põe o botão Iniciar e os ícones da barra de tarefas no canto esquerdo, como no Windows 10. Só muda a aparência.",
            Hive.User, [new(Advanced, "TaskbarAl", DWord, 0, null)]),
        new("sem-visao-tarefas", "\uE7C4", "Esconder a Visão de Tarefas", "Win+Tab continua funcionando",
            "Tira da barra de tarefas o botão que mostra as janelas abertas e as áreas de trabalho. Win+Tab continua funcionando.",
            Hive.User, [new(Advanced, "ShowTaskViewButton", DWord, 0, null)]),
        new("sem-busca", "\uE721", "Esconder a busca", "No menu Iniciar, é só digitar",
            "Tira a caixa ou o ícone de busca da barra de tarefas. A busca continua no menu Iniciar: é só começar a digitar.",
            Hive.User, [new(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", DWord, 0, null)]),
        new("menu-classico", "\uE700", "Menu completo no botão direito", "Vale ao reiniciar o Explorador",
            "Volta o menu do botão direito do Windows 10, com todas as opções de uma vez, sem precisar clicar em \"Mostrar mais opções\".",
            Hive.User,
            [new(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", Text, "", null,
                KeyToRemove: @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}")],
            RestartsExplorer: true),
        new("segundos-relogio", "\uE823", "Segundos no relógio", "Mostra também os segundos",
            "Mostra os segundos no relógio da barra de tarefas.",
            Hive.User, [new(Advanced, "ShowSecondsInSystemClock", DWord, 1, null)]),
        new("finalizar-tarefa", "\uE711", "Fechar programa travado", "\"Finalizar tarefa\" no botão direito",
            "Põe a opção \"Finalizar tarefa\" no menu do botão direito de cada programa na barra de tarefas, para fechar um programa travado sem abrir o Gerenciador de Tarefas.",
            Hive.User, [new(Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", DWord, 1, null)]),
        new("menus-sem-atraso", "\uE8C4", "Menus sem espera", "Vale ao sair da conta e voltar",
            "Os submenus abrem na hora em que o ponteiro passa por cima, sem a espera de 0,4 segundo do Windows. Muda a sensação de uso, não a velocidade do PC.",
            Hive.User, [new(@"Control Panel\Desktop", "MenuShowDelay", Text, "0", "400")], SignOut: true),
        new("mouse-sem-aceleracao", "\uE962", "Mouse sem aceleração", "Vale ao sair da conta e voltar",
            "O ponteiro anda sempre a mesma distância para o mesmo movimento da mão, rápido ou devagar. Quem joga costuma preferir assim.",
            Hive.User,
            [
                new(@"Control Panel\Mouse", "MouseSpeed", Text, "0", "1"),
                new(@"Control Panel\Mouse", "MouseThreshold1", Text, "0", "6"),
                new(@"Control Panel\Mouse", "MouseThreshold2", Text, "0", "10"),
            ], SignOut: true),
        new("tela-azul-detalhada", "\uE7BA", "Tela azul detalhada", "Mostra o erro. Vale para o PC todo",
            "Se o Windows travar com a tela azul, ela mostra o código e os detalhes do erro no lugar da carinha triste. Ajuda a pesquisar a causa.",
            Hive.Machine,
            [
                new(@"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters", DWord, 1, null),
                new(@"SYSTEM\CurrentControlSet\Control\CrashControl", "DisableEmoticon", DWord, 1, null),
            ]),
    ];

    // Os cartões da tela Aparência e uso, na ordem da tela.
    public static IReadOnlyList<CardGroup> AppearanceGroups { get; } =
    [
        new("Barra de tarefas", ["barra-esquerda", "sem-visao-tarefas", "sem-busca", "segundos-relogio", "finalizar-tarefa"]),
        new("Menus e mouse", ["menu-classico", "menus-sem-atraso", "mouse-sem-aceleracao"]),
        new("Se o Windows travar", ["tela-azul-detalhada"]),
    ];

    // Na tela Privacidade, o interruptor mostra o recurso: ligado = como o Windows vem (ajuste NÃO aplicado).
    public static IReadOnlyList<Tweak> PrivacyExtra { get; } =
    [
        new("dicas-tela-bloqueio", "\uE72E", "Dicas na tela de bloqueio", "Textos e propaganda sobre a imagem",
            "Os textos, dicas e propagandas que o Windows põe por cima da imagem da tela de bloqueio.",
            Hive.User,
            [
                new(Cdm, "RotatingLockScreenOverlayEnabled", DWord, 0, null),
                new(Cdm, "SubscribedContent-338387Enabled", DWord, 0, null),
            ]),
        new("apps-sugeridos", "\uE896", "Instalar aplicativos sugeridos", "O Windows baixa apps e jogos sozinho",
            "O Windows instala sozinho, na sua conta, aplicativos e jogos sugeridos pela Microsoft e pelo fabricante do PC.",
            Hive.User,
            [
                new(Cdm, "SilentInstalledAppsEnabled", DWord, 0, null),
                new(Cdm, "PreInstalledAppsEnabled", DWord, 0, null),
                new(Cdm, "OemPreInstalledAppsEnabled", DWord, 0, null),
            ]),
        new("localizacao", "\uE81D", "Localização", "Os aplicativos sabem onde o PC está",
            "Deixa os aplicativos da sua conta saberem onde o PC está. Desligado, mapas e clima pedem a cidade.",
            Hive.User,
            [new(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", Text, "Deny", "Allow")]),
        new("recall", "\uE722", "Recall (capturas da IA)", "Só em PCs Copilot+. Vale para o PC todo",
            "O Recall guarda capturas da tela para a IA do Windows achar o que você viu. Só existe em PCs Copilot+; nos outros o ajuste não muda nada.",
            Hive.Machine, [new(@"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", DWord, 1, null)],
            Evidence.NoProvenGain),
        new("otimizacao-entrega", "\uE898", "Enviar atualizações a outros PCs", "Usa a sua internet. Vale para o PC todo",
            "A Otimização de Entrega manda pedaços das atualizações do Windows que o seu PC já baixou para outros PCs. Desligado, o PC continua baixando as atualizações normalmente.",
            Hive.Machine, [new(@"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", DWord, 0, null)]),
    ];

    public static IEnumerable<Tweak> All => Appearance.Concat(PrivacyExtra);

    // Widgets não é ajuste: o Windows proíbe gravar a regra AllowNewsAndInterests até para
    // administrador (achado na VM, 10/12/2026). O botão só abre as Configurações da barra de tarefas.
    public static Shortcut WidgetsShortcut { get; } = new("widgets", "Widgets na barra de tarefas",
        "Para esconder o botão de Widgets (notícias e clima), desligue \"Widgets\" nas Configurações da barra de tarefas. O TuneBox só abre essa tela.",
        "ms-settings:taskbar");

    public static IReadOnlyList<string> Keys(Tweak tweak) =>
        tweak.Values.Select(v => v.KeyToRemove ?? v.SubKey).Distinct().ToList();

    // O identificador da ação de administrador que aplica (ou volta) um ajuste do PC.
    public static string ActionId(Tweak tweak, bool apply) => $"ajuste.{tweak.Id}.{(apply ? "aplicar" : "voltar")}";

    // Aplicado = todos os valores iguais aos que o TuneBox grava.
    public static bool IsApplied(RegistryKey root, Tweak tweak) =>
        tweak.Values.All(v => Equals(Read(root, v), v.Applied));

    public static void Set(RegistryKey root, Tweak tweak, bool apply)
    {
        foreach (TweakValue v in tweak.Values) Write(root, v, apply ? v.Applied : v.Default);
    }

    // O que o histórico guarda: o ajuste e o valor de cada um, como texto (null = não existia).
    private sealed record UndoData(string Id, List<string?> Data);

    public static string Snapshot(RegistryKey root, Tweak tweak) =>
        JsonSerializer.Serialize(new UndoData(tweak.Id, tweak.Values.Select(v => Read(root, v)?.ToString()).ToList()));

    // Devolve os valores guardados. O texto vem de um arquivo: chave e nome saem da lista do código,
    // do arquivo só vêm os dados, conferidos antes de gravar qualquer coisa.
    //   hive: quando informado, o ajuste tem de ser dessa raiz (a ação de administrador só desfaz os do PC).
    public static Tweak Restore(RegistryKey root, string undoData, Hive? hive = null)
    {
        (Tweak tweak, UndoData data) = ParseUndo(undoData);
        if (hive is not null && tweak.Hive != hive)
            throw new InvalidDataException("O registro deste ajuste no histórico não pôde ser lido.");
        if (data.Data is null || data.Data.Count != tweak.Values.Count)
            throw new InvalidDataException("O registro deste ajuste no histórico está incompleto.");

        var values = new object?[tweak.Values.Count];
        for (int i = 0; i < values.Length; i++) values[i] = Parse(tweak.Values[i].Kind, data.Data[i]);
        for (int i = 0; i < values.Length; i++) Write(root, tweak.Values[i], values[i]);
        return tweak;
    }

    // De qual ajuste é um registro do histórico, sem gravar nada (a tela decide se pede administrador).
    public static Tweak FromUndo(string undoData) => ParseUndo(undoData).Tweak;

    private static (Tweak Tweak, UndoData Data) ParseUndo(string undoData)
    {
        UndoData? data;
        try { data = JsonSerializer.Deserialize<UndoData>(undoData); }
        catch (JsonException) { data = null; }

        Tweak tweak = All.FirstOrDefault(t => t.Id == data?.Id)
            ?? throw new InvalidDataException("O registro deste ajuste no histórico não pôde ser lido.");
        return (tweak, data!);
    }

    private static object? Parse(RegistryValueKind kind, string? text) => text switch
    {
        null => null,
        _ when kind == DWord => int.TryParse(text, out int n) ? n : throw new InvalidDataException("Número inválido no histórico."),
        _ when text.Any(char.IsControl) => throw new InvalidDataException("Texto inválido no histórico."),
        _ => text,
    };

    private static object? Read(RegistryKey root, TweakValue v)
    {
        using RegistryKey? key = root.OpenSubKey(v.SubKey);
        return key?.GetValue(v.Name);
    }

    private static void Write(RegistryKey root, TweakValue v, object? value)
    {
        if (value is not null)
        {
            using RegistryKey key = root.CreateSubKey(v.SubKey);
            key.SetValue(v.Name, value, v.Kind);
        }
        else if (v.KeyToRemove is not null) root.DeleteSubKeyTree(v.KeyToRemove, throwOnMissingSubKey: false);
        else
        {
            using RegistryKey? key = root.OpenSubKey(v.SubKey, writable: true);
            key?.DeleteValue(v.Name, throwOnMissingValue: false);
        }
    }

    // ---------- Administrador ----------

    // O texto do histórico do ajuste a desfazer. A tela grava aqui e logo chama RunAdmin(UndoActionId);
    // a ação lê uma vez e esvazia. São só dados: Restore confere tudo contra a lista do código.
    public static string? PendingUndo { get; set; }

    public static int RunElevated(Tweak tweak, bool apply)
    {
        Set(Registry.LocalMachine, tweak, apply);
        return AdminCode.Done;
    }

    public static int RunUndoElevated()
    {
        string data = PendingUndo ?? throw new InvalidDataException("Nada a desfazer.");
        PendingUndo = null;
        Restore(Registry.LocalMachine, data, Hive.Machine);
        return AdminCode.Done;
    }

    // As fichas do catálogo: duas por ajuste do PC, mais o desfazer e o liga/desliga da conta.
    internal static IEnumerable<CatalogAction> CatalogActions()
    {
        const string undo = "Mude o interruptor de volta ou use Desfazer no Histórico.";
        yield return new(ToggleActionId, "Ligar ou desligar um ajuste da sua conta",
            "Muda um ajuste da aparência ou da privacidade da sua conta do Windows.",
            "Muda um valor do registro da sua conta. Antes, o TuneBox guarda o valor anterior e uma cópia .reg.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: false, Reversible: true, undo);
        yield return new(UndoActionId, "Desfazer um ajuste do PC",
            "Devolve um ajuste do PC inteiro ao valor que o Histórico guardou.",
            "Muda um valor do registro do PC (HKEY_LOCAL_MACHINE). Pede administrador.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: true, Reversible: true, undo, RunUndoElevated);
        foreach (Tweak t in All.Where(t => t.Hive == Hive.Machine))
            foreach (bool apply in new[] { true, false })
                yield return new(ActionId(t, apply), (apply ? "Aplicar: " : "Voltar ao padrão: ") + t.Name, t.What,
                    "Muda um valor do registro do PC inteiro (HKEY_LOCAL_MACHINE), para todas as contas. Pede administrador.",
                    Risk.Safe, t.Evidence, RequiresAdmin: true, Reversible: true, undo, () => RunElevated(t, apply));
    }
}
