namespace TuneBox.Core;

// O que o winget estava fazendo quando respondeu.
public enum WingetStep { Update, Install, Uninstall }

// Onde o "Reinstalar" parou. Done = foi até o fim.
public enum ReinstallStage { Download, Uninstall, Install, Done }

// 2.1.1: as respostas do winget em português: o que houve e o que fazer, com o código no fim.
// Os códigos estão em "winget error 0x..." e na documentação dele (returnCodes.md).
public static class WingetErrors
{
    // Os códigos que mudam o que o TuneBox faz. "unchecked" = os mesmos 32 bits, como em C.
    internal const int RefusesAdmin = unchecked((int)0x8A150056);        // o instalador proíbe administrador
    internal const int UserPackage = unchecked((int)0x8A15007D);         // o pacote é da conta: administrador não mexe
    internal const int MsiFailed = unchecked((int)0x8A150049);
    internal const int NotFound = unchecked((int)0x8A150014);
    internal const int UninstallerFailed = unchecked((int)0x8A150030);
    internal const int DownloadProhibited = unchecked((int)0x8A15006C);  // o pacote não deixa só baixar
    public const int OtherTechnology = unchecked((int)0x8A15008E);       // a versão nova usa outro tipo de instalador

    // Terminou e só falta reiniciar (0x...0109 e 0x...010B) também é sucesso.
    public static bool Succeeded(WingetStep step, int code) =>
        code == 0 || (step != WingetStep.Uninstall && code is unchecked((int)0x8A150109) or unchecked((int)0x8A15010B));

