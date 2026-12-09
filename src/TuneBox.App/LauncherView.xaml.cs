using System.Numerics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TuneBox.Core;

namespace TuneBox.App;

// A home: a fileira com as quatro áreas e, embaixo, o nome e a explicação da área em foco.
public sealed partial class LauncherView : UserControl
{
    // O ícone em foco cresce de 78 para 106 pixels. "f" no fim = número do tipo float.
    private const float Grow = 106f / 78f;
    private const float Extra = (106f - 78f) / 2; // quanto ele cresce para cada lado

    private readonly Dictionary<string, Button> _tiles = new(); // a chave é o Id da área
    private readonly DispatcherQueueTimer _infoTimer;           // conta os 1,2 s até a explicação
    private Area? _selected;                                    // "?" = pode ser null (nenhuma ainda)
    private readonly HoverGate _gate = new();                   // o ponteiro se mexeu de verdade?

    // Avisam a janela principal: o usuário pediu para abrir uma área / o foco mudou de área.
    internal event Action<Area>? AreaRequested;
    internal event Action<Area>? AreaSelected;

    public LauncherView()
    {
        InitializeComponent();

        foreach (Area area in Areas.All)
        {
            Button tile = CreateTile(area);
            _tiles[area.Id] = tile;
            TileRow.Children.Add(tile);
        }

        // Um relógio de um disparo só: 1,2 s depois de Start(), mostra a explicação.
        _infoTimer = DispatcherQueue.CreateTimer();
        _infoTimer.Interval = TimeSpan.FromSeconds(1.2);
        _infoTimer.IsRepeating = false;
        _infoTimer.Tick += (_, _) => ShowInfo(true);

        ShowInfo(false);

        // A tela inteira acompanha o ponteiro, para o primeiro movimento sobre um ícone já
        // contar. "true" no fim = recebe o evento mesmo que um botão já o tenha tratado.
        AddHandler(PointerMovedEvent, new PointerEventHandler((_, e) => Track(e)), true);
        PointerExited += (_, _) => _gate.Forget(); // saiu da tela: a volta começa do zero

        Loaded += (_, _) =>
        {
            ToolStatus.Changed += Render;
            FocusArea(null);
            ToolStatus.Refresh();
        };
        Unloaded += (_, _) => ToolStatus.Changed -= Render;
    }

    // Põe o foco do teclado no ícone de uma área (ao abrir o app e ao voltar para a home).
    // Com null, o foco vai para a última área escolhida.
    internal void FocusArea(string? areaId)
    {
        Area area = Areas.All.FirstOrDefault(a => a.Id == areaId) ?? _selected ?? Areas.All[0];
        _tiles[area.Id].Focus(FocusState.Programmatic);
        Select(area);
    }

    private Button CreateTile(Area area)
    {
        var tile = new Button
        {
            Style = (Style)Application.Current.Resources["TuneBoxTileStyle"],
            Content = new FontIcon { Glyph = area.Glyph, FontSize = 30 },
            CenterPoint = new Vector3(39, 39, 0), // o ícone cresce a partir do meio (78 / 2)
        };
        AutomationProperties.SetName(tile, area.Name); // o nome lido pelo leitor de tela

        // Quem escolhe a área é o foco: das setas, de um clique ou, desde a 1.6, do mouse que se
        // MEXE sobre o ícone. Mouse parado não conta (defeito 2 do QA da 1.0): HoverGate decide.
        // Este evento chega antes do da tela (ele "sobe" do ícone para a tela).
        tile.AddHandler(PointerMovedEvent, new PointerEventHandler((_, e) =>
        {
            // FocusState.Pointer: foco dado pelo mouse, sem o contorno que o teclado mostra.
            if (Track(e) && tile.FocusState == FocusState.Unfocused) tile.Focus(FocusState.Pointer);
        }), true);
        tile.GotFocus += (_, _) => Select(area);
        tile.Click += (_, _) => AreaRequested?.Invoke(area);
        return tile;
    }

