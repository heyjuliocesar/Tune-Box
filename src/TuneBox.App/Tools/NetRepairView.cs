using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "Reparos": consertar a rede, o Windows Update e o winget. Cada um com a confirmação da
// ficha do catálogo. O Windows Update usa a mesma trava das atualizações, da limpeza do cache e
// do Reparo; o winget usa a trava de atualizar e desinstalar aplicativos.
internal sealed class NetRepairView : UserControl
{
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };

    public NetRepairView()
    {
        AutomationProperties.SetLiveSetting(_state, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Text = "Consertos para quando algo do Windows parou de funcionar. Use só quando houver problema: com tudo funcionando, eles não melhoram nada." +
                   (App.IsAdmin ? "" : " Todos pedem o TuneBox aberto como administrador."),
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
        });
        page.Children.Add(_state);
        Add(page, Network.RepairId, "A internet não funciona", "Reparar a rede", null, "Reparar a rede? Vai pedir para reiniciar o PC.");
        Add(page, Network.UpdateResetId, "O Windows Update trava ou repete um erro", "Redefinir", Jobs.WindowsUpdate, "Redefinir o Windows Update?");
        Add(page, Network.WingetRepairId, "O winget não funciona (telas Atualizações e Desinstalar)", "Reparar o winget", Jobs.AppUpgrade, "Reparar o winget?");
        page.Children.Add(new JobPanel(Jobs.WindowsUpdate));
        Content = page;
    }

    private void Add(StackPanel page, string actionId, string problem, string buttonText, Job? job, string title)
    {
        ActionCatalog.TryGet(actionId, out CatalogAction? action);
        var button = new Button { Content = buttonText };
        AutomationProperties.SetName(button, action!.Name);
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            _state.Text = action.Name + "...";
            _state.Text = await AdminActions.ConfirmAndRunAsync(this, actionId, title, job: job) ?? "";
            button.IsEnabled = true;
        };
        page.Children.Add(Ui.ActionRow(action.Name, problem + ". " + action.What, button, wrap: true));
    }
}
