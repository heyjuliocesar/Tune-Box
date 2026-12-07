using System.Management;

namespace TuneBox.Core;

// WMI é o "banco de dados" do Windows sobre a própria máquina: discos, antivírus, firewall...
// Consulta-se com uma linguagem parecida com SQL. Esta classe esconde a parte repetitiva.
internal static class Wmi
{
    // Roda a consulta e transforma cada linha do resultado com a função "read".
    // Lança ManagementException se o Windows recusar ou a classe não existir.
    public static List<T> Query<T>(string scope, string query, Func<ManagementBaseObject, T> read)
    {
        using var searcher = new ManagementObjectSearcher(scope, query);
        using ManagementObjectCollection rows = searcher.Get();

        var result = new List<T>();
        foreach (ManagementBaseObject row in rows)
        {
            using (row) // cada linha segura um recurso do Windows; "using" o libera na hora
                result.Add(read(row));
        }
        return result;
    }
}
