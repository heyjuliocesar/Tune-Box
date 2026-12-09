# Funções da API do Windows usadas pelos scripts de medição (foco, minimizar, foto da janela).
# Uso: . "$PSScriptRoot\win32.ps1"

Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;

public static class Win32
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }

    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetShellWindow(); // a area de trabalho
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

    // Leva o ponteiro do mouse a um ponto da tela e o balanca 1 pixel, como uma mao faria, com
    // movimentos de verdade que a janela percebe. (Ate a 1.5 era SetCursorPos mais +1 e -1
    // seguidos: o Windows juntava os dois em "nenhum movimento" e o app nunca via o ponteiro.)
    public static void MovePointer(int x, int y)
    {
        SetCursorPos(x, y);
        MoveTo(x + 1, y); System.Threading.Thread.Sleep(40);
        MoveTo(x, y);
    }

    // Desliza o ponteiro ate um ponto em 20 passos, como uma mao arrastando o mouse.
    public static void GlidePointer(int x, int y)
    {
        POINT from; GetCursorPos(out from);
        for (int i = 1; i <= 20; i++)
        {
            MoveTo(from.X + (x - from.X) * i / 20, from.Y + (y - from.Y) * i / 20);
            System.Threading.Thread.Sleep(25);
        }
    }

    // Um movimento de verdade ate um ponto exato. ABSOLUTE usa a escala 0..65535 da tela
    // principal, e assim a "aceleracao do ponteiro" do Windows nao muda o destino.
    static void MoveTo(int x, int y)
    {
        const uint Move = 0x0001, Absolute = 0x8000;
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1); // largura e altura da tela principal
        mouse_event(Move | Absolute, (x * 65535 + w / 2) / (w - 1), (y * 65535 + h / 2) / (h - 1), 0, UIntPtr.Zero);
    }
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);

    public const int SW_MINIMIZE = 6, SW_RESTORE = 9;

    // Aperta e solta uma tecla (codigo virtual do Windows) na janela que esta em foco.
    public const byte VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_LEFT = 0x25, VK_RIGHT = 0x27, VK_DOWN = 0x28, VK_TAB = 0x09;
    public static void Key(byte vk)
    {
        keybd_event(vk, 0, 0, UIntPtr.Zero);
        keybd_event(vk, 0, 2, UIntPtr.Zero);
    }

    // Traz a janela para a frente. O Windows só deixa um programa "roubar" o foco logo depois
    // de uma tecla; por isso simulamos um toque na tecla Alt antes de pedir.
    public static bool Focus(IntPtr h)
    {
        keybd_event(0x12, 0, 0, UIntPtr.Zero);
        keybd_event(0x12, 0, 2, UIntPtr.Zero);
        SetForegroundWindow(h);
        return GetForegroundWindow() == h;
    }

    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint flags);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint flags);

    // Le / muda a opcao "Efeitos de animacao" do Windows so para a sessao atual (nao grava no perfil).
    public static bool GetAnimations() { bool on = true; SystemParametersInfo(0x1042, 0, ref on, 0); return on; }
    public static void SetAnimations(bool on) { SystemParametersInfo(0x1043, 0, (IntPtr)(on ? 1 : 0), 2); }

    // Diz se o fundo esta se mexendo: tira duas fotos da janela e compara a metade direita,
    // abaixo da faixa do alto. Na home so ha fundo ali (os icones e os textos, que mudam a cada
    // segundo, ficam a esquerda). Olha um ponto a cada 3, de cima ate embaixo: o canto de cima
    // a esquerda, usado ate a 1.0, era parado no fundo Retro neon.
    public static bool Moving(IntPtr h, int waitMs)
    {
        string a = System.IO.Path.GetTempFileName(), b = System.IO.Path.GetTempFileName();
        try
        {
            Snapshot(h, a); System.Threading.Thread.Sleep(waitMs); Snapshot(h, b);
            using (var x = new Bitmap(a)) using (var y = new Bitmap(b))
                for (int row = 90; row < x.Height - 12; row += 3)
                    for (int col = x.Width * 55 / 100; col < x.Width - 12; col += 3)
                        if (x.GetPixel(col, row) != y.GetPixel(col, row)) return true;
            return false;
        }
        finally { System.IO.File.Delete(a); System.IO.File.Delete(b); }
    }

    // Fotografa só a janela pedida (mesmo coberta por outras), sem capturar o resto da tela.
    public static void Snapshot(IntPtr h, string path)
    {
        RECT r; GetWindowRect(h, out r);
        using (var bmp = new Bitmap(r.R - r.L, r.B - r.T))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                IntPtr dc = g.GetHdc();
                PrintWindow(h, dc, 2); // 2 = PW_RENDERFULLCONTENT (inclui conteúdo desenhado pela placa de vídeo)
                g.ReleaseHdc(dc);
            }
            bmp.Save(path);
        }
    }
}
'@ -ReferencedAssemblies System.Drawing -ErrorAction Stop
[Win32]::SetProcessDPIAware() | Out-Null
