namespace TuneBox.Core;

// Uma atualização do Windows que ainda não foi instalada.
public sealed record PendingUpdate(string Title, bool Downloaded);

// Pergunta ao Windows Update o que está pendente. Só lista: instalar continua sendo pelo
// Windows Update. Usa a internet e pode levar de alguns segundos a um minuto.
// Não precisa de administrador (verificado num Windows 11).
public static class WindowsUpdates
{
    // Usa a interface oficial do Windows Update (um objeto COM chamado "Microsoft.Update.Session").
    // "dynamic" diz ao C#: descubra os métodos deste objeto só na hora de rodar. É o jeito mais
    // curto de usar um objeto COM sem escrever a descrição de toda a interface.
    // Pode lançar COMException (sem internet, serviço parado): quem chama trata.
    public static IReadOnlyList<PendingUpdate> Search()
    {
        Type type = Type.GetTypeFromProgID("Microsoft.Update.Session")
            ?? throw new InvalidOperationException("O Windows Update não está disponível neste PC.");
        dynamic session = Activator.CreateInstance(type)!;
        // O filtro: ainda não instaladas e não escondidas pelo usuário.
        dynamic result = session.CreateUpdateSearcher().Search("IsInstalled=0 and IsHidden=0");

        var updates = new List<PendingUpdate>();
        foreach (dynamic update in result.Updates)
            updates.Add(new PendingUpdate((string)update.Title, (bool)update.IsDownloaded));
        return updates;
    }
}
