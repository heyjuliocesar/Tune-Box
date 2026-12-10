using TuneBox.Core;

namespace TuneBox.Tests;

// 2.0: backup dos drivers de terceiros. O pnputil de verdade nunca roda aqui: o comando é só
// montado, e a cópia e a conferência são testadas com pastas temporárias que imitam a exportação.
public sealed class DriverBackupTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "TuneBox.Tests", Guid.NewGuid().ToString("N"));

    public DriverBackupTests() => Directory.CreateDirectory(_pasta);

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    // Imita o que o pnputil grava: uma pasta por pacote, com o .inf e os arquivos dele.
    private string Exportacao(params string[] pacotes)
    {
        string raiz = Path.Combine(_pasta, "exportado");
        foreach (string p in pacotes)
        {
            string dir = Path.Combine(raiz, p + "_amd64_123");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, p), "[Version]");
            File.WriteAllText(Path.Combine(dir, "driver.sys"), new string('x', 100));
        }
        return raiz;
    }

    [Fact]
    public void O_comando_e_o_pnputil_do_Windows_para_a_pasta_fixa()
    {
        Assert.Equal(new SystemCommand(Path.Combine(Environment.SystemDirectory, "pnputil.exe"),
            ["/export-driver", "*", DriverBackup.StagingFolder]), DriverBackup.ExportCommand);
        Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), DriverBackup.StagingFolder);
    }

    [Fact]
    public void Conta_os_pacotes_e_o_tamanho()
    {
        (int pacotes, long bytes) = DriverBackup.Count(Exportacao("nvidia.inf", "realtek.inf"));
        Assert.Equal(2, pacotes);
        Assert.Equal(2 * (9 + 100), bytes);
        Assert.Equal((0, 0L), DriverBackup.Count(Path.Combine(_pasta, "nao-existe")));
    }

    [Fact]
    public void Copia_tudo_para_a_pasta_escolhida_e_a_copia_confere()
    {
        string origem = Exportacao("a.inf", "b.inf", "c.inf");
        string destino = Path.Combine(_pasta, "escolhida", "TuneBox drivers");

        // A cópia é um script do PowerShell (pela conta comum no app; aqui, pela conta dos testes).
        string fim = Path.Combine(_pasta, "fim.txt");
        using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            DriverBackup.CopyArguments(origem, destino, fim)) { CreateNoWindow = true, UseShellExecute = false })!)
            p.WaitForExit(60_000);

        Assert.Equal(DriverBackup.Count(origem), DriverBackup.Count(destino));
    }

    [Theory]
    [InlineData(3, 3, true, "Os 3 pacotes de driver foram copiados")]
    [InlineData(2, 3, false, "Faltaram 1 de 3 pacotes")]
    [InlineData(0, 0, true, "Este PC não tem drivers de terceiros")]
    public void Diz_se_a_copia_esta_completa(int copiados, int instalados, bool completo, string inicio)
    {
        (bool ok, string texto) = DriverBackup.Verdict(copiados, instalados, 1_048_576);
        Assert.Equal(completo, ok);
        Assert.StartsWith(inicio, texto);
    }

    [Fact]
    public void Exportar_e_acao_de_administrador_que_so_cria_arquivos()
    {
        Assert.True(ActionCatalog.TryGet(DriverBackup.ActionId, out CatalogAction? a));
        Assert.True(a!.RequiresAdmin);
        Assert.Equal(Risk.Safe, a.Risk);
        Assert.Equal(AdminCode.NeedsAdmin, ActionCatalog.RunAdmin(DriverBackup.ActionId, elevated: false).Code);
    }

    [Fact]
    public void Os_instalados_sao_os_oem_inf_da_pasta_do_Windows()
    {
        string inf = Path.Combine(_pasta, "INF");
        Directory.CreateDirectory(inf);
        foreach (string f in new[] { "oem1.inf", "oem12.inf", "machine.inf", "oem3.pnf" }) File.WriteAllText(Path.Combine(inf, f), "");
        Assert.Equal(2, DriverBackup.InstalledPackages(inf));
    }
}
