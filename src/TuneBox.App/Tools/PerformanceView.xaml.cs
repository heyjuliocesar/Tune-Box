using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Desempenho": memória, processador, unidades e tempo ligado. Só leitura.
public sealed partial class PerformanceView : UserControl
{
    private int _pulses;

    public PerformanceView()
    {
        InitializeComponent();
        // Só recebe o pulso enquanto está na tela. Ao sair (Unloaded) se desinscreve,
        // senão continuaria trabalhando escondida e nunca seria liberada da memória.
        Loaded += (_, _) =>
        {
            Pulse.Tick += Refresh;
            Refresh();
        };
        Unloaded += (_, _) => Pulse.Tick -= Refresh;
    }

    private void Refresh()
    {
        MemoryStatus memory = Live.Memory;
        RamText.Text = $"{Format.Bytes((long)memory.UsedBytes)} em uso de {Format.Bytes((long)memory.TotalBytes)} ({Format.Percent(memory.UsedPercent)})";
        // Valores arredondados de propósito: a barra do WinUI anima a cada mudança, e mandar um
        // número quebrado novo todo segundo custava ~6% de um núcleo (medido no protótipo).
        RamBar.Value = Math.Round(memory.UsedPercent);

        CpuText.Text = $"{Format.Percent(Live.Cpu)} em uso";
        CpuBar.Value = Math.Round(Live.Cpu);

        UptimeText.Text = Format.Uptime(TimeSpan.FromMilliseconds(Environment.TickCount64));

        // A temperatura muda devagar e ler custa abrir o nvidia-smi: a cada 5 segundos.
        if (_pulses % 5 == 0) RefreshTemperatures();
        // As unidades mudam devagar: reler a cada 10 segundos basta.
        if (_pulses++ % 10 == 0) RefreshDrives();
    }

    // 1.9: a leitura roda fora da thread da tela (abrir o nvidia-smi leva ~100 ms).
    private async void RefreshTemperatures()
    {
        List<string> lines = await Task.Run(() => Temperatures.Describe(Temperatures.ReadGpus(), Temperatures.ReadCpu()));
        while (TempLines.Children.Count < lines.Count) TempLines.Children.Add(new TextBlock());
        while (TempLines.Children.Count > lines.Count) TempLines.Children.RemoveAt(TempLines.Children.Count - 1);
        for (int i = 0; i < lines.Count; i++) ((TextBlock)TempLines.Children[i]).Text = lines[i];
    }

    // Ler as unidades pode demorar (um HD parado precisa girar antes de responder),
    // então a leitura vai para outra thread e a tela é montada quando ela volta.
    private async void RefreshDrives()
    {
        IReadOnlyList<DriveSpace>? drives = await Task.Run(() =>
        {
            try { return Drives.ReadFixed(); }
            catch (IOException) { return null; }
        });

        if (drives is null)
        {
            DriveState.Text = "Não foi possível ler as unidades.";
            DriveState.Visibility = Visibility.Visible;
            return;
        }

        DriveState.Visibility = Visibility.Collapsed;
        // Remonta a lista só se a quantidade de unidades mudou; senão só atualiza os valores,
        // para não recriar as barras (e as animações delas) à toa.
        if (DriveList.Children.Count != drives.Count)
        {
            DriveList.Children.Clear();
            foreach (DriveSpace _ in drives)
            {
                var row = new StackPanel { Spacing = 6 };
                row.Children.Add(new TextBlock());
                row.Children.Add(new ProgressBar { Maximum = 100 });
                DriveList.Children.Add(row);
            }
        }

        for (int i = 0; i < drives.Count; i++)
        {
            DriveSpace d = drives[i];
            var row = (StackPanel)DriveList.Children[i];
            string name = d.Name.TrimEnd('\\') + (d.Label.Length > 0 ? $" ({d.Label})" : "");
            ((TextBlock)row.Children[0]).Text =
                $"{name} · {Format.Bytes(d.FreeBytes)} livres de {Format.Bytes(d.TotalBytes)} ({Format.Percent(d.UsedPercent)} em uso)";
            var bar = (ProgressBar)row.Children[1];
            bar.Value = Math.Round(d.UsedPercent);
            AutomationProperties.SetName(bar, $"Espaço usado em {name}");
        }
    }
}
