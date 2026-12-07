using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace TuneBox.App;

// Pedaços de tela reaproveitados pelas ferramentas.
internal static class Ui
{
    // Ícones de estado. Cada estado tem ícone, texto e cor: nada depende só da cor.
    public const string Ok = "";       // visto
    public const string Warn = "";     // triângulo de aviso
    public const string Risk = "";     // erro
    public const string Unknown = "";  // interrogação
    public const string Info = "";     // informação

    // A cor que acompanha cada ícone, tirada do tema do sistema (muda sozinha no alto contraste).
    public static Brush BrushFor(string glyph) => (Brush)Application.Current.Resources[glyph switch
    {
        Ok => "SystemFillColorSuccessBrush",
        Warn => "SystemFillColorCautionBrush",
        Risk => "SystemFillColorCriticalBrush",
        _ => "TextFillColorSecondaryBrush",
    }];

    // Uma linha de estado: ícone à esquerda, título em destaque e explicação embaixo.
    public static FrameworkElement StatusRow(string glyph, string title, string detail)
    {
        var icon = new FontIcon
        {
            Glyph = glyph,
            FontSize = 20,
            Foreground = BrushFor(glyph),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 14, 0),
        };
        var texts = new StackPanel { Spacing = 2 };
        texts.Children.Add(new TextBlock
        {
            Text = title,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            TextWrapping = TextWrapping.Wrap,
        });
        texts.Children.Add(new TextBlock
        {
            Text = detail,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(texts, 1);
        row.Children.Add(icon);
        row.Children.Add(texts);
        return row;
    }
}
