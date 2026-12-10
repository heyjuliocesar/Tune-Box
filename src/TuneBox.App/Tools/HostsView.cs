using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "Arquivo hosts": mostra o arquivo, deixa editar e grava com administrador, depois de
// conferir cada linha, guardar uma cópia e o texto de antes no histórico.
internal sealed class HostsView : UserControl
{
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _text = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.NoWrap,
        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
        MinHeight = 260,
        MaxHeight = 420,
        IsSpellCheckEnabled = false,
    };
    private string _original = "";

    public HostsView()
    {
        AutomationProperties.SetName(_text, "Conteúdo do arquivo hosts");
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        ScrollViewer.SetHorizontalScrollBarVisibility(_text, ScrollBarVisibility.Auto);

        var save = new Button { Content = "Gravar" };
        AutomationProperties.SetName(save, "Gravar o arquivo hosts");
        save.Click += (_, _) => Save();
        var reload = new Button { Content = "Descartar o que mudei" };
        reload.Click += (_, _) => Load();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        buttons.Children.Add(save);
        buttons.Children.Add(reload);

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Text = "Cada linha é um endereço e um ou mais nomes de site (exemplo: 0.0.0.0 site.com bloqueia site.com). " +
                   "Linhas que começam com # são comentários. Uma linha errada pode deixar um site sem abrir." +
                   (App.IsAdmin ? "" : " Gravar pede o TuneBox aberto como administrador."),
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });
        page.Children.Add(_text);
        page.Children.Add(buttons);
        page.Children.Add(_state);
        Content = page;
        Loaded += (_, _) => Load();
    }

    private void Load()
    {
        try
        {
            _original = File.ReadAllText(Hosts.FilePath);
            _text.Text = _original.Replace("\r\n", "\r");
            _state.Text = "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _state.Text = "Não foi possível ler o arquivo hosts: " + Failure.Explain(e);
        }
    }

    private async void Save()
    {
        // A caixa de texto do WinUI separa as linhas com \r; o arquivo usa \r\n.
        string text = _text.Text.Replace("\r\n", "\r").Replace("\r", "\r\n");
        if (text == _original) { _state.Text = "Nada mudou."; return; }
        IReadOnlyList<int> bad = Hosts.Validate(text);
        if (bad.Count > 0)
        {
            _state.Text = "Nada foi gravado. Linhas com erro: " + string.Join(", ", bad.Take(10)) +
                ". Cada linha precisa ser um endereço e um nome (ou um comentário com #).";
            return;
        }

        string old = _original;
        _state.Text = await AdminActions.ConfirmAndRunAsync(this, Hosts.SaveActionId, "Gravar o arquivo hosts?",
            undoData: old,
            beforeRun: () =>
            {
                // A cópia do arquivo de antes, além do texto no histórico.
                SafePath.WriteText(Path.Combine(Hosts.BackupFolder, $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_hosts.txt"), old,
                    new System.Text.UTF8Encoding(false), append: false);
                Hosts.Pending = text;
            }) ?? "";
        Load();
    }
}
