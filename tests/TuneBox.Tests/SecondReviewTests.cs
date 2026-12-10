using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using TuneBox.Core;

namespace TuneBox.Tests;

// Segunda revisão de segurança da 2.0 (docs/seguranca-2.0.md, R2-1 a R2-7). Cada teste reproduz
// um ataque de um programa SEM administrador. Os ataques de verdade, como administrador, ficam no
// teste "seguranca2" da máquina virtual.
public sealed class SecondReviewTests : IDisposable
{
    private readonly string _pasta = Path.Combine(Path.GetTempPath(), "tunebox-seg2-" + Guid.NewGuid().ToString("N"));

    public SecondReviewTests() => Directory.CreateDirectory(_pasta);

    public void Dispose()
    {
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

    // ---------- R2-1: variáveis de ambiente que o .NET obedece ----------

    // Ataque: um programa comum grava DOTNET_STARTUP_HOOKS em HKCU\Environment; o .NET do TuneBox
    // administrador carregaria a DLL dele. Com o recurso desligado no projeto, a variável é ignorada.
    [Fact]
    public void O_app_desliga_os_ganchos_de_inicializacao_do_NET()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta != null && !File.Exists(Path.Combine(pasta.FullName, "TuneBox.slnx"))) pasta = pasta.Parent;
        XDocument projeto = XDocument.Load(Path.Combine(pasta!.FullName, @"src\TuneBox.App\TuneBox.App.csproj"));
        Assert.Equal("false", projeto.Descendants("StartupHookSupport").FirstOrDefault()?.Value);
    }

    // As que fazem o .NET ou o Windows App SDK carregar código de fora ou gravar um arquivo.
    [Theory]
    [InlineData("DOTNET_STARTUP_HOOKS")]
    [InlineData("CORECLR_ENABLE_PROFILING")]
    [InlineData("CORECLR_PROFILER_PATH")]
    [InlineData("DOTNET_EnableEventPipe")]
    [InlineData("DOTNET_EventPipeOutputPath")]
    [InlineData("DOTNET_DbgEnableMiniDump")]
    [InlineData("COMPlus_DbgMiniDumpName")]
    [InlineData("COREHOST_TRACEFILE")]
    [InlineData("dotnet_startup_hooks")]
    public void Variavel_que_muda_o_NET_e_suspeita(string nome) =>
        Assert.Equal([nome], SafeEnvironment.Suspicious(new Dictionary<string, string> { [nome] = "x", ["PATH"] = "y", ["TEMP"] = "z" }));

    // As do próprio dotnet (linha de comando) não mexem no app: o Júlio tem DOTNET_CLI_TELEMETRY_OPTOUT.
    [Theory]
    [InlineData("DOTNET_CLI_TELEMETRY_OPTOUT")]
    [InlineData("DOTNET_NOLOGO")]
    // O Windows App SDK do próprio app grava estas duas ao abrir, por cima do que viesse de fora\r
    // (achado na VM: o app administrador fechava sozinho com o aviso).
    [InlineData("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY")]
    [InlineData("MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY_PID")]
    [InlineData("PATH")]
    public void Variavel_inofensiva_nao_e_suspeita(string nome) =>
        Assert.Empty(SafeEnvironment.Suspicious(new Dictionary<string, string> { [nome] = "1" }));

    // Antes de pedir administrador, o app tira do próprio ambiente tudo o que é do .NET e troca o
    // PATH pelo do PC inteiro (sem as pastas da conta): o processo administrador herda esse ambiente.
    [Fact]
    public void Antes_de_pedir_administrador_o_ambiente_fica_limpo()
    {
        var antes = new Dictionary<string, string>
        {
            ["DOTNET_STARTUP_HOOKS"] = @"C:\x\a.dll", ["CORECLR_PROFILER_PATH"] = @"C:\x\p.dll",
            ["MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY"] = @"C:\x", ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
            ["PATH"] = @"C:\Windows\system32;C:\Users\x\bin", ["TEMP"] = @"C:\Users\x\Temp",
        };
        IReadOnlyDictionary<string, string?> mudar = SafeEnvironment.ForElevation(antes, machinePath: @"C:\Windows\system32");
        Assert.Null(mudar["DOTNET_STARTUP_HOOKS"]);
        Assert.Null(mudar["CORECLR_PROFILER_PATH"]);
        Assert.Null(mudar["MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY"]);
        Assert.Null(mudar["DOTNET_CLI_TELEMETRY_OPTOUT"]);
        Assert.Equal(@"C:\Windows\system32", mudar["PATH"]);
        Assert.False(mudar.ContainsKey("TEMP"));
    }

    // Achado na VM: o processo administrador recebe as variáveis da conta direto do registro
    // (HKCU\Environment e HKCU\Volatile Environment), não do processo que pediu. Por isso a etapa
    // comum lê o registro e, com uma suspeita lá, nem pede administrador.
    [Fact]
    public void Le_as_variaveis_gravadas_no_registro_da_conta()
    {
        using var chave = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\TuneBox.Tests\Ambiente");
        try
        {
            chave.SetValue("DOTNET_EnableEventPipe", "1");
            chave.SetValue("TEMP", @"%USERPROFILE%\Temp", Microsoft.Win32.RegistryValueKind.ExpandString);
            IReadOnlyDictionary<string, string> lidas = SafeEnvironment.ReadKey(chave);
            Assert.Equal(["DOTNET_EnableEventPipe"], SafeEnvironment.Suspicious(lidas));
            Assert.True(lidas.ContainsKey("temp"));
        }
        finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\TuneBox.Tests\Ambiente"); }
    }

    // ---------- R2-2 e R2-7: Histórico com Id copiado e marcas plantadas ----------

    private (string Usuario, string Maquina, HistoryEntry Verdadeiro) DoisHistoricos()
    {
        string maquina = Path.Combine(_pasta, "maquina.jsonl"), usuario = Path.Combine(_pasta, "usuario.jsonl");
        var verdadeiro = HistoryEntry.New(Hosts.SaveActionId, "Gravar o arquivo hosts", "d", undoData: "127.0.0.1 localhost\r\n");
        File.WriteAllText(maquina, JsonSerializer.Serialize(verdadeiro) + "\n");
        return (usuario, maquina, verdadeiro);
    }

    // Ataque: o Histórico protegido dá leitura a todos; o atacante copia o Id de um registro de lá
    // para um registro dele no Histórico da conta, com o texto do hosts que quiser.
    [Fact]
    public void Registro_da_conta_com_Id_do_historico_protegido_e_ignorado()
    {
        var (usuario, maquina, verdadeiro) = DoisHistoricos();
        var falso = verdadeiro with { Title = "falso", UndoData = "6.6.6.6 banco.exemplo\r\n" };
        File.WriteAllText(usuario, JsonSerializer.Serialize(falso) + "\n");

        IReadOnlyList<HistoryEntry> todos = History.Read(usuario, maquina);
        HashSet<Guid> ids = History.Read(maquina).Select(e => e.Id).ToHashSet();

        HistoryEntry unico = Assert.Single(todos);
        Assert.Equal(verdadeiro.UndoData, unico.UndoData);
        Assert.All(todos.Where(e => History.TrustedForUndo(e, ids)), e => Assert.Equal(verdadeiro, e));
    }

    // Ataque: uma marca "Desfez" ou "Não aconteceu" na conta apontando para o registro protegido
    // esconderia o Desfazer verdadeiro.
    [Fact]
    public void Marca_da_conta_nao_vale_para_registro_do_historico_protegido()
    {
        var (usuario, maquina, verdadeiro) = DoisHistoricos();
        File.WriteAllLines(usuario,
        [
            JsonSerializer.Serialize(HistoryEntry.New(Hosts.SaveActionId, "Desfez", "d", undoes: verdadeiro.Id)),
            JsonSerializer.Serialize(HistoryEntry.New(Hosts.SaveActionId, "x", "d") with { Failed = verdadeiro.Id }),
        ]);

        IReadOnlyList<HistoryEntry> todos = History.Read(usuario, maquina);
        HistoryEntry lido = Assert.Single(todos, e => e.Id == verdadeiro.Id);
        Assert.Equal(verdadeiro.Title, lido.Title);         // não virou "Não aconteceu"
        Assert.NotNull(lido.UndoData);
        Assert.False(History.IsUndone(todos, lido));       // não virou "Desfeito"
    }

    [Fact]
    public void Marca_do_mesmo_arquivo_continua_valendo()
    {
        var (usuario, maquina, verdadeiro) = DoisHistoricos();
        File.AppendAllText(maquina, JsonSerializer.Serialize(HistoryEntry.New(Hosts.SaveActionId, "Desfez", "d", undoes: verdadeiro.Id)) + "\n");
        IReadOnlyList<HistoryEntry> todos = History.Read(usuario, maquina);
        Assert.True(History.IsUndone(todos, todos.Single(e => e.Id == verdadeiro.Id)));
    }

    // ---------- R2-3: tarefas, sem o grupo Administradores ----------

    // No app administrador o grupo Administradores entra LIGADO nas identidades; quase toda tarefa
    // de outro programa parecia "da sua conta". As identidades da conta não podem incluí-lo.
    [Fact]
    public void Identidades_da_conta_nao_incluem_o_grupo_Administradores()
    {
        var eu = new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null);
        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var usuarios = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        IReadOnlyList<SecurityIdentifier> ids = ScheduledTasks.UserIdentities(eu, [admins, usuarios]);
        Assert.DoesNotContain(admins, ids);
        Assert.Contains(usuarios, ids);
        Assert.Contains(eu, ids);
        Assert.DoesNotContain(admins, ScheduledTasks.MyIdentities()); // no GitHub os testes rodam como administrador
        Assert.False(ScheduledTasks.CanWrite("D:P(A;;FA;;;BA)(A;;FA;;;SY)", ScheduledTasks.UserIdentities(eu, [admins])));
    }

    // ---------- R2-4: cópia dos drivers pela conta comum ----------

    // A cópia sai do administrador: um script do PowerShell, rodado pela conta comum, copia da
    // pasta exportada para a escolhida e grava o código de saída. Aqui o script roda de verdade
    // (pela conta dos testes), com aspas simples no nome da pasta.
    [Fact]
    public void Script_de_copia_dos_drivers_copia_e_avisa_o_fim()
    {
        string origem = Path.Combine(_pasta, "exportados"), destino = Path.Combine(_pasta, "D'Ávila & cia", "TuneBox drivers");
        Directory.CreateDirectory(Path.Combine(origem, "pacote.inf_amd64_1"));
        File.WriteAllText(Path.Combine(origem, "pacote.inf_amd64_1", "pacote.inf"), "inf");
        string fim = Path.Combine(_pasta, "fim.txt");

        string[] args = DriverBackup.CopyArguments(origem, destino, fim);
        Assert.All(args, a => Assert.Matches("^[A-Za-z0-9+/=-]+$", a)); // nada que a linha de comando interprete
        using Process p = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), args) { CreateNoWindow = true, UseShellExecute = false })!;
        p.WaitForExit(60_000);

        Assert.Equal("inf", File.ReadAllText(Path.Combine(destino, "pacote.inf_amd64_1", "pacote.inf")));
        Assert.Equal("0", File.ReadAllText(fim).Trim());
    }

    // ---------- R2-5: subpasta plantada na pasta protegida ----------

    // Ataque: a conta comum cria C:\ProgramData\TuneBox antes do app, com uma subpasta "logs" dela
    // (ou uma junção). Trancar a pasta de cima não muda a subpasta: ela é posta de lado.
    [Fact]
    public void Subpasta_de_outro_dono_na_pasta_protegida_e_posta_de_lado()
    {
        Directory.CreateDirectory(Path.Combine(_pasta, "logs"));
        History.SetAsideForeignFiles(_pasta, [new SecurityIdentifier(WellKnownSidType.LocalServiceSid, null)]);
        Assert.False(Directory.Exists(Path.Combine(_pasta, "logs")));
    }

    [Fact]
    public void Juncao_na_pasta_protegida_e_posta_de_lado_mesmo_de_dono_confiavel()
    {
        string fora = Path.Combine(_pasta, "..", Path.GetFileName(_pasta) + "-fora");
        Directory.CreateDirectory(fora);
        try
        {
            Juncao(Path.Combine(_pasta, "logs"), fora);
            History.SetAsideForeignFiles(_pasta, [WindowsIdentity.GetCurrent().Owner!, WindowsIdentity.GetCurrent().User!]);
            Assert.False(Directory.Exists(Path.Combine(_pasta, "logs")));
            Assert.True(Directory.Exists(fora));
        }
        finally { Directory.Delete(fora, recursive: true); }
    }

    // ---------- R2-6: gravar sem corrida ----------

    // Ataque: entre conferir a pasta e abrir o arquivo, a pasta é trocada por uma junção; o
    // administrador criaria um arquivo vazio do outro lado. A troca tem de ser impossível ali.
    [Fact]
    public void Pasta_nao_pode_ser_trocada_entre_conferir_e_gravar()
    {
        string pasta = Path.Combine(_pasta, "TuneBox"), fora = Path.Combine(_pasta, "fora");
        Directory.CreateDirectory(pasta); Directory.CreateDirectory(fora);
        bool trocou = false;
        SafePath.AfterFolderCheck = _ =>
        {
            try { Directory.Move(pasta, pasta + "-velha"); Juncao(pasta, fora); trocou = true; }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        };
        try
        {
            try { SafePath.WriteText(Path.Combine(pasta, "settings.json"), "{}", new UTF8Encoding(false), append: false); }
            catch (IOException) { }
        }
        finally { SafePath.AfterFolderCheck = null; }
        Assert.False(trocou, "a pasta foi trocada no meio da gravação");
        Assert.Empty(Directory.GetFiles(fora));
    }
}