    public static string Explain(WingetStep step, int code)
    {
        // Uma "tupla": três textos de uma vez, conforme o que estava sendo feito.
        (string done, string verb, string own) = step switch
        {
            WingetStep.Update => ("Atualizado.", "atualizar", "Atualize pelo próprio programa."),
            WingetStep.Install => ("Instalado.", "instalar", "Baixe do site oficial do programa."),
            _ => ("Desinstalado.", "desinstalar", "Desinstale pelas Configurações do Windows, em Aplicativos instalados."),
        };
        if (code == 0) return done;
        if (Succeeded(step, code)) return done + " Reinicie o PC para terminar.";

        // "code & 0xFFFF" = só os 4 últimos dígitos, se o começo for o do winget (0x8A15).
        string text = (code >>> 16 == 0x8A15 ? code & 0xFFFF : -1) switch
        {
            0x56 => $"Este instalador não aceita rodar como administrador. {own}",
            0x7D => "Está instalado só para uma conta, e o winget não mexe nele como administrador. " +
                    "Abra o TuneBox sem administrador ou use o próprio programa.",
            0x8E => "A versão nova usa outro tipo de instalador, e o winget não passa de um para o outro. " +
                    "Para ter a versão nova, é preciso desinstalar e instalar: use o botão Reinstalar.",
            0x11 => "O arquivo baixado é diferente do que o catálogo do winget espera. Pode ser só o catálogo atrasado, " +
                    "mas por segurança o TuneBox não instala. Tente de novo em alguns dias ou atualize pelo próprio programa.",
            0x57 => "O arquivo deste programa foi trocado depois de instalado (talvez ele mesmo tenha se atualizado), " +
                    "e o winget não mexe nele. " + (step == WingetStep.Uninstall ? "Apague pelo próprio programa." : "Atualize pelo próprio programa."),
            0x49 or 0x06 or 0x4A or 0x52 or 0x115 =>
                    $"O instalador do programa parou com erro. Reinicie o PC e tente de novo; se repetir: {Lower(own)}",
            0x30 or 0x66 => $"O desinstalador do programa parou com erro ou foi cancelado. Feche o programa e tente de novo; se repetir: {Lower(own)}",
            0x2F => $"Este programa não informou como se desinstala. {own}",
            0x2B or 0x4F => "Não há versão nova que sirva para este PC. Não precisa fazer nada.",
            0x50 => $"O winget não sabe qual versão está instalada. {own}",
            0x68 or 0x62 => "Este programa está marcado no winget para não mudar de versão. Para liberar, use o comando \"winget pin remove\".",
            0x14 or 0x17 or 0x35 => "O winget não achou este programa. Procure de novo: a lista pode estar velha.",
            0x16 or 0x67 => $"Há mais de uma versão deste programa instalada, e o winget não sabe em qual mexer. {own}",
            0x10 or 0x113 => $"Não há instalador que sirva para este PC. {own}",
            0x61 or 0x10D or 0x10E => "Já há uma versão deste programa instalada, igual ou mais nova. Não precisa fazer nada.",
            0x114 => $"Este instalador não sabe atualizar por cima. {own}",
            0x08 or 0x2E or 0x86 or 0x107 or 0x6B => "O download não terminou. Confira a internet e tente de novo.",
            0x0F or 0x3F or 0x45 or 0x4B or 0x0A or 0x0B or 0x15 =>
                    "O winget não conseguiu abrir o catálogo de programas. Confira a internet e tente de novo; " +
                    "se repetir, use Rede e reparos, Reparos, \"Reparar o winget\".",
            0x6D => "Um serviço que o winget usa está ocupado. Espere alguns minutos e tente de novo.",
            0x19 => "Este programa só muda com administrador. Abra o TuneBox como administrador e tente de novo.",
            0x1B or 0x1C or 0x3A or 0x10F => "Uma regra da empresa ou da escola que cuida deste PC não deixa. Fale com quem cuida dele.",
            0x2D or 0x60 => $"O Windows achou o instalador suspeito e não deixou abrir. Não insista. {own}",
            0x101 or 0x103 or 0x111 => "O programa está aberto. Feche o programa (olhe também perto do relógio) e tente de novo.",
            0x102 => "Outro programa está sendo instalado agora. Espere ele terminar e tente de novo.",
            0x104 or 0x110 or 0x4C => $"Falta uma peça de que este programa depende. {own}",
            0x105 => "Falta espaço no disco. Libere espaço (a tela Limpeza ajuda) e tente de novo.",
            0x106 => "Falta memória livre. Feche outros programas e tente de novo.",
            0x10A => "O Windows precisa reiniciar antes. Reinicie o PC e tente de novo.",
            0x10C or 0x05 => "A instalação foi cancelada. Tente de novo quando quiser.",
            _ => $"O winget não conseguiu {verb} e não explicou o motivo. Reinicie o PC e tente de novo; se repetir: {Lower(own)}",
        };
        return $"{text} {CodeText(code)}";
    }

    // Quando nem a lista veio (telas Atualizações e Desinstalar).
    public static string ExplainList(int code) =>
        $"O winget não respondeu como esperado. Confira a internet e tente de novo; se repetir, use Rede e reparos, Reparos, \"Reparar o winget\". {CodeText(code)}";

    // O mais importante primeiro: o aplicativo ficou no PC ou não?
    public static string ExplainReinstall(ReinstallStage stopped, int code) => stopped switch
    {
        ReinstallStage.Done => "Reinstalado, na versão nova." + (code == 0 ? "" : " Reinicie o PC para terminar."),
        ReinstallStage.Download => "O aplicativo continua instalado como estava: o TuneBox confere o instalador novo antes de remover. " +
            Explain(WingetStep.Install, code),
        ReinstallStage.Uninstall => "A desinstalação não terminou, e o TuneBox não instalou a versão nova. " + Explain(WingetStep.Uninstall, code),
        _ => "O aplicativo foi removido, mas a versão nova não instalou. Clique em Reinstalar para tentar de novo. " + Explain(WingetStep.Install, code),
    };

    // A tela mostra este pedaço em letra pequena (Ui.ShowResult acha pelo começo "(código 0x").
    private static string CodeText(int code) => $"(código 0x{code:X8})";

    private static string Lower(string s) => char.ToLower(s[0]) + s[1..];
}
