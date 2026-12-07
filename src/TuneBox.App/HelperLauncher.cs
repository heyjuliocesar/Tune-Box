using System.ComponentModel;
using System.Diagnostics;

namespace TuneBox.App;

// Inicia o ajudante (TuneBox.Helper.exe) como administrador. É o único ponto do App que pede o UAC.
internal static class HelperLauncher
{
    // Roda uma ação de administrador do catálogo e devolve o código de saída do ajudante
    // (ver HelperExit). Devolve null se o usuário respondeu "Não" ao pedido do Windows.
    // Só o identificador da ação é passado: nenhum comando, caminho ou chave.
    public static Task<int?> RunAsync(string actionId) => Task.Run<int?>(() =>
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "TuneBox.Helper.exe"),
            Arguments = actionId,
            UseShellExecute = true, // necessário para o Verb funcionar
            Verb = "runas",         // "runas" = executar como administrador (abre o UAC)
        };
        try
        {
            using Process helper = Process.Start(startInfo)!;
            helper.WaitForExit();
            return helper.ExitCode;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) // 1223 = o usuário clicou "Não" no UAC
        {
            return null;
        }
    });
}
