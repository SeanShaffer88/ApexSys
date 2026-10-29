using System.Windows;
using System.Windows.Media;

namespace HardwareLens;

public sealed class ActivityChart : FrameworkElement
{
    public List<(double? Cpu, double Memory)> Samples { get; } = [];
    public ActivityChart() { Height = 105; MinWidth = 160; }
    public void Add(LiveSample s) { Samples.Add((s.CpuPercent, s.MemoryPercent)); if(Samples.Count > 60) Samples.RemoveAt(0); InvalidateVisual(); }
    public void Clear() { Samples.Clear(); InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight-12;
        var grid = new Pen(new SolidColorBrush(Color.FromRgb(49,53,65)), 1);
        for(int i=0;i<4;i++) dc.DrawLine(grid,new Point(0,i*h/3),new Point(w,i*h/3));
        if (Samples.Count < 2) return;
        Area(dc,Samples.Select(s=>(double?)s.Memory).ToList(),w,h,Color.FromArgb(12,UiPalette.MemorySeries.R,UiPalette.MemorySeries.G,UiPalette.MemorySeries.B));
        Area(dc,Samples.Select(s=>s.Cpu).ToList(),w,h,Color.FromArgb(20,UiPalette.CpuSeries.R,UiPalette.CpuSeries.G,UiPalette.CpuSeries.B));
        Draw(dc, Samples.Select(s => s.Cpu).ToList(), w,h,UiPalette.CpuSeries);
        Draw(dc, Samples.Select(s => (double?)s.Memory).ToList(), w,h,UiPalette.MemorySeries,true);
    }
    private static void Area(DrawingContext dc,List<double?> values,double w,double h,Color color)
    {
        var fill=new SolidColorBrush(color);
        for(int i=1;i<values.Count;i++)
        {
            if(values[i-1] is not double a || values[i] is not double b || !double.IsFinite(a) || !double.IsFinite(b))continue;
            double x1=(i-1)*w/59,x2=i*w/59;
            var shape=new StreamGeometry();
            using(var path=shape.Open())
            {
                path.BeginFigure(new Point(x1,h),true,true);
                path.LineTo(new Point(x1,h-h*Math.Clamp(a,0,100)/100),true,false);
                path.LineTo(new Point(x2,h-h*Math.Clamp(b,0,100)/100),true,false);
                path.LineTo(new Point(x2,h),true,false);
            }
            shape.Freeze();dc.DrawGeometry(fill,null,shape);
        }
    }
    private static void Draw(DrawingContext dc, List<double?> values, double w, double h, Color color,bool dashed=false)
    {
        var pen = new Pen(new SolidColorBrush(color),2);
        if(dashed)pen.DashStyle=new DashStyle(new double[]{4,3},0);
        for(int i=1;i<values.Count;i++)
        {
            if (values[i-1] is not double a || values[i] is not double b || !double.IsFinite(a) || !double.IsFinite(b)) continue;
            dc.DrawLine(pen,new Point((i-1)*w/59,h-h*Math.Clamp(a,0,100)/100),new Point(i*w/59,h-h*Math.Clamp(b,0,100)/100));
        }
    }
}
