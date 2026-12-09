using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace TuneBox.Core;

// Os efeitos visuais menores do Windows (a lista de "Opções de Desempenho > Efeitos Visuais").
// [Flags] = cada efeito é um bit de um número, como as máscaras de bits em C: dá para guardar os
// doze num número só, juntar com | e testar com HasFlag.
[Flags]
public enum VisualEffects
{
    None = 0,
    MenuAnimation = 1 << 0,
    ComboBoxAnimation = 1 << 1,
    SmoothListScrolling = 1 << 2,
    TooltipAnimation = 1 << 3,
    SelectionFade = 1 << 4,
    CursorShadow = 1 << 5,
    DropShadow = 1 << 6,
    DragFullWindows = 1 << 7,
    TaskbarAnimations = 1 << 8,
    TranslucentSelection = 1 << 9,
    IconLabelShadow = 1 << 10,
    Peek = 1 << 11,
    All = (1 << 12) - 1, // os doze bits ligados
}

// Como ler e mudar um efeito. Ou ele muda por uma função do Windows (Get e Set são os códigos
// dela), ou por um valor do registro da conta (Key e Value). Os do registro só aparecem na tela
// depois de sair da conta e entrar de novo.
public sealed record VisualEffect(VisualEffects Flag, string Name, uint Get = 0, uint Set = 0,
    string? Key = null, string? Value = null);

// Os ajustes que um perfil controla, do jeito que estão (ou devem ficar) no PC.
//   Effects: null = "não sei / não mexa". É o caso das fotografias do histórico e do perfil
//   personalizado gravados até a 1.4, que não tinham os efeitos.
public sealed record TuningState(bool WindowAnimations, bool ContentAnimations, bool Transparency,
    Guid PowerPlan, bool GameMode, VisualEffects? Effects = null);

// Um perfil pronto. O Modo de Jogo não aparece aqui porque todos os perfis o deixam ligado.
public sealed record Profile(string Id, string Name, string Description,
    bool WindowAnimations, bool ContentAnimations, bool Transparency, Guid PowerPlan, VisualEffects Effects);

// Perfis: ler os ajustes, calcular o que muda, aplicar e desfazer.
public static class Tuning
{
    // Os planos de energia que vêm com o Windows têm sempre estes identificadores.
    public static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");
    public static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static readonly Guid PowerSaver = new("a1841308-3541-4fab-bc81-f71556f20b4a");

    public static IReadOnlyList<Profile> Profiles { get; } =
    [
        new("fps-maximo", "FPS máximo",
            "Tudo o que é enfeite fica desligado e a energia vai para o desempenho. Para jogar.",
            WindowAnimations: false, ContentAnimations: false, Transparency: false, HighPerformance, VisualEffects.None),
        new("fps-com-animacao", "FPS com um pouco de animação",
            "Como o FPS máximo, mas as janelas ainda abrem e fecham com animação.",
            WindowAnimations: true, ContentAnimations: false, Transparency: false, HighPerformance, VisualEffects.None),
        new("dia-a-dia", "Dia a dia",
            "Animações ligadas, sem transparência, energia equilibrada. Para trabalhar e estudar.",
            WindowAnimations: true, ContentAnimations: true, Transparency: false, Balanced, VisualEffects.All),
        new("visual-completo", "Visual completo",
            "Todos os efeitos do Windows ligados, com energia equilibrada.",
            WindowAnimations: true, ContentAnimations: true, Transparency: true, Balanced, VisualEffects.All),
    ];

    private const string AdvancedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

    // Os doze efeitos, na ordem em que aparecem na tela. Ficaram de fora, de propósito, a
    // suavização das fontes e as miniaturas das fotos: desligá-las piora a leitura e o uso, e
    // não é "enfeite".
    public static IReadOnlyList<VisualEffect> Effects { get; } =
    [
        new(VisualEffects.MenuAnimation, "Animar os menus", Get: 0x1002, Set: 0x1003),
        new(VisualEffects.ComboBoxAnimation, "Abrir as caixas de lista deslizando", Get: 0x1004, Set: 0x1005),
        new(VisualEffects.SmoothListScrolling, "Rolagem suave das listas", Get: 0x1006, Set: 0x1007),
        new(VisualEffects.TooltipAnimation, "Animar as dicas que aparecem sobre os botões", Get: 0x1016, Set: 0x1017),
        new(VisualEffects.SelectionFade, "Esmaecer o item de menu depois do clique", Get: 0x1014, Set: 0x1015),
        new(VisualEffects.CursorShadow, "Sombra sob o ponteiro do mouse", Get: 0x101A, Set: 0x101B),
        new(VisualEffects.DropShadow, "Sombra sob as janelas", Get: 0x1024, Set: 0x1025),
        new(VisualEffects.DragFullWindows, "Mostrar a janela inteira ao arrastar", Get: 0x0026, Set: SPI_SETDRAGFULLWINDOWS),
        new(VisualEffects.TaskbarAnimations, "Animações na barra de tarefas", Key: AdvancedKey, Value: "TaskbarAnimations"),
        new(VisualEffects.TranslucentSelection, "Retângulo de seleção translúcido", Key: AdvancedKey, Value: "ListviewAlphaSelect"),
        new(VisualEffects.IconLabelShadow, "Sombra nos nomes dos ícones da área de trabalho", Key: AdvancedKey, Value: "ListviewShadow"),
        new(VisualEffects.Peek, "Espiar a área de trabalho (Peek)", Key: @"Software\Microsoft\Windows\DWM", Value: "EnableAeroPeek"),
    ];

