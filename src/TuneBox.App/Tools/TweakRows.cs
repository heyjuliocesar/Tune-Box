using System.Security;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0: a linha de um ajuste de registro (Tweak, no Core), com o interruptor e todo o caminho da
// mudança: confirmação, cópia .reg, histórico com o valor anterior e só então a gravação.
// Serve às telas Aparência e uso e Privacidade.
internal static class TweakRows
{
    //   owner:       a tela (para a confirmação aparecer na janela certa).
    //   showFeature: true na Privacidade, onde o interruptor mostra o recurso do Windows
    //                (ligado = como vem de fábrica = ajuste NÃO aplicado).
    //   report:      onde escrever o resultado.
    public static FrameworkElement Create(UserControl owner, Tweak tweak, bool showFeature, Action<string> report)
    {
        RegistryKey root = tweak.Hive == Hive.User ? Registry.CurrentUser : Registry.LocalMachine;
        bool applied = Tweaks.IsApplied(root, tweak); // ler o PC não precisa de administrador
        var toggle = new ToggleSwitch
        {
            IsOn = showFeature ? !applied : applied,
            OnContent = "Ligado",
            OffContent = "Desligado",
            MinWidth = 0,
            // Ajuste do PC inteiro sem administrador: só mostra como está.
            IsEnabled = tweak.Hive == Hive.User || App.IsAdmin,
        };
        AutomationProperties.SetName(toggle, tweak.Name);

        bool settingUp = false; // true quando a própria tela devolve o interruptor (não foi o usuário)
        toggle.Toggled += async (_, _) =>
        {
            if (settingUp) return;
            bool apply = showFeature ? !toggle.IsOn : toggle.IsOn;
            string? error = await ChangeAsync(owner, tweak, apply, showFeature);
            if (error is not null)
            {
                settingUp = true;
                toggle.IsOn = !toggle.IsOn; // nada mudou: o interruptor volta
                settingUp = false;
            }
            report(error ?? $"{tweak.Name}: {(toggle.IsOn ? "ligado" : "desligado")}.");
        };

        string detail = tweak.What
            + (tweak.Hive == Hive.Machine ? " Vale para o PC inteiro e pede administrador." : "")
            + (tweak.RestartsExplorer ? " Vale depois de reiniciar o Explorador." : "")
            + (tweak.SignOut ? " Vale depois de sair da conta e entrar de novo." : "");
        return Ui.ActionRow(tweak.Name, detail, toggle, wrap: true);
    }

    // Devolve null se mudou, "" se o usuário cancelou, ou a frase do erro.
    private static async Task<string?> ChangeAsync(UserControl owner, Tweak tweak, bool apply, bool privacy)
    {
        string title = (apply ? (privacy ? "Desligar: " : "Ligar: ") : (privacy ? "Ligar: " : "Desligar: ")) + tweak.Name + "?";
        string risk = "É seguro e dá para desfazer. "
            + (privacy ? "É um ajuste de privacidade: não deixa o PC mais rápido."
                       : "Só muda a aparência ou o jeito de usar: não deixa o PC mais rápido.")
            + (tweak.Evidence == Evidence.NoProvenGain ? " Neste PC o ajuste pode não ter efeito." : "");
        string changes = tweak.Hive == Hive.Machine
            ? "Muda uma regra do registro do PC inteiro (vale para todas as contas). Pede administrador."
            : "Muda um valor do registro da sua conta, o mesmo que as Configurações do Windows mudam.";
        if (!await Ui.ConfirmAsync(owner.XamlRoot, title, tweak.What + "\n" + changes, risk,
                "Mude o interruptor de volta ou use Desfazer no Histórico. Antes de mudar, o TuneBox guarda o valor anterior e uma cópia .reg em %LocalAppData%\\TuneBox\\registro.",
                apply != privacy ? "Ligar" : "Desligar"))
            return "";

        try
        {
            RegistryKey root = tweak.Hive == Hive.User ? Registry.CurrentUser : Registry.LocalMachine;
            // Ordem importa: cópia .reg, valor anterior no histórico, e SÓ ENTÃO a mudança.
            RegistryBackup.Save(root, Tweaks.Keys(tweak), "ajuste-" + tweak.Id);
            // Se a mudança falhar, o Histórico marca como "não aconteceu" (sem Desfazer).
            AdminResult? r = null;
            // Ajuste do PC inteiro: no Histórico protegido, que a conta comum não edita (o Desfazer
            // dele roda como administrador com o valor guardado).
            string historyPath = History.UserPath;
            if (tweak.Hive == Hive.Machine)
            {
                History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);
                historyPath = History.MachinePath;
            }
            bool ok = await History.RecordThenRunAsync(historyPath, HistoryEntry.New(Tweaks.ToggleActionId,
                title.TrimEnd('?'), tweak.What, Tweaks.Snapshot(root, tweak)), async () =>
            {
                if (tweak.Hive == Hive.User)
                {
                    Tweaks.Set(root, tweak, apply);
                    return true;
                }
                r = await App.RunAdminAsync(Tweaks.ActionId(tweak, apply));
                return r.Code == AdminCode.Done;
            });
            return ok ? null : "Não foi possível alterar: " + r?.Error;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return "Não foi possível alterar: " + Failure.Explain(e);
        }
    }
}
