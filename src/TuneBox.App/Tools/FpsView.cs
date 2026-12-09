using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "FPS" (1.8): mede os quadros por segundo de um jogo aberto. Quem conta os quadros é o
// PresentMon, que vem junto com o TuneBox; esta tela só escolhe o jogo, roda e mostra o resumo.
// Não tem XAML: é montada aqui mesmo, como a de Processos.
internal sealed class FpsView : UserControl
{
    private readonly ComboBox _games = new() { PlaceholderText = "Escolha o jogo", MinWidth = 320 };
    private readonly ComboBox _seconds = new() { ItemsSource = new[] { "15 segundos", "30 segundos", "60 segundos" }, SelectedIndex = 1 };
    private readonly Button _measure = new() { Content = "Medir", Style = (Style)Application.Current.Resources["AccentButtonStyle"] };
    private readonly ProgressBar _progress = new() { IsIndeterminate = true, Visibility = Visibility.Collapsed };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _result = new() { TextWrapping = TextWrapping.Wrap, FontSize = 18 };
    private readonly TextBlock _compare = new() { TextWrapping = TextWrapping.Wrap }; // 1.9: o benchmark

    // Um programa com janela: o que aparece na lista e o nome do .exe que vai para o PresentMon.
    private sealed record Game(string Label, string Exe)
    {
        public override string ToString() => Label; // é o texto que o ComboBox mostra
    }

