using TuneBox.Core;

namespace TuneBox.Tests;

// 2.1.1: as falhas do winget vistas no PC do Júlio (10/12/2026) e reproduzidas na máquina virtual.
public class WingetErrorsTests
{
    private const int SoNaConta = unchecked((int)0x8A15007D), MsiFalhou = unchecked((int)0x8A150049),
        OutraTecnologia = unchecked((int)0x8A15008E), HashDiferente = unchecked((int)0x8A150011),
        Trocado = unchecked((int)0x8A150057), NaoAchou = unchecked((int)0x8A150014);

    // ---------- Pacote da conta: roda pela conta comum ----------

    [Theory]
    [InlineData(SoNaConta)]
    [InlineData(unchecked((int)0x8A150056))]
    public async Task Os_dois_codigos_de_recusa_do_administrador_vao_para_a_conta_comum(int recusa)
    {
        Assert.Equal((0, true), await Winget.AdminFirstAsync(true, () => Task.FromResult(recusa), () => Task.FromResult(0), () => { }));
    }

    // ---------- MSI instalado para todos ----------

    [Theory]
    [InlineData(MsiFalhou, true, true, 0, true)]             // instalado para todos: repete com ALLUSERS=1
    [InlineData(MsiFalhou, true, false, MsiFalhou, false)]   // instalado na conta: o motivo é outro
    [InlineData(MsiFalhou, false, true, MsiFalhou, false)]   // sem administrador não dá para instalar para todos
    [InlineData(HashDiferente, true, true, HashDiferente, false)]
    [InlineData(0, true, true, 0, false)]
    public async Task So_repete_o_MSI_para_todos_quando_ele_ja_e_de_todos(int codigo, bool admin, bool paraTodos, int esperado, bool repetiu)
    {
        int vezes = 0;
        int final = await Winget.RetryForAllUsersAsync(codigo, admin, () => Task.FromResult(paraTodos),
            () => { vezes++; return Task.FromResult(0); });
        Assert.Equal((esperado, repetiu ? 1 : 0), (final, vezes));
    }

    [Fact]
    public void Para_todos_so_acrescenta_o_argumento_fixo()
    {
        Assert.Equal([.. Winget.UpgradeArguments("ArtCraft.GridCraft"), "--custom", "ALLUSERS=1"],
            Winget.UpgradeForAllArguments("ArtCraft.GridCraft"));
        Assert.Throws<ArgumentException>(() => Winget.UpgradeForAllArguments("a b"));
    }

    // ---------- A verificação do instalador nunca é desligada ----------

    [Fact]
    public void Nenhum_argumento_ignora_a_verificacao_do_instalador()
    {
        string[][] todos = [Winget.UpgradeArguments("a.b"), Winget.UpgradeForAllArguments("a.b"), Winget.UninstallArguments("a.b"),
            Winget.DownloadArguments("a.b", @"C:\pasta"), GameComponents.InstallArguments("a.b")];
        Assert.All(todos, a => Assert.DoesNotContain(a, x => x is "--ignore-security-hash" or "--force"));
    }

    // ---------- Desinstalador silencioso quebrado ----------

    // Visto no Proton Pass: ele registra "Update.exe --uninstall -s", e o Update.exe não aceita "-s".
    [Theory]
    [InlineData(unchecked((int)0x8A150030), 0, 1)] // o silencioso parou com erro: tenta o normal
    [InlineData(0, 0, 0)]
    [InlineData(SoNaConta, SoNaConta, 0)]          // outro motivo: o normal não ajudaria
    public async Task Desinstalador_silencioso_que_falha_da_lugar_ao_normal(int silencioso, int esperado, int vezes)
    {
        int normal = 0;
        (int codigo, _) = await Winget.QuietThenNormalAsync(() => Task.FromResult((silencioso, false)),
            () => { normal++; return Task.FromResult((0, false)); });
        Assert.Equal((esperado, vezes), (codigo, normal));
        // Sem --silent o winget ainda usa o modo silencioso; é o --interactive que chama o normal.
        Assert.Equal(Winget.UninstallArguments("a.b").Select(a => a == "--silent" ? "--interactive" : a), Winget.UninstallArguments("a.b", silent: false));
    }

    // ---------- As frases ----------

    [Theory]
    [InlineData(WingetStep.Update)]
    [InlineData(WingetStep.Install)]
    [InlineData(WingetStep.Uninstall)]
    public void Nenhuma_falha_aparece_so_como_codigo(WingetStep passo)
    {
        // Todos os códigos da documentação do winget, mais um que não existe.
        foreach (int baixo in Enumerable.Range(0x01, 0x8E).Concat(Enumerable.Range(0x101, 0x15)).Append(0xFFF))
        {
            int codigo = unchecked((int)0x8A150000) + baixo;
            if (WingetErrors.Succeeded(passo, codigo)) continue;
            string texto = WingetErrors.Explain(passo, codigo);
            string frase = texto[..texto.IndexOf(" (código ", StringComparison.Ordinal)];
            Assert.True(frase.Count(c => c == '.') >= 2, texto);      // o que houve E o que fazer
            Assert.EndsWith($"(código 0x{codigo:X8})", texto);         // o código fica no fim
        }
    }

