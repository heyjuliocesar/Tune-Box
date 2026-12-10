using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TuneBox.Core;
using Windows.Foundation;

namespace TuneBox.App;

// 2.1: as peças das listas e dos ajustes, com a cara da fileira do início. Um cartão (Card) guarda
// uma lista (RowList) de linhas (Row); CardColumns põe os cartões em duas colunas.

// Uma linha: o bloco com o ícone, o nome e a explicação, e à direita o controle que age sobre ela
// (um interruptor, um botão, uma caixa de marcar) ou nada.
// ": Grid" = esta classe É um Grid (herança), com o que foi acrescentado abaixo.
internal sealed partial class Row : Grid
{
    // As mesmas contas do launcher: o bloco escolhido cresce de 78 para 106. Aqui ele tem 40.
    private const float Grow = 106f / 78f, Tile = 40, Extra = Tile * (Grow - 1) / 2;

    // Só uma linha fica escolhida por vez no app inteiro, como na fileira.
    private static Row? _chosen;
    private static readonly HoverGate Gate = new(); // o mouse se mexeu de verdade, ou a tela é que andou?

    private readonly Border _tile;
    private readonly Border _line;

    public TextBlock Title { get; }
    public TextBlock Detail { get; }
    public StackPanel Texts { get; }           // quem precisar põe mais coisa embaixo dos textos
    public ToggleButton? Box { get; }          // a caixa de marcar (ou a bolinha), quando a linha tem uma

    // A linha fina de separação, em cima de todas menos da primeira. Quem decide é a RowList.
    internal bool Separated { set => _line.Opacity = value ? 1 : 0; }

    //   risk: com texto, um triângulo discreto ao lado do nome (a ferramenta pode alterar o PC).
    public Row(string glyph, string title, string detail, FrameworkElement? right = null, string? risk = null)
    {
        Padding = new Thickness(22, 0, 22, 0);
        MinHeight = 60;
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent); // o vazio da linha também sente o mouse
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _line = new Border { Style = Res("TuneBoxLineStyle"), Margin = new Thickness(54, 0, 0, 0) };
        SetColumnSpan(_line, 3);

        _tile = new Border
        {
            Style = Res("TuneBoxMiniTileStyle"),
            Child = new FontIcon { Glyph = glyph, FontSize = 20 },
            CenterPoint = new Vector3(Tile / 2, Tile / 2, 0), // cresce a partir do meio
        };

        Title = new TextBlock { Text = title, FontSize = 16, TextWrapping = TextWrapping.Wrap };
        Detail = new TextBlock { Text = detail, Style = Res("TuneBoxRowDetailStyle") };
        Ui.HideWhenEmpty(Detail);
        Texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 10, 16, 10) };
        Texts.Children.Add(risk is null ? Title : WithRisk(Title, risk));
        Texts.Children.Add(Detail);
        SetColumn(Texts, 1);

        Children.Add(_line);
        Children.Add(_tile);
        Children.Add(Texts);
        if (right is null) return;

        right.VerticalAlignment = VerticalAlignment.Center;
        FrameworkElement corner = right is ToggleSwitch toggle ? WithLabel(toggle) : right;
        SetColumn(corner, 2);
        Children.Add(corner);

        // ToggleButton é a "mãe" da caixa de marcar e da bolinha de escolha única. (O interruptor não é.)
        if (right is ToggleButton box)
        {
            Box = box;
            box.MinWidth = 0;
            if (AutomationProperties.GetName(box).Length == 0) AutomationProperties.SetName(box, title);
            // Clicar em qualquer ponto da linha marca ou desmarca, não só em cima da caixinha.
            // A bolinha só marca: quem desmarca é a escolha de outra.
            Tapped += (_, e) =>
            {
                if (box.IsEnabled && !IsInside(e.OriginalSource, box)) box.IsChecked = box is RadioButton || box.IsChecked != true;
            };
        }
        Selectable();
    }

    // Faz a linha ser escolhida como um ícone da fileira: pelo foco do teclado dentro dela ou pelo
    // mouse que se MEXE em cima. Linha que só informa não chama isto.
    public void Selectable()
    {
        GotFocus += (_, _) => Choose();
        AddHandler(PointerMovedEvent, new PointerEventHandler((_, e) =>
        {
            Point p = e.GetCurrentPoint(null).Position; // null = medido na janela, que não se mexe
            if (Gate.Moved(p.X, p.Y)) Choose();
        }), true);
        Unloaded += (_, _) => { if (_chosen == this) { Show(false); _chosen = null; } };
    }

    public void Choose()
    {
        if (_chosen == this) return;
        _chosen?.Show(false);
        _chosen = this;
        Show(true);
    }

    // O bloco cresce, ganha o contorno e empurra o texto. As "Transition" animam sozinhas a
    // mudança; com Movimento reduzido elas não existem e a troca é na hora.
    private void Show(bool on)
    {
        bool motion = Ui.CanAnimate;
        _tile.ScaleTransition = motion ? new Vector3Transition() : null;
        Texts.TranslationTransition = motion ? new Vector3Transition() : null;
        _tile.Scale = new Vector3(on ? Grow : 1);
        _tile.BorderThickness = new Thickness(on ? 1.1 : 0);
        Texts.Translation = new Vector3(on ? Extra + 3 : 0, 0, 0);
    }

    // A situação de uma ferramenta. Aviso ou erro ganham o ícone colorido na frente do texto.
    public void SetStatus(string text, string glyph)
    {
        Detail.Inlines.Clear();
        if (glyph is Ui.Warn or Ui.Risk)
            Detail.Inlines.Add(new Run
            {
                Text = glyph + "  ",
                FontFamily = (FontFamily)Application.Current.Resources["SymbolThemeFontFamily"],
                Foreground = Ui.BrushFor(glyph),
            });
        Detail.Inlines.Add(new Run { Text = text });
        Detail.Visibility = Visibility.Visible;
    }

    // A cor do ícone, nas linhas de situação (visto verde, aviso amarelo...).
    public Row Colored(string glyph)
    {
        ((FontIcon)_tile.Child).Foreground = Ui.BrushFor(glyph);
        return this;
    }

    private static StackPanel WithRisk(TextBlock title, string risk)
    {
        var badge = new FontIcon
        {
            Glyph = Ui.Warn,
            FontSize = 11,
            Opacity = 0.62,
            Foreground = Ui.BrushFor(Ui.Warn),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetToolTip(badge, risk); // parar o mouse sobre ele mostra o risco
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        line.Children.Add(title);
        line.Children.Add(badge);
        return line;
    }

    // O interruptor do Windows escreve "Ligado" à direita dele. Aqui a palavra vai à esquerda, do
    // lado do nome, e o interruptor fica alinhado na beirada do cartão.
    private static StackPanel WithLabel(ToggleSwitch toggle)
    {
        // Sem texto escolhido pela tela, o padrão do controle é "On"/"Off", em inglês.
        string on = toggle.ReadLocalValue(ToggleSwitch.OnContentProperty) as string ?? "Ligado";
        string off = toggle.ReadLocalValue(ToggleSwitch.OffContentProperty) as string ?? "Desligado";
        toggle.OnContent = toggle.OffContent = "";
        toggle.MinWidth = 0;
        toggle.Margin = new Thickness(0, 0, -12, 0); // o espaço que ele guarda para a palavra
        var label = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAccessibilityView(label, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw); // o leitor já lê o estado do interruptor
        void Write() => (label.Text, label.Opacity) = toggle.IsOn ? (on, 1) : (off, 0.78);
        toggle.RegisterPropertyChangedCallback(ToggleSwitch.IsOnProperty, (_, _) => Write());
        Write();

        var corner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        corner.Children.Add(label);
        corner.Children.Add(toggle);
        return corner;
    }

    private static bool IsInside(object? source, DependencyObject owner)
    {
        for (var e = source as DependencyObject; e is not null; e = VisualTreeHelper.GetParent(e))
            if (ReferenceEquals(e, owner)) return true;
        return false;
    }

    private static Style Res(string key) => (Style)Application.Current.Resources[key];
}

