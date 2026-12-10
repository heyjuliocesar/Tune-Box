using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "Atalhos do Windows": botões que só abrem telas do próprio Windows. Não mudam nada,
// por isso não pedem confirmação.
internal sealed class ShortcutsView : UserControl
{
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };

    public ShortcutsView()
    {
        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Text = "Cada botão abre uma tela do Windows. O TuneBox não muda nada aqui.",
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });
        page.Children.Add(_state);
        foreach (Shortcut s in Network.Shortcuts)
        {
            var open = new Button { Content = "Abrir" };
            AutomationProperties.SetName(open, "Abrir: " + s.Name);
            open.Click += async (_, _) => _state.Text = await OpenAsync(s);
            page.Children.Add(Ui.ActionRow(s.Name, s.What, open, wrap: true));
        }
        Content = page;
    }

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
