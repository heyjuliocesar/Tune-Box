using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Perfis": mostra os ajustes atuais, a prévia do que cada perfil mudaria, e aplica.
public sealed partial class ProfilesView : UserControl
{
    private TuningState _current = null!;         // lido em Load(), antes de qualquer uso
    private IReadOnlyList<Guid> _plans = [];      // os planos de energia que existem neste PC

    public ProfilesView()
    {
        InitializeComponent();

        foreach (Profile profile in Tuning.Profiles)
        {
            var texts = new StackPanel { Spacing = 2, Margin = new Thickness(0, 0, 0, 6) };
            texts.Children.Add(new TextBlock
            {
                Text = profile.Name,
                Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            });
            texts.Children.Add(new TextBlock
            {
                Text = profile.Description,
                Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            });
            // Tag guarda o perfil junto da opção, para sabermos qual foi escolhido.
            var choice = new RadioButton { Content = texts, Tag = profile };
            // O nome que o leitor de tela fala (sem isto, a opção ficaria sem nome).
            AutomationProperties.SetName(choice, profile.Name + ". " + profile.Description);
            Choices.Items.Add(choice);
        }

        Loaded += (_, _) => Load();
    }

    private Profile? Selected => (Choices.SelectedItem as RadioButton)?.Tag as Profile;

    // Lê os ajustes do Windows e refaz a prévia.
    private void Load()
    {
        _current = Tuning.Read(Registry.CurrentUser);
        _plans = Tuning.PowerPlans();
        Current.Text = string.Join("\n", Tuning.Describe(_current));
        ShowPreview();
    }

    private void Choices_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowPreview();

    private void ShowPreview()
    {
        if (Selected is not { } profile)
        {
            ApplyButton.IsEnabled = false;
            return;
        }

        TuningState target = Tuning.Target(profile, _current, _plans);
        IReadOnlyList<string> changes = Tuning.Changes(_current, target);
        var lines = changes.Count == 0
            ? new List<string> { "Nada: o PC já está neste perfil." }
            : changes.Select(c => "• " + c).ToList();
        if (!_plans.Contains(profile.PowerPlan))
            lines.Add($"Este PC não tem o plano de energia \"{Tuning.PlanName(profile.PowerPlan)}\"; o plano atual fica como está.");

        Preview.Text = string.Join("\n", lines);
        ApplyButton.IsEnabled = changes.Count > 0;
    }

    private async void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } profile) return;
        ActionCatalog.TryGet(ActionCatalog.ApplyProfile, out CatalogAction? action);
        bool wantRestorePoint = RestoreBox.IsChecked == true;

        if (!await Ui.ConfirmAsync(XamlRoot, $"Aplicar o perfil {profile.Name}?",
                action!.Changes + "\n" + Preview.Text + (wantRestorePoint
                    ? "\nAntes, o TuneBox pede ao Windows um ponto de restauração (o Windows vai pedir permissão de administrador)."
                    : ""),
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
                int? code = await HelperLauncher.RunAsync(RestorePoint.ActionId);
                if (code != HelperExit.Done)
                {
                    State.Text = (code is null
                            ? "Você não autorizou o administrador, então o ponto de restauração não foi criado."
                            : "O Windows não criou o ponto de restauração (a proteção do sistema pode estar desligada).")
                        + " Nada foi alterado. Para aplicar sem o ponto, desmarque a opção.";
                    return;
                }
            }

            // Lê de novo na hora de aplicar: o que vale é o estado deste instante.
            TuningState before = Tuning.Read(Registry.CurrentUser);
            TuningState target = Tuning.Target(profile, before, Tuning.PowerPlans());
            IReadOnlyList<string> changes = Tuning.Changes(before, target);

            // Ordem importa: primeiro a fotografia vai para o histórico, depois a mudança.
            History.Append(History.UserPath, HistoryEntry.New(ActionCatalog.ApplyProfile,
                "Aplicou o perfil: " + profile.Name, string.Join("; ", changes), Tuning.Serialize(before)));
            Tuning.Apply(Registry.CurrentUser, before, target);

            // Confere: lê de novo e compara com o que o perfil pedia.
            IReadOnlyList<string> missing = Tuning.Changes(Tuning.Read(Registry.CurrentUser), target);
            State.Text = missing.Count == 0
                ? $"Perfil {profile.Name} aplicado e conferido. Para voltar atrás, use Desfazer no Histórico."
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
