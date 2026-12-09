using TuneBox.Core;

namespace TuneBox.Tests;

public class SummariesTests
{
    private static PhysicalDisk Disco(HealthState s) => new("Disco", DiskKind.Ssd, 1000, s);

    private static readonly FirewallProfile[] FirewallLigado =
        [new("Domínio", true), new("Privado", true), new("Público", true)];

    private static readonly AntivirusProduct Bom = new("Defender", Enabled: true, UpToDate: true);

    [Fact]
    public void Disks_sem_nenhum_disco()
    {
        Assert.Equal("Nenhum disco informado pelo Windows", Summaries.Disks([]));
    }

    [Fact]
    public void Disks_saudaveis_no_singular_e_no_plural()
    {
        Assert.Equal("1 disco, saudável", Summaries.Disks([Disco(HealthState.Healthy)]));
        Assert.Equal("2 discos, todos saudáveis",
            Summaries.Disks([Disco(HealthState.Healthy), Disco(HealthState.Healthy)]));
    }

    [Fact]
    public void Disks_o_pior_estado_manda_no_resumo()
    {
        Assert.Equal("Atenção: 1 disco em risco",
            Summaries.Disks([Disco(HealthState.Healthy), Disco(HealthState.Warning), Disco(HealthState.AtRisk)]));
        Assert.Equal("Atenção: 2 discos com sinais de desgaste",
            Summaries.Disks([Disco(HealthState.Warning), Disco(HealthState.Warning), Disco(HealthState.Unknown)]));
        Assert.Equal("2 discos; saúde não informada em 1",
            Summaries.Disks([Disco(HealthState.Healthy), Disco(HealthState.Unknown)]));
    }

    [Fact]
    public void Security_tudo_certo()
    {
        // Um produto inativo ao lado de um bom não é problema: basta um protegendo.
        var r = new SecurityReport([Bom, new("Outro", false, false)], FirewallLigado);

        Assert.Equal("Antivírus e firewall ligados", Summaries.Security(r));
        Assert.False(Summaries.SecurityNeedsAttention(r));
    }

    [Theory]
    [InlineData(false, false, "Atenção: antivírus desligado")]
    [InlineData(true, false, "Atenção: antivírus desatualizado")]
    public void Security_antivirus_com_problema(bool ligado, bool atualizado, string esperado)
    {
        var r = new SecurityReport([new("AV", ligado, atualizado)], FirewallLigado);

        Assert.Equal(esperado, Summaries.Security(r));
        Assert.True(Summaries.SecurityNeedsAttention(r));
    }

    [Fact]
    public void Security_sem_antivirus_registrado()
    {
        Assert.Equal("Atenção: nenhum antivírus registrado",
            Summaries.Security(new SecurityReport([], FirewallLigado)));
    }

    [Fact]
    public void Security_firewall_desligado_cita_os_perfis()
    {
        FirewallProfile[] fw = [new("Domínio", true), new("Privado", false), new("Público", false)];

        Assert.Equal("Atenção: firewall desligado em Privado e Público",
            Summaries.Security(new SecurityReport([Bom], fw)));

        FirewallProfile[] todos = [new("Domínio", false), new("Privado", false), new("Público", false)];
        Assert.Equal("Atenção: firewall desligado em Domínio, Privado e Público",
            Summaries.Security(new SecurityReport([Bom], todos)));
    }

    [Fact]
    public void Security_junta_os_problemas_e_avisa_o_que_nao_conseguiu_ler()
    {
        FirewallProfile[] fw = [new("Público", false)];

        Assert.Equal("Atenção: antivírus desligado · firewall desligado em Público",
            Summaries.Security(new SecurityReport([new("AV", false, true)], fw)));
        Assert.Equal("Atenção: antivírus não pôde ser lido · firewall não pôde ser lido",
            Summaries.Security(new SecurityReport(null, null)));
    }

    [Theory]
    [InlineData(0, "Nada para limpar agora")]
    [InlineData(3L * 1024 * 1024 * 1024, "3,0 GB podem ser liberados")]
    [InlineData(300 * 1024, "300 KB podem ser liberados")]
    public void Cleanup_mostra_quanto_pode_ser_liberado(long bytes, string esperado)
    {
        Assert.Equal(esperado, Summaries.Cleanup(bytes));
    }

    [Fact]
    public void Startup_conta_so_os_programas_ligados()
    {
        StartupEntry Entrada(string nome, bool ligado) => new(nome, "x", StartupSource.UserRun, ligado);

        Assert.Equal("Nenhum programa abre junto com o Windows", Summaries.Startup([Entrada("a", false)]));
        Assert.Equal("1 programa abre junto com o Windows", Summaries.Startup([Entrada("a", true), Entrada("b", false)]));
        Assert.Equal("2 programas abrem junto com o Windows", Summaries.Startup([Entrada("a", true), Entrada("b", true)]));
    }

    [Fact]
    public void Space_mostra_o_espaco_livre_do_disco_do_Windows()
    {
        const long GB = 1024L * 1024 * 1024;
        DriveSpace[] discos = [new("D:\\", "Jogos", 1000 * GB, 900 * GB), new("C:\\", "", 465 * GB, 120 * GB)];

        Assert.Equal("C: 120,0 GB livres de 465,0 GB", Summaries.Space(discos, @"C:\Windows"));
    }

    [Fact]
    public void Space_sem_o_disco_do_Windows_na_lista_convida_a_abrir()
    {
        Assert.Equal("Abra para ver o que ocupa espaço", Summaries.Space([], @"C:\Windows"));
    }

    [Theory]
    [InlineData(0, "Nenhum ajuste de aparência ligado")]
    [InlineData(1, "1 ajuste de aparência ligado")]
    [InlineData(3, "3 ajustes de aparência ligados")]
    public void Appearance_conta_os_ajustes_ligados(int ligados, string esperado)
    {
        Assert.Equal(esperado, Summaries.Appearance(ligados));
    }

    [Fact]
    public void Dns_diz_qual_servico_cada_placa_usa()
    {
        DnsSetting Placa(string v4) => new("{A}", "Ethernet", 1, 1, v4, "");
        Assert.Equal("DNS automático (o da sua rede)", Summaries.Dns([Placa("")]));
        Assert.Equal("DNS: Cloudflare", Summaries.Dns([Placa("1.1.1.1,1.0.0.1")]));
        Assert.Equal("DNS fixo: 192.168.0.10", Summaries.Dns([Placa("192.168.0.10")]));
        Assert.Equal("Nenhuma placa de rede conectada", Summaries.Dns([]));
    }
}
