using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "Atalhos do Windows": botões que só abrem telas do próprio Windows. Não mudam nada,
// por isso não pedem confirmação.
internal sealed class ShortcutsView : UserControl
{
    private readonly TextBlock _state = Ui.State();

    public ShortcutsView()
    {
        List<UIElement> rows = Network.Shortcuts.Select(s => (UIElement)new Row(Glyph(s.Id), s.Name, s.What,
            Ui.Button("Abrir", async () => _state.Text = await OpenAsync(s), "Abrir: " + s.Name))).ToList();
        int half = (rows.Count + 1) / 2;
        Content = Ui.Page(Ui.Intro("Cada botão abre uma tela do Windows. O TuneBox não muda nada aqui."), _state,
            new CardColumns([Card.Of(null, rows.Take(half))], [Card.Of(null, rows.Skip(half))]));
    }

    private static string Glyph(string id) => id switch
    {
        "apps" => "\uE71D",
        "seguranca" => "\uEA18",
        "windows-update" => "\uE895",
        "som" => "\uE767",
        "rede" => "\uE774",
        "impressoras" => "\uE749",
        "data-hora" => "\uE787",
        "energia" => "\uE945",
        "armazenamento" => "\uEDA2",
        _ => "\uE772",
    };

    // Também usada pela tela Aparência e uso (o botão dos Widgets).
    internal static async Task<string> OpenAsync(Shortcut s)
    {
        try
        {
            // Os alvos vêm de uma lista fixa do código (Network.Shortcuts).
            if (s.Target.EndsWith(".msc", StringComparison.Ordinal))
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, s.Target)) { UseShellExecute = true })?.Dispose();
            else if (!await Windows.System.Launcher.LaunchUriAsync(new Uri(s.Target)))
                return "O Windows não abriu " + s.Name + ".";
            return "";
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return "Não foi possível abrir " + s.Name + ": " + Failure.Explain(e);
        }
    }
}
