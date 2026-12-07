using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Segurança": estado do antivírus e do firewall. Só leitura: nada aqui altera as proteções.
public sealed partial class SecurityView : UserControl
{
    public SecurityView()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private async void Load()
    {
        SecurityReport report = await Task.Run(SecurityStatus.Read);
        State.Text = Summaries.Security(report);

        AntivirusList.Children.Clear();
        if (report.Antivirus is null)
        {
            AntivirusList.Children.Add(Ui.StatusRow(Ui.Unknown, "Não foi possível ler",
                "O Windows não respondeu sobre o antivírus."));
        }
        else if (report.Antivirus.Count == 0)
        {
            AntivirusList.Children.Add(Ui.StatusRow(Ui.Warn, "Nenhum antivírus registrado no Windows",
                "Abra a Segurança do Windows para conferir a proteção contra vírus."));
        }
        else
        {
            foreach (AntivirusProduct product in report.Antivirus)
            {
                (string glyph, string detail) = (product.Enabled, product.UpToDate) switch
                {
                    (true, true) => (Ui.Ok, "Ligado e atualizado."),
                    (true, false) => (Ui.Warn, "Ligado, mas desatualizado. Abra o programa e procure por atualizações."),
                    _ => (Ui.Unknown, "Sem proteção ativa agora."),
                };
                AntivirusList.Children.Add(Ui.StatusRow(glyph, product.Name, detail));
            }
        }

        FirewallList.Children.Clear();
        if (report.Firewall is null)
        {
            FirewallList.Children.Add(Ui.StatusRow(Ui.Unknown, "Não foi possível ler",
                "O Windows não respondeu sobre o firewall."));
        }
        else
        {
            foreach (FirewallProfile profile in report.Firewall)
            {
                FirewallList.Children.Add(profile.Enabled
                    ? Ui.StatusRow(Ui.Ok, $"Perfil {profile.Name}", "Ligado.")
                    : Ui.StatusRow(Ui.Warn, $"Perfil {profile.Name}",
                        "Desligado. Você pode ligar de volta na Segurança do Windows."));
            }
        }
    }

    // Abre o aplicativo do próprio Windows. "windowsdefender:" é um endereço especial dele.
    private async void OpenWindowsSecurity_Click(object sender, RoutedEventArgs e)
    {
        await Windows.System.Launcher.LaunchUriAsync(new Uri("windowsdefender:"));
    }
}
