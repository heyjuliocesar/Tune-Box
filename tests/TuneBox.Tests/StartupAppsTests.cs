using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.Tests;

// Os testes usam uma chave de rascunho própria (HKCU\Software\TuneBox.Tests\<aleatório>) no lugar
// das chaves de verdade do Windows, e duas pastas temporárias no lugar das pastas Inicializar.
// Nenhuma entrada real de inicialização é lida ou alterada aqui.
// [Collection]: as classes com este mesmo nome nunca rodam ao mesmo tempo. As duas usam a chave
// de rascunho "TuneBox.Tests" e uma atrapalharia a limpeza da outra.
[Collection("registro")]
public sealed class StartupAppsTests : IDisposable
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Run32 = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    private readonly string _nomeChave = @"Software\TuneBox.Tests\" + Guid.NewGuid().ToString("N");
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-teste-" + Guid.NewGuid().ToString("N"));
    private readonly RegistryKey _usuario;
    private readonly RegistryKey _maquina;
    private readonly StartupPlaces _lugares;

    private static readonly byte[] Ligado = [2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] Desligado = [3, 0, 0, 0, 0x0E, 0x74, 0x20, 0xDC, 0xBE, 0x58, 0xDD, 0x01];

    public StartupAppsTests()
    {
        _usuario = Registry.CurrentUser.CreateSubKey(_nomeChave + @"\usuario");
        _maquina = Registry.CurrentUser.CreateSubKey(_nomeChave + @"\maquina");
        string pastaUsuario = Directory.CreateDirectory(Path.Combine(_pasta, "usuario")).FullName;
        string pastaTodos = Directory.CreateDirectory(Path.Combine(_pasta, "todos")).FullName;
        _lugares = new StartupPlaces(_usuario, _maquina, pastaUsuario, pastaTodos);
    }

    public void Dispose()
    {
        _usuario.Dispose();
        _maquina.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_nomeChave, throwOnMissingSubKey: false);
        // Remove também a chave-mãe dos testes, se não sobrou nada dentro dela.
        using (RegistryKey? mae = Registry.CurrentUser.OpenSubKey(@"Software\TuneBox.Tests"))
            if (mae is { SubKeyCount: 0, ValueCount: 0 })
                Registry.CurrentUser.DeleteSubKey(@"Software\TuneBox.Tests", throwOnMissingSubKey: false);
        Directory.Delete(_pasta, recursive: true);
    }

    private static void Valor(RegistryKey raiz, string chave, string nome, object valor)
    {
        using RegistryKey k = raiz.CreateSubKey(chave);
        k.SetValue(nome, valor, valor is byte[] ? RegistryValueKind.Binary : RegistryValueKind.String);
    }

    private byte[]? Aprovacao(string sub, string nome)
    {
        using RegistryKey? k = _usuario.OpenSubKey(Approved + sub);
        return (byte[]?)k?.GetValue(nome);
    }

    // Defeito 3 do QA da 1.0: ao LIGAR um programa, a confirmação falava de "menos programas".
    [Fact]
    public void O_texto_de_risco_muda_conforme_liga_ou_desliga()
    {
        string ligar = StartupApps.RiskNote(enabling: true);
        string desligar = StartupApps.RiskNote(enabling: false);

        Assert.Contains("Mais um programa", ligar);
        Assert.DoesNotContain("Menos programas", ligar);
        Assert.Contains("Menos programas", desligar);
        // Regra 5 do projeto: nenhum dos dois promete ganho sem medição.
        Assert.Contains("ainda não mede", ligar);
        Assert.Contains("ainda não mede", desligar);
    }

    [Theory]
    [InlineData(null, true)]                 // sem registro de aprovação: o Windows trata como ligado
    [InlineData(new byte[] { 2, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 6, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 3, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 7, 0, 0, 0 }, false)]
    [InlineData(new byte[0], true)]
    public void Primeiro_byte_par_e_ligado_e_impar_e_desligado(byte[]? valor, bool ligado)
    {
        Assert.Equal(ligado, StartupApps.IsEnabled(valor));
    }

    [Fact]
    public void Monta_o_valor_de_12_bytes_como_o_Windows()
    {
        var quando = DateTime.FromFileTimeUtc(0x01DD58BEDC20740E);

        Assert.Equal(Ligado, StartupApps.Blob(enabled: true, quando));
        Assert.Equal(Desligado, StartupApps.Blob(enabled: false, quando));
    }

    [Fact]
    public void Le_as_entradas_de_cada_lugar_com_o_estado_certo()
    {
        Valor(_usuario, Run, "Discord", @"C:\discord.exe --start");
        Valor(_usuario, Approved + "Run", "Discord", Desligado);
        Valor(_usuario, Run, "SemAprovacao", @"C:\x.exe");
        Valor(_usuario, Approved + "Run", "Orfa", Desligado); // aprovação sem entrada: não aparece
        Valor(_maquina, Run, "SecurityHealth", @"C:\sh.exe");
        Valor(_maquina, Approved + "Run", "SecurityHealth", new byte[] { 6, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
        Valor(_maquina, Run32, "Everything", @"C:\e.exe");
        Valor(_maquina, Approved + "Run32", "Everything", Desligado);
        File.WriteAllText(Path.Combine(_lugares.UserFolder, "Agente.lnk"), "");
        File.WriteAllText(Path.Combine(_lugares.UserFolder, "desktop.ini"), "");
        Valor(_usuario, Approved + "StartupFolder", "Agente.lnk", Desligado);
        File.WriteAllText(Path.Combine(_lugares.CommonFolder!, "Todos.lnk"), "");

        IReadOnlyList<StartupEntry> entradas = StartupApps.Read(_lugares);

        Assert.Equal(
        [
            new("Discord", @"C:\discord.exe --start", StartupSource.UserRun, false),
            new("SemAprovacao", @"C:\x.exe", StartupSource.UserRun, true),
            new("Agente.lnk", Path.Combine(_lugares.UserFolder, "Agente.lnk"), StartupSource.UserFolder, false),
            new("SecurityHealth", @"C:\sh.exe", StartupSource.MachineRun, true),
            new("Everything", @"C:\e.exe", StartupSource.MachineRun32, false),
            new("Todos.lnk", Path.Combine(_lugares.CommonFolder!, "Todos.lnk"), StartupSource.MachineFolder, true),
        ], entradas);
        Assert.True(entradas[0].CanChange);
        Assert.True(entradas[2].CanChange);
        Assert.False(entradas[3].CanChange);
    }

    [Fact]
    public void Nada_configurado_devolve_lista_vazia()
    {
        Assert.Empty(StartupApps.Read(_lugares));
    }

    [Fact]
    public void Desligar_e_ligar_gravam_o_valor_do_Windows_sem_tocar_na_entrada()
    {
        Valor(_usuario, Run, "Discord", @"C:\discord.exe");
        var entrada = new StartupEntry("Discord", @"C:\discord.exe", StartupSource.UserRun, true);
        var quando = DateTime.FromFileTimeUtc(0x01DD58BEDC20740E);

        StartupApps.SetEnabled(_lugares, entrada, enabled: false, quando);
        Assert.Equal(Desligado, Aprovacao("Run", "Discord"));
        Assert.False(Assert.Single(StartupApps.Read(_lugares)).Enabled);

        StartupApps.SetEnabled(_lugares, entrada, enabled: true, quando);
        Assert.Equal(Ligado, Aprovacao("Run", "Discord"));
        using RegistryKey run = _usuario.OpenSubKey(Run)!;
        Assert.Equal(@"C:\discord.exe", run.GetValue("Discord")); // a entrada continua lá
    }

    [Fact]
    public void Entrada_da_pasta_Inicializar_usa_a_chave_StartupFolder()
    {
        var entrada = new StartupEntry("Agente.lnk", "x", StartupSource.UserFolder, true);

        StartupApps.SetEnabled(_lugares, entrada, enabled: false, DateTime.UtcNow);

        Assert.False(StartupApps.IsEnabled(Aprovacao("StartupFolder", "Agente.lnk")));
    }

    [Fact]
    public void Desfazer_devolve_exatamente_o_valor_anterior()
    {
        Valor(_usuario, Run, "Discord", @"C:\discord.exe");
        Valor(_usuario, Approved + "Run", "Discord", Desligado);
        var entrada = new StartupEntry("Discord", @"C:\discord.exe", StartupSource.UserRun, false);

        string anterior = StartupApps.Snapshot(_lugares, entrada); // tirado ANTES de aplicar
        StartupApps.SetEnabled(_lugares, entrada, enabled: true, DateTime.UtcNow);
        StartupApps.Restore(_lugares, anterior);

        Assert.Equal(Desligado, Aprovacao("Run", "Discord")); // inclusive a data antiga
    }

    [Fact]
    public void Desfazer_apaga_o_valor_quando_antes_nao_havia_nenhum()
    {
        var entrada = new StartupEntry("SemAprovacao", "x", StartupSource.UserRun, true);

        string anterior = StartupApps.Snapshot(_lugares, entrada);
        StartupApps.SetEnabled(_lugares, entrada, enabled: false, DateTime.UtcNow);
        StartupApps.Restore(_lugares, anterior);

        Assert.Null(Aprovacao("Run", "SemAprovacao"));
    }

    [Theory]
    [InlineData(StartupSource.MachineRun)]
    [InlineData(StartupSource.MachineRun32)]
    [InlineData(StartupSource.MachineFolder)]
    public void Recusa_alterar_entrada_que_vale_para_todos_os_usuarios(StartupSource origem)
    {
        var entrada = new StartupEntry("SecurityHealth", "x", origem, true);

        Assert.Throws<InvalidOperationException>(() => StartupApps.SetEnabled(_lugares, entrada, false, DateTime.UtcNow));
        Assert.Throws<InvalidOperationException>(() => StartupApps.Snapshot(_lugares, entrada));
        using RegistryKey? k = _maquina.OpenSubKey(Approved + "Run");
        Assert.Null(k); // nada foi criado do lado da máquina
    }

    // O arquivo de histórico pode ter sido editado por alguém: os dados de desfazer são conferidos.
    [Theory]
    [InlineData("isto nao e json")]
    [InlineData("null")]
    [InlineData("{\"Source\":\"MachineRun\",\"Name\":\"X\",\"Previous\":null}")]            // lugar que o TuneBox não altera
    [InlineData("{\"Source\":\"UserRun\",\"Name\":\"\",\"Previous\":null}")]                // sem nome
    [InlineData("{\"Source\":\"UserRun\",\"Name\":\"X\",\"Previous\":\"AAAA\"}")]           // tamanho errado (3 bytes)
    [InlineData("{\"Source\":\"LugarQueNaoExiste\",\"Name\":\"X\",\"Previous\":null}")]
    public void Desfazer_recusa_dados_invalidos(string dados)
    {
        Assert.Throws<InvalidDataException>(() => StartupApps.Restore(_lugares, dados));
    }
}
