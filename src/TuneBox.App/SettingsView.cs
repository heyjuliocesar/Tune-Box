using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App;

// A tela Configurações: uma lista simples com três partes (Papel de parede, Movimento e Sobre),
// cada uma num cartão. Só muda o próprio TuneBox; nada aqui mexe no Windows.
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
        StackPanel page = Ui.Page();

        // "with" copia as preferências trocando um campo; Prefs.Set grava e avisa a janela.
        page.Children.Add(Choice("Papel de parede",
            "O fundo animado. Os três primeiros mudam de cor conforme a área em foco.",
            Wallpapers.Select(w => w.Label),
            Array.FindIndex(Wallpapers, w => w.Kind == Prefs.Current.Background),
            columns: 3,
            i => Prefs.Set(Prefs.Current with { Background = Wallpapers[i].Kind })));

        page.Children.Add(Choice("Movimento",
            "Reduzido: as telas trocam na hora e o fundo fica parado.",
            ["Completo", "Reduzido"],
            Prefs.Current.ReducedMotion ? 1 : 0,
            columns: 2,
            i => Prefs.Set(Prefs.Current with { ReducedMotion = i == 1 })));

        // A versão vem do próprio programa (a do .csproj). ToString(3) = três números: 1.1.0.
        string version = typeof(SettingsView).Assembly.GetName().Version?.ToString(3) ?? "";
        page.Children.Add(new Card("Sobre",
            Ui.Note($"TuneBox {version}. Uma vida extra para o seu PC."),
            Ui.Note("Software livre, licença GPL-3.0: você pode usar, estudar, modificar e compartilhar."),
            Ui.Note("A organização das telas e o movimento foram inspirados em \"PS5 Interactive UI\", " +
                "de Jarrett Harris (Comunidade do Figma, licença CC BY 4.0). Só as ideias: nenhum ícone, imagem, " +
                "fonte, som ou marca veio de lá."),
            Ui.Note("Feito com .NET (licença MIT) e Windows App SDK (licença própria da Microsoft). " +
                "A lista completa está no arquivo THIRD-PARTY.md.")));

        Content = page;
    }

    // Uma parte com título, explicação e opções de escolha única. "onChange" recebe a posição
    // da opção escolhida. Action<int> = função que recebe um int e não devolve nada.
    private static Card Choice(string title, string hint, IEnumerable<string> options, int selected,
        int columns, Action<int> onChange)
    {
        // RadioButtons é o grupo de "bolinhas" do WinUI: só uma fica marcada, e as setas do
        // teclado andam entre elas.
        var group = new RadioButtons { MaxColumns = columns, Margin = new Thickness(22, 4, 22, 8) };
        foreach (string option in options) group.Items.Add(option);
        group.SelectedIndex = selected;
        AutomationProperties.SetName(group, title);
        // Inscrito só depois de marcar a opção atual, para a marcação inicial não contar como mudança.
        group.SelectionChanged += (_, _) =>
        {
            if (group.SelectedIndex >= 0) onChange(group.SelectedIndex);
        };

        return new Card(title, Ui.Note(hint), group);
    }
}
