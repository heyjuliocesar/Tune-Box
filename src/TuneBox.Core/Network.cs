using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Win32;

namespace TuneBox.Core;

// Um programa do Windows com argumentos fixos. "Arguments" é uma lista: cada item chega ao programa
// como um argumento separado, sem passar por um interpretador de comandos.
//   OneIsOk: o código 1 também conta como "deu certo" (ver RepairCommands).
public sealed record SystemCommand(string Exe, string[] Arguments, bool OneIsOk = false)
{
    // Um record compara listas pelo endereço; aqui interessa o conteúdo.
    public bool Equals(SystemCommand? other) => other is not null && Exe == other.Exe && Arguments.SequenceEqual(other.Arguments);
    public override int GetHashCode() => HashCode.Combine(Exe, Arguments.Length);
}

// Um atalho para uma tela do próprio Windows. Só abre: não muda nada.
public sealed record Shortcut(string Id, string Name, string What, string Target);

// Um serviço de DNS público. Os endereços vieram do winutil (config/dns.json, MIT).
public sealed record DnsProvider(string Id, string Name, string What, string[] V4, string[] V6);

// O DNS de uma placa de rede: qual placa e os servidores fixos dela ("" = automático, o da rede).
//   Index4/Index6: o número da placa no Windows para IPv4 e IPv6 (0 = a placa não tem IPv6).
public sealed record DnsSetting(string Guid, string Name, int Index4, int Index6, string V4, string V6);

// 2.0, área Rede e reparos: DNS, reparo da rede, do Windows Update e do winget, e atalhos.
public static class Network
{
    public const string FlushDnsId = "rede.limpar-dns";
    public const string RepairId = "rede.reparar";
    public const string UpdateResetId = "rede.redefinir-windows-update";
    public const string WingetRepairId = "rede.reparar-winget";
    public const string DnsAutomaticId = "rede.dns-automatico";
    public const string DnsUndoId = "rede.dns-desfazer";
    public static string DnsActionId(DnsProvider p) => "rede.dns-" + p.Id;

    private static string System32(string exe) => Path.Combine(Environment.SystemDirectory, exe);
    private static string Netsh => System32("netsh.exe");

    public static IReadOnlyList<Shortcut> Shortcuts { get; } =
    [
        new("apps", "Apps e recursos", "Os aplicativos instalados e os recursos opcionais do Windows.", "ms-settings:appsfeatures"),
        new("seguranca", "Segurança do Windows", "O antivírus, o firewall e a proteção contra ameaças.", "windowsdefender:"),
        new("windows-update", "Windows Update", "As atualizações do Windows e o histórico delas.", "ms-settings:windowsupdate"),
        new("som", "Som", "Alto-falantes, fones e microfone.", "ms-settings:sound"),
        new("rede", "Rede e Internet", "O estado da conexão, o Wi-Fi e os adaptadores de rede.", "ms-settings:network-status"),
        new("impressoras", "Impressoras", "As impressoras e os scanners instalados.", "ms-settings:printers"),
        new("data-hora", "Data e hora", "O fuso horário e o acerto automático do relógio.", "ms-settings:dateandtime"),
        new("energia", "Energia", "Quando a tela desliga e quando o PC dorme.", "ms-settings:powersleep"),
        new("armazenamento", "Armazenamento", "O espaço dos discos e o Sensor de Armazenamento.", "ms-settings:storagesense"),
        new("dispositivos", "Gerenciador de Dispositivos", "Cada peça do PC e o driver dela.", "devmgmt.msc"),
    ];

    public static IReadOnlyList<DnsProvider> Providers { get; } =
    [
        new("cloudflare", "Cloudflare", "O DNS da Cloudflare (1.1.1.1). Conhecido por responder rápido e guardar poucos dados.",
            ["1.1.1.1", "1.0.0.1"], ["2606:4700:4700::1111", "2606:4700:4700::1001"]),
        new("google", "Google", "O DNS público do Google (8.8.8.8).",
            ["8.8.8.8", "8.8.4.4"], ["2001:4860:4860::8888", "2001:4860:4860::8844"]),
        new("quad9", "Quad9", "O DNS da Quad9 (9.9.9.9). Bloqueia endereços conhecidos por espalhar vírus.",
            ["9.9.9.9", "149.112.112.112"], ["2620:fe::fe", "2620:fe::9"]),
        new("adguard", "AdGuard", "O DNS da AdGuard. Bloqueia muitos anúncios e rastreadores; algum site pode deixar de abrir direito.",
            ["94.140.14.14", "94.140.15.15"], ["2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff"]),
    ];