    // Passa a posição do ponteiro (medida na tela do launcher) para o HoverGate. True = mexeu.
    private bool Track(PointerRoutedEventArgs e)
    {
        Windows.Foundation.Point point = e.GetCurrentPoint(this).Position;
        return _gate.Moved(point.X, point.Y);
    }

    private void Select(Area area)
    {
        bool changed = area != _selected;
        _selected = area;

        // Redesenha a fileira: o escolhido cresce e ganha contorno. Crescer (Scale) não empurra
        // os vizinhos, então quem vem depois é deslocado (Translation) para a distância entre
        // os ícones continuar igual.
        // Uma "Transition" anima sozinha toda mudança da propriedade; sem ela (null), a troca é
        // imediata. É decidido a cada vez porque o "Movimento" pode ser mudado nas Configurações.
        bool passed = false, motion = Ui.CanAnimate;
        foreach (Area other in Areas.All)
        {
            Button tile = _tiles[other.Id];
            bool chosen = other == area;
            tile.ScaleTransition = motion ? new Vector3Transition() : null;
            tile.TranslationTransition = motion ? new Vector3Transition() : null;
            tile.Scale = new Vector3(chosen ? Grow : 1);
            tile.BorderThickness = new Thickness(chosen ? 1.5 : 0);
            tile.Translation = new Vector3(chosen ? Extra : passed ? 2 * Extra : 0, 0, 0);
            if (chosen) passed = true;
        }
        // Do botão "Abrir", a seta para cima volta para a área escolhida.
        OpenButton.XYFocusUp = _tiles[area.Id];

        Render();
        // Mudou de área: esconde a explicação e recomeça a contagem de 1,2 s.
        if (changed)
        {
            ShowInfo(false);
            _infoTimer.Start(); // Start num relógio já ligado recomeça do zero
            AreaSelected?.Invoke(area);
        }
    }

    private void ShowInfo(bool on)
    {
        // Com movimento, a explicação aparece aos poucos e sobe 10 pixels.
        bool motion = Ui.CanAnimate;
        Info.OpacityTransition = motion ? new ScalarTransition() : null;
        Info.TranslationTransition = motion ? new Vector3Transition() : null;
        Info.Opacity = on ? 1 : 0;
        Info.Translation = new Vector3(0, on ? 0 : 10, 0);
        // Escondida, a explicação não pode ser clicada nem receber o foco das setas.
        Info.IsHitTestVisible = on;
        OpenButton.IsTabStop = on;
    }

    // Escreve os textos da área escolhida. Também roda quando a situação de alguma ferramenta muda.
    private void Render()
    {
        if (_selected is null || Visibility != Visibility.Visible) return;

        AreaName.Text = _selected.Name;
        AreaWhat.Text = _selected.What;
        AreaRisk.Text = _selected.Risk;
        // Cadeado para a área que só lê; triângulo de aviso para a que pode alterar o PC.
        AreaRiskIcon.Glyph = _selected.ToolIds.Any(id => ToolCatalog.Get(id).Alters) ? Ui.Warn : Ui.ReadOnly;

        StatusLines.Children.Clear();
        foreach (string id in _selected.ToolIds)
            StatusLines.Children.Add(Ui.StatusLine(ToolStatus.Of(id).Glyph, StatusText(_selected, id)));

        // O leitor de tela não espera os 1,2 s: recebe a explicação inteira junto com o nome.
        foreach (Area area in Areas.All)
        {
            string status = string.Join(". ", area.ToolIds.Select(id => StatusText(area, id)));
            AutomationProperties.SetHelpText(_tiles[area.Id], $"{area.What} {area.Risk} {status}.");
        }
    }

    // "Disco: tudo certo". Numa área de uma ferramenta só, o nome dela seria repetição.
    private static string StatusText(Area area, string toolId)
    {
        string text = ToolStatus.Of(toolId).Text;
        return area.ToolIds.Count == 1 ? text : $"{ToolCatalog.Get(toolId).Title}: {text}";
    }

    private void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is not null) AreaRequested?.Invoke(_selected);
    }
}
