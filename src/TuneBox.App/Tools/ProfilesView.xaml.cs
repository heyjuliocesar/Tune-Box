using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Perfis": mostra os ajustes atuais, a prévia do que cada perfil mudaria, e aplica.
// São os quatro perfis prontos e um quinto, "Personalizado", em que o usuário escolhe cada ajuste.
public sealed partial class ProfilesView : UserControl
{
    private const string CustomName = "Personalizado";

    private TuningState _current = null!;         // lido em Load(), antes de qualquer uso
    private IReadOnlyList<Guid> _plans = [];      // os planos de energia que existem neste PC
    private bool _filling;                        // true enquanto o código preenche os ajustes do personalizado

    public ProfilesView()
    {
        InitializeComponent();

        foreach (Profile profile in Tuning.Profiles)
            AddChoice(profile.Name, profile.Description, profile);
        // Tag guarda o perfil junto da opção; a do personalizado guarda só o nome.
        AddChoice(CustomName, "Você escolhe cada ajuste. O TuneBox guarda a sua escolha.", CustomName);

        // Uma caixa de marcar por efeito visual; Tag guarda qual efeito ela representa.
        foreach (VisualEffect effect in Tuning.Effects)
        {
            var box = new CheckBox { Content = effect.Name, Tag = effect.Flag };
            box.Click += Custom_Changed;
            EffectsPanel.Children.Add(box);
        }

        Loaded += (_, _) =>
        {
            Load();
            FillCustom();
        };
    }

