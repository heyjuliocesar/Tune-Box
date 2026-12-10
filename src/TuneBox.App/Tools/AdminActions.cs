using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// 2.0: o caminho comum das ações de administrador das telas novas: confirmação pela ficha do
// catálogo (o que acontece, risco, como desfazer), histórico e a ação, que só recebe o identificador.
internal static class AdminActions
{
    // Devolve null se o usuário cancelou; senão, a frase do resultado.
    //   undoData: o valor de antes, gravado no histórico ANTES de rodar (null = não tem desfazer).
    //   job:      a trava que não deixa rodar duas tarefas que se atrapalham (null = ação rápida).
    public static async Task<string?> ConfirmAndRunAsync(UserControl owner, string actionId, string title,
        string? extra = null, string? undoData = null, Job? job = null, Action? beforeRun = null)
    {
        if (job is { Running: true } || job is { Blocked: true })
            return "Outra tarefa que mexe no mesmo lugar está rodando. Espere ela terminar.";

        ActionCatalog.TryGet(actionId, out CatalogAction? action);
        if (!await Ui.ConfirmAsync(owner.XamlRoot, title,
                action!.What + "\n" + action.Changes + (extra is null ? "" : "\n" + extra),
                ActionCatalog.Label(action.Risk) + "." + (action.Risk == Risk.Safe ? "" : " Leia o que vai acontecer antes de continuar."),
                action.Undo, "Continuar"))
            return null;

        // Sem administrador a confirmação aparece mesmo assim (dá para ler o que aconteceria), mas nada roda.
        if (!App.IsAdmin) return "Esta ação pede o TuneBox aberto como administrador. Feche e abra de novo, aceitando o pedido do Windows.";
        if (job is not null && !job.TryBegin(actionId, action.Name + "...", DateTime.UtcNow))
            return "Outra tarefa que mexe no mesmo lugar começou agora. Espere ela terminar.";
        try
        {
            beforeRun?.Invoke();
            History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);
            AdminResult r = null!;
            bool ok;
            // Reversível: o valor de antes vai para o histórico ANTES de mudar; se falhar, o
            // Histórico marca como "não aconteceu" (sem Desfazer).
            // Revisão de segurança: no Histórico protegido (C:\ProgramData\TuneBox), que a conta comum
            // não edita; o Desfazer destas ações só vale de lá (History.TrustedForUndo).
            if (undoData is not null)
                ok = await History.RecordThenRunAsync(History.MachinePath, HistoryEntry.New(actionId, action.Name, action.Changes, undoData),
                    async () => (r = await App.RunAdminAsync(actionId)).Code == AdminCode.Done);
            else
            {
                r = await App.RunAdminAsync(actionId);
                ok = r.Code == AdminCode.Done;
                if (ok) History.Append(History.UserPath, HistoryEntry.New(actionId, action.Name, action.Changes));
            }
            string result = ok ? action.Name + ": feito." : action.Name + ": não foi possível (" + (r.Error ?? "motivo desconhecido") + ").";
            job?.End(result, ok);
            return result;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            job?.End(Failure.Explain(e), ok: false);
            return action.Name + ": não foi possível (" + Failure.Explain(e) + ").";
        }
    }
}
