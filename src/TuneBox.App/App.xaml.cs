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

    // Guardado num campo pelo mesmo motivo: enquanto o app vive, o "cadeado" continua nosso.
    private readonly Mutex? _oneInstance;

    // O app está rodando como administrador? Falso com --sem-admin ou se o pedido do Windows
    // foi recusado: nesse caso as ações de administrador respondem que não podem rodar.
    public static bool IsAdmin => Environment.IsPrivilegedProcess;

    // A conta do app é a de quem está no PC? Falso quando a senha digitada no pedido de
    // administrador foi a de OUTRA conta. Perguntado uma vez só ("Lazy" = na primeira leitura).
    private static readonly Lazy<bool> _sameAccount =
        new(() => Elevation.SameAccount(Environment.UserName, Elevation.SessionUser()));
    public static bool SameAccount => _sameAccount.Value;

    public App()
    {
        // Desde a 1.5 o TuneBox roda como administrador. Se abriu sem, ele se reabre pedindo e
        // esta cópia termina aqui, antes de montar qualquer tela. A regra mora no Core (Elevation).
        string[] args = Environment.GetCommandLineArgs().Skip(1).ToArray(); // o [0] é o próprio .exe

        // Segurança (R2-1): com uma variável que muda o .NET, o app não vira administrador. Antes de
        // pedir, olha o próprio ambiente e o registro da conta (de onde o Windows monta o ambiente
        // do processo administrador; achado na VM). Se já abriu como administrador (pelo
        // "Executar como administrador"), a variável já foi lida pelo .NET: avisa e fecha.
        Launch launch = Elevation.Decide(args, IsAdmin);
        IReadOnlyList<string> suspicious = IsAdmin ? SafeEnvironment.Suspicious(SafeEnvironment.Current())
            : launch == Launch.Relaunch ? SafeEnvironment.SuspiciousForElevation() : [];
        if (suspicious.Count > 0)
        {
            MessageBoxW(0, "O TuneBox fechou sem fazer nada.\n\nA sua conta tem esta variável de ambiente, " +
                "que pode fazer o .NET de um programa administrador carregar um programa de fora:\n\n" + string.Join("\n", suspicious) +
                "\n\nSe não foi você que a criou, um programa da sua conta pode estar tentando virar administrador: rode o antivírus. " +
                "Para apagar: Configurações > Sistema > Sobre > Configurações avançadas do sistema > Variáveis de ambiente. " +
                "Abra o TuneBox com o duplo clique normal, sem \"Executar como administrador\".",
                "TuneBox: variável de ambiente suspeita", 0x10); // 0x10 = ícone de erro
            Environment.Exit(1);
        }

        if (launch == Launch.Relaunch && RelaunchAsAdmin(args))
            Environment.Exit(0);

        // Uma janela só. Um Mutex com nome é um cadeado que o Windows inteiro enxerga: quem chega
        // depois descobre que ele já existe, traz a janela aberta para a frente e termina.
        // Duas janelas não sabiam o que a outra rodava (dois reparos juntos, por exemplo).
        // ponytail: o nome muda com o administrador, então uma janela comum (--sem-admin) e uma
        // de administrador ainda convivem. É o que os scripts de conferência precisam.
        _oneInstance = new Mutex(initiallyOwned: true, IsAdmin ? "TuneBox.administrador" : "TuneBox.comum", out bool first);
        if (!first)
        {
            using Process me = Process.GetCurrentProcess();
            foreach (Process other in Process.GetProcessesByName(me.ProcessName))
            {
                if (other.Id != me.Id && other.MainWindowHandle != 0)
                {
                    ShowWindow(other.MainWindowHandle, 9); // 9 = restaurar, se estiver minimizada
                    SetForegroundWindow(other.MainWindowHandle);
                }
                other.Dispose();
            }
            Environment.Exit(0);
        }

        InitializeComponent(); // carrega o App.xaml
        // Se algo quebrar sem tratamento, o motivo vai para o registro de diagnóstico (que só
        // existe quando os scripts de conferência ligam a variável TUNEBOX_MEDIR).
        UnhandledException += (_, e) => Diag.Log("erro sem tratamento: " + e.Exception);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ShowWindow(nint window, int command);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint type);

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
        // Segurança (R2-1): a cópia administrador herda o ambiente desta. Antes de pedir, sai tudo o
        // que muda o .NET e o PATH volta ao do PC inteiro.
        SafeEnvironment.CleanForElevation();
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
