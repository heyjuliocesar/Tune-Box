using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using TuneBox.Core;

namespace TuneBox.App;

// A janela do protótipo. "partial" porque a outra metade da classe é gerada a partir do
// MainWindow.xaml (é de lá que vêm RamText, RamBar, AdminButton, AdminResult e StarHost).
public sealed partial class MainWindow : Window
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private readonly DispatcherQueueTimer _ramTimer;
    private readonly Hyperspace _background;

    public MainWindow()
    {
        InitializeComponent(); // monta os controles descritos no XAML
        Title = "TuneBox";
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1100, 700));

        _background = new Hyperspace(StarHost);

        // Timer da RAM: dispara na própria thread da interface, uma vez por segundo.
        // ponytail: ler a RAM leva microssegundos, então não precisa de thread separada.
        // Leituras lentas (saúde do disco, por exemplo) devem ir para Task.Run na 0.1.
        _ramTimer = DispatcherQueue.CreateTimer();
        _ramTimer.Interval = TimeSpan.FromSeconds(1);
        _ramTimer.Tick += (_, _) =>
        {
            ShowRam();
            // Rede de segurança: se o app abrir sem receber o foco (iniciado por outro programa,
            // por exemplo), o WinUI avisa "ativado" mesmo assim e nunca avisa "desativado".
            // Conferir o foco real aqui corrige o fundo em no máximo 1 segundo.
            _background.SetRunning(GetForegroundWindow() == WinRT.Interop.WindowNative.GetWindowHandle(this));
        };
        ShowRam();
        _ramTimer.Start();

        VisibilityChanged += OnVisibilityChanged; // minimizou / restaurou
        Activated += OnActivated;                 // ganhou / perdeu o foco

        LogFirstFrame();
    }

    private void ShowRam()
    {
        MemoryStatus memory = SystemMemory.Read();
        const double GiB = 1024.0 * 1024 * 1024;
        RamText.Text = string.Format(PtBr, "RAM em uso: {0:F1} GB de {1:F1} GB ({2:F0}%)",
            memory.UsedBytes / GiB, memory.TotalBytes / GiB, memory.UsedPercent);
        // Porcentagem inteira de propósito: a barra do WinUI anima a cada mudança de valor, e
        // mandar um número quebrado diferente todo segundo custava ~6% de um núcleo (medido).
        // Com o valor arredondado, atribuir o mesmo número de novo não faz nada.
        RamBar.Value = Math.Round(memory.UsedPercent);
    }

    // Janela minimizada não é visível: para o timer. Ao voltar, atualiza na hora e religa.
    private void OnVisibilityChanged(object sender, WindowVisibilityChangedEventArgs e)
    {
        if (e.Visible)
        {
            ShowRam();
            _ramTimer.Start();
        }
        else
        {
            _ramTimer.Stop();
        }
        Diag.Log(e.Visible ? "ram: timer ligado" : "ram: timer parado");
    }

    // O fundo só anima com a janela em foco. Minimizar também tira o foco, então cobre os dois casos.
    private void OnActivated(object sender, WindowActivatedEventArgs e)
    {
        Diag.Log($"foco: {e.WindowActivationState}");
        _background.SetRunning(e.WindowActivationState != WindowActivationState.Deactivated);
    }

    // "async void" só é aceitável em tratadores de evento como este: permite usar "await"
    // para esperar o ajudante sem congelar a janela.
    private async void AdminButton_Click(object sender, RoutedEventArgs e)
    {
        AdminButton.IsEnabled = false;
        AdminResult.Text = "Aguardando a confirmação do Windows…";
        try
        {
            // Task.Run joga a espera para outra thread; a interface continua respondendo.
            int exitCode = await Task.Run(() => RunHelperElevated(ActionCatalog.TestIsElevated));
            AdminResult.Text = exitCode switch
            {
                HelperExit.Yes => "Funcionou: o ajudante rodou como administrador. Nada foi alterado no PC.",
                HelperExit.No => "O ajudante rodou, mas sem privilégio de administrador.",
                HelperExit.Refused => "O ajudante recusou o pedido: a ação não está no catálogo.",
                _ => $"O ajudante terminou com um código inesperado ({exitCode}).",
            };
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) // 1223 = o usuário clicou "Não" no UAC
        {
            AdminResult.Text = "Você cancelou o pedido de administrador. Nada foi alterado.";
        }
        catch (Exception ex)
        {
            AdminResult.Text = "Não foi possível iniciar o ajudante: " + ex.Message;
        }
        finally
        {
            AdminButton.IsEnabled = true;
        }
    }

    // Inicia o TuneBox.Helper.exe que está na mesma pasta do app, pedindo administrador.
    // Só o identificador da ação é passado: nenhum comando, caminho ou chave.
    private static int RunHelperElevated(string actionId)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "TuneBox.Helper.exe"),
            Arguments = actionId,
            UseShellExecute = true, // necessário para o Verb funcionar
            Verb = "runas",         // "runas" = executar como administrador (abre o UAC)
        };
        using Process helper = Process.Start(startInfo)!;
        helper.WaitForExit();
        return helper.ExitCode;
    }

    // Função da API do Windows: devolve a janela que está com o foco agora.
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    // Só para as medições: anota quanto tempo passou do início do processo até o primeiro quadro desenhado.
    private void LogFirstFrame()
    {
        void OnRendered(object? sender, RenderedEventArgs e)
        {
            CompositionTarget.Rendered -= OnRendered;
            double ms = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
            Diag.Log($"primeiro quadro: {ms:F0} ms");
        }
        CompositionTarget.Rendered += OnRendered;
    }
}
