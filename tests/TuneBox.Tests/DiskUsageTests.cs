using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using TuneBox.Core;

namespace TuneBox.Tests;

// A tela Espaço só mede. Os testes usam uma pasta de teste, nunca as pastas reais do PC.
public sealed class DiskUsageTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));
    private string Raiz => Path.Combine(_pasta, "raiz");

    public DiskUsageTests() => Directory.CreateDirectory(Raiz);

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, recursive: true);
    }

    // Cria um arquivo de "tamanho" bytes dentro da raiz de teste (ou de outra pasta).
    private string Arquivo(string relativo, int tamanho, string? raiz = null)
    {
        string caminho = Path.Combine(raiz ?? Raiz, relativo);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, new byte[tamanho]);
        return caminho;
    }

    [Fact]
    public void Soma_os_arquivos_de_cada_subpasta_em_qualquer_profundidade()
    {
        Arquivo(@"fotos\a.jpg", 100);
        Arquivo(@"fotos\viagem\b.jpg", 50);
        Arquivo(@"fotos\viagem\praia\c.jpg", 25);

        FolderSize fotos = Assert.Single(DiskUsage.Measure(Raiz));

        Assert.Equal("fotos", fotos.Name);
        Assert.Equal(Path.Combine(Raiz, "fotos"), fotos.Path);
        Assert.Equal(175, fotos.Bytes);
        Assert.Equal(3, fotos.Files);
        Assert.True(fotos.IsFolder);
        Assert.False(fotos.Denied);
    }

    [Fact]
    public void A_maior_vem_primeiro()
    {
        Arquivo(@"pequena\a", 10);
        Arquivo(@"grande\a", 1000);
        Arquivo(@"media\a", 100);

        Assert.Equal(["grande", "media", "pequena"], DiskUsage.Measure(Raiz).Select(f => f.Name));
    }

    [Fact]
    public void Arquivos_soltos_viram_uma_linha_propria()
    {
        Arquivo("solto1.txt", 30);
        Arquivo("solto2.txt", 20);
        Arquivo(@"pasta\a", 5);

        IReadOnlyList<FolderSize> linhas = DiskUsage.Measure(Raiz);

        FolderSize soltos = linhas[0]; // 50 bytes: maior que a pasta
        Assert.Equal(DiskUsage.LooseFiles, soltos.Name);
        Assert.Equal(50, soltos.Bytes);
        Assert.Equal(2, soltos.Files);
        Assert.False(soltos.IsFolder); // não dá para "entrar" nela
        Assert.Equal(2, linhas.Count);
    }

    [Fact]
    public void Pasta_vazia_aparece_com_zero_e_sem_linha_de_soltos()
    {
        Directory.CreateDirectory(Path.Combine(Raiz, "vazia"));

        FolderSize vazia = Assert.Single(DiskUsage.Measure(Raiz));

        Assert.Equal(new FolderSize("vazia", Path.Combine(Raiz, "vazia"), 0, 0, IsFolder: true, Denied: false), vazia);
    }

    [Fact]
    public void Nao_entra_em_atalho_de_pasta()
    {
        // Uma junção dentro da raiz apontando para fora: se a contagem entrasse, somaria duas
        // vezes o que está em outro lugar (o Windows tem várias dessas na pasta do usuário).
        string fora = Path.Combine(_pasta, "fora");
        Arquivo("grande.bin", 5000, fora);
        string juncao = Path.Combine(Raiz, "atalho");
        using (Process p = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/c", "mklink", "/J", juncao, fora])
            { CreateNoWindow = true, UseShellExecute = false })!)
        {
            p.WaitForExit();
            Assert.Equal(0, p.ExitCode);
        }
        Arquivo(@"pasta\atalho-de-dentro\x", 1); // pasta comum com nome parecido: essa conta

        IReadOnlyList<FolderSize> linhas = DiskUsage.Measure(Raiz);
        Directory.Delete(juncao); // sem "recursive": remove só a junção, não o que está do outro lado

        Assert.Equal(["pasta"], linhas.Select(f => f.Name));
        Assert.Equal(1, linhas[0].Bytes);
    }

    [Fact]
    public void Arquivo_que_esta_so_na_nuvem_nao_conta()
    {
        // O OneDrive marca assim o arquivo que aparece na pasta mas não ocupa o disco.
        Arquivo(@"docs\no-disco.txt", 40);
        File.SetAttributes(Arquivo(@"docs\na-nuvem.txt", 9000), FileAttributes.Offline);

        FolderSize docs = Assert.Single(DiskUsage.Measure(Raiz));

        Assert.Equal(40, docs.Bytes);
        Assert.Equal(1, docs.Files);
    }

    [Fact]
    public void Pasta_que_o_Windows_nao_deixa_abrir_vem_marcada_sem_acesso()
    {
        Arquivo(@"aberta\a", 10);
        string trancada = Path.GetDirectoryName(Arquivo(@"aberta\trancada\segredo", 999))!;

        // Nega a este usuário o direito de listar a pasta de teste; no fim, tira a regra.
        var info = new DirectoryInfo(trancada);
        var regra = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!,
            FileSystemRights.ListDirectory, AccessControlType.Deny);
        DirectorySecurity seguranca = info.GetAccessControl();
        seguranca.AddAccessRule(regra);
        info.SetAccessControl(seguranca);
        try
        {
            FolderSize aberta = Assert.Single(DiskUsage.Measure(Raiz));

            Assert.Equal(10, aberta.Bytes); // o que deu para ler continua contando
            Assert.True(aberta.Denied);
        }
        finally
        {
            seguranca.RemoveAccessRule(regra);
            info.SetAccessControl(seguranca);
        }
    }

    [Fact]
    public void Cancelar_para_a_contagem()
    {
        Arquivo(@"a\x", 1);
        Arquivo(@"b\x", 1);
        using var cancelar = new CancellationTokenSource();
        cancelar.Cancel(); // já chega cancelado

        Assert.Empty(DiskUsage.Measure(Raiz, cancelar.Token));
    }

    [Fact]
    public void Avisa_cada_linha_assim_que_fica_pronta()
    {
        Arquivo(@"a\x", 1);
        Arquivo(@"b\x", 2);
        Arquivo("solto", 3);
        var avisadas = new List<string>();

        DiskUsage.Measure(Raiz, onItem: f => avisadas.Add(f.Name));

        // Em ordem alfabética só para comparar: "(" vem antes das letras.
        Assert.Equal([DiskUsage.LooseFiles, "a", "b"], avisadas.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Lugar_que_nao_existe_e_erro_e_nao_lista_vazia()
    {
        Assert.Throws<DirectoryNotFoundException>(() => DiskUsage.Measure(Path.Combine(Raiz, "nao-existe")));
    }
}