    public FpsView()
    {
        var refresh = new Button { Content = "Atualizar a lista" };
        refresh.Click += (_, _) => LoadGames();
        _measure.Click += (_, _) => Measure();

        var choose = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        choose.Children.Add(_games);
        choose.Children.Add(refresh);
        var run = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        run.Children.Add(_seconds);
        run.Children.Add(_measure);

        var page = new StackPanel { Spacing = 14 };
        page.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.Resources["TuneBoxHintStyle"],
            Text = "Abra o jogo, escolha-o aqui e clique em Medir. Durante a medição, volte para o jogo e jogue " +
                   "normalmente. Quem conta os quadros é o PresentMon, da Intel, que vem junto com o TuneBox. " +
                   "Nada é alterado no jogo nem no PC. Para comparar um perfil, meça antes e depois de aplicá-lo.",
        });
        page.Children.Add(choose);
        page.Children.Add(run);
        page.Children.Add(_progress);
        page.Children.Add(_state);
        page.Children.Add(_result);
        page.Children.Add(_compare);
        Ui.HideWhenEmpty(_state, _result, _compare);
        Content = page;

        // O PresentMon lê os eventos de quadro do Windows, e isso só funciona como administrador.
        if (!App.IsAdmin)
        {
            _measure.IsEnabled = false;
            _state.Text = "A medição precisa do TuneBox aberto como administrador.";
        }
        Loaded += (_, _) => LoadGames();
    }

    // Os programas com janela aberta, menos o próprio TuneBox. Um por nome de .exe.
    private async void LoadGames()
    {
        int self = Environment.ProcessId;
        List<Game> games = await Task.Run(() => Process.GetProcesses()
            .Where(p => p.Id != self && p.MainWindowHandle != 0)
            .Select(p => new Game($"{p.MainWindowTitle} ({p.ProcessName}.exe)", p.ProcessName + ".exe"))
            .DistinctBy(g => g.Exe, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList());
        string? chosen = (_games.SelectedItem as Game)?.Exe;
        _games.ItemsSource = games;
        _games.SelectedItem = games.FirstOrDefault(g => g.Exe == chosen);
    }

    private async void Measure()
    {
        if (_games.SelectedItem is not Game game) { _state.Text = "Escolha o jogo na lista."; return; }
        int seconds = new[] { 15, 30, 60 }[_seconds.SelectedIndex];

        _measure.IsEnabled = false;
        _progress.Visibility = Visibility.Visible;
        _result.Text = "";
        _compare.Text = "";
        _state.Text = $"Medindo {game.Exe} por {seconds} segundos. Volte para o jogo e jogue normalmente.";
        try
        {
            // 1.9: enquanto o PresentMon mede, a temperatura da placa de vídeo é lida a cada 3 segundos.
            using var done = new CancellationTokenSource();
            Task<int?> hottest = Task.Run(() => HottestGpu(done.Token));
            (int code, string output, string error) = await Task.Run(() => RunPresentMon(game.Exe, seconds));
            done.Cancel();
            int? gpuMax = await hottest;

            FpsResult? r = Fps.Summarize(Fps.ParseCsv(output.Split('\n', StringSplitOptions.TrimEntries)));
            if (r is not null)
            {
                _state.Text = $"{game.Exe}, {Format.Count(r.Frames)} quadros em {seconds} segundos.";
                _result.Text = $"Média: {r.Average:0} FPS · 1% mais lentos: {r.Low1:0} FPS · pior quadro: {r.WorstMs:0} ms" +
                               (gpuMax is { } t ? $"\nPlaca de vídeo chegou a {t} °C." : "");
                _compare.Text = await Task.Run(() => Save(game.Exe, r, gpuMax));
            }
            else if (code != 0)
                _state.Text = $"O PresentMon não conseguiu medir (código {code}). " + error.Split('\n')[0].Trim();
            else
                _state.Text = "Nenhum quadro foi contado. Confira se o jogo estava aberto e desenhando na tela " +
                              "(minimizado, ele para de desenhar).";
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or TimeoutException)
        {
            _state.Text = "Não foi possível medir: " + e.Message;
        }
        finally
        {
            _progress.Visibility = Visibility.Collapsed;
            _measure.IsEnabled = App.IsAdmin;
        }
    }

    // Guarda a medição com o perfil que está valendo e devolve a comparação com a anterior do mesmo
    // jogo. É o benchmark: medir, trocar de perfil, medir de novo.
    private static string Save(string game, FpsResult r, int? gpuMax)
    {
        string profile = Summaries.Profile(Tuning.Read(Microsoft.Win32.Registry.CurrentUser), Tuning.PowerPlans(),
            Prefs.Current.CustomProfile);
        var record = new FpsRecord(DateTime.Now, game, profile, r.Average, r.Low1, r.WorstMs, gpuMax);
        FpsRecord? before = FpsLog.Last(FpsLog.Read(FpsLog.Path), game);
        try { FpsLog.Append(FpsLog.Path, record); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "Não deu para guardar a medição: " + e.Message; }
        return profile + ". " + FpsLog.Compare(before, record);
    }

    // A maior temperatura da placa de vídeo até "stop" ser cancelado. null = não deu para ler.
    private static int? HottestGpu(CancellationToken stop)
    {
        int? max = null;
        while (!stop.IsCancellationRequested)
        {
            foreach (GpuTemp g in Temperatures.ReadGpus()) max = Math.Max(max ?? g.Celsius, g.Celsius);
            stop.WaitHandle.WaitOne(3000);
        }
        return max;
    }

    // Roda o PresentMon e devolve o código de saída, o CSV e as mensagens de erro. Roda fora da
    // thread da tela (Task.Run). Se passar muito do tempo pedido, é encerrado.
    private static (int, string, string) RunPresentMon(string exe, int seconds)
    {
        var start = new ProcessStartInfo(Fps.ExePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string arg in Fps.Arguments(exe, seconds)) start.ArgumentList.Add(arg);

        using Process p = Process.Start(start)!;
        // As duas saídas são lidas ao mesmo tempo: lendo uma de cada vez, o PresentMon poderia
        // travar esperando alguém esvaziar a outra.
        Task<string> output = p.StandardOutput.ReadToEndAsync();
        Task<string> error = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(TimeSpan.FromSeconds(seconds + 30)))
        {
            p.Kill();
            throw new TimeoutException("o PresentMon não terminou no tempo esperado.");
        }
        return (p.ExitCode, output.Result, error.Result);
    }
}
