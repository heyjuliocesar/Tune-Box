using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0, tela "Reparos": consertar a rede, o Windows Update e o winget. Cada um com a confirmação da
// ficha do catálogo. O Windows Update usa a mesma trava das atualizações, da limpeza do cache e
// do Reparo; o winget usa a trava de atualizar e desinstalar aplicativos.
internal sealed class NetRepairView : UserControl
{
    private readonly TextBlock _state = Ui.State();

    public NetRepairView()
    {
        Content = Ui.Page(
            Ui.Intro("Use só quando houver problema: com tudo funcionando, eles não melhoram nada." +
                (App.IsAdmin ? "" : " Todos pedem o TuneBox aberto como administrador.")),
            _state,
            new JobPanel(Jobs.WindowsUpdate),
            Card.Of("O que parou de funcionar?",
            [
                Create("\uE774", Network.RepairId, "A internet não funciona", null, "Reparar a rede? Vai pedir para reiniciar o PC."),
                Create("\uE895", Network.UpdateResetId, "O Windows Update trava ou repete um erro", Jobs.WindowsUpdate, "Redefinir o Windows Update?"),
                Create("\uE7B8", Network.WingetRepairId, "As telas Atualizações e Desinstalar não funcionam", Jobs.AppUpgrade, "Reparar o winget?"),
            ]));
    }

    // Uma linha: o problema em destaque (é o que a pessoa reconhece) e o conserto embaixo.
    private Row Create(string glyph, string actionId, string problem, Job? job, string title)
    {
        ActionCatalog.TryGet(actionId, out CatalogAction? action);
        Button button = null!;
        button = Ui.Button("Reparar", async () =>
        {
            button.IsEnabled = false;
            _state.Text = action!.Name + "...";
            _state.Text = await AdminActions.ConfirmAndRunAsync(this, actionId, title, job: job) ?? "";
            button.IsEnabled = true;
        }, action!.Name);
        return new Row(glyph, problem, action.What, button);
    }
}