    [Theory]
    [InlineData(HashDiferente, "alguns dias", "próprio programa")]
    [InlineData(OutraTecnologia, "Reinstalar", "outro tipo")]
    [InlineData(Trocado, "próprio programa", "trocado")]
    [InlineData(SoNaConta, "só para uma conta", "sem administrador")]
    [InlineData(MsiFalhou, "instalador", "Reinicie")]
    [InlineData(unchecked((int)0x8A150101), "aberto", "Feche")]
    [InlineData(unchecked((int)0x8A150105), "espaço", "Libere")]
    public void Diz_o_que_houve_e_o_que_fazer(int codigo, string a, string b)
    {
        string texto = WingetErrors.Explain(WingetStep.Update, codigo);
        Assert.Contains(a, texto);
        Assert.Contains(b, texto);
    }

    // O instalador terminou e só falta reiniciar: é sucesso, e o aplicativo sai da lista.
    [Theory]
    [InlineData(0, true)]
    [InlineData(unchecked((int)0x8A150109), true)]
    [InlineData(unchecked((int)0x8A15010B), true)]
    [InlineData(unchecked((int)0x8A15010A), false)] // precisa reiniciar ANTES: não instalou
    [InlineData(HashDiferente, false)]
    public void Falta_reiniciar_conta_como_sucesso(int codigo, bool ok)
    {
        Assert.Equal(ok, WingetErrors.Succeeded(WingetStep.Update, codigo));
        if (ok && codigo != 0) Assert.Contains("Reinicie o PC", WingetErrors.Explain(WingetStep.Update, codigo));
    }

    // A mesma regra fora do winget: o que tem código também diz o que fazer.
    [Fact]
    public void As_outras_falhas_com_codigo_tambem_dizem_o_que_fazer()
    {
        Exception[] falhas = [new IOException("x", unchecked((int)0x80070005)), new System.ComponentModel.Win32Exception(5),
            new System.Runtime.InteropServices.COMException("x", unchecked((int)0x80240438))];
        Assert.All(falhas, e => Assert.Contains("tente de novo", Failure.Explain(e)));
    }

    [Fact]
    public void As_atualizacoes_do_Windows_que_falham_tem_nome_e_o_que_fazer()
    {
        Assert.Equal("", WindowsUpdates.DescribeFailures([]));
        string texto = WindowsUpdates.DescribeFailures(["KB1", "KB2"]);
        Assert.Contains("KB1; KB2", texto);
        Assert.Contains("Reinicie o PC e tente de novo", texto);
    }

    // ---------- Reinstalar ----------

    [Theory]
    //          baixar  desinst  instalar   onde parou               chamadas
    [InlineData(0, 0, 0, ReinstallStage.Done, "bdi")]
    [InlineData(HashDiferente, 0, 0, ReinstallStage.Download, "b")]  // instalador ruim: não remove nada
    [InlineData(0, 5, 0, ReinstallStage.Uninstall, "bd")]             // não removeu: não instala por cima
    [InlineData(0, NaoAchou, 0, ReinstallStage.Done, "bdi")]          // já tinha sido removido: só instala
    [InlineData(0, 0, 7, ReinstallStage.Install, "bdi")]
    [InlineData(unchecked((int)0x8A15006C), 0, 0, ReinstallStage.Done, "bdi")] // o pacote proíbe baixar à parte
    public async Task Reinstalar_confere_o_instalador_antes_de_remover(int baixar, int desinstalar, int instalar, ReinstallStage parou, string ordem)
    {
        string chamadas = "";
        Func<Task<int>> Passo(char letra, int codigo) => () => { chamadas += letra; return Task.FromResult(codigo); };
        (ReinstallStage onde, _) = await Winget.ReinstallStepsAsync(Passo('b', baixar), Passo('d', desinstalar), Passo('i', instalar));
        Assert.Equal((parou, ordem), (onde, chamadas));
    }

    [Fact]
    public void Reinstalar_diz_se_o_aplicativo_ficou_ou_foi_removido()
    {
        Assert.Contains("continua instalado", WingetErrors.ExplainReinstall(ReinstallStage.Download, HashDiferente));
        Assert.Contains("foi removido", WingetErrors.ExplainReinstall(ReinstallStage.Install, HashDiferente));
        Assert.DoesNotContain("foi removido", WingetErrors.ExplainReinstall(ReinstallStage.Uninstall, 5));
        Assert.Equal("Reinstalado, na versão nova.", WingetErrors.ExplainReinstall(ReinstallStage.Done, 0));
    }

    [Theory]
    [InlineData("Nefarius Virtual Gamepad Emulation Bus Driver", "ViGEm.ViGEmBus", true)]
    [InlineData("ViGEm Bus", "ViGEm.ViGEmBus", true)]
    [InlineData("Proton Pass", "Proton.ProtonPass", false)]
    public void Reconhece_um_driver(string nome, string id, bool driver) =>
        Assert.Equal(driver, Winget.IsDriver(new AppUpgrade(nome, id, "1", "2")));

    [Fact]
    public void Reinstalar_e_acao_do_catalogo_sem_desfazer_e_avisa_do_risco()
    {
        Assert.True(ActionCatalog.TryGet(ActionCatalog.ReinstallApp, out CatalogAction? a));
        Assert.False(a!.Reversible);
        Assert.Contains("configurações", a.Changes);
        Assert.Contains("fica removido", a.Changes);
    }
}
