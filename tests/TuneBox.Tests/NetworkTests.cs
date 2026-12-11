using TuneBox.Core;

namespace TuneBox.Tests;

// 2.0, área Rede e reparos. Os comandos são só montados e conferidos aqui: nenhum teste troca o
// DNS, repara a rede ou para serviço de verdade. As pastas do Windows Update são imitadas numa
// pasta temporária.
public sealed class NetworkTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "TuneBox.Tests", Guid.NewGuid().ToString("N"));

    public NetworkTests() => Directory.CreateDirectory(_pasta);

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static string Netsh => Path.Combine(Environment.SystemDirectory, "netsh.exe");

    [Fact]
    public void Atalhos_so_abrem_telas_do_Windows()
    {
        Assert.Equal(
            ["apps", "seguranca", "windows-update", "som", "rede", "impressoras", "data-hora", "energia", "armazenamento", "dispositivos"],
            Network.Shortcuts.Select(s => s.Id));
        Assert.All(Network.Shortcuts, s => Assert.True(
            s.Target.StartsWith("ms-settings:", StringComparison.Ordinal)
            || s.Target is "windowsdefender:" or "devmgmt.msc", s.Target));
    }

    [Fact]
    public void Os_quatro_DNS_tem_os_enderecos_publicados()
    {
        Assert.Equal(["cloudflare", "google", "quad9", "adguard"], Network.Providers.Select(p => p.Id));
        DnsProvider cf = Network.Providers[0];
        Assert.Equal(["1.1.1.1", "1.0.0.1"], cf.V4);
        Assert.Equal(["2606:4700:4700::1111", "2606:4700:4700::1001"], cf.V6);
        Assert.Equal(["94.140.14.14", "94.140.15.15"], Network.Providers[3].V4);
        Assert.All(Network.Providers, p => Assert.All(p.V4.Concat(p.V6), ip => Assert.True(System.Net.IPAddress.TryParse(ip, out _))));
    }

    [Fact]
    public void Trocar_o_DNS_monta_os_comandos_do_netsh_pelo_numero_da_placa()
    {
        var placa = new DnsSetting("{A}", "Ethernet", 12, 13, "", "");
        IReadOnlyList<SystemCommand> cmds = Network.DnsCommands(placa, ["1.1.1.1", "1.0.0.1"], ["2606:4700:4700::1111"]);

        Assert.Equal([
            new SystemCommand(Netsh, ["interface", "ipv4", "set", "dnsservers", "name=12", "static", "1.1.1.1", "primary", "validate=no"]),
            new SystemCommand(Netsh, ["interface", "ipv4", "add", "dnsservers", "name=12", "1.0.0.1", "index=2", "validate=no"]),
            new SystemCommand(Netsh, ["interface", "ipv6", "set", "dnsservers", "name=13", "static", "2606:4700:4700::1111", "primary", "validate=no"]),
        ], cmds);
    }

    [Fact]
    public void Automatico_volta_ao_DNS_da_rede()
    {
        var placa = new DnsSetting("{A}", "Wi-Fi", 7, 7, "8.8.8.8", "");
        Assert.Equal([
            new SystemCommand(Netsh, ["interface", "ipv4", "set", "dnsservers", "name=7", "source=dhcp"]),
            new SystemCommand(Netsh, ["interface", "ipv6", "set", "dnsservers", "name=7", "source=dhcp"]),
        ], Network.DnsCommands(placa, [], []));
    }

    [Fact]
    public void Placa_sem_IPv6_nao_recebe_comando_de_IPv6()
    {
        var placa = new DnsSetting("{A}", "Ethernet", 12, 0, "", "");
        Assert.DoesNotContain(Network.DnsCommands(placa, ["9.9.9.9"], ["2620:fe::fe"]), c => c.Arguments.Contains("ipv6"));
    }

    [Fact]
    public void O_DNS_anterior_vai_e_volta_do_historico()
    {
        DnsSetting[] antes = [new("{A}", "Ethernet", 12, 13, "192.168.0.1,8.8.8.8", ""), new("{B}", "Wi-Fi", 7, 7, "", "")];
        Assert.Equal(antes, Network.ParseSnapshot(Network.Snapshot(antes)));
    }

    [Fact]
    public void Texto_do_DNS_aceita_virgula_ou_espaco()
    {
        Assert.Equal(["192.168.0.1", "8.8.8.8"], Network.SplitServers("192.168.0.1, 8.8.8.8"));
        Assert.Empty(Network.SplitServers(""));
    }

    [Theory]
    [InlineData("lixo")]
    [InlineData("[{\"Guid\":\"{A}\",\"Name\":\"x\",\"Index4\":12,\"Index6\":0,\"V4\":\"1.1.1.1 & calc\",\"V6\":\"\"}]")]
    [InlineData("[{\"Guid\":\"{A}\",\"Name\":\"x\",\"Index4\":0,\"Index6\":0,\"V4\":\"1.1.1.1\",\"V6\":\"\"}]")]
    [InlineData("[{\"Guid\":\"{A}\",\"Name\":\"x\",\"Index4\":3,\"Index6\":0,\"V4\":\"2606:4700::1\",\"V6\":\"\"}]")]
    public void Historico_de_DNS_estranho_e_recusado(string dados)
    {
        Assert.Throws<InvalidDataException>(() => Network.ParseSnapshot(dados));
    }

    [Fact]
    public void Reparar_a_rede_redefine_winsock_e_tcpip_e_limpa_o_cache()
    {
        string ipconfig = Path.Combine(Environment.SystemDirectory, "ipconfig.exe");
        Assert.Equal([
            new SystemCommand(Netsh, ["winsock", "reset"]),
            new SystemCommand(Netsh, ["int", "ip", "reset"]),
            new SystemCommand(ipconfig, ["/flushdns"]),
        ], Network.RepairCommands);
    }

    // Achado da VM (10/12/2026): num Windows limpo, "netsh int ip reset" redefine tudo, falha em
    // um item protegido ("Acesso negado"), pede para reiniciar e sai com 1. O app dizia "não foi
    // possível" e nem limpava o cache de DNS. Só esse comando aceita o 1; os outros, só o 0.
    [Fact]
    public void Na_rede_so_o_reset_do_ip_aceita_o_codigo_1()
    {
        Assert.Equal([false, true, false], Network.RepairCommands.Select(c => c.OneIsOk));
        Assert.True(Network.Succeeded(new SystemCommand(Netsh, ["int", "ip", "reset"], OneIsOk: true), 1));
        Assert.False(Network.Succeeded(new SystemCommand(Netsh, ["winsock", "reset"]), 1));
        Assert.False(Network.Succeeded(new SystemCommand(Netsh, ["int", "ip", "reset"], OneIsOk: true), 2));
        Assert.True(Network.Succeeded(new SystemCommand(Netsh, ["winsock", "reset"]), 0));
    }

    [Fact]
    public void Redefinir_o_Update_renomeia_a_pasta_de_downloads_e_apaga_a_fila_do_BITS()
    {
        string sd = Path.Combine(_pasta, "SoftwareDistribution"), fila = Path.Combine(_pasta, "Downloader");
        Directory.CreateDirectory(Path.Combine(sd, "Download", "pacote"));
        File.WriteAllText(Path.Combine(sd, "Download", "pacote", "a.cab"), "novo");
        Directory.CreateDirectory(Path.Combine(sd, "Download.bak"));
        File.WriteAllText(Path.Combine(sd, "Download.bak", "velho.cab"), "velho");
        Directory.CreateDirectory(Path.Combine(sd, "DataStore"));
        Directory.CreateDirectory(fila);
        File.WriteAllText(Path.Combine(fila, "qmgr.db"), "fila");
        File.WriteAllText(Path.Combine(fila, "outro.txt"), "fica");

        Network.ResetUpdateFolders(sd, fila);

        Assert.False(Directory.Exists(Path.Combine(sd, "Download")));
        Assert.True(File.Exists(Path.Combine(sd, "Download.bak", "pacote", "a.cab")));   // a cópia é a de agora
        Assert.False(File.Exists(Path.Combine(sd, "Download.bak", "velho.cab")));        // a de antes saiu
        Assert.True(Directory.Exists(Path.Combine(sd, "DataStore")));                     // o histórico do Update fica
        Assert.False(File.Exists(Path.Combine(fila, "qmgr.db")));
        Assert.True(File.Exists(Path.Combine(fila, "outro.txt")));
    }

    [Fact]
    public void Redefinir_o_Update_sem_as_pastas_nao_quebra()
    {
        Network.ResetUpdateFolders(Path.Combine(_pasta, "nao-existe"), Path.Combine(_pasta, "tambem-nao"));
    }

    // Logo depois de ligar o PC, o Windows Update ainda usa a pasta: a mensagem pede para esperar.
    [Fact]
    public void Redefinir_o_Update_com_a_pasta_em_uso_pede_para_esperar_e_tentar_de_novo()
    {
        string sd = Path.Combine(_pasta, "SD2"), baixado = Path.Combine(sd, "Download");
        Directory.CreateDirectory(baixado);
        using FileStream emUso = File.Create(Path.Combine(baixado, "a.cab"));

        var e = Assert.Throws<InvalidOperationException>(() => Network.ResetUpdateFolders(sd, Path.Combine(_pasta, "nada")));
        Assert.Contains("Espere alguns minutos e tente de novo", e.Message);
        Assert.Contains("ligar o PC", e.Message);
    }

    // QA na VM: o reparo falhou uma vez em três (logo depois de ligar o PC). O reparo não muda;
    // a mensagem diz para esperar e tentar de novo.
    [Fact]
    public void Reparar_o_winget_que_falha_pede_para_esperar_e_tentar_de_novo()
    {
        var e = Assert.Throws<InvalidOperationException>(() =>
            Network.RepairWinget(_ => throw new InvalidOperationException("powershell.exe ... terminou com o código 1.")));
        Assert.Contains("Espere", e.Message);
        Assert.Contains("tente de novo", e.Message);
        Assert.DoesNotContain("powershell", e.Message);

        IEnumerable<SystemCommand>? rodou = null;
        Assert.Equal(AdminCode.Done, Network.RepairWinget(c => rodou = c));
        Assert.Same(Network.WingetRepairCommands, rodou); // o reparo em si é o mesmo
    }

    [Fact]
    public void Reparar_o_winget_nao_baixa_nada()
    {
        Assert.All(Network.WingetRepairCommands, c => Assert.DoesNotContain(c.Arguments, a => a.Contains("http", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains(Network.WingetRepairCommands, c => c.Arguments.SequenceEqual(["source", "reset", "--force", "--disable-interactivity"]));
    }

    [Fact]
    public void As_acoes_da_rede_sao_de_administrador_e_estao_no_catalogo()
    {
        string[] ids = [Network.FlushDnsId, Network.RepairId, Network.UpdateResetId, Network.WingetRepairId, Network.DnsAutomaticId,
            Network.DnsUndoId, Hosts.SaveActionId, .. Network.Providers.Select(Network.DnsActionId)];
        Assert.All(ids, id =>
        {
            Assert.True(ActionCatalog.TryGet(id, out CatalogAction? a), id);
            Assert.True(a!.RequiresAdmin, id);
            Assert.Equal(AdminCode.NeedsAdmin, ActionCatalog.RunAdmin(id, elevated: false).Code);
        });
    }
}
