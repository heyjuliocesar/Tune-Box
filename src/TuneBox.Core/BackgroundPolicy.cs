namespace TuneBox.Core;

public enum BackgroundMode
{
    Hidden,  // não aparece
    Frozen,  // aparece parado
    Running, // aparece animado
}

// A regra do fundo animado num lugar só, sem depender de tela, para poder ser testada.
public static class BackgroundPolicy
{
    public static BackgroundMode Decide(BackgroundKind kind, bool focused, bool animationsEnabled,
        bool onBattery, bool highContrast)
    {
        // Some: o usuário desligou, o PC está na bateria (economia), ou o alto contraste está
        // ligado (enfeite atrás do texto atrapalha quem precisa de contraste).
        if (kind == BackgroundKind.Off || onBattery || highContrast)
            return BackgroundMode.Hidden;

        // Fica parado: o Windows está com animações reduzidas, ou a janela não está em foco.
        if (!animationsEnabled || !focused)
            return BackgroundMode.Frozen;

        return BackgroundMode.Running;
    }
}
