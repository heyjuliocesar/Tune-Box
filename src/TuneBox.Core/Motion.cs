namespace TuneBox.Core;

// A regra do movimento num lugar só, sem depender de tela, para poder ser testada.
public static class Motion
{
    // O app só anima se o Windows estiver com os "Efeitos de animação" ligados E o usuário não
    // tiver pedido "Movimento reduzido" nas Configurações do TuneBox.
    public static bool Allowed(bool windowsAnimations, bool reducedMotion) =>
        windowsAnimations && !reducedMotion;

    // Quanto dura a troca de tela, em milissegundos: abrir é mais lento que voltar.
    // Sem movimento, 0: a troca é imediata.
    public static int Milliseconds(bool opening, bool allowed) =>
        !allowed ? 0 : opening ? 450 : 250;
}
