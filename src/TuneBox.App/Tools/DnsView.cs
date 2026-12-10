using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "DNS": mostra o DNS de cada placa de rede, troca por um serviço da lista, volta ao
// automático e limpa o cache. O DNS de antes vai para o histórico antes de trocar.
internal sealed class DnsView : UserControl
{
    private readonly TextBlock _state = Ui.State();
    private readonly RowList _current = new();
    private IReadOnlyList<DnsSetting> _adapters = [];

    public DnsView()
    {
        var rows = new List<UIElement>();
        foreach (DnsProvider p in Network.Providers)
            rows.Add(new Row(p.Id switch { "quad9" => "\uEA18", "adguard" => "\uE8F8", _ => "\uE774" }, p.Name, p.What,
                Ui.Button("Usar", () => Change(Network.DnsActionId(p), "Usar o DNS " + p.Name + "?", string.Join(", ", p.V4)), "Usar " + p.Name)));
        rows.Add(new Row("\uE777", "Automático", "O DNS que a sua rede fornece, como o Windows vem de fábrica.",
            Ui.Button("Usar", () => Change(Network.DnsAutomaticId, "Voltar ao DNS automático?"), "Voltar ao automático")));

        Content = Ui.Page(
            Ui.Intro("O DNS diz ao PC em qual endereço fica cada site. Trocar não garante internet mais rápida; alguns serviços bloqueiam sites perigosos ou anúncios." +
                (App.IsAdmin ? "" : " Trocar pede o TuneBox aberto como administrador.")),
            _state,
            new Card("Agora", _current),
            Card.Of("Trocar", rows),
            Card.Of("Um site não abre?",
            [
                new Row("\uE72C", "Limpar o cache de DNS", "Ajuda quando um site mudou de endereço. Não muda nenhum ajuste.",
                    Ui.Button("Limpar", async () => _state.Text = await AdminActions.ConfirmAndRunAsync(this, Network.FlushDnsId, "Limpar o cache de DNS?") ?? "", "Limpar o cache")),
            ]));
        Loaded += (_, _) => Load();
    }

    private async void Load()
    {
        _adapters = await Task.Run(Network.ReadAdapters);
        _current.Children.Clear();
        if (_adapters.Count == 0) _current.Children.Add(Ui.Note("Nenhuma placa de rede conectada."));
        foreach (DnsSetting a in _adapters)
            _current.Children.Add(new Row("\uE968", a.Name, Summaries.Dns([a])));
    }

    private async void Change(string actionId, string title, string? servers = null)
    {
        IReadOnlyList<DnsSetting> before = await Task.Run(Network.ReadAdapters);
        if (before.Count == 0) { _state.Text = "Nenhuma placa de rede conectada: não há o que trocar."; return; }
        _state.Text = await AdminActions.ConfirmAndRunAsync(this, actionId, title,
            extra: (servers is null ? "" : "Endereços: " + servers + ".\n") + "Placas que mudam: " + string.Join(", ", before.Select(a => a.Name)) + ".",
            undoData: Network.Snapshot(before)) ?? "";
        Load();
    }
}
