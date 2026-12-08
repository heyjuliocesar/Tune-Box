using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Espaço": mostra quanto cada pasta de um lugar ocupa, da maior para a menor, e deixa
// entrar nas pastas. Só leitura: nada aqui apaga arquivo. Não tem XAML: é montada aqui mesmo.
internal sealed class SpaceView : UserControl
{
    private readonly ComboBox _places = new() { MinWidth = 220 };
    private readonly Button _up = IconButton("", "Subir uma pasta");
    private readonly Button _explorer = IconButton("", "Abrir no Explorador");
    private readonly Button _cancel = new() { Content = "Cancelar", Visibility = Visibility.Collapsed };
    private readonly TextBlock _path = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _list = new() { Spacing = 4 };

    private readonly List<FolderSize> _lines = [];
    private string _folder = "";
    // A "ficha de cancelamento" da contagem em andamento. Trocar de pasta cancela a anterior.
    private CancellationTokenSource? _counting;

    public SpaceView()
    {
        AutomationProperties.SetName(_places, "Lugar a medir");
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        // Os lugares: a pasta do usuário e cada disco fixo. Tag guarda o caminho de cada opção.
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _places.Items.Add(new ComboBoxItem { Content = "Minha pasta (" + Path.GetFileName(home) + ")", Tag = home });
        foreach (DriveSpace drive in Drives.ReadFixed())
        {
            string label = drive.Label.Length > 0 ? $"Disco {drive.Name} ({drive.Label})" : $"Disco {drive.Name}";
            _places.Items.Add(new ComboBoxItem { Content = label, Tag = drive.Name });
        }
        _places.SelectedIndex = 0;
        _places.SelectionChanged += (_, _) => Go((string)((ComboBoxItem)_places.SelectedItem).Tag);

        _up.Click += (_, _) => { if (Path.GetDirectoryName(_folder) is { } parent) Go(parent); };
        _explorer.Click += (_, _) => OpenInExplorer(_folder);
        _cancel.Click += (_, _) => _counting?.Cancel();

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        bar.Children.Add(_places);
        bar.Children.Add(_up);
        bar.Children.Add(_explorer);
        bar.Children.Add(_cancel);

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Mostra quanto cada pasta ocupa, da maior para a menor. Clique numa pasta para ver o que há " +
                   "dentro dela. O TuneBox só mede: para apagar, use o Explorador ou a Limpeza.",
        });
        page.Children.Add(bar);
        page.Children.Add(_path);
        page.Children.Add(_state);
        page.Children.Add(_list);
        Content = page;

        Loaded += (_, _) => Go(home);
        Unloaded += (_, _) => _counting?.Cancel(); // saiu da tela: a contagem para
    }

    // Mede uma pasta e mostra as linhas conforme ficam prontas.
    private async void Go(string folder)
    {
        _counting?.Cancel();
        var counting = _counting = new CancellationTokenSource();

        _folder = folder;
        _path.Text = folder;
        _up.IsEnabled = Path.GetDirectoryName(folder) is not null; // a raiz de um disco não tem "acima"
        _lines.Clear();
        _list.Children.Clear();
        _cancel.Visibility = Visibility.Visible;
        _state.Text = "Medindo...";

        bool opened = await Task.Run(() =>
        {
            try
            {
                // onItem roda na thread da contagem; TryEnqueue passa a linha para a thread da
                // interface, a única que pode mexer na tela.
                DiskUsage.Measure(folder, counting.Token, line => DispatcherQueue.TryEnqueue(() =>
                {
                    if (_counting != counting) return; // o usuário já foi para outra pasta
                    _lines.Add(line);
                    Render();
                    _state.Text = $"Medindo... {_lines.Count} prontas.";
                }));
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        });

        if (_counting != counting) return; // outra contagem tomou o lugar desta
        // As últimas linhas ainda estão na fila da interface; esta mensagem entra atrás delas.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_counting != counting) return;
            _cancel.Visibility = Visibility.Collapsed;
            _state.Text = !opened ? "O Windows não deixou abrir esta pasta."
                : counting.IsCancellationRequested ? "Contagem cancelada: a lista está incompleta."
                : _lines.Count == 0 ? "Esta pasta está vazia."
                : Format.Bytes(_lines.Sum(l => l.Bytes)) + " neste lugar."
                  + (_lines.Any(l => l.Denied) ? " Parte não pôde ser lida (sem acesso): o total real é maior." : "");
        });
    }

    // Redesenha a lista, da maior para a menor. A barra de cada linha é proporcional à maior.
    private void Render()
    {
        _list.Children.Clear();
        long largest = Math.Max(1, _lines.Max(l => l.Bytes));
        foreach (FolderSize line in _lines.OrderByDescending(l => l.Bytes))
        {
            string files = line.Files == 1 ? "1 arquivo" : $"{Format.Count(line.Files)} arquivos";
            string detail = line.Denied && line.Files == 0 ? "sem acesso"
                : $"{Format.Bytes(line.Bytes)} · {files}" + (line.Denied ? " · parte sem acesso" : "");

            var name = new TextBlock { Text = line.Name, TextTrimming = TextTrimming.CharacterEllipsis };
            var size = new TextBlock
            {
                Text = detail,
                Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            var meter = new ProgressBar { Value = 100.0 * line.Bytes / largest, Margin = new Thickness(0, 6, 0, 0) };
            AutomationProperties.SetAccessibilityView(meter, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);

            // Duas colunas (nome e tamanho) e a barra embaixo, ocupando as duas.
            var content = new Grid { ColumnSpacing = 12 };
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(size, 1);
            Grid.SetRow(meter, 1);
            Grid.SetColumnSpan(meter, 2);
            content.Children.Add(name);
            content.Children.Add(size);
            content.Children.Add(meter);

            if (line.IsFolder)
            {
                // Uma pasta é um botão: clicar entra nela.
                var row = new Button
                {
                    Content = content,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(12, 8, 12, 10),
                };
                AutomationProperties.SetName(row, $"{line.Name}, {detail}. Entrar na pasta.");
                row.Click += (_, _) => Go(line.Path);
                _list.Children.Add(row);
            }
            else
            {
                // Os arquivos soltos não são uma pasta: a linha é só informação.
                content.Margin = new Thickness(13, 8, 13, 10);
                _list.Children.Add(content);
            }
        }
    }

    // Abre a pasta no Explorador de Arquivos. O programa é chamado pelo caminho completo dentro
    // da pasta do Windows, e a pasta vai como argumento separado (ArgumentList cuida das aspas).
    private void OpenInExplorer(string folder)
    {
        try
        {
            var start = new ProcessStartInfo(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"))
            { UseShellExecute = false };
            start.ArgumentList.Add(folder);
            Process.Start(start)?.Dispose();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
        {
            _state.Text = "Não foi possível abrir o Explorador de Arquivos.";
        }
    }

    private static Button IconButton(string glyph, string text)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 14 });
        content.Children.Add(new TextBlock { Text = text });
        return new Button { Content = content };
    }
}
