using TuneBox.Core;

namespace TuneBox.Tests;

public class BackgroundPolicyTests
{
    [Theory]
    //          fundo                     visível mov.   bateria contraste  esperado
    [InlineData(BackgroundKind.Hyperspace, true,  true,  false, false, BackgroundMode.Running)]
    [InlineData(BackgroundKind.Particles,  true,  true,  false, false, BackgroundMode.Running)]
    [InlineData(BackgroundKind.Hyperspace, false, true,  false, false, BackgroundMode.Frozen)]  // minimizada ou escondida
    [InlineData(BackgroundKind.Hyperspace, true,  false, false, false, BackgroundMode.Frozen)]  // movimento reduzido
    [InlineData(BackgroundKind.Hyperspace, true,  true,  true,  false, BackgroundMode.Hidden)]  // na bateria
    [InlineData(BackgroundKind.Hyperspace, true,  true,  false, true,  BackgroundMode.Hidden)]  // alto contraste
    [InlineData(BackgroundKind.Off,        true,  true,  false, false, BackgroundMode.Hidden)]  // desligado pelo usuário
    [InlineData(BackgroundKind.Hyperspace, false, false, true,  true,  BackgroundMode.Hidden)]  // esconder vence congelar
    public void Decide_aplica_as_regras_do_fundo(BackgroundKind fundo, bool visivel, bool movimento,
        bool bateria, bool contraste, BackgroundMode esperado)
    {
        Assert.Equal(esperado, BackgroundPolicy.Decide(fundo, visivel, movimento, bateria, contraste));
    }
}
