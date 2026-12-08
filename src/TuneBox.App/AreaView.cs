using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TuneBox.Core;

namespace TuneBox.App;

// A lista das ferramentas de uma área: uma linha por ferramenta (ícone, nome e situação),
// separadas por linhas finas. Não tem XAML: a tela é pequena e é montada aqui mesmo.
// ": StackPanel" = esta classe É um StackPanel (herança), com o que foi acrescentado abaixo.
internal sealed class AreaView : StackPanel
{
    // Onde a situação de cada ferramenta é desenhada. A chave é o Id da ferramenta.
    private readonly Dictionary<string, (Button Row, Border Status)> _rows = new();

    public event Action<ToolInfo>? ToolRequested;

    // focusToolId: a linha que recebe o foco do teclado (null = a primeira).
    public AreaView(Area area, string? focusToolId)
    {
        // ponytail: largura fixa; numa janela com menos de ~750 de largura o destaque da linha
        // é cortado à direita (o texto, à esquerda, continua inteiro).
        Width = 660;
        XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Enabled; // setas para cima e para baixo

        foreach (string id in area.ToolIds)
        {
            ToolInfo tool = ToolCatalog.Get(id);

            var status = new Border();
            var texts = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(new TextBlock { Text = tool.Title, FontSize = 16 });
            texts.Children.Add(status);

            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
            content.Children.Add(new FontIcon { Glyph = tool.Glyph, FontSize = 22 });
            content.Children.Add(texts);

            var row = new Button
            {
                Style = (Style)Application.Current.Resources["TuneBoxRowButtonStyle"],
                Content = content,
            };
            AutomationProperties.SetName(row, tool.Title);
            row.Click += (_, _) => ToolRequested?.Invoke(tool);

            // A linha fina entre um item e o seguinte.
            if (Children.Count > 0)
            {
                Children.Add(new Border
                {
                    Height = 1,
                    Margin = new Thickness(22, 0, 22, 0),
                    Background = (Brush)Application.Current.Resources["TuneBoxLineBrush"],
                });
            }
            Children.Add(row);
            _rows[id] = (row, status);
        }

        string focus = focusToolId is not null && _rows.ContainsKey(focusToolId) ? focusToolId : area.ToolIds[0];
        Loaded += (_, _) =>
        {
            ToolStatus.Changed += Render;
            Render();
            _rows[focus].Row.Focus(FocusState.Programmatic);
        };
        Unloaded += (_, _) => ToolStatus.Changed -= Render;
    }

    // Escreve a situação de agora em cada linha (e no texto que o leitor de tela lê).
    private void Render()
    {
        foreach ((string id, (Button row, Border status)) in _rows)
        {
            (string text, string glyph) = ToolStatus.Of(id);
            status.Child = Ui.StatusLine(glyph, text);
            AutomationProperties.SetHelpText(row, text);
        }
    }
}