    private void AddChoice(string name, string description, object tag)
    {
        var texts = new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 0, 6) };
        texts.Children.Add(new TextBlock
        {
            Text = name,
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
        });
        texts.Children.Add(new TextBlock
        {
            Text = description,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });
        var choice = new RadioButton { Content = texts, Tag = tag };
        // O nome que o leitor de tela fala (sem isto, a opção ficaria sem nome).
        AutomationProperties.SetName(choice, name + ". " + description);
        Choices.Items.Add(choice);
    }

    // O que está marcado: um Profile (perfil pronto), o texto CustomName (personalizado) ou null.
    private object? SelectedTag => (Choices.SelectedItem as RadioButton)?.Tag;

    private string SelectedName => SelectedTag is Profile profile ? profile.Name : CustomName;

    // Aonde a opção marcada quer chegar a partir de "current". Null = nada marcado.
    // "switch" com tipos: o primeiro caso que combinar com o que está em SelectedTag vale.
    private TuningState? Target(TuningState current, IReadOnlyList<Guid> plans) => SelectedTag switch
    {
        Profile profile => Tuning.Target(profile, current, plans),
        string => Tuning.Target(ReadCustom(), current, plans),
        _ => null,
    };

    // Lê os ajustes do Windows e refaz a prévia.
    private void Load()
    {
        _current = Tuning.Read(Registry.CurrentUser);
        _plans = Tuning.PowerPlans();
        Current.Text = string.Join("\n", Tuning.Describe(_current));
        ShowPreview();
    }

    // ---------- Os ajustes do perfil personalizado ----------

    // Preenche as caixas com o perfil guardado; se não há nenhum, com o que o PC tem agora.
    private void FillCustom()
    {
        TuningState start = Prefs.Current.CustomProfile ?? _current;

        _filling = true; // marcar pelo código dispara os mesmos eventos de um clique: ignoramos
        WindowAnimationsBox.IsChecked = start.WindowAnimations;
        ContentAnimationsBox.IsChecked = start.ContentAnimations;
        TransparencyBox.IsChecked = start.Transparency;
        GameModeBox.IsChecked = start.GameMode;
        // Personalizado guardado antes da 1.5 não tem os efeitos: usa os do PC.
        VisualEffects effects = start.Effects ?? _current.Effects ?? VisualEffects.All;
        foreach (CheckBox box in EffectsPanel.Children.Cast<CheckBox>())
            box.IsChecked = effects.HasFlag((VisualEffects)box.Tag);

        PlanBox.Items.Clear();
        foreach (Guid plan in Tuning.PlanChoices(_plans, _current.PowerPlan))
        {
            string name = Tuning.PlanName(plan);
            PlanBox.Items.Add(new ComboBoxItem { Content = name == "outro plano" ? "O plano em uso agora" : name, Tag = plan });
        }
        // O plano guardado, se este PC o oferece; senão, o que está em uso.
        Guid wanted = PlanBox.Items.Cast<ComboBoxItem>().Any(i => (Guid)i.Tag == start.PowerPlan)
            ? start.PowerPlan
            : _current.PowerPlan;
        PlanBox.SelectedItem = PlanBox.Items.Cast<ComboBoxItem>().First(i => (Guid)i.Tag == wanted);
        _filling = false;
    }

    private TuningState ReadCustom() => new(
        WindowAnimations: WindowAnimationsBox.IsChecked == true,
        ContentAnimations: ContentAnimationsBox.IsChecked == true,
        Transparency: TransparencyBox.IsChecked == true,
        PowerPlan: PlanBox.SelectedItem is ComboBoxItem item ? (Guid)item.Tag : _current.PowerPlan,
        GameMode: GameModeBox.IsChecked == true,
        // Junta num número só as marcas das caixas marcadas (| é o "ou" bit a bit, como em C).
        Effects: EffectsPanel.Children.Cast<CheckBox>().Where(b => b.IsChecked == true)
            .Aggregate(VisualEffects.None, (sum, b) => sum | (VisualEffects)b.Tag));

    // O usuário mexeu num ajuste: guarda nas preferências do TuneBox (não no Windows) e refaz a prévia.
    private void Custom_Changed(object sender, RoutedEventArgs e)
    {
        if (_filling) return;
        Prefs.Set(Prefs.Current with { CustomProfile = ReadCustom() });
        ShowPreview();
    }

    // ---------- Prévia e aplicação ----------

    private void Choices_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        CustomPanel.Visibility = SelectedTag is string ? Visibility.Visible : Visibility.Collapsed;
        // Os ajustes aparecem no fim da lista, que pode estar fora da tela: rola até eles.
        // UpdateLayout arruma a tela agora, para o painel já ter tamanho quando pedimos para mostrá-lo.
        if (SelectedTag is string)
        {
            CustomPanel.UpdateLayout();
            CustomPanel.StartBringIntoView();
        }
        ShowPreview();
    }

    private void ShowPreview()
    {
        if (Target(_current, _plans) is not { } target)
        {
            ApplyButton.IsEnabled = false;
            return;
        }

        IReadOnlyList<string> changes = Tuning.Changes(_current, target);
        var lines = changes.Count == 0
            ? new List<string> { "Nada: o PC já está neste perfil." }
            : changes.Select(c => "• " + c).ToList();
        if (SelectedTag is Profile profile && !_plans.Contains(profile.PowerPlan))
            lines.Add($"Este PC não tem o plano de energia \"{Tuning.PlanName(profile.PowerPlan)}\"; o plano atual fica como está.");

        if (Tuning.NeedsSignOut(_current, target))
            lines.Add("Alguns destes efeitos só aparecem depois de sair da conta do Windows e entrar de novo.");

        Preview.Text = string.Join("\n", lines);
        ApplyButton.IsEnabled = changes.Count > 0;
    }

    private async void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedTag is null) return;
        string name = SelectedName;
        ActionCatalog.TryGet(ActionCatalog.ApplyProfile, out CatalogAction? action);
        bool wantRestorePoint = RestoreBox.IsChecked == true;

        if (!await Ui.ConfirmAsync(XamlRoot, $"Aplicar o perfil {name}?",
                action!.Changes + "\n" + Preview.Text + (wantRestorePoint
                    ? "\nAntes, o TuneBox pede ao Windows um ponto de restauração."
                    : "")
                // Desde a 1.5 o TuneBox não obedece mais às animações do Windows: avisa, para o
                // usuário não estranhar o app continuar se mexendo depois do perfil.
                + "\nO TuneBox continua animado. Para parar o movimento dele, use Movimento reduzido nas Configurações do TuneBox.",
                ActionCatalog.Label(action.Risk) + ". Ganho não medido: o TuneBox ainda não mede FPS.",
                action.Undo, "Aplicar"))
            return;

        Busy.IsActive = true;
        ApplyButton.IsEnabled = false;
        try
        {
            if (wantRestorePoint)
            {
                State.Text = "Pedindo o ponto de restauração ao Windows...";
                AdminResult admin = await App.RunAdminAsync(RestorePoint.ActionId);
                if (admin.Code != AdminCode.Done)
                {
                    State.Text = (admin.Error ?? "O Windows não criou o ponto de restauração (a proteção do sistema pode estar desligada).")
                        + " Nada foi alterado. Para aplicar sem o ponto, desmarque a opção.";
                    return;
                }
            }

            // Lê de novo na hora de aplicar: o que vale é o estado deste instante.
            TuningState before = Tuning.Read(Registry.CurrentUser);
            if (Target(before, Tuning.PowerPlans()) is not { } target) return;
            IReadOnlyList<string> changes = Tuning.Changes(before, target);

            // Ordem importa: primeiro a fotografia vai para o histórico, depois a mudança.
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.ApplyProfile,
                "Aplicou o perfil: " + name, string.Join("; ", changes), Tuning.Serialize(before)));
            Tuning.Apply(Registry.CurrentUser, before, target);

            // Confere: lê de novo e compara com o que o perfil pedia.
            IReadOnlyList<string> missing = Tuning.Changes(Tuning.Read(Registry.CurrentUser), target);
            State.Text = missing.Count == 0
                ? $"Perfil {name} aplicado e conferido. Para voltar atrás, use Desfazer no Histórico."
                : "O Windows não aceitou tudo. Ficou faltando:\n" + string.Join("\n", missing);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
                                       or System.ComponentModel.Win32Exception)
        {
            State.Text = "Não foi possível aplicar o perfil: " + ex.Message;
        }
        finally
        {
            Busy.IsActive = false;
            Load(); // mostra o estado que ficou valendo e religa o botão se ainda houver o que mudar
        }
    }
}
