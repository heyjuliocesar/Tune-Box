using System.Diagnostics;
using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.Tests;

// A cópia do registro é testada só na chave de teste HKCU\Software\TuneBox.Tests.
public sealed class RegistryBackupTests : IDisposable
{
    private readonly string _nomeChave = @"Software\TuneBox.Tests\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey _usuario;
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));

    public RegistryBackupTests() => _usuario = Registry.CurrentUser.CreateSubKey(_nomeChave);

    public void Dispose()
    {
        _usuario.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_nomeChave, throwOnMissingSubKey: false);
        if (Directory.Exists(_pasta)) Directory.Delete(_pasta, recursive: true);
    }

    // A prova de que o arquivo serve: o próprio Windows (reg import) devolve os valores apagados.
    [Fact]
    public void O_arquivo_devolve_os_valores_pelo_reg_import()
    {
        using (RegistryKey k = _usuario.CreateSubKey(@"A\B"))
        {
            k.SetValue("numero", 7, RegistryValueKind.DWord);
            k.SetValue("texto", @"C:\pasta ""com aspas""", RegistryValueKind.String);
            k.SetValue("bytes", new byte[] { 2, 0, 0, 0, 255 }, RegistryValueKind.Binary);
            k.SetValue("grande", 1L << 40, RegistryValueKind.QWord);
            k.SetValue("expande", @"%TEMP%\x", RegistryValueKind.ExpandString);
            k.SetValue("varios", new[] { "um", "dois" }, RegistryValueKind.MultiString);
            k.SetValue("", "padrão", RegistryValueKind.String);
        }

        string arquivo = RegistryBackup.Save(_usuario, [@"A\B", @"Nao\Existe"], "teste", _pasta, DateTime.Now);

        _usuario.DeleteSubKeyTree("A");
        Process reg = Process.Start(new ProcessStartInfo("reg.exe", ["import", arquivo]) { CreateNoWindow = true, RedirectStandardError = true })!;
        reg.WaitForExit();
        Assert.Equal(0, reg.ExitCode);

        using RegistryKey volta = _usuario.OpenSubKey(@"A\B")!;
        Assert.Equal(7, volta.GetValue("numero"));
        Assert.Equal(@"C:\pasta ""com aspas""", volta.GetValue("texto"));
        Assert.Equal(new byte[] { 2, 0, 0, 0, 255 }, volta.GetValue("bytes"));
        Assert.Equal(1L << 40, volta.GetValue("grande"));
        Assert.Equal(@"%TEMP%\x", volta.GetValue("expande", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(RegistryValueKind.ExpandString, volta.GetValueKind("expande"));
        Assert.Equal(new[] { "um", "dois" }, volta.GetValue("varios"));
        Assert.Equal("padrão", volta.GetValue(""));
    }

    [Fact]
    public void O_nome_do_arquivo_tem_a_data_e_a_acao()
    {
        string arquivo = RegistryBackup.Save(_usuario, [], "perfis", _pasta, new DateTime(2026, 12, 9, 14, 5, 3));

        Assert.Equal(Path.Combine(_pasta, "2026-12-09_14-05-03_perfis.reg"), arquivo);
    }

    // Cada classe que mexe no registro lista as chaves que toca; esquecer uma deixaria um valor sem cópia.
    [Fact]
    public void As_chaves_de_cada_ajuste_estao_na_lista()
    {
        Assert.All(Privacy.Settings, s => Assert.Contains(s.SubKey, Privacy.Keys));
        Assert.All(Tuning.Effects.Where(e => e.Key is not null), e => Assert.Contains(e.Key!, Tuning.Keys));
        Assert.Contains(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", Tuning.Keys);
        Assert.Contains(@"Software\Microsoft\GameBar", Tuning.Keys);
        Assert.Contains(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", StartupApps.Keys);
        Assert.Contains(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder", StartupApps.Keys);
    }
}
