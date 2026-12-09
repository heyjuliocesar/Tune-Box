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

    // O título de uma parte da tela. O leitor de tela o anuncia como título de nível 2.
    public static TextBlock Heading(string text)
    {
        var heading = new TextBlock { Text = text, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHeadingLevel(heading,
            Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        return heading;
    }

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
            Width = 320,
            HorizontalAlignment = HorizontalAlignment.Left,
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
    public static void HideWhenEmpty(params TextBlock[] texts)
    {
        foreach (TextBlock text in texts)
        {
            void Update() => text.Visibility = string.IsNullOrEmpty(text.Text) ? Visibility.Collapsed : Visibility.Visible;
            text.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => Update());
            Update();
        }
    }

    // Uma linha de lista: título em destaque e explicação à esquerda; à direita, o controle que
    // age sobre ela (um botão, um interruptor) ou nada.
    // "wrap" = a explicação quebra em várias linhas em vez de terminar em "...".
    // "details" = a explicação é um caminho de arquivo ou comando: fica escondida atrás de um
    // "ver detalhes" (1.5), para a lista mostrar só os nomes.
    public static Grid ActionRow(string title, string detail, FrameworkElement? right = null, bool wrap = false,
        bool details = false)
    {
        wrap |= details;
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = title,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var hint = new TextBlock
        {
            Text = detail,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis, // texto comprido termina em "..."
        };
        if (!wrap) ToolTipService.SetToolTip(hint, detail); // e aparece inteiro ao parar o mouse
        if (details)
        {
            hint.Visibility = Visibility.Collapsed;
            hint.IsTextSelectionEnabled = true; // dá para copiar o caminho
            // HyperlinkButton: um botão com cara de link. Cada clique mostra ou esconde o caminho.
            var link = new HyperlinkButton { Content = "ver detalhes", Padding = new Thickness(0) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(link, "Ver detalhes de " + title);
            link.Click += (_, _) =>
            {
                bool show = hint.Visibility == Visibility.Collapsed;
                hint.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                link.Content = show ? "esconder detalhes" : "ver detalhes";
            };
            texts.Children.Add(link);
        }
        texts.Children.Add(hint);

        var row = new Grid { ColumnSpacing = 16 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(texts);
        if (right is not null)
        {
            right.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(right, 1);
            row.Children.Add(right);
        }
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
