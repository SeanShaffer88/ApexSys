using System.Windows.Media;

namespace HardwareLens;

public static class UiPalette
{
    public static readonly Color CpuSeries=Color.FromRgb(185,78,92);
    public static readonly Color MemorySeries=Color.FromRgb(166,176,198);
    public static SolidColorBrush CpuBrush => new(CpuSeries);
    public static SolidColorBrush MemoryBrush => new(MemorySeries);
}
