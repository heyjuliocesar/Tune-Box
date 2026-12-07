using TuneBox.Core;

namespace TuneBox.Helper;

// O ajudante inteiro. O App o inicia como administrador passando UM argumento: o identificador
// de uma ação do catálogo. Qualquer outra coisa é recusada sem executar nada.
public static class Program
{
    public static int Main(string[] args)
    {
        // Regra de segurança central: exatamente um argumento, e ele tem de existir no catálogo.
        // O texto recebido nunca é executado nem usado como caminho; serve só de chave de busca.
        if (args.Length != 1 || !ActionCatalog.TryGet(args[0], out CatalogAction? action))
            return HelperExit.Refused;

        return action!.Run() ? HelperExit.Yes : HelperExit.No;
    }
}
