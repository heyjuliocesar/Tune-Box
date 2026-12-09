using TuneBox.Core;

namespace TuneBox.Tests;

// A busca das listas longas (Processos, Desinstalar, Limpeza...) da 1.5.
public class SearchTests
{
    [Theory]
    [InlineData("Google Chrome", "", true)]            // busca vazia mostra tudo
    [InlineData("Google Chrome", "   ", true)]
    [InlineData("Google Chrome", "chrome", true)]      // maiúsculas não importam
    [InlineData("Google Chrome", "CHRO", true)]        // basta um pedaço
    [InlineData("Inicialização", "inicializacao", true)] // acentos não importam
    [InlineData("Inicializacao", "inicialização", true)]
    [InlineData("Microsoft Visual Studio Code", "code microsoft", true)] // todas as palavras, em qualquer ordem
    [InlineData("Microsoft Visual Studio Code", "code google", false)]   // falta uma: não mostra
    [InlineData("Google Chrome", "firefox", false)]
    public void Acha_pelo_texto_sem_ligar_para_maiusculas_acentos_e_ordem(string texto, string busca, bool esperado)
    {
        Assert.Equal(esperado, Search.Matches(texto, busca));
    }
}
