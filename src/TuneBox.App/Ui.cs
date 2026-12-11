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

    // O app pode animar? Falso só quando o usuário escolheu "Movimento reduzido" nas
    // Configurações do TuneBox: aí tudo troca na hora, sem movimento.
    // A regra em si mora no Core (Motion), onde é testada.
    public static bool CanAnimate => TuneBox.Core.Motion.Allowed(Prefs.Current.ReducedMotion);

    // Cadeado: o ícone de "só leitura", ao lado do texto de risco.
    public const string ReadOnly = "";

    // Uma linha pequena de situação: o ícone do estado e o texto, em cinza.
    public static StackPanel StatusLine(string glyph, string text)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        line.Children.Add(new FontIcon
        {
            Glyph = glyph,
            FontSize = 12,
            Foreground = BrushFor(glyph),
            VerticalAlignment = VerticalAlignment.Center,
        });
        line.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 13,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
        return line;
    }

    // A cor que acompanha cada ícone, tirada do tema do sistema (muda sozinha no alto contraste).
    public static Brush BrushFor(string glyph) => (Brush)Application.Current.Resources[glyph switch
    {
        Ok => "SystemFillColorSuccessBrush",
        Warn => "SystemFillColorCautionBrush",
        Risk => "SystemFillColorCriticalBrush",
        _ => "TextFillColorSecondaryBrush",
    }];

    // ---------- Pedaços de uma tela (2.1) ----------

    // A página: as partes, uma embaixo da outra.
    public static StackPanel Page(params UIElement[] parts)
    {
        var page = new StackPanel { Spacing = 14 };
        foreach (UIElement part in parts) page.Children.Add(part);
        return page;
    }

    // A frase de abertura da tela, direto sobre o fundo.
    public static TextBlock Intro(string text) => Styled(text, "TuneBoxIntroStyle");

    // Uma explicação dentro de um cartão.
    public static TextBlock Note(string text) => Styled(text, "TuneBoxCardTextStyle");

    // O texto de situação: some quando vazio, e o leitor de tela anuncia quando ele muda.
    public static TextBlock State(bool inCard = false)
    {
        TextBlock state = Styled("", inCard ? "TuneBoxCardTextStyle" : "TuneBoxIntroStyle");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetLiveSetting(state,
            Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        HideWhenEmpty(state);
        return state;
    }

    private static TextBlock Styled(string text, string style) =>
        new() { Text = text, Style = (Style)Application.Current.Resources[style] };

    //   name: o que o leitor de tela fala, quando só o texto do botão não basta ("Abrir" o quê?).
    public static Button Button(string text, Action click, string? name = null)
    {
        var button = new Button { Content = text };
        if (name is not null) Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    // Controles lado a lado, dentro de um cartão (alinhados com o texto dele).
    public static StackPanel Bar(params UIElement[] parts)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(22, 6, 22, 8) };
        foreach (UIElement part in parts) bar.Children.Add(part);
        return bar;
    }

    // Uma linha de estado, só para ler: o ícone tem a cor do estado.
    public static Row StatusRow(string glyph, string title, string detail) => new Row(glyph, title, detail).Colored(glyph);

    // Uma linha inteira que é um botão (entrar numa ferramenta, entrar numa pasta).
    public static Button RowButton(Row row, string name, Action click)
    {
        Button button = Button("", click, name);
        button.Style = (Style)Application.Current.Resources["TuneBoxRowButtonStyle"];
        button.Content = row;
        button.GotFocus += (_, _) => row.Choose();
        return button;
    }

    // ---------- Busca nas listas longas (1.5) ----------

    // O texto pelo qual cada linha é achada. Fica numa tabela à parte (e não na propriedade Tag)
    // porque várias linhas já usam Tag para outra coisa. ConditionalWeakTable = dicionário que
    // não impede o coletor de lixo de destruir a linha quando ela sai da tela.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, string> SearchTexts = new();

    // Marca a linha com o texto da busca e a devolve (para usar direto no Children.Add).
    public static T Searchable<T>(T row, string text) where T : FrameworkElement
    {
        SearchTexts.AddOrUpdate(row, text);
        return row;
    }

    // Esconde as linhas da lista que não combinam com a busca. Linha sem texto de busca (um
    // título, um aviso) continua aparecendo. Devolve quantas linhas com texto ficaram à vista.
    public static int Filter(Panel list, string query)
    {
        int shown = 0;
        foreach (FrameworkElement row in list.Children.OfType<FrameworkElement>())
        {
            if (!SearchTexts.TryGetValue(row, out string? text)) continue;
            bool match = TuneBox.Core.Search.Matches(text, query);
            row.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match) shown++;
        }
        return shown;
    }

    // A caixa de busca. "changed" é chamada a cada letra digitada, com o texto atual.
    // 1.6: uma TextBox simples. A AutoSuggestBox de antes traz junto uma lista de sugestões que
    // o TuneBox não usa e pesava na abertura da tela.
    public static TextBox SearchBox(string placeholder, Action<string> changed)
    {
        var box = new TextBox
        {
            PlaceholderText = "🔍 " + placeholder,
            MinWidth = 320,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(16),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, placeholder);
        box.TextChanged += (_, _) => changed(box.Text);
        return box;
    }

    // Pôr muitas linhas na tela de uma vez trava a janela por 60 a 90 ms (1.6, medido ao abrir
    // Processos, Desinstalar e Inicialização). Quem monta uma lista chama isto a cada linha:
    // a cada 12, o "await" devolve a vez à janela, que desenha um quadro antes do próximo lote.
    public static Task Breathe(int added) => added % 12 == 0 ? Task.Delay(1) : Task.CompletedTask;

    // Um texto de situação vazio some da tela e volta quando ganha texto (1.6). Num StackPanel,
    // até um texto vazio ocupa uma linha mais o espaçamento: era o buraco entre a busca e a lista.
    // RegisterPropertyChangedCallback = "me avise quando esta propriedade mudar".
    // Mostra um resultado com os códigos de erro em letra pequena, ao lado da explicação (2.1.1).
    public static void ShowResult(TextBlock block, string text)
    {
        block.Text = text;
        if (!text.Contains(" (código 0x")) return;
        block.Inlines.Clear();
        // Split com parênteses na expressão devolve também os pedaços que casaram.
        foreach (string part in System.Text.RegularExpressions.Regex.Split(text, @"(\(código 0x[0-9A-F]+\))"))
            block.Inlines.Add(part.StartsWith("(código 0x")
                ? new Microsoft.UI.Xaml.Documents.Run { Text = part, FontSize = 11, Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"] }
                : new Microsoft.UI.Xaml.Documents.Run { Text = part });
    }

    public static void HideWhenEmpty(params TextBlock[] texts)
    {
        foreach (TextBlock text in texts)
        {
            void Update() => text.Visibility = string.IsNullOrEmpty(text.Text) ? Visibility.Collapsed : Visibility.Visible;
            text.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => Update());
            Update();
        }
    }

    // Uma linha cuja explicação é um caminho de arquivo ou comando: fica escondida atrás de um
    // "ver detalhes" (1.5), para a lista mostrar só os nomes.
    public static Row PathRow(string glyph, string title, string path, FrameworkElement? right = null)
    {
        var row = new Row(glyph, title, path, right);
        row.Detail.Visibility = Visibility.Collapsed;
        row.Detail.IsTextSelectionEnabled = true; // dá para copiar o caminho
        // HyperlinkButton: um botão com cara de link. Cada clique mostra ou esconde o caminho.
        var link = new HyperlinkButton { Content = "ver detalhes", Padding = new Thickness(0), FontSize = 13 };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(link, "Ver detalhes de " + title);
        link.Click += (_, _) =>
        {
            bool show = row.Detail.Visibility == Visibility.Collapsed;
            row.Detail.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            link.Content = show ? "esconder detalhes" : "ver detalhes";
        };
        row.Texts.Children.Insert(1, link);
        return row;
    }

    // A confirmação que toda alteração mostra ANTES de mexer no PC (regra 1 do projeto):
    // o que vai acontecer, o risco e como desfazer. Devolve true só se o usuário confirmar.
    // "root" diz em qual janela a caixa aparece; toda tela tem o seu em this.XamlRoot.
    public static async Task<bool> ConfirmAsync(XamlRoot root, string title, string what, string risk,
        string undo, string confirmText)
    {
        var body = new StackPanel { Spacing = 6, MaxWidth = 460 };
        void Section(string heading, string text)
        {
            body.Children.Add(new TextBlock
            {
                Text = heading,
                Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
                Margin = new Thickness(0, 8, 0, 0),
            });
            body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        }
        Section("O que vai acontecer", what);
        Section("Risco", risk);
        Section("Como desfazer", undo);

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"],
            Title = title,
            Content = body,
            PrimaryButtonText = confirmText,
            CloseButtonText = "Cancelar",
            // Enter sem pensar cancela: confirmar exige escolher o botão de propósito.
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
