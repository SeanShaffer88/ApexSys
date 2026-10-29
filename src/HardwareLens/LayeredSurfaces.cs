using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace HardwareLens;

public partial class MainWindow
{
    private readonly Dictionary<string,ToggleButton> overviewTiles=[];
    private string? focusedMetric;
    private TextBlock? gpuStatusBadge;
    public string? FocusedMetric => focusedMetric;
    private static LinearGradientBrush SurfaceBorder(bool active=false)
    {
        var brush=new LinearGradientBrush {StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(active ? "#F1A0AC" : "#485262"),0));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(active ? "#66505C" : "#343C4B"),0.045));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(active ? "#45404E" : "#2D3441"),1));
        brush.Freeze();return brush;
    }
    private static DropShadowEffect SurfaceShadow(bool active=false) => new() {Color=Colors.Black,Direction=270,ShadowDepth=active ? 5 : 3,BlurRadius=active ? 14 : 10,Opacity=active ? 0.3 : 0.18,RenderingBias=RenderingBias.Performance};
    private ToggleButton MetricTile(string label,Border card)
    {
        var tile=new ToggleButton {Content=card,Style=(Style)FindResource("MetricTile"),Focusable=true};
        System.Windows.Automation.AutomationProperties.SetName(tile,label+" Metrics");
        overviewTiles.Add(label,tile);
        tile.Click+=(_,_)=>SelectMetric(focusedMetric==label ? null : label);
        tile.MouseEnter+=(_,_)=> {if(focusedMetric!=label && SystemParameters.ClientAreaAnimation)tile.RenderTransform=new TranslateTransform(0,-1);};
        tile.MouseLeave+=(_,_)=>ApplyMetricFocus();
        return tile;
    }
    public void SelectMetric(string? label)
    {
        if(label is not null && !overviewTiles.ContainsKey(label))throw new ArgumentException("Unknown overview metric.",nameof(label));
        focusedMetric=label;ApplyMetricFocus();
    }
    private void ApplyMetricFocus()
    {
        foreach(var (name,tile) in overviewTiles)
        {
            bool active=name==focusedMetric;tile.IsChecked=active;
            tile.Opacity=focusedMetric is null || active ? 1 : 0.72;
            tile.RenderTransform=new TranslateTransform(0,active && SystemParameters.ClientAreaAnimation ? -1 : 0);
            var card=(Border)tile.Content;card.Background=Brush(active ? "#2B3240" : "#232A35");card.BorderBrush=SurfaceBorder(active);card.Effect=SurfaceShadow(active);
        }
    }
    private void RefreshGpuBadge()
    {
        if(gpuStatusBadge is not null)gpuStatusBadge.Text=snapshot is not null ? "Saved" : paused ? "Paused" : "Live";
    }
}
