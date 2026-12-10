namespace TuneBox.Core;

// 2.1: um cartão de uma tela: o título e os identificadores do que está dentro, na ordem.
public sealed record CardGroup(string Title, IReadOnlyList<string> Ids);

// Uma área da home: um ícone da fileira que reúne ferramentas parecidas.
//   Glyph   = código do ícone na fonte de ícones do Windows 11 (Segoe Fluent Icons).
//   Hue     = a cor do papel de parede quando a área está em foco, em graus do círculo de
//             cores (0 = vermelho, 120 = verde, 240 = azul).
//   What    = para que serve, em uma frase.
//   Risk    = o que pode mudar no PC.
//   ToolIds = os identificadores das ferramentas (os mesmos do ToolCatalog, no App), na ordem
//             em que a home fala delas.
//   Groups  = os cartões da lista da área (as mesmas ferramentas, por assunto).
public sealed record Area(string Id, string Name, string Glyph, int Hue, string What, string Risk,
    IReadOnlyList<string> ToolIds, params CardGroup[] Groups);

// As áreas, na ordem da fileira. Ferramenta nova entra na lista de uma área; só uma
// área nova mexe na home.
public static class Areas
{
    public static readonly IReadOnlyList<Area> All =
    [
        new("meupc", "Meu PC", "", 172,
            "Vê os programas abertos, os discos, o espaço e a segurança.",
            "Só altera uma coisa: encerrar um programa aberto, depois da sua confirmação.",
            ["processos", "disco", "espaco", "seguranca"],
            new("Agora", ["processos", "seguranca"]), new("Discos", ["disco", "espaco"])),
        new("limpeza", "Limpeza", "", 215,
            "Libera espaço, remove aplicativos e escolhe o que o Windows abre sozinho.",
            "Mostra antes o que vai mudar e pede sua confirmação.",
            ["limpeza", "inicializacao", "desinstalar", "pre-instalados", "tarefas"],
            new("Liberar espaço", ["limpeza", "desinstalar", "pre-instalados"]), new("O que abre sozinho", ["inicializacao", "tarefas"])),
        new("perfis", "Perfis", "", 268,
            "Troca as animações, a transparência e o plano de energia de uma vez e ajusta a privacidade da sua conta.",
            "Muda ajustes do Windows. Dá para desfazer pelo Histórico.",
            ["perfis", "privacidade"],
            new CardGroup("Ajustes do Windows", ["perfis", "privacidade"])),
        new("aparencia", "Aparência e uso", "", 95,
            "Muda o jeito da barra de tarefas, dos menus, do relógio e do mouse. Só aparência e costume: nada aqui deixa o PC mais rápido.",
            "Muda ajustes do Windows. Dá para desfazer pelo Histórico.",
            ["aparencia"]),
        new("manutencao", "Manutenção", "", 24,
            "Atualiza aplicativos, mostra os drivers e roda os consertos do próprio Windows.",
            "Só roda depois da sua confirmação.",
            ["atualizacoes", "drivers", "reparo"],
            new("Deixar em dia", ["atualizacoes", "drivers"]), new("Consertar", ["reparo"])),
        new("rede", "Rede e reparos", "", 330,
            "Troca o DNS, conserta a rede, o Windows Update e o winget, edita o arquivo hosts e abre as telas do Windows mais usadas.",
            "Cada conserto mostra antes o que muda e pede sua confirmação. Os atalhos só abrem telas do Windows.",
            ["dns", "reparos-rede", "hosts", "atalhos"],
            new("Internet", ["dns", "hosts"]), new("Quando algo parou", ["reparos-rede"]), new("Telas do Windows", ["atalhos"])),
    ];
}
