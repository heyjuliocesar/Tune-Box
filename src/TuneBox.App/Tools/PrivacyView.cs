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
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _list = new() { Spacing = 14 };

    // true enquanto a própria tela mexe num interruptor (ao voltar atrás), para o evento
    // "Toggled" não achar que foi o usuário.
    private bool _settingUp;

    public PrivacyView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        var settings = new Button { Content = "Abrir a privacidade nas Configurações do Windows" };
        settings.Click += async (_, _) => await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:privacy"));

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(Hint(
            "Cada interruptor é um ajuste do Windows, o mesmo que as Configurações do Windows mudam. " +
            "Recall e Otimização de Entrega valem para o PC inteiro e pedem o TuneBox aberto como administrador. " +
            "Ligado é como o Windows vem de fábrica. Desligar não remove nenhum programa, e tudo volta pelo Histórico. " +
            "Alguns ajustes só aparecem depois de sair da conta e entrar de novo."));
        page.Children.Add(_state);
        page.Children.Add(_list);
        page.Children.Add(Ui.Heading("Só nas Configurações do Windows"));
        page.Children.Add(Hint(
            "O nível de dados de diagnóstico enviados à Microsoft fica em Privacidade e segurança, nas Configurações do Windows."));
        page.Children.Add(settings);
        Content = page;

        Loaded += (_, _) => Load();
    }

    private static TextBlock Hint(string text) =>
        new() { Text = text, Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] };

    private void Load()
    {
        _list.Children.Clear();
        try
        {
            foreach (PrivacySetting setting in Privacy.Settings)
                _list.Children.Add(CreateRow(setting, Privacy.IsOn(Registry.CurrentUser, setting)));
            // 2.0: tela de bloqueio, apps sugeridos, localização, Recall e Otimização de Entrega.
            foreach (Tweak tweak in Tweaks.PrivacyExtra)
                _list.Children.Add(TweakRows.Create(this, tweak, showFeature: true, text => _state.Text = text));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            _state.Text = "Não foi possível ler os ajustes de privacidade: " + Failure.Explain(e);
        }
    }

    // Uma linha: nome e explicação à esquerda, interruptor à direita.
    private FrameworkElement CreateRow(PrivacySetting setting, bool on)
    {
        var toggle = new ToggleSwitch { IsOn = on, OnContent = "Ligado", OffContent = "Desligado", MinWidth = 0 };
        AutomationProperties.SetName(toggle, setting.Name);
        toggle.Toggled += (_, _) => OnToggled(toggle, setting);

        // O selo avisa quando o Windows mais novo pode ignorar o ajuste.
        string detail = setting.Evidence == Evidence.NoProvenGain
            ? setting.What + " Em versões recentes do Windows 11 este ajuste pode não ter efeito."
            : setting.What;
        return Ui.ActionRow(setting.Name, detail, toggle, wrap: true);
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
