namespace TuneBox.Core;

// Um componente da lista: nome na tela, identificador do winget e para que serve.
public sealed record GameComponent(string Name, string Id, string What);

// 2.0, na tela Atualizações: peças que muitos jogos pedem para abrir (Visual C++, .NET, DirectX),
// instaladas pelo winget com identificadores fixos. Já instalado e em dia: o winget não mexe.
public static class GameComponents
{
    public const string ActionId = "apps.instalar-componentes";

    public static IReadOnlyList<GameComponent> All { get; } =
    [
        new("Visual C++ 2015 a 2022 (64 bits)", "Microsoft.VCRedist.2015+.x64", "A peça mais pedida por jogos e programas feitos em C++."),
        new("Visual C++ 2015 a 2022 (32 bits)", "Microsoft.VCRedist.2015+.x86", "A mesma peça para jogos e programas de 32 bits, ainda comuns."),
        new(".NET 8 para programas de janela", "Microsoft.DotNet.DesktopRuntime.8", "Pedido por launchers e ferramentas feitos em .NET."),
        new("DirectX (bibliotecas antigas)", "Microsoft.DirectX", "Partes do DirectX 9 a 11 que jogos mais velhos procuram e o Windows 11 não traz."),
    ];

    // Os componentes instalam para o PC inteiro e o instalador pede administrador. Pela conta
    // comum, com o app já como administrador, o Windows abria um segundo pedido e a instalação
    // ficava parada até alguém clicar (achado na VM, 10/12/2026). Por isso "asAdmin: true".
    public static bool ViaCommonAccount(bool isAdmin, bool sameAccount) =>
        Winget.ViaCommonAccount(isAdmin, asAdmin: true, sameAccount);

    public static string[] InstallArguments(string id) => Winget.IsValidId(id)
        ? ["install", "--id", id, "--exact", "--source", "winget", "--silent",
           "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"]
        : throw new ArgumentException("Identificador de aplicativo inválido.", nameof(id));

    // 0x8A15002B: não há versão mais nova; 0x8A150061: o pacote já está instalado.
    public static string DescribeExit(int code) => code switch
    {
        0 => "Instalado.",
        unchecked((int)0x8A15002B) or unchecked((int)0x8A150061) => "Já estava instalado, na versão mais nova.",
        _ => $"O winget não concluiu a instalação (código 0x{code:X8}).",
    };

    public static bool Succeeded(int code) => code is 0 or unchecked((int)0x8A15002B) or unchecked((int)0x8A150061);

    internal static CatalogAction CatalogAction() => new(ActionId, "Instalar componentes de jogos",
        "Instala as peças que muitos jogos pedem para abrir, pelo winget, o instalador de pacotes do próprio Windows.",
        "Baixa e instala cada componente marcado, da Microsoft. O que já está instalado e em dia fica como está. Ao continuar, você aceita a licença de cada um.",
        Risk.Caution, Evidence.NoProvenGain, RequiresAdmin: false, Reversible: false,
        "Não tem desfazer pelo TuneBox. Dá para remover cada componente em Configurações > Aplicativos, mas jogos que usam ele param de abrir.");
}