    // Aonde o perfil quer chegar a partir do estado atual. Se o PC não tem o plano de energia do
    // perfil (notebooks novos costumam ter só o Equilibrado), o plano atual fica.
    public static TuningState Target(Profile profile, TuningState current, IReadOnlyCollection<Guid> existingPlans) =>
        new(profile.WindowAnimations, profile.ContentAnimations, profile.Transparency,
            existingPlans.Contains(profile.PowerPlan) ? profile.PowerPlan : current.PowerPlan,
            GameMode: true, profile.Effects);

    // O alvo do perfil personalizado: exatamente o que o usuário escolheu (pode até desligar o
    // Modo de Jogo). Só o plano de energia é conferido: se este PC não o tem, o plano atual fica.
    // Um personalizado guardado antes da 1.5 não tem os efeitos visuais (null): ficam os do PC.
    public static TuningState Target(TuningState wanted, TuningState current, IReadOnlyCollection<Guid> existingPlans) =>
        wanted with
        {
            PowerPlan = existingPlans.Contains(wanted.PowerPlan) ? wanted.PowerPlan : current.PowerPlan,
            Effects = wanted.Effects ?? current.Effects,
        };

    // Os planos que a tela do perfil personalizado oferece: dos três que vêm com o Windows, os
    // que este PC tem, sempre na mesma ordem; e o plano em uso, mesmo que seja de outro tipo
    // (criado pelo fabricante, por exemplo), para o usuário poder deixá-lo como está.
    public static IReadOnlyList<Guid> PlanChoices(IReadOnlyCollection<Guid> existingPlans, Guid current)
    {
        var choices = new[] { Balanced, HighPerformance, PowerSaver }.Where(existingPlans.Contains).ToList();
        if (!choices.Contains(current)) choices.Add(current);
        return choices;
    }

    public static string PlanName(Guid plan) =>
        plan == Balanced ? "Equilibrado"
        : plan == HighPerformance ? "Alto desempenho"
        : plan == PowerSaver ? "Economia de energia"
        : WindowsPlanName(plan) ?? "outro plano";

