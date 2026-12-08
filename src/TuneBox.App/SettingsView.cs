using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TuneBox.Core;

namespace TuneBox.App;

// A tela Configurações: uma lista simples com três partes (Papel de parede, Movimento e Sobre),
// separadas por linhas finas. Só muda o próprio TuneBox; nada aqui mexe no Windows.
// Não tem XAML: a tela é pequena e é montada aqui mesmo.
internal sealed class SettingsView : UserControl
{
    // Os papéis de parede, na ordem em que aparecem: o nome na tela e o valor gravado.
    // Um fundo novo = uma linha aqui (e a classe dele, criada em MainWindow.CreateBackground).
    private static readonly (string Label, BackgroundKind Kind)[] Wallpapers =
    [
        ("Palco de luz", BackgroundKind.LightStage), ("Esferas", BackgroundKind.Spheres),
        ("Aurora", BackgroundKind.Aurora), ("Hiperespaço", BackgroundKind.Hyperspace),
        ("Partículas", BackgroundKind.Particles), ("Retrô neon", BackgroundKind.RetroNeon),
        ("Fase em pixel", BackgroundKind.PixelStage), ("Painel de jogo", BackgroundKind.GamePanel),
        ("Desligado", BackgroundKind.Off),
    ];

    public SettingsView()
    {
        var page = new StackPanel { Spacing = 20 };

        // "with" copia as preferências trocando um campo; Prefs.Set grava e avisa a janela.
        page.Children.Add(Choice("Papel de parede",
            "O fundo animado. Os três primeiros mudam de cor conforme a área em foco.",
            Wallpapers.Select(w => w.Label),
            Array.FindIndex(Wallpapers, w => w.Kind == Prefs.Current.Background),
            columns: 3,
            i => Prefs.Set(Prefs.Current with { Background = Wallpapers[i].Kind })));

        page.Children.Add(Line());
        page.Children.Add(Choice("Movimento",
            "Reduzido: as telas trocam na hora e o fundo fica parado.",
            ["Completo", "Reduzido"],
            Prefs.Current.ReducedMotion ? 1 : 0,
            columns: 2,
            i => Prefs.Set(Prefs.Current with { ReducedMotion = i == 1 })));

        page.Children.Add(Line());
        // A versão vem do próprio programa (a do .csproj). ToString(3) = três números: 1.1.0.
        string version = typeof(SettingsView).Assembly.GetName().Version?.ToString(3) ?? "";
        var about = new StackPanel { Spacing = 8 };
        about.Children.Add(Heading("Sobre"));
        about.Children.Add(Text($"TuneBox {version}. Uma vida extra para o seu PC."));
        about.Children.Add(Text("Software livre, licença GPL-3.0: você pode usar, estudar, modificar e compartilhar."));
        about.Children.Add(Text("A organização das telas e o movimento foram inspirados em \"PS5 Interactive UI\", " +
            "de Jarrett Harris (Comunidade do Figma, licença CC BY 4.0). Só as ideias: nenhum ícone, imagem, " +
            "fonte, som ou marca veio de lá."));
        about.Children.Add(Text("Feito com .NET (licença MIT) e Windows App SDK (licença própria da Microsoft). " +
            "A lista completa está no arquivo THIRD-PARTY.md."));
        page.Children.Add(about);

        Content = page;
    }

    // Uma parte com título, explicação e opções de escolha única. "onChange" recebe a posição
    // da opção escolhida. Action<int> = função que recebe um int e não devolve nada.
    private static StackPanel Choice(string title, string hint, IEnumerable<string> options, int selected,
        int columns, Action<int> onChange)
    {
        // RadioButtons é o grupo de "bolinhas" do WinUI: só uma fica marcada, e as setas do
        // teclado andam entre elas.
        var group = new RadioButtons { MaxColumns = columns };
        foreach (string option in options) group.Items.Add(option);
        group.SelectedIndex = selected;
        AutomationProperties.SetName(group, title);
        // Inscrito só depois de marcar a opção atual, para a marcação inicial não contar como mudança.
        group.SelectionChanged += (_, _) =>
        {
            if (group.SelectedIndex >= 0) onChange(group.SelectedIndex);
        };

        var part = new StackPanel { Spacing = 6 };
        part.Children.Add(Heading(title));
        part.Children.Add(new TextBlock { Text = hint, Style = (Style)Application.Current.Resources["TuneBoxHintStyle"] });
        part.Children.Add(group);
        return part;
    }

    private static TextBlock Heading(string text)
    {
        var heading = new TextBlock { Text = text, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
        AutomationProperties.SetHeadingLevel(heading, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        return heading;
    }

    private static TextBlock Text(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    private static Border Line() => new()
    {
        Height = 1,
        Background = (Brush)Application.Current.Resources["TuneBoxLineBrush"],
    };
}
