using Microsoft.UI.Xaml;

namespace TuneBox.App;

// Ponto de partida do programa. O WinUI gera o "main" sozinho e chama esta classe.
public partial class App : Application
{
    // Guardar a janela num campo impede que o coletor de lixo a destrua.
    private Window? _window;

    public App()
    {
        InitializeComponent(); // carrega o App.xaml
    }

    // Chamado uma vez, quando o app começa.
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate(); // mostra a janela
    }
}