    // O nome que o próprio Windows dá ao plano (os criados pelo fabricante ou pelo usuário, como
    // o "Ultimate Performance"). Null se o Windows não conhece o plano.
    private static string? WindowsPlanName(Guid plan)
    {
        // Como em C: primeiro pergunta o tamanho, depois reserva a memória e pede o texto.
        uint size = 0;
        PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref size);
        if (size == 0) return null;
        IntPtr buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, buffer, ref size) != 0) return null;
            string? name = Marshal.PtrToStringUni(buffer)?.Trim();
            return string.IsNullOrEmpty(name) ? null : name;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    // A prévia: uma frase para cada ajuste que muda, e nada para o que fica igual.
    public static IReadOnlyList<string> Changes(TuningState from, TuningState to)
    {
        var changes = new List<string>();
        void Add(string what, string before, string after)
        {
            if (before != after) changes.Add($"{what}: {before} → {after}");
        }
        string OnOffF(bool on) => on ? "ligadas" : "desligadas"; // feminino plural
        Add("Animações das janelas", OnOffF(from.WindowAnimations), OnOffF(to.WindowAnimations));
        Add("Animações dentro das janelas", OnOffF(from.ContentAnimations), OnOffF(to.ContentAnimations));
        Add("Transparência", from.Transparency ? "ligada" : "desligada", to.Transparency ? "ligada" : "desligada");
        Add("Plano de energia", PlanName(from.PowerPlan), PlanName(to.PowerPlan));
        Add("Modo de Jogo", from.GameMode ? "ligado" : "desligado", to.GameMode ? "ligado" : "desligado");
        // Os efeitos só entram se os dois lados os conhecem (null = fotografia antiga: não mexe).
        if (from.Effects is { } before && to.Effects is { } after)
            foreach (VisualEffect effect in Effects)
                Add(effect.Name, before.HasFlag(effect.Flag) ? "ligado" : "desligado",
                    after.HasFlag(effect.Flag) ? "ligado" : "desligado");
        return changes;
    }

    // O estado em frases, para a tela "como está agora".
    // Verdadeiro se, entre "from" e "to", muda algum efeito que fica no registro: esses o Windows
    // só passa a mostrar depois de sair da conta e entrar de novo.
    public static bool NeedsSignOut(TuningState from, TuningState to) =>
        from.Effects is { } before && to.Effects is { } after &&
        Effects.Any(e => e.Key is not null && before.HasFlag(e.Flag) != after.HasFlag(e.Flag));

    public static IReadOnlyList<string> Describe(TuningState s)
    {
        var lines = new List<string>
        {
            "Animações das janelas: " + (s.WindowAnimations ? "ligadas" : "desligadas"),
            "Animações dentro das janelas: " + (s.ContentAnimations ? "ligadas" : "desligadas"),
            "Transparência: " + (s.Transparency ? "ligada" : "desligada"),
            "Plano de energia: " + PlanName(s.PowerPlan),
            "Modo de Jogo: " + (s.GameMode ? "ligado" : "desligado"),
        };
        if (s.Effects is { } effects)
            lines.Add($"Efeitos visuais: {Effects.Count(e => effects.HasFlag(e.Flag))} de {Effects.Count} ligados");
        return lines;
    }

    // A "fotografia" que vai para o histórico e permite desfazer.
    public static string Serialize(TuningState state) => JsonSerializer.Serialize(state);

    // Lê uma fotografia do histórico. O arquivo pode ter sido editado por alguém, então conferimos:
    // tem de ser JSON válido e trazer um plano de energia de verdade.
    public static TuningState Parse(string json)
    {
        try
        {
            if (JsonSerializer.Deserialize<TuningState>(json) is { } state && state.PowerPlan != Guid.Empty)
                return state;
        }
        catch (JsonException) { }
        throw new InvalidDataException("Dados de desfazer inválidos.");
    }

    // ---------- O sistema de verdade ----------

    // As chaves que um perfil toca: as do TuneBox e as que o próprio Windows grava quando recebe
    // um ajuste (Control Panel\Desktop). É o que a cópia do registro (RegistryBackup) guarda.
    public static IReadOnlyList<string> Keys => [PersonalizeKey, GameBarKey,
        @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects",
        @"Control Panel\Desktop", @"Control Panel\Desktop\WindowMetrics",
        .. Effects.Where(e => e.Key is not null).Select(e => e.Key!).Distinct()];

    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string GameBarKey = @"Software\Microsoft\GameBar";

    // "user" é a raiz do registro do usuário: Registry.CurrentUser no app, uma chave de rascunho nos testes.
    public static TuningState Read(RegistryKey user)
    {
        var animation = new ANIMATIONINFO { cbSize = (uint)Marshal.SizeOf<ANIMATIONINFO>() };
        SystemParametersInfo(SPI_GETANIMATION, animation.cbSize, ref animation, 0);
        int content = 1;
        SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref content, 0);

        return new TuningState(
            WindowAnimations: animation.iMinAnimate != 0,
            ContentAnimations: content != 0,
            // Valor ausente = padrão do Windows = ligado, nos dois casos.
            Transparency: ReadFlag(user, PersonalizeKey, "EnableTransparency"),
            PowerPlan: ActivePowerPlan(),
            GameMode: ReadFlag(user, GameBarKey, "AutoGameModeEnabled"),
            Effects: ReadEffects(user));
    }

    // Lê os doze efeitos e junta os ligados num número só.
    private static VisualEffects ReadEffects(RegistryKey user)
    {
        VisualEffects on = VisualEffects.None;
        foreach (VisualEffect effect in Effects)
        {
            bool isOn;
            if (effect.Key is not null)
                isOn = ReadFlag(user, effect.Key, effect.Value!);
            else
            {
                int value = 1; // se o Windows não responder, conta como ligado (o padrão dele)
                SystemParametersInfo(effect.Get, 0, ref value, 0);
                isOn = value != 0;
            }
            if (isOn) on |= effect.Flag;
        }
        return on;
    }

    private static bool ReadFlag(RegistryKey user, string key, string name)
    {
        using RegistryKey? k = user.OpenSubKey(key);
        return k?.GetValue(name) is not int value || value != 0;
    }

    // Aplica só o que é diferente entre "from" e "to". O que já está certo não é tocado.
    public static void Apply(RegistryKey user, TuningState from, TuningState to)
    {
        if (from.WindowAnimations != to.WindowAnimations)
        {
            var animation = new ANIMATIONINFO
            {
                cbSize = (uint)Marshal.SizeOf<ANIMATIONINFO>(),
                iMinAnimate = to.WindowAnimations ? 1 : 0,
            };
            SystemParametersInfo(SPI_SETANIMATION, animation.cbSize, ref animation, SPIF_SAVE_AND_NOTIFY);
        }
        if (from.ContentAnimations != to.ContentAnimations)
            // Neste ajuste o valor vai no próprio parâmetro, não num ponteiro (assim manda a documentação).
            SystemParametersInfo(SPI_SETCLIENTAREAANIMATION, 0, to.ContentAnimations ? 1 : 0, SPIF_SAVE_AND_NOTIFY);
        if (from.Transparency != to.Transparency)
            WriteFlag(user, PersonalizeKey, "EnableTransparency", to.Transparency);
        if (from.GameMode != to.GameMode)
            WriteFlag(user, GameBarKey, "AutoGameModeEnabled", to.GameMode);
        if (from.Effects is { } before && to.Effects is { } after && before != after)
        {
            foreach (VisualEffect effect in Effects)
            {
                bool on = after.HasFlag(effect.Flag);
                if (before.HasFlag(effect.Flag) == on) continue; // já está certo: não toca
                if (effect.Key is not null)
                    WriteFlag(user, effect.Key, effect.Value!, on);
                else if (effect.Set == SPI_SETDRAGFULLWINDOWS)
                    // Este é o único em que o valor vai no segundo parâmetro (assim manda a documentação).
                    SystemParametersInfo(effect.Set, on ? 1u : 0u, (nint)0, SPIF_SAVE_AND_NOTIFY);
                else
                    SystemParametersInfo(effect.Set, 0, (nint)(on ? 1 : 0), SPIF_SAVE_AND_NOTIFY);
            }
            // Diz à janela "Opções de Desempenho" que a escolha é "Personalizar" (3); sem isto ela
            // continuaria marcando "Deixar o Windows escolher". É só o que essa janela mostra:
            // por isso não entra na fotografia nem volta no desfazer.
            using RegistryKey fx = user.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects");
            fx.SetValue("VisualFXSetting", 3, RegistryValueKind.DWord);
        }
        if (from.PowerPlan != to.PowerPlan)
        {
            Guid plan = to.PowerPlan;
            uint error = PowerSetActiveScheme(IntPtr.Zero, ref plan);
            if (error != 0)
                throw new IOException($"O Windows não aceitou o plano de energia (código {error}).");
        }
    }

    private static void WriteFlag(RegistryKey user, string key, string name, bool on)
    {
        using RegistryKey k = user.CreateSubKey(key);
        k.SetValue(name, on ? 1 : 0, RegistryValueKind.DWord);
    }

    // Os planos de energia que existem neste PC.
    public static IReadOnlyList<Guid> PowerPlans()
    {
        var plans = new List<Guid>();
        for (uint i = 0; ; i++)
        {
            Guid plan = Guid.Empty;
            uint size = 16; // um GUID tem 16 bytes
            if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ACCESS_SCHEME, i, ref plan, ref size) != 0)
                break; // código diferente de 0 = acabou a lista
            plans.Add(plan);
        }
        return plans;
    }

    private static Guid ActivePowerPlan()
    {
        // A função devolve um ponteiro para um GUID que ela mesma alocou; copiamos e liberamos.
        if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr pointer) != 0) return Guid.Empty;
        try { return Marshal.PtrToStructure<Guid>(pointer); }
        finally { LocalFree(pointer); }
    }

    // ---------- API do Windows ----------

    private const uint SPI_GETANIMATION = 0x0048, SPI_SETANIMATION = 0x0049;
    private const uint SPI_GETCLIENTAREAANIMATION = 0x1042, SPI_SETCLIENTAREAANIMATION = 0x1043;
    private const uint SPI_SETDRAGFULLWINDOWS = 0x0025;
    // Grava no perfil do usuário (1) e avisa os programas abertos que o ajuste mudou (2).
    private const uint SPIF_SAVE_AND_NOTIFY = 1 | 2;
    private const uint ACCESS_SCHEME = 16;

    // Cópia da struct ANIMATIONINFO do <winuser.h>: iMinAnimate liga a animação de minimizar e maximizar.
    [StructLayout(LayoutKind.Sequential)]
    private struct ANIMATIONINFO
    {
        public uint cbSize;
        public int iMinAnimate;
    }

    // A mesma função do Windows declarada três vezes, uma para cada tipo do terceiro parâmetro.
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref ANIMATIONINFO value, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, nint value, uint flags);

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr rootKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadFriendlyName(IntPtr rootKey, ref Guid scheme, IntPtr subGroup,
        IntPtr setting, IntPtr buffer, ref uint bufferSize);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr rootKey, ref Guid schemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerEnumerate(IntPtr rootKey, IntPtr scheme, IntPtr subGroup, uint accessFlags,
        uint index, ref Guid buffer, ref uint bufferSize);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}
