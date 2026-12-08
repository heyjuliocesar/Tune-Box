using TuneBox.Core;

namespace TuneBox.Tests;

public class PreinstalledTests
{
    [Fact]
    public void So_aparece_o_que_esta_na_lista_e_instalado()
    {
        InstalledPackage[] instalados =
        [
            new("Microsoft.BingNews", "Microsoft.BingNews_4.55.1_x64__8wekyb3d8bbwe"),
            new("Microsoft.WindowsStore", "Microsoft.WindowsStore_22410_x64__8wekyb3d8bbwe"), // não está na lista
            new("microsoft.gethelp", "Microsoft.GetHelp_10.2409_x64__8wekyb3d8bbwe"),         // maiúsculas não importam
            new("TelegramMessengerLLP.TelegramDesktop", "Telegram_5_x64__t4vj0pshhgkwm"),     // o usuário que instalou
        ];

        IReadOnlyList<PreinstalledApp> achados = Preinstalled.Match(instalados);

        // Em ordem alfabética pelo nome mostrado.
        Assert.Equal(["Notícias", "Obter Ajuda"], achados.Select(a => a.Title));
        Assert.Equal("Microsoft.BingNews_4.55.1_x64__8wekyb3d8bbwe", achados[0].FullName);
    }

    [Fact]
    public void Sem_nenhum_da_lista_instalado_nao_aparece_nada()
    {
        Assert.Empty(Preinstalled.Match([new("Microsoft.WindowsCalculator", "Calc_1_x64__8wekyb3d8bbwe")]));
    }

    [Fact]
    public void Cada_app_da_lista_tem_nome_e_explicacao_e_nao_se_repete()
    {
        Assert.NotEmpty(Preinstalled.Known);
        Assert.All(Preinstalled.Known, k =>
        {
            Assert.False(string.IsNullOrWhiteSpace(k.Title), k.PackageName);
            Assert.False(string.IsNullOrWhiteSpace(k.What), k.PackageName);
        });
        Assert.Equal(Preinstalled.Known.Count,
            Preinstalled.Known.Select(k => k.PackageName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    // O plano do projeto corta "remover Edge ou Microsoft Store"; e as peças abaixo, se saírem,
    // quebram outras coisas ou levam dados do usuário junto.
    [Theory]
    [InlineData("Microsoft.WindowsStore")]
    [InlineData("Microsoft.StorePurchaseApp")]
    [InlineData("Microsoft.MicrosoftEdge.Stable")]
    [InlineData("Microsoft.DesktopAppInstaller")]   // o winget
    [InlineData("Microsoft.SecHealthUI")]           // a tela da Segurança do Windows
    [InlineData("Microsoft.Windows.Photos")]
    [InlineData("Microsoft.WindowsCalculator")]
    [InlineData("Microsoft.WindowsNotepad")]
    [InlineData("Microsoft.Paint")]
    [InlineData("Microsoft.ZuneMusic")]             // o reprodutor de mídia padrão
    [InlineData("Microsoft.WindowsTerminal")]
    [InlineData("Microsoft.MicrosoftStickyNotes")]  // guarda anotações do usuário
    [InlineData("Microsoft.GamingServices")]
    [InlineData("Microsoft.XboxIdentityProvider")]
    [InlineData("Microsoft.XboxGamingOverlay")]
    public void App_protegido_nunca_esta_na_lista(string pacote)
    {
        Assert.DoesNotContain(Preinstalled.Known, k => k.PackageName.Equals(pacote, StringComparison.OrdinalIgnoreCase));
    }
}
