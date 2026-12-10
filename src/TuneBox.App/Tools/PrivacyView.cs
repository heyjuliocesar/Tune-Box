using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Privacidade": um interruptor para cada ajuste de privacidade que a conta do usuário pode
// mudar sem administrador. Não tem XAML: é montada aqui mesmo.
internal sealed class PrivacyView : UserControl
{
    private readonly TextBlock _state = Ui.State();

    // true enquanto a própria tela mexe num interruptor (ao voltar atrás), para o evento
    // "Toggled" não achar que foi o usuário.
    private bool _settingUp;

    public PrivacyView()
    {
        try
        {
            List<Card> cards = Privacy.Groups.Select(g => Card.Of(g.Title, g.Ids.Select(CreateRow))).ToList();
            cards.Add(Card.Of("Só nas Configurações do Windows",
            [
                new Row("\uE9D9", "Dados de diagnóstico", "O que o Windows envia à Microsoft",
                    Ui.Button("Abrir", OpenSettings, "Abrir a privacidade nas Configurações do Windows")),
            ]));
            Content = Ui.Page(
                Ui.Intro("Ligado é como o Windows vem de fábrica. Desligar não remove nenhum programa."),
                _state, new CardColumns(cards.Take(1), cards.Skip(1)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            _state.Text = "Não foi possível ler os ajustes de privacidade: " + Failure.Explain(e);
            Content = _state;
        }
    }

    private async void OpenSettings() => await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:privacy"));

    // A linha de um ajuste, pelo identificador que está no cartão (Privacy.Groups).
    private UIElement CreateRow(string id)
    {
        // 2.0: tela de bloqueio, apps sugeridos, localização, Recall e Otimização de Entrega.
        if (Tweaks.PrivacyExtra.FirstOrDefault(t => t.Id == id) is { } tweak)
            return TweakRows.Create(this, tweak, showFeature: true, text => _state.Text = text);

        PrivacySetting setting = Privacy.Settings.First(s => s.Id == id);
        var toggle = new ToggleSwitch { IsOn = Privacy.IsOn(Registry.CurrentUser, setting) };
        AutomationProperties.SetName(toggle, setting.Name);
        toggle.Toggled += (_, _) => OnToggled(toggle, setting);
        return new Row(setting.Glyph, setting.Name, setting.Hint, toggle);
    }

    private async void OnToggled(ToggleSwitch toggle, PrivacySetting setting)
    {
        if (_settingUp) return;
        bool wanted = toggle.IsOn;

        ActionCatalog.TryGet(ActionCatalog.PrivacyToggle, out CatalogAction? action);
        bool confirmed = await Ui.ConfirmAsync(XamlRoot,
            (wanted ? "Ligar: " : "Desligar: ") + setting.Name + "?",
            setting.What + "\n" + action!.Changes,
            // Frase simples no lugar dos selos "Seguro. Plausível:" (1.5).
            (action.Risk == Risk.Safe ? "É seguro e dá para desfazer" : ActionCatalog.Label(action.Risk))
                + ". É um ajuste de privacidade: não deixa o PC mais rápido."
                + (setting.Evidence == Evidence.NoProvenGain ? " Em versões recentes do Windows 11 pode não ter efeito." : ""),
            action.Undo,
            wanted ? "Ligar" : "Desligar");

        string? error = null;
        if (confirmed)
        {
            try
            {
                // Ordem importa: fotografa o valor atual, grava no histórico e SÓ ENTÃO altera.
                RegistryBackup.Save(Registry.CurrentUser, Privacy.Keys, "privacidade"); // 1.7: cópia das chaves em %LocalAppData%\TuneBox\registro antes de mexer.
                string undo = Privacy.Snapshot(Registry.CurrentUser, setting);
                await History.RecordThenRunAsync(History.UserPath, HistoryEntry.New(ActionCatalog.PrivacyToggle,
                    (wanted ? "Ligou: " : "Desligou: ") + setting.Name, setting.What, undo),
                    () => { Privacy.Set(Registry.CurrentUser, setting, wanted); return Task.FromResult(true); });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
            {
                error = "Não foi possível alterar: " + Failure.Explain(e);
            }
        }

        if (!confirmed || error is not null)
        {
            // Nada mudou: devolve o interruptor à posição anterior.
            _settingUp = true;
            toggle.IsOn = !wanted;
            _settingUp = false;
        }
        _state.Text = error ?? (confirmed ? $"{setting.Name}: {(wanted ? "ligado" : "desligado")}." : "");
    }
}
