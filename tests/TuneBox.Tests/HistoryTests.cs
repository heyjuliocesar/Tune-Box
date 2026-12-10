using System.Security.AccessControl;
using System.Security.Principal;
using TuneBox.Core;

namespace TuneBox.Tests;

public sealed class HistoryTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));
    private string Arquivo => Path.Combine(_pasta, "sub", "history.jsonl");

    public void Dispose()
    {
        if (!Directory.Exists(_pasta)) return;
        // Um dos testes tranca a pasta; o dono sempre pode devolver as permissões herdadas.
        var aberta = new DirectorySecurity();
        aberta.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
        new DirectoryInfo(_pasta).SetAccessControl(aberta);
        Directory.Delete(_pasta, recursive: true);
    }

    private static HistoryEntry Registro(string titulo, DateTime quando, Guid? desfaz = null, string? dados = null) =>
        new(Guid.NewGuid(), quando, "inicializacao.alternar", titulo, "detalhe", dados, desfaz);

    // QA na VM (10/12/2026): o registro (com o valor anterior) é gravado ANTES de mudar. Se a
    // mudança falhar, o Histórico não pode mostrar como feita nem oferecer Desfazer.
    [Fact]
    public async Task Mudanca_que_falha_aparece_como_nao_feita_e_sem_desfazer()
    {
        var antes = HistoryEntry.New("ajuste.alternar", "Ligar: Algo", "detalhe", undoData: "{\"x\":1}");
        bool? gravadoAntes = null;

        bool ok = await History.RecordThenRunAsync(Arquivo, antes, () =>
        {
            gravadoAntes = History.Read(Arquivo).Single().UndoData == "{\"x\":1}";
            return Task.FromResult(false);
        });

        Assert.False(ok);
        Assert.True(gravadoAntes); // o valor anterior já estava no arquivo quando a mudança rodou
        HistoryEntry visto = Assert.Single(History.Read(Arquivo));
        Assert.Equal(antes.Id, visto.Id);
        Assert.StartsWith("Não aconteceu: ", visto.Title);
        Assert.Null(visto.UndoData); // sem Desfazer
    }

    [Fact]
    public async Task Mudanca_que_lanca_erro_tambem_aparece_como_nao_feita()
    {
        var antes = HistoryEntry.New("ajuste.alternar", "Ligar: Algo", "detalhe", undoData: "{}");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            History.RecordThenRunAsync(Arquivo, antes, () => throw new UnauthorizedAccessException("Attempted to perform an unauthorized operation.")));

        HistoryEntry visto = Assert.Single(History.Read(Arquivo));
        Assert.StartsWith("Não aconteceu: ", visto.Title);
        Assert.Null(visto.UndoData);
    }

    [Fact]
    public async Task Mudanca_que_da_certo_fica_com_o_desfazer()
    {
        var antes = HistoryEntry.New("ajuste.alternar", "Ligar: Algo", "detalhe", undoData: "{}");

        Assert.True(await History.RecordThenRunAsync(Arquivo, antes, () => Task.FromResult(true)));

        Assert.Equal([antes], History.Read(Arquivo));
    }

    [Fact]
    public void Arquivo_ausente_devolve_lista_vazia()
    {
        Assert.Empty(History.Read(Arquivo));
    }

    [Fact]
    public void Acrescentar_cria_a_pasta_e_ler_devolve_do_mais_novo_para_o_mais_antigo()
    {
        var antigo = Registro("antigo", new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), dados: "{\"x\":1}");
        var novo = Registro("novo", new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

        History.Append(Arquivo, antigo);
        History.Append(Arquivo, novo);

        Assert.Equal([novo, antigo], History.Read(Arquivo));
    }

    [Fact]
    public void Linha_quebrada_e_ignorada_sem_perder_as_outras()
    {
        var bom = Registro("bom", DateTime.UtcNow);
        History.Append(Arquivo, bom);
        File.AppendAllText(Arquivo, "{ isto nao e json\n\nnull\n");

        Assert.Equal([bom], History.Read(Arquivo));
    }

    [Fact]
    public void Le_varios_arquivos_juntos_em_ordem_de_data()
    {
        string outro = Path.Combine(_pasta, "maquina", "history.jsonl");
        var a = Registro("a", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var b = Registro("b", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        var c = Registro("c", new DateTime(2026, 1, 3, 0, 0, 0, DateTimeKind.Utc));
        History.Append(Arquivo, a);
        History.Append(outro, b);
        History.Append(Arquivo, c);

        Assert.Equal([c, b, a], History.Read(Arquivo, outro));
    }

    [Fact]
    public void Registro_que_desfaz_outro_marca_o_original_como_desfeito()
    {
        var original = Registro("desligou", DateTime.UtcNow.AddMinutes(-2), dados: "{}");
        var outro = Registro("outro", DateTime.UtcNow.AddMinutes(-1), dados: "{}");
        var desfeito = Registro("desfez", DateTime.UtcNow, desfaz: original.Id);
        IReadOnlyList<HistoryEntry> todos = [desfeito, outro, original];

        Assert.True(History.IsUndone(todos, original));
        Assert.False(History.IsUndone(todos, outro));
    }

    // A pasta do histórico do ajudante: só administradores e o sistema podem escrever.
    [Fact]
    public void Pasta_protegida_nao_herda_permissoes_e_so_administradores_escrevem()
    {
        Directory.CreateDirectory(_pasta);

        History.ProtectFolder(_pasta);

        DirectorySecurity seguranca = new DirectoryInfo(_pasta).GetAccessControl();
        Assert.True(seguranca.AreAccessRulesProtected); // não herda da pasta de cima
        var podemEscrever = new[]
        {
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
        };
        var regras = seguranca.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();
        Assert.NotEmpty(regras);
        foreach (FileSystemAccessRule regra in regras.Where(r => (r.FileSystemRights & FileSystemRights.Write) != 0))
            Assert.Contains((SecurityIdentifier)regra.IdentityReference, podemEscrever);
    }
}
