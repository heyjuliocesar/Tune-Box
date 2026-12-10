using System.Management;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TuneBox.Core;

namespace TuneBox.App.Tools;

// Tela "Disco": cada disco físico e a saúde informada pelo Windows. Só leitura.
public sealed partial class DiskView : UserControl
{
    public DiskView()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Load();

    private async void Load()
    {
        RefreshButton.IsEnabled = false;
        State.Text = "Lendo os discos...";
        State.Visibility = Visibility.Visible;

        // A consulta ao Windows pode levar algum tempo: roda em outra thread (Task.Run)
        // e o "await" devolve o controle à interface enquanto isso.
        IReadOnlyList<PhysicalDisk>? disks = await Task.Run(() =>
        {
            try { return DiskHealth.Read(); }
            catch (Exception e) when (e is ManagementException or UnauthorizedAccessException) { return null; }
        });

        List.Children.Clear();
        if (disks is null)
        {
            State.Text = "Não foi possível ler os discos. Tente o botão Ler de novo.";
        }
        else if (disks.Count == 0)
        {
            State.Text = "O Windows não informou nenhum disco.";
        }
        else
        {
            State.Visibility = Visibility.Collapsed;
            foreach (PhysicalDisk disk in disks)
            {
                string kind = disk.Kind switch
                {
                    DiskKind.Ssd => "SSD",
                    DiskKind.Hdd => "HD",
                    _ => "Tipo não informado",
                };
                string glyph = disk.Health switch
                {
                    HealthState.Healthy => Ui.Ok,
                    HealthState.Warning => Ui.Warn,
                    HealthState.AtRisk => Ui.Risk,
                    _ => Ui.Unknown,
                };
                List.Children.Add(Ui.StatusRow(glyph,
                    $"{disk.Model} · {kind} · {Format.Bytes(disk.SizeBytes)}",
                    $"{DiskHealth.Label(disk.Health)}. {DiskHealth.Explain(disk.Health)}"));
            }
        }
        RefreshButton.IsEnabled = true;
    }
}
