using System.Runtime.InteropServices;

namespace TuneBox.Core;

// O que o app faz ao abrir: segue em frente ou se reabre pedindo administrador.
public enum Launch { Continue, Relaunch }

// A regra do administrador num lugar só, sem depender de tela, para poder ser testada.
// Desde a 1.5 o TuneBox roda inteiro como administrador (decisão do Júlio em 08/12/2026).
public static class Elevation
{
    // Abre sem pedir administrador: para os scripts de conferência e para as fotos. Nesse modo
    // as ações que exigem administrador respondem "sem administrador" e não rodam.
    public const string NoAdminFlag = "--sem-admin";

    public static Launch Decide(string[] args, bool elevated) =>
        elevated || args.Contains(NoAdminFlag) ? Launch.Continue : Launch.Relaunch;

    // A conta que roda o app é a mesma que está sentada no PC? Quando uma conta comum digita a
    // senha de outro administrador no pedido do Windows, o app passa a rodar como esse outro:
    // os ajustes "da sua conta" (privacidade, inicialização, perfis) seriam os dele.
    // Sem saber quem está na sessão (texto vazio), não alarma.
    public static bool SameAccount(string processUser, string sessionUser) =>
        sessionUser.Length == 0 || string.Equals(processUser, sessionUser, StringComparison.OrdinalIgnoreCase);

    // O nome da conta dona da sessão (quem fez o login na tela), perguntado ao Windows.
    // Devolve "" se o Windows não responder.
    public static string SessionUser()
    {
        const int CurrentSession = -1, UserName = 5; // WTS_CURRENT_SESSION e WTSUserName
        if (!WTSQuerySessionInformation(IntPtr.Zero, CurrentSession, UserName, out IntPtr buffer, out _))
            return "";
        try { return Marshal.PtrToStringUni(buffer) ?? ""; }
        finally { WTSFreeMemory(buffer); } // o Windows alocou o texto; nós liberamos, como um free() em C
    }

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "WTSQuerySessionInformationW")]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass,
        out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);
}
