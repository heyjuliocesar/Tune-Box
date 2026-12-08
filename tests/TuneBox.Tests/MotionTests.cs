using TuneBox.Core;

namespace TuneBox.Tests;

public class MotionTests
{
    [Theory]
    //          animações do Windows, movimento reduzido, esperado
    [InlineData(true,  false, true)]
    [InlineData(false, false, false)] // o Windows está com as animações desligadas
    [InlineData(true,  true,  false)] // o usuário pediu "Movimento reduzido" no TuneBox
    [InlineData(false, true,  false)]
    public void So_ha_movimento_com_as_animacoes_do_Windows_ligadas_e_sem_movimento_reduzido(
        bool windows, bool reduzido, bool esperado)
    {
        Assert.Equal(esperado, Motion.Allowed(windows, reduzido));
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
        bool animar = Motion.Allowed(windowsAnimations: true, reducedMotion: true);

        Assert.Equal(BackgroundMode.Frozen,
            BackgroundPolicy.Decide(BackgroundKind.LightStage, focused: true, animar, onBattery: false, highContrast: false));
    }
}
