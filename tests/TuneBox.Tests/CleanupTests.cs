using System.Diagnostics;
using TuneBox.Core;

namespace TuneBox.Tests;

// A limpeza é testada em pastas de teste ("Windows simulado"): nunca nas pastas reais do PC.
public sealed class CleanupTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));
    private string Raiz => Path.Combine(_pasta, "raiz");
    private static readonly DateTime Agora = DateTime.UtcNow;
    private static readonly DateTime Corte = Agora - Cleanup.MinAge;

    public CleanupTests() => Directory.CreateDirectory(Raiz);

    public void Dispose()
    {
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, recursive: true);
    }

    // Cria um arquivo de "tamanho" bytes mexido pela última vez há "dias" dias.
    private string Arquivo(string relativo, int tamanho, double dias, string? raiz = null)
    {
        string caminho = Path.Combine(raiz ?? Raiz, relativo);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        File.WriteAllBytes(caminho, new byte[tamanho]);
        File.SetLastWriteTimeUtc(caminho, Agora.AddDays(-dias));
        return caminho;
    }

    [Fact]
    public void Medir_conta_so_o_que_tem_mais_de_24_horas_e_nao_apaga_nada()
    {
        string velho1 = Arquivo("a.tmp", 100, dias: 3);
        string velho2 = Arquivo(@"sub\b.tmp", 50, dias: 2);
        string novo = Arquivo("c.tmp", 1000, dias: 0.5);

        SweepResult r = Cleanup.Sweep(Raiz, Corte, delete: false);

        Assert.Equal(new SweepResult(Files: 2, Bytes: 150, Skipped: 0), r);
        Assert.True(File.Exists(velho1) && File.Exists(velho2) && File.Exists(novo));
    }

    [Fact]
    public void Limpar_apaga_os_antigos_e_mantem_os_recentes()
    {
        string velho = Arquivo("a.tmp", 100, dias: 3);
        string novo = Arquivo("c.tmp", 1000, dias: 0.5);

        SweepResult r = Cleanup.Sweep(Raiz, Corte, delete: true);

        Assert.Equal(new SweepResult(1, 100, 0), r);
        Assert.False(File.Exists(velho));
        Assert.True(File.Exists(novo));
    }

    [Fact]
    public void Subpasta_antiga_que_ficou_vazia_some_mas_a_raiz_nunca()
    {
        Arquivo(@"velha\dentro\a.tmp", 10, dias: 5);
        Directory.SetLastWriteTimeUtc(Path.Combine(Raiz, @"velha\dentro"), Agora.AddDays(-5));
        Directory.SetLastWriteTimeUtc(Path.Combine(Raiz, "velha"), Agora.AddDays(-5));

        Cleanup.Sweep(Raiz, Corte, delete: true);

        Assert.False(Directory.Exists(Path.Combine(Raiz, "velha")));
        Assert.True(Directory.Exists(Raiz));
    }

    [Fact]
    public void Subpasta_com_arquivo_recente_fica()
    {
        Arquivo(@"sub\velho.tmp", 10, dias: 5);
        string novo = Arquivo(@"sub\novo.tmp", 10, dias: 0);

        Cleanup.Sweep(Raiz, Corte, delete: true);

        Assert.True(File.Exists(novo));
    }

    [Fact]
    public void Subpasta_vazia_criada_agora_fica()
    {
        string recente = Path.Combine(Raiz, "recente");
        Directory.CreateDirectory(recente);

        Cleanup.Sweep(Raiz, Corte, delete: true);

        Assert.True(Directory.Exists(recente));
    }

    // Regra de segurança do plano: a limpeza não segue atalhos de pasta. Uma junção dentro da pasta
    // de temporários apontando para Documentos, por exemplo, não pode fazer Documentos ser apagado.
    [Fact]
    public void Nao_entra_em_juncao_nem_apaga_o_que_esta_do_outro_lado()
    {
        string fora = Path.Combine(_pasta, "fora");
        string precioso = Arquivo("precioso.txt", 10, dias: 30, raiz: fora);
        string juncao = Path.Combine(Raiz, "atalho");
        // "mklink /J" cria uma junção sem precisar de administrador.
        using (Process p = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/c", "mklink", "/J", juncao, fora])
            { CreateNoWindow = true, UseShellExecute = false })!)
        {
            p.WaitForExit();
            Assert.Equal(0, p.ExitCode);
        }

        SweepResult medido = Cleanup.Sweep(Raiz, Corte, delete: false);
        SweepResult limpo = Cleanup.Sweep(Raiz, Corte, delete: true);

        Assert.Equal(0, medido.Files);
        Assert.Equal(0, limpo.Files);
        Assert.True(File.Exists(precioso));
        Assert.True(Directory.Exists(juncao));
        Directory.Delete(juncao); // sem "recursive": remove só a junção, não o que está do outro lado
    }

    [Fact]
    public void Arquivo_em_uso_e_pulado_e_contado()
    {
        string emUso = Arquivo("em-uso.tmp", 10, dias: 3);
        string livre = Arquivo("livre.tmp", 20, dias: 3);

        SweepResult r;
        // FileShare.None = ninguém mais pode abrir nem apagar enquanto este "using" durar.
        using (new FileStream(emUso, FileMode.Open, FileAccess.Read, FileShare.None))
            r = Cleanup.Sweep(Raiz, Corte, delete: true);

        Assert.Equal(new SweepResult(Files: 1, Bytes: 20, Skipped: 1), r);
        Assert.True(File.Exists(emUso));
        Assert.False(File.Exists(livre));
    }

    [Fact]
    public void Pasta_que_nao_existe_devolve_zero()
    {
        Assert.Equal(new SweepResult(0, 0, 0), Cleanup.Sweep(Path.Combine(_pasta, "nao-existe"), Corte, delete: true));
    }

    [Fact]
    public void Cancelado_nao_apaga_nada()
    {
        string velho = Arquivo("a.tmp", 100, dias: 3);
        using var cancelar = new CancellationTokenSource();
        cancelar.Cancel();

        SweepResult r = Cleanup.Sweep(Raiz, Corte, delete: true, cancelar.Token);

        Assert.Equal(0, r.Files);
        Assert.True(File.Exists(velho));
    }

    [Fact]
    public void Run_limpa_e_grava_o_resultado_no_historico()
    {
        Arquivo("a.tmp", 2 * 1024 * 1024, dias: 3);
        string historico = Path.Combine(_pasta, "history.jsonl");
        var alvo = new CleanupTarget("limpeza.temp-usuario", Raiz);

        SweepResult r = Cleanup.Run(alvo, historico, Agora);

        Assert.Equal(1, r.Files);
        HistoryEntry registro = Assert.Single(History.Read(historico));
        Assert.Equal("limpeza.temp-usuario", registro.ActionId);
        Assert.Equal(Cleanup.Describe(r), registro.Detail);
        Assert.Null(registro.UndoData); // limpeza não tem volta
    }

    [Theory]
    [InlineData(0, 0, 0, "Nada para apagar.")]
    [InlineData(1, 2097152, 0, "Apagou 1 arquivo (2 MB).")]
    [InlineData(30, 2097152, 0, "Apagou 30 arquivos (2 MB).")]
    [InlineData(30, 2097152, 1, "Apagou 30 arquivos (2 MB). 1 item em uso foi mantido.")]
    [InlineData(19659, 2097152, 1200, "Apagou 19.659 arquivos (2 MB). 1.200 itens em uso foram mantidos.")]
    [InlineData(0, 0, 4, "Nada foi apagado. 4 itens em uso foram mantidos.")]
    public void Descreve_o_resultado(int arquivos, long bytes, int pulados, string esperado)
    {
        Assert.Equal(esperado, Cleanup.Describe(new SweepResult(arquivos, bytes, pulados)));
    }

    // Os alvos de verdade são pastas fixas, montadas a partir das pastas padrão do Windows.
    [Fact]
    public void Os_alvos_reais_sao_pastas_fixas_conhecidas()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var esperado = new Dictionary<string, string>
        {
            ["limpeza.temp-usuario"] = Path.Combine(local, "Temp"),
            ["limpeza.despejos"] = Path.Combine(local, "CrashDumps"),
            ["limpeza.cache-directx"] = Path.Combine(local, "D3DSCache"),
            ["limpeza.temp-windows"] = Path.Combine(windows, "Temp"),
            ["limpeza.miniaturas"] = Path.Combine(local, @"Microsoft\Windows\Explorer"),
            ["limpeza.relatorios-erro"] = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\WER"),
            ["limpeza.cache-windows-update"] = Path.Combine(windows, @"SoftwareDistribution\Download"),
        };

        Assert.Equal(esperado, Cleanup.Targets.ToDictionary(t => t.ActionId, t => t.Folder));
    }

    // ---------- 1.7: miniaturas, relatórios de erro e cache do Windows Update ----------

    // O filtro vale só para o primeiro nível: na pasta do Explorer só entram os arquivos
    // "thumbcache_*.db" (o cache de ícones e o resto ficam); dentro de uma pasta que passou no
    // filtro (como ReportArchive), entra tudo.
    [Fact]
    public void O_filtro_escolhe_so_o_primeiro_nivel()
    {
        Arquivo("thumbcache_256.db", 100, dias: 3);
        Arquivo("iconcache_256.db", 1000, dias: 3);
        Arquivo(@"outra\thumbcache_32.db", 10000, dias: 3);

        Assert.Equal(new SweepResult(1, 100, 0), Cleanup.Sweep(Raiz, Corte, delete: false, pattern: "thumbcache_*.db"));
    }

    [Fact]
    public void Pasta_que_passa_no_filtro_entra_inteira()
    {
        Arquivo(@"ReportArchive\AppCrash_x\Report.wer", 100, dias: 3);
        Arquivo(@"ReportQueue\Report.wer", 50, dias: 3);
        Arquivo(@"ERC\config.xml", 1000, dias: 3);

        SweepResult r = Cleanup.Sweep(Raiz, Corte, delete: true, pattern: "Report*");

        Assert.Equal(new SweepResult(2, 150, 0), r);
        Assert.True(File.Exists(Path.Combine(Raiz, @"ERC\config.xml")));
    }

    // Cache que o Windows refaz sozinho (as miniaturas) não precisa esperar 24 horas: o que está
    // em uso é pulado do mesmo jeito.
    [Fact]
    public void Alvo_com_idade_zero_limpa_tambem_o_recente()
    {
        Arquivo("thumbcache_96.db", 100, dias: 0);
        var alvo = new CleanupTarget("limpeza.miniaturas", Raiz, "thumbcache_*.db", TimeSpan.Zero);

        DateTime depois = Agora.AddSeconds(1); // a medição sempre vem depois de o arquivo ser gravado
        Assert.Equal(1, Cleanup.Measure(alvo, depois).Files);
        Assert.Equal(1, Cleanup.Run(alvo, Path.Combine(_pasta, "h.jsonl"), depois).Files);
        Assert.False(File.Exists(Path.Combine(Raiz, "thumbcache_96.db")));
    }

    [Fact]
    public void Os_filtros_e_idades_dos_alvos_novos()
    {
        CleanupTarget Alvo(string id) => Cleanup.Targets.Single(t => t.ActionId == id);

        Assert.Equal(("thumbcache_*.db", TimeSpan.Zero), (Alvo("limpeza.miniaturas").Pattern, Alvo("limpeza.miniaturas").MinAge));
        Assert.Equal(("Report*", Cleanup.MinAge), (Alvo("limpeza.relatorios-erro").Pattern, Alvo("limpeza.relatorios-erro").MinAge));
        Assert.Equal(("*", Cleanup.MinAge), (Alvo("limpeza.cache-windows-update").Pattern, Alvo("limpeza.cache-windows-update").MinAge));
        Assert.Equal(("*", Cleanup.MinAge), (Alvo("limpeza.temp-usuario").Pattern, Alvo("limpeza.temp-usuario").MinAge));
    }

    [Theory]
    [InlineData("limpeza.miniaturas", false)]
    [InlineData("limpeza.relatorios-erro", true)]
    [InlineData("limpeza.cache-windows-update", true)]
    public void Os_alvos_novos_estao_no_catalogo(string id, bool administrador)
    {
        Assert.True(ActionCatalog.TryGet(id, out CatalogAction? acao));
        Assert.Equal(administrador, acao!.RequiresAdmin);
        Assert.False(acao.Reversible);
        // Sem administrador, a ação de administrador não roda e diz o motivo (não toca no PC).
        if (administrador)
            Assert.Equal(AdminCode.NeedsAdmin, ActionCatalog.RunAdmin(id, elevated: false).Code);
    }
}
