using System.Globalization;
using System.Text;

namespace TuneBox.Core;

// A busca das listas longas: decide se uma linha aparece para o que o usuário digitou.
public static class Search
{
    // Verdadeiro se "text" contém TODAS as palavras de "query", em qualquer ordem, sem ligar
    // para maiúsculas nem acentos. Busca vazia mostra tudo.
    public static bool Matches(string text, string query)
    {
        string where = Plain(text);
        // Split sem separador indicado corta nos espaços; RemoveEmptyEntries descarta os pedaços vazios.
        return Plain(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).All(where.Contains);
    }

    // Minúsculas e sem acentos. FormD separa a letra do acento ("ç" vira "c" + cedilha solta);
    // depois é só jogar fora os acentos soltos (NonSpacingMark).
    private static string Plain(string text) => string.Concat(
        text.ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
