namespace TuneBox.Core;

// A "ficha" de uma tarefa demorada (um reparo, uma rodada de atualizações).
//
// Por que existe: a tela de uma ferramenta é destruída quando o usuário volta ao início e criada
// de novo quando ele entra outra vez. Se "está rodando?" morasse num campo da tela, a tela nova
// nasceria achando que nada roda e deixaria começar a mesma tarefa pela segunda vez. A ficha
// mora fora da tela, vive enquanto o app vive, e toda tela nova pergunta a ela.
//
// Não tem trava (lock): tudo aqui é chamado pela thread da interface. Num método "async" de
// tela, o código depois de um "await" volta para essa mesma thread.
public sealed class Job
{
    public bool Running { get; private set; }

    // Qual tarefa está rodando ou rodou por último (o identificador da ação). Null = nenhuma ainda.
    public string? Key { get; private set; }

    public DateTime StartedUtc { get; private set; }

    // O texto a mostrar: o andamento enquanto roda e, depois, o resultado.
    public string State { get; private set; } = "";

    // O usuário pediu para parar. Quem executa a tarefa lê isto entre uma etapa e outra.
    public bool StopRequested { get; private set; }

    // Avisa as telas de que algo mudou. Um "event" é uma lista de funções a chamar.
    public event Action? Changed;

    // Outra ficha que não pode rodar junto com esta (reparo e Windows Update, por exemplo: os
    // dois mexem nos arquivos do sistema). Null = nenhuma.
    public Job? Rival { get; set; }

    // A ficha rival está rodando: esta não pode começar agora.
    public bool Blocked => Rival is { Running: true };

    // Tenta começar. Devolve false, sem mexer em nada, se já existe uma tarefa rodando (aqui ou
    // na ficha rival).
    public bool TryBegin(string key, string state, DateTime nowUtc)
    {
        if (Running || Blocked) return false;

        Running = true;
        Key = key;
        StartedUtc = nowUtc;
        State = state;
        StopRequested = false; // um pedido de parar antigo não vale para a tarefa nova
        Changed?.Invoke();     // "?." = só chama se houver alguém inscrito
        return true;
    }

    public void Report(string state)
    {
        State = state;
        Changed?.Invoke();
    }

    public void RequestStop()
    {
        if (!Running) return;
        StopRequested = true;
        Changed?.Invoke();
    }

    // Termina e guarda o resultado. Key continua dizendo de qual tarefa ele é.
    public void End(string state)
    {
        Running = false;
        State = state;
        Changed?.Invoke();
    }
}
