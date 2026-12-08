namespace TuneBox.Core;

// Um app que vem com o Windows e que o TuneBox aceita remover.
//   PackageName: o nome do pacote, como o Windows o conhece (não muda com a versão).
//   Title, What: o nome e a explicação mostrados na tela.
public sealed record KnownApp(string PackageName, string Title, string What);

// Um pacote instalado na conta do usuário, como o Windows informa.
//   FullName: o nome completo (com versão), que é o que se usa para remover.
public sealed record InstalledPackage(string Name, string FullName);

// Um app da lista que está instalado: é uma linha da tela.
public sealed record PreinstalledApp(string Title, string What, string FullName);

// A lista fechada dos apps pré-instalados que podem sair sem quebrar nada. Quem não está aqui
// não aparece na tela: Edge, Microsoft Store, Fotos, Calculadora, Bloco de Notas, Paint, o
// reprodutor de mídia, o Terminal, as peças do Xbox e as do sistema (PreinstalledTests prova).
public static class Preinstalled
{
    public static IReadOnlyList<KnownApp> Known { get; } =
    [
        new("Microsoft.BingNews", "Notícias", "O aplicativo de notícias da Microsoft."),
        new("Microsoft.BingWeather", "Clima", "O aplicativo de previsão do tempo."),
        new("Microsoft.BingSearch", "Bing", "O aplicativo de busca do Bing."),
        new("Microsoft.MicrosoftSolitaireCollection", "Paciência", "A coleção de jogos de paciência, com anúncios."),
        new("Clipchamp.Clipchamp", "Clipchamp", "O editor de vídeo da Microsoft."),
        new("Microsoft.Getstarted", "Dicas", "O aplicativo de dicas do Windows."),
        new("Microsoft.GetHelp", "Obter Ajuda", "O aplicativo de suporte da Microsoft."),
        new("Microsoft.WindowsFeedbackHub", "Hub de Comentários", "Serve para mandar sugestões e problemas à Microsoft."),
        new("Microsoft.MicrosoftOfficeHub", "Microsoft 365 (atalho)", "O atalho que leva ao Office na internet. Não é o Office instalado."),
        new("Microsoft.Todos", "Microsoft To Do", "O aplicativo de listas de tarefas."),
        new("Microsoft.PowerAutomateDesktop", "Power Automate", "Ferramenta para automatizar tarefas repetidas."),
        new("Microsoft.ZuneVideo", "Filmes e TV", "O aplicativo antigo de vídeos."),
        new("Microsoft.People", "Pessoas", "A agenda de contatos."),
        new("Microsoft.WindowsMaps", "Mapas", "O aplicativo de mapas."),
        new("Microsoft.OutlookForWindows", "Outlook (novo)", "O novo aplicativo de e-mail. As contas e os e-mails ficam no servidor."),
        new("MSTeams", "Microsoft Teams", "O aplicativo de reuniões e conversas."),
        new("Microsoft.Windows.DevHome", "Dev Home", "Painel para programadores."),
        new("Microsoft.YourPhone", "Vincular ao Celular", "Mostra as notificações e as fotos do celular no PC."),
        new("MicrosoftCorporationII.QuickAssist", "Assistência Rápida", "Deixa outra pessoa ver ou controlar o seu PC para ajudar."),
        new("Microsoft.Copilot", "Copilot", "O aplicativo do assistente de IA da Microsoft."),
        new("Microsoft.549981C3F5F10", "Cortana", "A assistente de voz antiga, já aposentada pela Microsoft."),
    ];

    // Os apps da lista que estão instalados, em ordem alfabética pelo nome mostrado.
    public static IReadOnlyList<PreinstalledApp> Match(IEnumerable<InstalledPackage> installed) => installed
        .Join(Known, p => p.Name, k => k.PackageName,                   // casa pacote instalado com app da lista
            (p, k) => new PreinstalledApp(k.Title, k.What, p.FullName),
            StringComparer.OrdinalIgnoreCase)
        .OrderBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase)
        .ToList();
}