    // ---------- DNS ----------

    // Os comandos do netsh para uma placa. Listas vazias = voltar ao automático (DHCP).
    public static IReadOnlyList<SystemCommand> DnsCommands(DnsSetting adapter, string[] v4, string[] v6)
    {
        var list = new List<SystemCommand>();
        void Add(string family, int index, string[] servers)
        {
            if (index <= 0) return; // a placa não tem essa família
            string name = "name=" + index;
            if (servers.Length == 0)
            {
                list.Add(new(Netsh, ["interface", family, "set", "dnsservers", name, "source=dhcp"]));
                return;
            }
            list.Add(new(Netsh, ["interface", family, "set", "dnsservers", name, "static", servers[0], "primary", "validate=no"]));
            for (int i = 1; i < servers.Length; i++)
                list.Add(new(Netsh, ["interface", family, "add", "dnsservers", name, servers[i], $"index={i + 1}", "validate=no"]));
        }
        Add("ipv4", adapter.Index4, v4);
        Add("ipv6", adapter.Index6, v6);
        return list;
    }

    public static string[] SplitServers(string text) =>
        text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // As placas ligadas que têm saída para a internet (um gateway), com o DNS fixo de cada uma,
    // lido do registro (vazio = automático). Ler não precisa de administrador.
    public static IReadOnlyList<DnsSetting> ReadAdapters()
    {
        var list = new List<DnsSetting>();
        foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up
                || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            IPInterfaceProperties ip = nic.GetIPProperties();
            if (ip.GatewayAddresses.Count == 0) continue;
            int i4 = nic.Supports(NetworkInterfaceComponent.IPv4) ? ip.GetIPv4Properties().Index : 0;
            int i6 = nic.Supports(NetworkInterfaceComponent.IPv6) ? ip.GetIPv6Properties().Index : 0;
            list.Add(new(nic.Id, nic.Name, i4, i6, NameServer("Tcpip", nic.Id), NameServer("Tcpip6", nic.Id)));
        }
        return list;
    }

    private static string NameServer(string service, string guid)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{service}\Parameters\Interfaces\{guid}");
        return key?.GetValue("NameServer") as string ?? "";
    }

    public static string Snapshot(IEnumerable<DnsSetting> adapters) => JsonSerializer.Serialize(adapters);

    // O DNS de antes, do histórico. Só passa o que é número de placa e endereço de IP de verdade.
    public static IReadOnlyList<DnsSetting> ParseSnapshot(string data)
    {
        List<DnsSetting>? list;
        try { list = JsonSerializer.Deserialize<List<DnsSetting>>(data); }
        catch (JsonException) { list = null; }
        if (list is null) throw new InvalidDataException("O DNS guardado no histórico não pôde ser lido.");
        foreach (DnsSetting a in list)
        {
            bool ok = a.Index4 > 0 && a.Index6 >= 0
                && SplitServers(a.V4 ?? "?").All(s => IPAddress.TryParse(s, out IPAddress? ip) && ip.AddressFamily == AddressFamily.InterNetwork)
                && SplitServers(a.V6 ?? "?").All(s => IPAddress.TryParse(s, out IPAddress? ip) && ip.AddressFamily == AddressFamily.InterNetworkV6);
            if (!ok) throw new InvalidDataException("O DNS guardado no histórico tem um endereço inválido.");
        }
        return list;
    }

    // O DNS anterior, para a ação de desfazer. A tela grava aqui e logo chama RunAdmin(DnsUndoId).
    public static string? PendingDnsUndo { get; set; }

    private static int RunDns(DnsProvider? provider)
    {
        foreach (DnsSetting a in ReadAdapters())
            Run(DnsCommands(a, provider?.V4 ?? [], provider?.V6 ?? []));
        Run([new(System32("ipconfig.exe"), ["/flushdns"])]);
        return AdminCode.Done;
    }

    private static int RunDnsUndo()
    {
        string data = PendingDnsUndo ?? throw new InvalidDataException("Nada a desfazer.");
        PendingDnsUndo = null;
        foreach (DnsSetting a in ParseSnapshot(data))
            Run(DnsCommands(a, SplitServers(a.V4), SplitServers(a.V6)));
        Run([new(System32("ipconfig.exe"), ["/flushdns"])]);
        return AdminCode.Done;
    }

    // ---------- Reparos ----------

    public static IReadOnlyList<SystemCommand> RepairCommands { get; } =
    [
        new(Netsh, ["winsock", "reset"]),
        // Num Windows limpo ele redefine tudo, falha em um item protegido ("Acesso negado"),
        // pede para reiniciar e sai com 1 (achado na VM, 10/12/2026).
        new(Netsh, ["int", "ip", "reset"], OneIsOk: true),
        new(System32("ipconfig.exe"), ["/flushdns"]),
    ];

    // Restaura as fontes do winget e registra de novo o Instalador de Aplicativos que já está no PC.
    // Não baixa nada (o winutil baixa um instalador; aqui isso ficou de fora de propósito).
    public static IReadOnlyList<SystemCommand> WingetRepairCommands { get; } =
    [
        new(Winget.ExePath, ["source", "reset", "--force", "--disable-interactivity"]),
        new(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            ["-NoProfile", "-NonInteractive", "-Command",
             "Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe"]),
    ];

    // Roda o reparo do winget ("run" = Run no app; outro nos testes). Na VM falhou uma vez em três,
    // logo depois de ligar (a Loja atualizando o Instalador de Aplicativos): a mensagem pede para
    // esperar e tentar de novo, no lugar da linha de comando.
    public static int RepairWinget(Action<IEnumerable<SystemCommand>> run)
    {
        // Sem o winget achado (atalho quebrado), pula o "source reset" e só registra o Instalador de novo.
        try { run(Winget.IsInstalled ? WingetRepairCommands : WingetRepairCommands.Skip(1)); }
        catch (InvalidOperationException)
        {
            throw new InvalidOperationException("O Windows não terminou o reparo agora. Espere alguns minutos e tente de novo: " +
                "logo depois de ligar o PC, a Loja pode estar atualizando o Instalador de Aplicativos.");
        }
        return AdminCode.Done;
    }

    // Os serviços que o Windows Update usa, na ordem de parar (BITS baixa, wuauserv instala,
    // cryptsvc confere as assinaturas). Religam na ordem contrária.
    private static readonly string[] UpdateServices = ["bits", "wuauserv", "cryptsvc"];

    // A parte de arquivos da redefinição: a pasta de downloads vira Download.bak (a cópia anterior
    // sai) e a fila do BITS (qmgr*) é apagada. O histórico do Update (DataStore) fica.
    public static void ResetUpdateFolders(string softwareDistribution, string downloader)
    {
        string download = Path.Combine(softwareDistribution, "Download"), backup = download + ".bak";
        try
        {
            if (Directory.Exists(download))
            {
                if (Directory.Exists(backup)) Directory.Delete(backup, recursive: true);
                Directory.Move(download, backup);
            }
            if (Directory.Exists(downloader))
                foreach (string f in Directory.GetFiles(downloader, "qmgr*")) File.Delete(f);
        }
        // 2.1.1: visto na VM logo depois de ligar (0x80070005): o Windows ainda está usando a pasta.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException("O Windows Update está usando os arquivos agora. Espere alguns minutos e tente de novo: " +
                "logo depois de ligar o PC, ele costuma estar procurando atualizações.");
        }
    }

    private static int RunUpdateReset()
    {
        string net = System32("net.exe");
        try
        {
            foreach (string s in UpdateServices) RunAllowFail(new(net, ["stop", s, "/y"]));
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string data = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            ResetUpdateFolders(Path.Combine(windows, "SoftwareDistribution"), Path.Combine(data, @"Microsoft\Network\Downloader"));
        }
        finally
        {
            // Os serviços religam mesmo se a parte dos arquivos falhar.
            foreach (string s in UpdateServices.Reverse()) RunAllowFail(new(net, ["start", s]));
        }
        return AdminCode.Done;
    }

    // ---------- Rodar ----------

    // Roda em ordem e para no primeiro que falhar, com o código dele na mensagem.
    internal static void Run(IEnumerable<SystemCommand> commands)
    {
        foreach (SystemCommand c in commands)
        {
            int code = RunAllowFail(c);
            if (!Succeeded(c, code))
                throw new InvalidOperationException($"{Path.GetFileName(c.Exe)} {string.Join(' ', c.Arguments)} terminou com o código {code}.");
        }
    }

    public static bool Succeeded(SystemCommand c, int code) => code == 0 || (code == 1 && c.OneIsOk);

    private static int RunAllowFail(SystemCommand c)
    {
        var info = new ProcessStartInfo(c.Exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string a in c.Arguments) info.ArgumentList.Add(a);
        using Process p = Process.Start(info)!;
        // Lê as duas saídas juntas: se uma enche enquanto a outra é esperada, o programa trava.
        Task<string> err = p.StandardError.ReadToEndAsync();
        p.StandardOutput.ReadToEnd();
        err.Wait();
        p.WaitForExit();
        return p.ExitCode;
    }

    // ---------- Catálogo ----------

    internal static IEnumerable<CatalogAction> CatalogActions()
    {
        const string dnsUndo = "Use Desfazer no Histórico: cada placa volta ao DNS que tinha antes. Ou escolha \"Automático\" nesta tela.";
        foreach (DnsProvider p in Providers)
            yield return new(DnsActionId(p), "Usar o DNS " + p.Name, p.What,
                $"Troca o DNS de cada placa de rede ligada para {string.Join(" e ", p.V4)} (e os endereços IPv6 do mesmo serviço) e limpa o cache de DNS. Os sites continuam os mesmos; muda só quem responde onde cada um está. Pede administrador.",
                Risk.Safe, Evidence.NoProvenGain, RequiresAdmin: true, Reversible: true, dnsUndo, () => RunDns(p));
        yield return new(DnsAutomaticId, "Voltar ao DNS automático",
            "Volta a usar o DNS que a sua rede (o roteador ou a operadora) fornece, como o Windows vem de fábrica.",
            "Apaga o DNS fixo de cada placa de rede ligada e limpa o cache de DNS. Pede administrador.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: true, Reversible: true, dnsUndo, () => RunDns(null));
        yield return new(DnsUndoId, "Desfazer a troca de DNS",
            "Devolve a cada placa de rede o DNS que ela tinha antes, como o Histórico guardou.",
            "Muda o DNS das placas de rede guardadas no Histórico. Pede administrador.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: true, Reversible: true, dnsUndo, RunDnsUndo);
        yield return new(FlushDnsId, "Limpar o cache de DNS",
            "Esquece os endereços de sites que o Windows já consultou. Ajuda quando um site mudou de endereço e não abre.",
            "Esvazia a lista de endereços guardada pelo Windows (ipconfig /flushdns). Pede administrador.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: true, Reversible: false,
            "Não precisa desfazer: o Windows refaz a lista sozinho conforme você usa a internet.",
            () => { Run([new(System32("ipconfig.exe"), ["/flushdns"])]); return AdminCode.Done; });
        yield return new(RepairId, "Reparar a rede",
            "Volta as configurações de rede do Windows ao padrão. Ajuda quando a internet some depois de um programa de VPN ou de um vírus.",
            "Redefine o Winsock e o TCP/IP (netsh winsock reset e netsh int ip reset) e limpa o cache de DNS. Um IP fixo, um DNS fixo ou uma VPN podem precisar ser configurados de novo. Só vale depois de reiniciar o PC. Pede administrador.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: true, Reversible: false,
            "Não tem desfazer: as configurações de rede ficam como o Windows vem de fábrica.",
            () => { Run(RepairCommands); return AdminCode.Done; });
        yield return new(UpdateResetId, "Redefinir o Windows Update",
            "Ajuda quando o Windows Update trava ou repete o mesmo erro.",
            @"Para os serviços do Windows Update (BITS, wuauserv e cryptsvc), renomeia C:\Windows\SoftwareDistribution\Download para Download.bak (a cópia anterior sai), apaga a fila de downloads do BITS e religa os serviços. O histórico de atualizações fica. Pede administrador.",
            Risk.Caution, Evidence.Plausible, RequiresAdmin: true, Reversible: false,
            "Não tem desfazer, e não precisa: o Windows Update baixa de novo o que for preciso. A pasta Download.bak pode ser apagada depois.",
            RunUpdateReset);
        yield return new(WingetRepairId, "Reparar o winget",
            "Ajuda quando as telas Atualizações e Desinstalar dizem que o winget não funciona.",
            "Restaura as fontes de pacotes do winget (winget source reset) e registra de novo o Instalador de Aplicativos que já está no PC. Não baixa nada. Pede administrador.",
            Risk.Safe, Evidence.Plausible, RequiresAdmin: true, Reversible: false,
            "Não precisa desfazer: as fontes voltam ao padrão do winget.",
            () => RepairWinget(Run));
        yield return Hosts.CatalogAction();
    }
}
