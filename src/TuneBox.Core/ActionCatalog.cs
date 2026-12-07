namespace TuneBox.Core;

// Uma ação do catálogo. "record" é um tipo só de dados: o C# cria o construtor e as propriedades sozinho.
// Run é uma função sem parâmetros que devolve verdadeiro ou falso (Func<bool>), parecido com um
// ponteiro de função em C.
// ponytail: o protótipo só guarda id, nome e a função. A ficha completa do plano (risco, selo,
// reversível, ler/aplicar/conferir/desfazer) entra na 0.2, junto com a primeira ação que altera o PC.
public sealed record CatalogAction(string Id, string Name, Func<bool> Run);

// O catálogo fixo: a lista fechada de tudo o que o ajudante sabe fazer.
// Quem pede uma ação só informa o identificador; o que será executado está escrito aqui, no código.
public static class ActionCatalog
{
    // Ação de teste do protótipo: só responde se o processo está rodando como administrador.
    public const string TestIsElevated = "teste.esta-elevado";

    // Dictionary = tabela de busca por chave. StringComparer.Ordinal compara byte a byte:
    // maiúsculas, espaços ou qualquer coisa a mais tornam o identificador diferente.
    private static readonly Dictionary<string, CatalogAction> Actions = new(StringComparer.Ordinal)
    {
        [TestIsElevated] = new CatalogAction(
            TestIsElevated,
            "Verificar se está rodando como administrador",
            () => Environment.IsPrivilegedProcess),
    };

    // Devolve true e preenche "action" se o identificador existe; senão devolve false.
    // "out" é um parâmetro de saída, como passar um ponteiro para a função preencher em C.
    public static bool TryGet(string id, out CatalogAction? action) => Actions.TryGetValue(id, out action);
}

// Códigos de saída do ajudante (o "return" do main). É por eles que o App fica sabendo o resultado.
// Valores diferentes de 0 e 1 de propósito: se o ajudante quebrar, o código de erro do Windows
// não será confundido com uma resposta válida.
// ponytail: código de saída só carrega um número. Quando uma ação precisar devolver texto ou
// progresso (sfc, DISM), trocar por um canal nomeado (named pipe).
public static class HelperExit
{
    public const int Yes = 10;     // a ação rodou e respondeu "sim"
    public const int No = 11;      // a ação rodou e respondeu "não"
    public const int Refused = 64; // pedido recusado: não é um identificador do catálogo
}
