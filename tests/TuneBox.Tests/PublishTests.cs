using System.Xml.Linq;

namespace TuneBox.Tests;

// Achado da VM de testes (10/12/2026): o "dotnet publish" (como se monta o .zip portátil) gerava
// uma pasta sem o TuneBox.App.pri, onde ficam as telas compiladas. Num Windows limpo o app fechava
// ao abrir (Microsoft.UI.Xaml.dll, 0xc000027b). Com EnableMsixTooling o .pri vai junto.
// Publicar de verdade aqui levaria minutos; o teste confere a opção no projeto, e a prova de que
// ela resolve é o teste "abrir" na VM (docs/qa-2.0-vm.md).
public class PublishTests
{
    private static XDocument ProjetoDoApp()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta != null && !File.Exists(Path.Combine(pasta.FullName, "TuneBox.slnx")) && !Directory.Exists(Path.Combine(pasta.FullName, "src")))
            pasta = pasta.Parent;
        Assert.NotNull(pasta);
        return XDocument.Load(Path.Combine(pasta.FullName, @"src\TuneBox.App\TuneBox.App.csproj"));
    }

    [Fact]
    public void PublicarLevaOArquivoDeTelasDoApp()
    {
        string? valor = ProjetoDoApp().Descendants("EnableMsixTooling").FirstOrDefault()?.Value;
        Assert.Equal("true", valor);
    }
}
