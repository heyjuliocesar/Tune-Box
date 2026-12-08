using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using TuneBox.Core;

namespace TuneBox.App;

// Ponto de partida do programa. O WinUI gera o "main" sozinho e chama esta classe.
public partial class App : Application
{
    // Guardar a janela num campo impede que o coletor de lixo a destrua.
    private Window? _window;

    // O app está rodando como administrador? Falso com --sem-admin ou se o pedido do Windows
    // foi recusado: nesse caso as ações de administrador respondem que não podem rodar.
    public static bool IsAdmin => Environment.IsPrivilegedProcess;

    public App()
    {
        // Desde a 1.5 o TuneBox roda como administrador. Se abriu sem, ele se reabre pedindo e
        // esta cópia termina aqui, antes de montar qualquer tela. A regra mora no Core (Elevation).
        string[] args = Environment.GetCommandLineArgs().Skip(1).ToArray(); // o [0] é o próprio .exe
        if (Elevation.Decide(args, IsAdmin) == Launch.Relaunch && RelaunchAsAdmin(args))
            Environment.Exit(0);

        InitializeComponent(); // carrega o App.xaml
        // Se algo quebrar sem tratamento, o motivo vai para o registro de diagnóstico (que só
        // existe quando os scripts de conferência ligam a variável TUNEBOX_MEDIR).
        UnhandledException += (_, e) => Diag.Log("erro sem tratamento: " + e.Exception);
    }

    // Abre outra cópia do app como administrador. Devolve false se o usuário respondeu "Não" ao
    // pedido do Windows: aí esta cópia continua, sem administrador.
    private static bool RelaunchAsAdmin(string[] args)
    {
        var startInfo = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = true, // necessário para o Verb funcionar
            Verb = "runas",         // "runas" = executar como administrador (abre o pedido do Windows)
        };
        foreach (string arg in args) startInfo.ArgumentList.Add(arg);
        try
        {
            Process.Start(startInfo)?.Dispose();
            return true;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) // 1223 = o usuário clicou "Não"
        {
            return false;
        }
    }

    // Roda uma ação de administrador do catálogo fora da thread da interface (para a janela não
    // travar) e devolve o código e, se deu errado, o motivo. Só o identificador é passado.
    public static Task<AdminResult> RunAdminAsync(string actionId) =>
        Task.Run(() => ActionCatalog.RunAdmin(actionId, IsAdmin));

    // Chamado uma vez, quando o app começa.
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate(); // mostra a janela
    }
}
