using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.Tests;

// 2.0: desligar a hibernação na Limpeza. O estado é lido de uma chave de rascunho; o powercfg de
// verdade nunca roda nos testes.
[Collection("registro")]
public sealed class HibernationTests : IDisposable
{
    private readonly string _nomeChave = @"Software\TuneBox.Tests\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey _raiz;

    public HibernationTests() => _raiz = Registry.CurrentUser.CreateSubKey(_nomeChave);

    public void Dispose()
    {
        _raiz.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_nomeChave, throwOnMissingSubKey: false);
        using RegistryKey? mae = Registry.CurrentUser.OpenSubKey(@"Software\TuneBox.Tests");
        if (mae is { SubKeyCount: 0, ValueCount: 0 })
            Registry.CurrentUser.DeleteSubKey(@"Software\TuneBox.Tests", throwOnMissingSubKey: false);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Le_se_esta_ligada_pelo_registro(int valor, bool ligada)
    {
        using (RegistryKey k = _raiz.CreateSubKey(@"SYSTEM\CurrentControlSet\Control\Power")) k.SetValue("HibernateEnabled", valor);
        Assert.Equal(ligada, Hibernation.IsEnabled(_raiz));
    }

    [Fact]
    public void Sem_o_valor_no_registro_nao_se_sabe()
    {
        Assert.Null(Hibernation.IsEnabled(_raiz));
    }

    [Fact]
    public void Os_comandos_sao_o_powercfg_do_Windows()
    {
        string powercfg = Path.Combine(Environment.SystemDirectory, "powercfg.exe");
        Assert.Equal(new SystemCommand(powercfg, ["/hibernate", "off"]), Hibernation.Command(enable: false));
        Assert.Equal(new SystemCommand(powercfg, ["/hibernate", "on"]), Hibernation.Command(enable: true));
    }

    [Fact]
    public void O_arquivo_fica_na_raiz_do_disco_do_Windows()
    {
        Assert.Equal(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!, "hiberfil.sys"), Hibernation.FilePath);
    }

    [Fact]
    public void Desligar_e_ligar_sao_acoes_de_administrador_reversiveis()
    {
        foreach (string id in new[] { Hibernation.DisableId, Hibernation.EnableId })
        {
            Assert.True(ActionCatalog.TryGet(id, out CatalogAction? a));
            Assert.True(a!.RequiresAdmin && a.Reversible);
            Assert.Equal(AdminCode.NeedsAdmin, ActionCatalog.RunAdmin(id, elevated: false).Code);
        }
    }

    [Fact]
    public void O_aviso_mostra_o_tamanho_e_o_que_some()
    {
        string aviso = Hibernation.Warning(6_800_000_000);
        Assert.Contains("6,3 GB", aviso);
        Assert.Contains("hibernação", aviso);
        Assert.Contains("início rápido", aviso);
    }
}
