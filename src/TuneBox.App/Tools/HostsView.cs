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
    private readonly TextBlock _state = Ui.State(inCard: true);
    private readonly TextBox _text = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.NoWrap,
        FontFamily = new FontFamily("Cascadia Mono, Consolas"),
        MinHeight = 260,
        MaxHeight = 420,
        IsSpellCheckEnabled = false,
        CornerRadius = new CornerRadius(12),
        Margin = new Thickness(22, 4, 22, 4),
    };
    private string _original = "";

    public HostsView()
    {
        AutomationProperties.SetName(_text, "Conteúdo do arquivo hosts");
        ScrollViewer.SetHorizontalScrollBarVisibility(_text, ScrollBarVisibility.Auto);

        Content = Ui.Page(
            Ui.Intro("Cada linha é um endereço e um ou mais sites. Exemplo: 0.0.0.0 site.com bloqueia site.com. " +
                "Linhas com # são comentários. Uma linha errada pode deixar um site sem abrir." +
                (App.IsAdmin ? "" : " Gravar pede o TuneBox aberto como administrador.")),
            new Card("Conteúdo do arquivo", _text,
                Ui.Bar(Ui.Button("Gravar", Save, "Gravar o arquivo hosts"), Ui.Button("Descartar o que mudei", Load)),
                _state));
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
