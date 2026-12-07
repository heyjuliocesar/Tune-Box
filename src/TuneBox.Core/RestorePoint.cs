using System.Management;
using System.Runtime.InteropServices;

namespace TuneBox.Core;

// Ponto de restauração do Windows: uma "foto" dos arquivos e ajustes do sistema para onde dá
// para voltar pela Restauração do Sistema. Criar um exige administrador.
// Não há como testar sem alterar o PC: é executado primeiro na máquina virtual.
public static class RestorePoint
{
    public const string ActionId = "sistema.ponto-de-restauracao";

    // Pede ao Windows para criar o ponto. Devolve false se o Windows recusar (proteção do
    // sistema desligada, por exemplo). O Windows cria no máximo um por dia: se já existe um
    // recente, ele responde "certo" sem criar outro.
    public static bool TryCreate(string description)
    {
        try
        {
            // A classe SystemRestore do WMI é a interface oficial para isto.
            using var restore = new ManagementClass(@"\\.\root\default", "SystemRestore", null);
            using ManagementBaseObject parameters = restore.GetMethodParameters("CreateRestorePoint");
            parameters["Description"] = description;
            parameters["RestorePointType"] = 12; // 12 = mudança de configurações
            parameters["EventType"] = 100;       // 100 = início de uma mudança no sistema
            using ManagementBaseObject result = restore.InvokeMethod("CreateRestorePoint", parameters, null);
            return Convert.ToUInt32(result["ReturnValue"]) == 0;
        }
        catch (Exception e) when (e is ManagementException or COMException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // O que o ajudante executa para "sistema.ponto-de-restauracao".
    internal static int RunElevated()
    {
        try
        {
            History.ProtectFolder(Path.GetDirectoryName(History.MachinePath)!);
            bool created = TryCreate("TuneBox");
            History.Append(History.MachinePath, HistoryEntry.New(ActionId, "Ponto de restauração",
                created ? "O Windows aceitou o pedido de ponto de restauração."
                        : "O Windows não criou o ponto (a proteção do sistema pode estar desligada)."));
            return created ? HelperExit.Done : HelperExit.Failed;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return HelperExit.Failed;
        }
    }
}
