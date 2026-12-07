namespace TuneBox.Core;

// Espaço de uma unidade (C:, D:...). Name é a raiz ("C:\"), Label é o nome dado pelo usuário.
public sealed record DriveSpace(string Name, string Label, long TotalBytes, long FreeBytes)
{
    public long UsedBytes => TotalBytes - FreeBytes;
    public double UsedPercent => TotalBytes == 0 ? 0 : 100.0 * UsedBytes / TotalBytes;
}

public static class Drives
{
    // Só unidades fixas e prontas: pendrives, DVDs e unidades de rede ficam de fora,
    // porque podem demorar a responder ou nem estar conectados.
    public static IReadOnlyList<DriveSpace> ReadFixed() =>
        DriveInfo.GetDrives()
            .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
            .Select(d => new DriveSpace(d.Name, d.VolumeLabel, d.TotalSize, d.TotalFreeSpace))
            .ToList();
}
