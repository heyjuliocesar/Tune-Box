using Microsoft.Win32;
using TuneBox.Core;

namespace TuneBox.Tests;

// 2.0: os ajustes de registro de "Aparência e uso" e os novos da Privacidade. Tudo é testado numa
// chave de rascunho: a mesma função que o App chama com a raiz da conta (ou do PC) recebe aqui
// uma chave dentro de HKCU\Software\TuneBox.Tests. Nenhum teste toca o registro de verdade.
[Collection("registro")]
public sealed class TweaksTests : IDisposable
{
    private readonly string _nomeChave = @"Software\TuneBox.Tests\" + Guid.NewGuid().ToString("N");
    private readonly RegistryKey _raiz;

    public TweaksTests() => _raiz = Registry.CurrentUser.CreateSubKey(_nomeChave);

    public void Dispose()
    {
        _raiz.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_nomeChave, throwOnMissingSubKey: false);
        using RegistryKey? mae = Registry.CurrentUser.OpenSubKey(@"Software\TuneBox.Tests");
        if (mae is { SubKeyCount: 0, ValueCount: 0 })
            Registry.CurrentUser.DeleteSubKey(@"Software\TuneBox.Tests", throwOnMissingSubKey: false);
    }

    private static Tweak Ajuste(string id) => Tweaks.All.Single(t => t.Id == id);

    private object? Valor(string subChave, string nome)
    {
        using RegistryKey? k = _raiz.OpenSubKey(subChave);
        return k?.GetValue(nome);
    }

    [Fact]
    public void Aparencia_e_privacidade_tem_os_ajustes_do_desenho()
    {
        Assert.Equal(
            ["barra-esquerda", "sem-visao-tarefas", "sem-busca", "menu-classico", "segundos-relogio",
             "finalizar-tarefa", "menus-sem-atraso", "mouse-sem-aceleracao", "tela-azul-detalhada"],
            Tweaks.Appearance.Select(t => t.Id));
        Assert.Equal(["dicas-tela-bloqueio", "apps-sugeridos", "localizacao", "recall", "otimizacao-entrega"],
            Tweaks.PrivacyExtra.Select(t => t.Id));
        Assert.All(Tweaks.All, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Name));
            Assert.False(string.IsNullOrWhiteSpace(t.What));
            Assert.NotEmpty(t.Values);
        });
    }

    [Fact]
    public void So_tela_azul_recall_e_otimizacao_de_entrega_sao_do_PC()
    {
        Assert.Equal(["tela-azul-detalhada", "recall", "otimizacao-entrega"],
            Tweaks.All.Where(t => t.Hive == Hive.Machine).Select(t => t.Id));
    }

    // QA na VM (10/12/2026): o Windows proíbe gravar AllowNewsAndInterests até para administrador.
    // O ajuste saiu; no lugar, um atalho para as Configurações da barra de tarefas.
    [Fact]
    public void Widgets_e_so_um_atalho_para_as_configuracoes_da_barra()
    {
        Assert.DoesNotContain(Tweaks.All, t => t.Values.Any(v => v.SubKey.Contains(@"Microsoft\Dsh", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal("ms-settings:taskbar", Tweaks.WidgetsShortcut.Target);
        Assert.False(ActionCatalog.TryGet("ajuste.sem-widgets.aplicar", out _));
    }

    [Fact]
    public void Aplicar_grava_os_valores_e_voltar_devolve_o_padrao()
    {
        Tweak barra = Ajuste("barra-esquerda");
        Assert.False(Tweaks.IsApplied(_raiz, barra));

        Tweaks.Set(_raiz, barra, apply: true);
        Assert.Equal(0, Valor(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl"));
        Assert.True(Tweaks.IsApplied(_raiz, barra));

        Tweaks.Set(_raiz, barra, apply: false);
        Assert.Null(Valor(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl"));
        Assert.False(Tweaks.IsApplied(_raiz, barra));
    }

    [Fact]
    public void Ajuste_de_texto_com_varios_valores_aplica_e_volta_todos()
    {
        Tweak mouse = Ajuste("mouse-sem-aceleracao");

        Tweaks.Set(_raiz, mouse, apply: true);
        Assert.Equal("0", Valor(@"Control Panel\Mouse", "MouseSpeed"));
        Assert.Equal("0", Valor(@"Control Panel\Mouse", "MouseThreshold1"));
        Assert.Equal("0", Valor(@"Control Panel\Mouse", "MouseThreshold2"));
        Assert.True(Tweaks.IsApplied(_raiz, mouse));

        Tweaks.Set(_raiz, mouse, apply: false);
        Assert.Equal(["1", "6", "10"],
            new[] { "MouseSpeed", "MouseThreshold1", "MouseThreshold2" }.Select(n => Valor(@"Control Panel\Mouse", n)));
    }

    [Fact]
    public void So_esta_aplicado_quando_todos_os_valores_batem()
    {
        Tweak mouse = Ajuste("mouse-sem-aceleracao");
        Tweaks.Set(_raiz, mouse, apply: true);
        using (RegistryKey k = _raiz.CreateSubKey(@"Control Panel\Mouse")) k.SetValue("MouseThreshold2", "10");

        Assert.False(Tweaks.IsApplied(_raiz, mouse));
    }

    [Fact]
    public void Menu_classico_cria_a_chave_e_voltar_apaga_a_chave_inteira()
    {
        const string clsid = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        Tweak menu = Ajuste("menu-classico");

        Tweaks.Set(_raiz, menu, apply: true);
        Assert.Equal("", Valor(clsid + @"\InprocServer32", ""));
        Assert.True(Tweaks.IsApplied(_raiz, menu));

        Tweaks.Set(_raiz, menu, apply: false);
        using RegistryKey? sobrou = _raiz.OpenSubKey(clsid);
        Assert.Null(sobrou);
        Assert.False(Tweaks.IsApplied(_raiz, menu));
    }

    [Fact]
    public void Desfazer_devolve_exatamente_o_que_havia_antes()
    {
        // Antes: o relógio sem o valor (padrão) e os menus com um atraso escolhido pelo usuário.
        using (RegistryKey k = _raiz.CreateSubKey(@"Control Panel\Desktop")) k.SetValue("MenuShowDelay", "250");
        Tweak menus = Ajuste("menus-sem-atraso"), relogio = Ajuste("segundos-relogio");
        string antesMenus = Tweaks.Snapshot(_raiz, menus), antesRelogio = Tweaks.Snapshot(_raiz, relogio);

        Tweaks.Set(_raiz, menus, apply: true);
        Tweaks.Set(_raiz, relogio, apply: true);
        Assert.Equal("0", Valor(@"Control Panel\Desktop", "MenuShowDelay"));

        Assert.Equal(menus, Tweaks.Restore(_raiz, antesMenus));
        Assert.Equal(relogio, Tweaks.Restore(_raiz, antesRelogio));
        Assert.Equal("250", Valor(@"Control Panel\Desktop", "MenuShowDelay"));
        Assert.Null(Valor(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSecondsInSystemClock"));
    }

    [Fact]
    public void Desfazer_do_menu_classico_apaga_a_chave_que_nao_existia()
    {
        Tweak menu = Ajuste("menu-classico");
        string antes = Tweaks.Snapshot(_raiz, menu);
        Tweaks.Set(_raiz, menu, apply: true);

        Tweaks.Restore(_raiz, antes);

        using RegistryKey? sobrou = _raiz.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}");
        Assert.Null(sobrou);
    }

    [Theory]
    [InlineData("")]
    [InlineData("isto não é json")]
    [InlineData("{\"Id\":\"nao-existe\",\"Data\":[]}")]
    [InlineData("{\"Id\":\"segundos-relogio\",\"Data\":[]}")]               // quantidade de valores errada
    [InlineData("{\"Id\":\"menus-sem-atraso\",\"Data\":[\"a\\u0000b\"]}")]  // texto com caractere de controle
    [InlineData("{\"Id\":\"segundos-relogio\",\"Data\":[\"um\"]}")]         // número que não é número
    public void Desfazer_recusa_o_que_nao_veio_do_proprio_TuneBox(string dados)
    {
        Assert.Throws<InvalidDataException>(() => Tweaks.Restore(_raiz, dados));
        Assert.Equal(0, _raiz.SubKeyCount); // nada foi gravado
    }

    [Fact]
    public void Ajustes_do_PC_tem_acoes_de_administrador_e_os_da_conta_nao()
    {
        foreach (Tweak t in Tweaks.All)
            foreach (bool aplicar in new[] { true, false })
            {
                string id = Tweaks.ActionId(t, aplicar);
                bool existe = ActionCatalog.TryGet(id, out CatalogAction? acao);
                Assert.Equal(t.Hive == Hive.Machine, existe);
                if (existe) Assert.True(acao!.RequiresAdmin && acao.Reversible);
            }
        Assert.True(ActionCatalog.TryGet(Tweaks.UndoActionId, out CatalogAction? desfazer));
        Assert.True(desfazer!.RequiresAdmin);
    }

    [Fact]
    public void Acao_de_ajuste_do_PC_sem_administrador_nao_roda()
    {
        AdminResult r = ActionCatalog.RunAdmin(Tweaks.ActionId(Ajuste("tela-azul-detalhada"), true), elevated: false);
        Assert.Equal(AdminCode.NeedsAdmin, r.Code);
    }

    [Fact]
    public void Desfazer_de_administrador_recusa_ajuste_da_conta()
    {
        // Os dados de um ajuste da conta não podem ser usados para gravar na raiz do PC.
        string dados = Tweaks.Snapshot(_raiz, Ajuste("segundos-relogio"));
        Assert.Throws<InvalidDataException>(() => Tweaks.Restore(_raiz, dados, Hive.Machine));
    }

    [Fact]
    public void O_historico_diz_de_qual_ajuste_e_sem_gravar_nada()
    {
        Tweak recall = Ajuste("recall");
        Assert.Equal(recall, Tweaks.FromUndo(Tweaks.Snapshot(_raiz, recall)));
        Assert.Throws<InvalidDataException>(() => Tweaks.FromUndo("lixo"));
        Assert.Equal(0, _raiz.SubKeyCount);
    }

    [Fact]
    public void Chaves_sao_as_que_o_ajuste_toca()
    {
        Assert.Equal([@"Control Panel\Mouse"], Tweaks.Keys(Ajuste("mouse-sem-aceleracao")));
    }
}
