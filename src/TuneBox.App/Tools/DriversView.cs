using System.Management;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Drivers": lista os drivers que não são da Microsoft e leva à página oficial de cada
// fabricante conhecido. Só leitura: o TuneBox não baixa nem instala driver.
// Não tem XAML: a tela é uma lista montada aqui mesmo.
internal sealed class DriversView : UserControl
{
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _sources = new() { Spacing = 8 };
    private readonly StackPanel _list = new() { Spacing = 14 };
    private readonly AutoSuggestBox _search;

    public DriversView()
    {
        // O leitor de tela anuncia quando o texto de estado muda.
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetLiveSetting(_state,
            Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        _search = Ui.SearchBox("Procurar driver", query => Ui.Filter(_list, query));

        var page = new StackPanel { Spacing = 18 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Driver é o programa que faz o Windows conversar com um aparelho, como a placa de vídeo. " +
                   "Aqui aparecem os que não vieram da Microsoft. O TuneBox não baixa nem instala driver e não " +
                   "sabe qual é a versão mais nova: ele mostra o que está instalado e leva à página oficial.",
        });
        page.Children.Add(_state);
        page.Children.Add(_sources);
        page.Children.Add(_search);
        page.Children.Add(_list);
        Content = page;

        Loaded += (_, _) => Load();
    }

    private async void Load()
    {
        _state.Text = "Lendo os drivers (leva alguns segundos)...";

        // A consulta ao Windows demora: roda em outra thread e o "await" libera a interface.
        IReadOnlyList<DriverInfo>? drivers = await Task.Run(() =>
        {
            try { return Drivers.ThirdParty(Drivers.Read()); }
            catch (Exception e) when (e is ManagementException or UnauthorizedAccessException) { return null; }
        });

        if (drivers is null)
        {
            _state.Text = "Não foi possível ler os drivers.";
            return;
        }
        _state.Text = drivers.Count == 1
            ? "1 driver de outro fabricante."
            : $"{drivers.Count} drivers de outros fabricantes.";

        // Os botões: um para cada fabricante conhecido que tem driver neste PC, e o Windows Update.
        _sources.Children.Add(Ui.Heading("Onde buscar versões novas"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (DriverSource source in drivers.Select(d => Drivers.Source(d.Provider)).OfType<DriverSource>().Distinct())
            buttons.Children.Add(LinkButton("Página da " + source.Name, source.Url));
        buttons.Children.Add(LinkButton("Windows Update", Drivers.WindowsUpdate));
        _sources.Children.Add(buttons);

        // A lista já vem ordenada por tipo: um título a cada vez que o tipo muda.
        string? kind = null;
        foreach (DriverInfo driver in drivers)
        {
            if (Drivers.Kind(driver.ClassCode) != kind)
            {
                kind = Drivers.Kind(driver.ClassCode);
                TextBlock heading = Ui.Heading(kind);
                heading.Margin = new Thickness(0, 8, 0, 0);
                _list.Children.Add(heading);
            }
            string date = driver.Date is { } d ? d.ToString("dd/MM/yyyy") : "data não informada";
            _list.Children.Add(Ui.Searchable(Ui.StatusRow(Ui.Info, driver.Device,
                $"{driver.Provider} · versão {driver.Version} · {date}"), driver.Device + " " + driver.Provider));
        }
    }

    // Um botão que abre um endereço fixo (vindo do Core) no navegador ou nas Configurações do
    // Windows. A dica do botão mostra o endereço antes do clique.
    private Button LinkButton(string text, Uri address)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(new FontIcon { Glyph = "", FontSize = 14 }); // "abrir em outra janela"
        content.Children.Add(new TextBlock { Text = text });

        var button = new Button { Content = content };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, "Abrir: " + text);
        ToolTipService.SetToolTip(button, address.Scheme == "https" ? address.AbsoluteUri : "Abre as Configurações do Windows");
        button.Click += async (_, _) =>
        {
            // LaunchUriAsync pede ao Windows para abrir o endereço no programa padrão.
            if (!await Windows.System.Launcher.LaunchUriAsync(address))
                _state.Text = "O Windows não conseguiu abrir " + text + ".";
        };
        return button;
    }
}
