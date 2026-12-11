using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TuneBox.Core;

namespace TuneBox.App;

// A lista das ferramentas de uma área: um cartão por assunto, uma linha por ferramenta (ícone,
// nome e situação). Não tem XAML: a tela é pequena e é montada aqui mesmo.
// ": StackPanel" = esta classe É um StackPanel (herança), com o que foi acrescentado abaixo.
internal sealed partial class AreaView : StackPanel
{
    // Onde a situação de cada ferramenta é desenhada. A chave é o Id da ferramenta.
    private readonly Dictionary<string, (Button Button, Row Row)> _rows = new();

    public event Action<ToolInfo>? ToolRequested;

    // focusToolId: a linha que recebe o foco do teclado (null = a primeira).
    public AreaView(Area area, string? focusToolId)
    {
        Spacing = 14;
        XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Enabled; // setas para cima e para baixo

        foreach (CardGroup group in area.Groups)
            Children.Add(Card.Of(group.Title, group.Ids.Select(CreateRow)));

        string focus = focusToolId is not null && _rows.ContainsKey(focusToolId) ? focusToolId : area.Groups[0].Ids[0];
        Loaded += (_, _) =>
        {
            ToolStatus.Changed += Render;
            Render();
            _rows[focus].Button.Focus(FocusState.Programmatic);
        };
        Unloaded += (_, _) => ToolStatus.Changed -= Render;
    }

    private Button CreateRow(string id)
    {
        ToolInfo tool = ToolCatalog.Get(id);
        var arrow = new FontIcon { Glyph = "", FontSize = 12, Opacity = 0.7 };
        // Ferramenta que pode alterar o PC tem o triângulo de risco; a que só lê, não.
        var row = new Row(tool.Glyph, tool.Title, tool.Hint ?? "", arrow, tool.Alters ? tool.Risk : null);
        Button button = Ui.RowButton(row, tool.Title, () => ToolRequested?.Invoke(tool));
        _rows[id] = (button, row);
        return button;
    }

    // Escreve a situação de agora em cada linha (e no texto que o leitor de tela lê).
    private void Render()
    {
        foreach ((string id, (Button button, Row row)) in _rows)
        {
            ToolInfo tool = ToolCatalog.Get(id);
            (string text, string glyph) = ToolStatus.Of(id);
            if (tool.Hint is null) row.SetStatus(text, glyph);
            // Sem isto o leitor de tela perdia o risco quando a situação mudava (corrigido na 2.1).
            AutomationProperties.SetHelpText(button, (tool.Hint ?? text) + (tool.Alters ? ". Altera o PC. " + tool.Risk : ""));
        }
    }
}
