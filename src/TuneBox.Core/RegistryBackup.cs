using System.Text;
using Microsoft.Win32;

namespace TuneBox.Core;

// 1.7: antes de mudar o registro, o TuneBox grava uma cópia das chaves que vai tocar num arquivo
// .reg, o mesmo formato do Editor do Registro. É uma segunda rede de proteção: o Desfazer do
// Histórico continua sendo o caminho normal. Para usar a cópia, dê dois cliques no arquivo.
public static class RegistryBackup
{
    // %LocalAppData%\TuneBox\registro, ao lado do histórico.
    public static string Folder { get; } = Path.Combine(Path.GetDirectoryName(History.UserPath)!, "registro");

    // Grava todos os valores de cada subchave de "user" (sem descer às subchaves dela) e devolve o
    // caminho do arquivo. Chave que não existe fica só como comentário: não há o que copiar.
    // ponytail: os arquivos se acumulam (uns 2 KB cada); apagar os antigos se a pasta crescer.
    public static string Save(RegistryKey user, IEnumerable<string> subKeys, string action, string folder, DateTime now)
    {
        var text = new StringBuilder("Windows Registry Editor Version 5.00\r\n\r\n");
        text.Append($"; Cópia feita pelo TuneBox antes de: {action}\r\n\r\n");
        foreach (string subKey in subKeys.Distinct())
        {
            using RegistryKey? key = user.OpenSubKey(subKey);
            if (key is null) { text.Append($"; Não existia: {user.Name}\\{subKey}\r\n\r\n"); continue; }

            text.Append($"[{key.Name}]\r\n");
            foreach (string name in key.GetValueNames())
                text.Append(name == "" ? "@" : Quote(name)).Append('=').Append(Data(key, name)).Append("\r\n");
            text.Append("\r\n");
        }

        string path = Path.Combine(folder, $"{now:yyyy-MM-dd_HH-mm-ss}_{action}.reg");
        // O formato 5.00 é UTF-16 com BOM. Gravação conferida: recusa se a pasta for um atalho.
        SafePath.WriteText(path, text.ToString(), Encoding.Unicode, append: false);
        return path;
    }

    // Atalho para o App: grava na pasta padrão, com a hora de agora.
    public static string Save(RegistryKey user, IEnumerable<string> subKeys, string action) =>
        Save(user, subKeys, action, Folder, DateTime.Now);

    // Texto entre aspas, com \ e " escapados (é a regra do .reg).
    private static string Quote(string s) => "\"" + s.Replace(@"\", @"\\").Replace("\"", "\\\"") + "\"";

    // O valor no formato do .reg. Cada tipo tem o seu; os "hex(n)" são os bytes crus.
    private static string Data(RegistryKey key, string name)
    {
        object value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!;
        return key.GetValueKind(name) switch
        {
            RegistryValueKind.DWord => $"dword:{(uint)(int)value:x8}",
            RegistryValueKind.String => Quote((string)value),
            RegistryValueKind.Binary => "hex:" + Hex((byte[])value),
            RegistryValueKind.QWord => "hex(b):" + Hex(BitConverter.GetBytes((long)value)),
            RegistryValueKind.ExpandString => "hex(2):" + Hex(Encoding.Unicode.GetBytes((string)value + "\0")),
            RegistryValueKind.MultiString => "hex(7):" + Hex(Encoding.Unicode.GetBytes(string.Concat(((string[])value).Select(s => s + "\0")) + "\0")),
            RegistryValueKind kind => $"hex({(int)kind:x}):" + Hex(value as byte[] ?? []),
        };
    }

    private static string Hex(byte[] bytes) => string.Join(",", bytes.Select(b => b.ToString("x2")));
}
