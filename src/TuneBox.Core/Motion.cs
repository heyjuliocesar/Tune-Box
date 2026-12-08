namespace TuneBox.Core;

// A regra do movimento num lugar só, sem depender de tela, para poder ser testada.
public static class Motion
{
    // O app anima sempre, a não ser que o usuário peça "Movimento reduzido" nas Configurações do
    // TuneBox. Até a 1.4 o app também obedecia aos "Efeitos de animação" do Windows; como os
    // perfis desligam esses efeitos, o app ficava parado sem avisar. Agora só o ajuste dele vale.
    public static bool Allowed(bool reducedMotion) => !reducedMotion;

    // Quanto dura a troca de tela, em milissegundos: abrir é mais lento que voltar.
    // Sem movimento, 0: a troca é imediata.
    public static int Milliseconds(bool opening, bool allowed) =>
        !allowed ? 0 : opening ? 450 : 250;
}
