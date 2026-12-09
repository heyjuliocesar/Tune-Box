using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "DNS": mostra o DNS de cada placa de rede, troca por um serviço da lista, volta ao
// automático e limpa o cache. O DNS de antes vai para o histórico antes de trocar.
internal sealed class DnsView : UserControl
{
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _current = new() { Spacing = 4 };
    private IReadOnlyList<DnsSetting> _adapters = [];

    public DnsView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(Hint("O DNS é quem diz ao PC em qual endereço fica cada site. Trocar não deixa a internet mais rápida " +
            "de forma garantida; alguns serviços bloqueiam sites perigosos ou anúncios." +
            (App.IsAdmin ? "" : " Trocar pede o TuneBox aberto como administrador.")));
        page.Children.Add(Ui.Heading("Agora"));
        page.Children.Add(_current);
        page.Children.Add(_state);
        page.Children.Add(Ui.Heading("Trocar"));
        foreach (DnsProvider p in Network.Providers)
            page.Children.Add(Ui.ActionRow(p.Name, p.What + " Endereços: " + string.Join(", ", p.V4) + ".",
                Button("Usar " + p.Name, () => Change(Network.DnsActionId(p), "Usar o DNS " + p.Name + "?")), wrap: true));
        page.Children.Add(Ui.ActionRow("Automático", "O DNS que a sua rede fornece, como o Windows vem de fábrica.",
            Button("Voltar ao automático", () => Change(Network.DnsAutomaticId, "Voltar ao DNS automático?")), wrap: true));
        page.Children.Add(Ui.Heading("Cache"));
        page.Children.Add(Ui.ActionRow("Limpar o cache de DNS",
            "Ajuda quando um site mudou de endereço e não abre. Não muda nenhum ajuste.",
            Button("Limpar o cache", async () => _state.Text = await AdminActions.ConfirmAndRunAsync(this, Network.FlushDnsId, "Limpar o cache de DNS?") ?? ""),
            wrap: true));
        Content = page;
        Loaded += (_, _) => Load();
    }

    private static TextBlock Hint(string text) =>
        new() { Text = text, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] };

    private static Button Button(string text, Action click)
    {
        var b = new Button { Content = text };
        b.Click += (_, _) => click();
        return b;
    }

    private async void Load()
    {
        _adapters = await Task.Run(Network.ReadAdapters);
        _current.Children.Clear();
        if (_adapters.Count == 0) _current.Children.Add(new TextBlock { Text = "Nenhuma placa de rede conectada." });
        foreach (DnsSetting a in _adapters)
            _current.Children.Add(new TextBlock
            {
                Text = $"{a.Name}: " + Summaries.Dns([a]),
                TextWrapping = TextWrapping.Wrap,
            });
    }

    private async void Change(string actionId, string title)
    {
        IReadOnlyList<DnsSetting> before = await Task.Run(Network.ReadAdapters);
        if (before.Count == 0) { _state.Text = "Nenhuma placa de rede conectada: não há o que trocar."; return; }
        _state.Text = await AdminActions.ConfirmAndRunAsync(this, actionId, title,
            extra: "Placas que mudam: " + string.Join(", ", before.Select(a => a.Name)) + ".",
            undoData: Network.Snapshot(before)) ?? "";
        Load();
    }
}
