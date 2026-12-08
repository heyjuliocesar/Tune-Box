namespace TuneBox.Core;

// Uma área da home: um ícone da fileira que reúne ferramentas parecidas.
//   Glyph   = código do ícone na fonte de ícones do Windows 11 (Segoe Fluent Icons).
//   Hue     = a cor do papel de parede quando a área está em foco, em graus do círculo de
//             cores (0 = vermelho, 120 = verde, 240 = azul).
//   What    = para que serve, em uma frase.
//   Risk    = o que pode mudar no PC.
//   ToolIds = os identificadores das ferramentas (os mesmos do ToolCatalog, no App), na ordem
//             em que aparecem na lista da área.
public sealed record Area(string Id, string Name, string Glyph, int Hue, string What, string Risk,
    IReadOnlyList<string> ToolIds);

// As quatro áreas, na ordem da fileira. Ferramenta nova entra na lista de uma área; só uma
// área nova mexe na home.
public static class Areas
{
    public static readonly IReadOnlyList<Area> All =
    [
        new("meupc", "Meu PC", "", 172,
            "Vê como estão a memória, o processador, os discos, o espaço e a segurança.",
            "Só leitura: não altera nada no PC.",
            ["desempenho", "disco", "espaco", "seguranca"]),
        new("limpeza", "Limpeza", "", 215,
            "Libera espaço e escolhe o que abre junto com o Windows.",
            "Mostra antes o que vai mudar e pede sua confirmação.",
            ["limpeza", "inicializacao"]),
        new("perfis", "Perfis", "", 268,
            "Troca as animações, a transparência e o plano de energia de uma vez.",
            "Muda ajustes do Windows. Dá para desfazer pelo Histórico.",
            ["perfis"]),
        new("manutencao", "Manutenção", "", 24,
            "Atualiza aplicativos, mostra os drivers e roda os consertos do próprio Windows.",
            "Só roda depois da sua confirmação.",
            ["atualizacoes", "drivers", "reparo"]),
    ];
}