// A pilha de linhas de um cartão. Acerta sozinha a linha fina entre elas, mesmo quando a busca
// esconde algumas, e some com o cartão enquanto não há nada para mostrar.
public sealed partial class RowList : StackPanel
{
    // Chamada pelo Windows sempre que precisa saber o tamanho da lista.
    protected override Size MeasureOverride(Size available)
    {
        bool any = false;
        foreach (UIElement child in Children)
        {
            if (child.Visibility != Visibility.Visible) continue;
            // Na lista de uma área, a linha inteira é um botão e a Row está dentro dele.
            if ((child as Row ?? (child as ContentControl)?.Content as Row) is { } row) row.Separated = any;
            any = true;
        }
        if (Parent is FrameworkElement card) card.Opacity = any ? 1 : 0;
        return base.MeasureOverride(available);
    }
}

// Um cartão: o mesmo vidro dos blocos do início, com um título (ou nenhum) e o que vai dentro.
internal sealed partial class Card : StackPanel
{
    public Card(string? title, params UIElement[] content)
    {
        Style = (Style)Application.Current.Resources["TuneBoxCardStyle"];
        if (title is not null)
            Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.Resources["TuneBoxCardTitleStyle"] });
        foreach (UIElement part in content) Children.Add(part);
    }

    // Um cartão só de linhas.
    public static Card Of(string? title, IEnumerable<UIElement> rows)
    {
        var list = new RowList();
        foreach (UIElement row in rows) list.Children.Add(row);
        return new Card(title, list);
    }
}

// Os cartões em duas colunas; em janela estreita, uma embaixo da outra.
internal sealed partial class CardColumns : Grid
{
    private const double Narrow = 820;

    public CardColumns(IEnumerable<UIElement> left, IEnumerable<UIElement> right)
    {
        ColumnSpacing = 16;
        RowSpacing = 14;
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        StackPanel a = Stack(left), b = Stack(right);
        Children.Add(a);
        Children.Add(b);
        SizeChanged += (_, e) =>
        {
            bool one = e.NewSize.Width < Narrow;
            SetColumnSpan(a, one ? 2 : 1);
            SetColumnSpan(b, one ? 2 : 1);
            SetColumn(b, one ? 0 : 1);
            SetRow(b, one ? 1 : 0);
        };
    }

    private static StackPanel Stack(IEnumerable<UIElement> cards)
    {
        var stack = new StackPanel { Spacing = 14 };
        foreach (UIElement card in cards) stack.Children.Add(card);
        return stack;
    }
}
