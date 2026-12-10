using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using TuneBox.Core;

namespace TuneBox.Tests;

// Revisão de segurança da 2.0 (o app roda como administrador). Cada teste reproduz um jeito de um
// programa SEM administrador fazer o TuneBox agir fora do que deveria. Tudo em pasta temporária:
// as junções (atalhos de pasta) são criadas pelo mklink /J, que não pede administrador.
public sealed class SecurityTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-seg-" + Guid.NewGuid().ToString("N"));

    public SecurityTests() => Directory.CreateDirectory(_pasta);

    public void Dispose()
    {
        // Apaga as junções primeiro (Directory.Delete numa junção tira só o atalho).
        foreach (string d in Directory.GetDirectories(_pasta, "*", SearchOption.AllDirectories)
                     .Where(d => new DirectoryInfo(d).Attributes.HasFlag(FileAttributes.ReparsePoint)))
            if (Directory.Exists(d)) Directory.Delete(d);
        Directory.Delete(_pasta, recursive: true);
    }

    private static void Juncao(string link, string alvo)
    {
        using Process p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            ["/c", "mklink", "/J", link, alvo]) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        Assert.True(Directory.Exists(link), "não criou a junção");
    }

    // ---------- Limpeza: pasta trocada por junção no meio ----------

    // Ataque: a limpeza lista C:\Windows\Temp\x (pasta comum), alguém troca x por uma junção para
    // uma pasta importante e o app, como administrador, apaga lá dentro. Aqui a "troca" já está
    // feita: o caminho passa pela junção, e quem apaga tem de perceber que o arquivo real está fora.
    [Fact]
    public void Limpeza_nao_apaga_arquivo_cujo_caminho_real_esta_fora_da_pasta()
    {
        string raiz = Path.Combine(_pasta, "temp"), fora = Path.Combine(_pasta, "importante");
        Directory.CreateDirectory(raiz); Directory.CreateDirectory(fora);
        File.WriteAllText(Path.Combine(fora, "documento.txt"), "não apague");
        Juncao(Path.Combine(raiz, "x"), fora);

        string? real = SafePath.RealFolder(raiz);
        Assert.NotNull(real);
        Assert.False(SafePath.DeleteInside(Path.Combine(raiz, "x", "documento.txt"), real!, directory: false));
        Assert.True(File.Exists(Path.Combine(fora, "documento.txt")));
    }

    [Fact]
    public void Limpeza_apaga_normalmente_o_que_esta_dentro()
    {
        string raiz = Path.Combine(_pasta, "temp");
        Directory.CreateDirectory(Path.Combine(raiz, "sub"));
        File.WriteAllText(Path.Combine(raiz, "sub", "lixo.tmp"), "x");

        string real = SafePath.RealFolder(raiz)!;
        Assert.True(SafePath.DeleteInside(Path.Combine(raiz, "sub", "lixo.tmp"), real, directory: false));
        Assert.True(SafePath.DeleteInside(Path.Combine(raiz, "sub"), real, directory: true));
        Assert.False(Directory.Exists(Path.Combine(raiz, "sub")));
    }

    // Ataque: a própria pasta a limpar (o Temp da conta, por exemplo) vira uma junção para outra.
    [Fact]
    public void Pasta_a_limpar_que_e_uma_juncao_nao_e_limpa()
    {
        string fora = Path.Combine(_pasta, "importante"), raiz = Path.Combine(_pasta, "temp");
        Directory.CreateDirectory(fora);
        string arquivo = Path.Combine(fora, "velho.txt");
        File.WriteAllText(arquivo, "não apague");
        File.SetLastWriteTimeUtc(arquivo, DateTime.UtcNow.AddDays(-30));
        Juncao(raiz, fora);

        Assert.Null(SafePath.RealFolder(raiz));
        var alvo = new CleanupTarget("teste", raiz, "*", TimeSpan.FromDays(1));
        Cleanup.Run(alvo, Path.Combine(_pasta, "history.jsonl"), DateTime.UtcNow);
        Assert.True(File.Exists(arquivo));
    }

    // ---------- Gravar como administrador numa pasta da conta ----------

    // Ataque: %LocalAppData%\TuneBox\registro vira uma junção para outra pasta; o app, como
    // administrador, criaria ou sobrescreveria arquivos lá. A gravação tem de recusar.
    [Fact]
    public void Gravar_por_uma_juncao_e_recusado_e_nada_e_escrito_fora()
    {
        string fora = Path.Combine(_pasta, "sistema"), pasta = Path.Combine(_pasta, "TuneBox");
        Directory.CreateDirectory(fora); Directory.CreateDirectory(pasta);
        File.WriteAllText(Path.Combine(fora, "a.reg"), "original");
        Juncao(Path.Combine(pasta, "registro"), fora);

        Assert.Throws<IOException>(() => SafePath.WriteText(Path.Combine(pasta, "registro", "a.reg"), "trocado", Encoding.UTF8, append: false));
        Assert.Equal("original", File.ReadAllText(Path.Combine(fora, "a.reg")));
        Assert.Throws<IOException>(() => History.Append(Path.Combine(pasta, "registro", "history.jsonl"), HistoryEntry.New("x", "t", "d")));
    }

    [Fact]
    public void Gravar_numa_pasta_normal_funciona_e_append_acrescenta()
    {
        string arquivo = Path.Combine(_pasta, "a", "b.txt");
        SafePath.WriteText(arquivo, "um\n", Encoding.UTF8, append: false);
        SafePath.WriteText(arquivo, "dois\n", Encoding.UTF8, append: true);
        Assert.Equal("um\ndois\n", File.ReadAllText(arquivo));
        SafePath.WriteText(arquivo, "três", new UTF8Encoding(false), append: false);
        Assert.Equal("três", File.ReadAllText(arquivo));
    }

    // ---------- Desfazer com dados de um Histórico que a conta comum edita ----------

    // Ataque: um programa comum acrescenta ao history.jsonl da conta uma linha "hosts" (ou DNS)
    // com o texto que quiser; um clique em Desfazer gravaria isso como administrador. O Desfazer
    // das ações de administrador só vale para registros do Histórico protegido (C:\ProgramData).
    [Theory]
    [InlineData(Hosts.SaveActionId)]
    [InlineData("rede.dns-cloudflare")]
    [InlineData(Hibernation.DisableId)]
    public void Desfazer_de_acao_de_administrador_so_vem_do_historico_protegido(string acao)
    {
        var falso = HistoryEntry.New(acao, "Gravou o hosts", "d", undoData: "1.2.3.4 banco.com.br");
        Assert.True(History.UndoNeedsAdmin(falso));
        Assert.False(History.TrustedForUndo(falso, machineIds: new HashSet<Guid>()));
        Assert.True(History.TrustedForUndo(falso, machineIds: new HashSet<Guid> { falso.Id }));
    }

    [Fact]
    public void Ajuste_do_PC_inteiro_tambem_so_desfaz_pelo_historico_protegido()
    {
        string tela = "{\"Id\":\"tela-azul-detalhada\",\"Data\":[null,null]}";
        string barra = "{\"Id\":\"barra-esquerda\",\"Data\":[null]}";
        Assert.True(History.UndoNeedsAdmin(HistoryEntry.New(Tweaks.ToggleActionId, "t", "d", tela)));
        Assert.False(History.UndoNeedsAdmin(HistoryEntry.New(Tweaks.ToggleActionId, "t", "d", barra)));
        Assert.False(History.UndoNeedsAdmin(HistoryEntry.New(ActionCatalog.StartupToggle, "t", "d", "{}")));
    }

    // Ataque: antes de o TuneBox existir, a conta comum cria C:\ProgramData\TuneBox\history.jsonl
    // (C:\ProgramData deixa) com registros falsos e permissão só para ela. Trancar a pasta não muda
    // a permissão desse arquivo: ele é posto de lado, porque o dono não é administrador.
    [Fact]
    public void Arquivo_plantado_na_pasta_protegida_por_outro_dono_e_posto_de_lado()
    {
        string arquivo = Path.Combine(_pasta, "history.jsonl");
        File.WriteAllText(arquivo, "{}\n");
        // Confiável aqui só o "Serviço local": o dono do arquivo (a conta que roda o teste, ou
        // Administradores quando o teste roda como administrador, como no GitHub) não está na lista.
        var servicoLocal = new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null);

        History.SetAsideForeignFiles(_pasta, [servicoLocal]);

        Assert.False(File.Exists(arquivo));
        Assert.Single(Directory.GetFiles(_pasta, "history.jsonl.*"));
    }

    [Fact]
    public void Arquivo_de_dono_confiavel_fica()
    {
        string arquivo = Path.Combine(_pasta, "history.jsonl");
        File.WriteAllText(arquivo, "{}\n");
        History.SetAsideForeignFiles(_pasta, [WindowsIdentity.GetCurrent().Owner!, WindowsIdentity.GetCurrent().User!]);
        Assert.True(File.Exists(arquivo));
    }

    // ---------- winget ----------

    // Ataque: %LocalAppData%\Microsoft\WindowsApps\winget.exe é da conta comum; trocado por um
    // programa qualquer, rodaria como administrador. O app só usa o winget de verdade, dentro de
    // C:\Program Files\WindowsApps (onde a conta comum não grava), lido do atalho do Windows.
    [Theory]
    [InlineData(@"C:\Program Files\WindowsApps\Microsoft.DesktopAppInstaller_1.26.509.0_x64__8wekyb3d8bbwe\winget.exe", true)]
    [InlineData(@"C:\Users\x\AppData\Local\Microsoft\WindowsApps\winget.exe", false)]
    [InlineData(@"C:\Program Files\WindowsApps\Outro.App_1.0_x64__abc\winget.exe", false)]
    [InlineData(@"C:\Program Files\WindowsApps\Microsoft.DesktopAppInstaller_1_x64__8wekyb3d8bbwe\..\..\..\Users\x\winget.exe", false)]
    [InlineData(@"C:\Program Files\WindowsApps\Microsoft.DesktopAppInstaller_1_x64__8wekyb3d8bbwe\cmd.exe", false)]
    public void So_o_winget_da_pasta_protegida_do_Windows_e_aceito(string alvo, bool aceito) =>
        Assert.Equal(aceito, Winget.IsTrustedTarget(alvo, @"C:\Program Files"));

    [Fact]
    public void Le_o_destino_do_atalho_de_aplicativo_do_Windows()
    {
        // O formato do atalho (IO_REPARSE_TAG_APPEXECLINK): versão 3 e textos terminados em zero;
        // o terceiro é o programa de verdade.
        string[] textos = ["Microsoft.DesktopAppInstaller_8wekyb3d8bbwe", "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe!winget",
            @"C:\Program Files\WindowsApps\Microsoft.DesktopAppInstaller_1_x64__8wekyb3d8bbwe\winget.exe", "0"];
        byte[] dados = [.. BitConverter.GetBytes(3), .. Encoding.Unicode.GetBytes(string.Concat(textos.Select(t => t + "\0")))];
        Assert.Equal(textos[2], Winget.AppExecLinkTarget(dados));
        Assert.Null(Winget.AppExecLinkTarget([1, 2]));
    }

    [Fact]
    public void Neste_PC_o_winget_usado_e_o_da_pasta_protegida()
    {
        if (!File.Exists(Winget.AliasPath)) return; // PC sem winget: nada a conferir
        Assert.True(Winget.IsTrustedTarget(Winget.ExePath,
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)), Winget.ExePath);
    }

    // ---------- Pasta fixa da exportação de drivers ----------

    // Ataque: a conta comum cria C:\ProgramData\TuneBox como junção para outra pasta antes de o app
    // exportar os drivers; o app apagaria e escreveria lá. A preparação recusa.
    [Fact]
    public void Exportar_drivers_recusa_pasta_mae_que_e_juncao()
    {
        string fora = Path.Combine(_pasta, "fora"), mae = Path.Combine(_pasta, "TuneBox");
        Directory.CreateDirectory(Path.Combine(fora, "drivers-exportados"));
        File.WriteAllText(Path.Combine(fora, "drivers-exportados", "a.inf"), "x");
        Juncao(mae, fora);

        Assert.Throws<IOException>(() => DriverBackup.PrepareStaging(Path.Combine(mae, "drivers-exportados")));
        Assert.True(File.Exists(Path.Combine(fora, "drivers-exportados", "a.inf")));
    }

    // ---------- Tarefas: Desfazer só de tarefa que a conta mexe sem administrador ----------

    // Ataque: uma linha plantada no Histórico da conta com o caminho de uma tarefa de outro
    // programa (um antivírus, por exemplo); como o app é administrador, o Desfazer a desligaria.
    [Fact]
    public void Desfazer_de_tarefa_so_vale_para_tarefa_que_a_conta_pode_mudar()
    {
        TaskInfo[] tarefas = [new(@"\Minha", "Minha", "a.exe", true, CanChange: true),
                              new(@"\Antivirus\Atualizar", "Atualizar", "av.exe", true, CanChange: false)];
        Assert.True(ScheduledTasks.MayUndo(new TaskUndo(@"\Minha", false), tarefas));
        Assert.False(ScheduledTasks.MayUndo(new TaskUndo(@"\Antivirus\Atualizar", false), tarefas));
        Assert.False(ScheduledTasks.MayUndo(new TaskUndo(@"\NaoExiste", false), tarefas));
    }
}