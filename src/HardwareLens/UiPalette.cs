using System.Windows.Media;

namespace HardwareLens;

public static class UiPalette
{
    public static readonly Color CpuSeries=Color.FromRgb(141,38,56);
    public static readonly Color MemorySeries=Color.FromRgb(185,190,200);
    public static SolidColorBrush CpuBrush => new(CpuSeries);
    public static SolidColorBrush MemoryBrush => new(MemorySeries);
}
