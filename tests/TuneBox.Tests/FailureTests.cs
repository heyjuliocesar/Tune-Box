using System.ComponentModel;
using System.Runtime.InteropServices;
using TuneBox.Core;

namespace TuneBox.Tests;

// QA na VM (10/12/2026): a tela mostrava "Attempted to perform an unauthorized operation." Nenhuma
// falha mostra texto cru do Windows como mensagem principal: a explicação vem em português.
public sealed class FailureTests
{
    public static TheoryData<Exception> DoWindows => new()
    {
        new UnauthorizedAccessException("Attempted to perform an unauthorized operation."),
        new System.Security.SecurityException("Requested registry access is not allowed."),
        new IOException("The process cannot access the file because it is being used by another process.", unchecked((int)0x80070020)),
        new FileNotFoundException("Could not find file 'C:\\x'."),
        new DirectoryNotFoundException("Could not find a part of the path."),
        new Win32Exception(5),
        new COMException("Catastrophic failure", unchecked((int)0x8000FFFF)),
        new TimeoutException("The operation has timed out."),
        new NullReferenceException(),
    };

    [Theory]
    [MemberData(nameof(DoWindows))]
    public void Erro_do_Windows_vira_explicacao_em_portugues(Exception e)
    {
        string texto = Failure.Explain(e);
        Assert.DoesNotContain(e.Message, texto);
        Assert.False(string.IsNullOrWhiteSpace(texto));
        Assert.Matches("[áâãçéêíóôõú]|Windows|TuneBox", texto); // português, não a frase original
    }

    [Fact]
    public void Frase_nossa_em_portugues_passa_como_esta()
    {
        Assert.Equal("O winget não respondeu a tempo.", Failure.Explain(new IOException("O winget não respondeu a tempo.")));
        Assert.Equal("Nada a desfazer.", Failure.Explain(new InvalidDataException("Nada a desfazer.")));
        Assert.Equal("x terminou com o código 1.", Failure.Explain(new InvalidOperationException("x terminou com o código 1.")));
    }

    [Fact]
    public void Acao_de_administrador_que_falha_devolve_portugues()
    {
        AdminResult r = ActionCatalog.Try(() => throw new UnauthorizedAccessException("Attempted to perform an unauthorized operation."));
        Assert.Equal(AdminCode.Failed, r.Code);
        Assert.DoesNotContain("Attempted", r.Error);
    }
}
