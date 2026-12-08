using TuneBox.Core;

namespace TuneBox.Tests;

public class MotionTests
{
    // Desde a 1.5 o TuneBox segue só o próprio ajuste: as animações do Windows desligadas (por
    // um perfil, por exemplo) não param mais o app.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)] // o usuário pediu "Movimento reduzido" no TuneBox
    public void So_o_movimento_reduzido_do_TuneBox_tira_o_movimento(bool reduzido, bool esperado)
    {
        Assert.Equal(esperado, Motion.Allowed(reduzido));
    }

    [Fact]
    public void Abrir_leva_450_ms_e_voltar_250_ms()
    {
        Assert.Equal(450, Motion.Milliseconds(opening: true, allowed: true));
        Assert.Equal(250, Motion.Milliseconds(opening: false, allowed: true));
    }

    [Fact]
    public void Sem_movimento_a_troca_e_imediata()
    {
        Assert.Equal(0, Motion.Milliseconds(opening: true, allowed: false));
        Assert.Equal(0, Motion.Milliseconds(opening: false, allowed: false));
    }

    [Fact]
    public void Com_movimento_reduzido_o_fundo_fica_parado()
    {
        bool animar = Motion.Allowed(reducedMotion: true);

        Assert.Equal(BackgroundMode.Frozen,
            BackgroundPolicy.Decide(BackgroundKind.LightStage, visible: true, animar, onBattery: false, highContrast: false));
    }
}
