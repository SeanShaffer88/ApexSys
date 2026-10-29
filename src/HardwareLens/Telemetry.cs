using System.Windows;
using System.Windows.Media;

namespace HardwareLens;

public sealed record ThermalPoint(DateTimeOffset Time,float? CpuTemperature,float? GpuTemperature,float? CpuClockMHz,float? GpuClockMHz);
public static class Telemetry
{
    public static float? CpuTemperature(LiveSample s)
    {
        var available=s.Sensors.Where(x=>x.Type=="Temperature" && x.Value is >0 and <=150).ToList();
        var cpu=available.Where(x=>x.HardwareType=="Cpu").ToList();
        if(cpu.Count==0)cpu=available.Where(x=>x.Hardware.Contains("Ryzen",StringComparison.OrdinalIgnoreCase) || x.Hardware.Contains("Intel Core",StringComparison.OrdinalIgnoreCase) || x.Name.StartsWith("CPU",StringComparison.OrdinalIgnoreCase)).ToList();
        return cpu.Select(x=>x.Value).DefaultIfEmpty(null).Max();
    }
    public static ThermalPoint Point(Snapshot snapshot,string? gpu)
    {
        var s=snapshot.Sample!;var selected=GpuMetrics.Select(snapshot,gpu);
        var clocks=s.Sensors.Where(x=>x.HardwareType=="Cpu" && x.Type=="Clock" && x.Value>0 && x.Name.Contains("Core",StringComparison.OrdinalIgnoreCase) && !x.Name.Contains("Effective",StringComparison.OrdinalIgnoreCase)).Select(x=>x.Value!.Value).ToList();
        float? gpuClock=s.Sensors.FirstOrDefault(x=>x.Hardware==selected?.Name && x.Type=="Clock" && x.Name=="GPU Core")?.Value;
        return new(s.Time,CpuTemperature(s),selected?.Temperature,clocks.Count>0 ? clocks.Average() : null,gpuClock);
    }
    public static TimeSpan PollInterval(bool adaptive,bool active,bool minimized,bool benchmarking)=>TimeSpan.FromSeconds(!adaptive || benchmarking ? 2 : minimized ? 15 : active ? 2 : 5);
}
public sealed record ThermalAlert(string Device,float Temperature,int Limit);
public sealed class ThermalAlerts
{
    private readonly HashSet<string> hot=[];
    private readonly Dictionary<string,DateTimeOffset> last=[];
    public List<ThermalAlert> Evaluate(ThermalPoint point,UserSettings settings)
    {
        var result=new List<ThermalAlert>();
        if(!settings.ThermalAlerts){hot.Clear();return result;}
        void Check(string device,float? temperature,int limit)
        {
            if(temperature is not float t || !float.IsFinite(t))return;
            if(t<limit-5){hot.Remove(device);return;}
            if(t<limit || hot.Contains(device))return;
            hot.Add(device);
            if(last.TryGetValue(device,out var previous) && point.Time-previous<TimeSpan.FromMinutes(1))return;
            last[device]=point.Time;result.Add(new(device,t,limit));
        }
        Check("CPU",point.CpuTemperature,settings.CpuLimit);Check("GPU",point.GpuTemperature,settings.GpuLimit);return result;
    }
}
public sealed class HistoryChart : FrameworkElement
{
    public List<(DateTimeOffset Time,double? A,double? B)> Points { get; }=[];
    public string FirstLabel { get; set; }="CPU";
    public string SecondLabel { get; set; }="GPU";
    public string Unit { get; set; }="°C";
    public double? FixedMax { get; set; }
    public HistoryChart(){Height=160;MinWidth=150;}
    public void Add(DateTimeOffset time,double? a,double? b=null){Points.Add((time,a,b));if(Points.Count>600)Points.RemoveAt(0);InvalidateVisual();}
    protected override void OnRender(DrawingContext dc)
    {
        double left=35,right=Math.Max(40,ActualWidth-8),top=8,bottom=ActualHeight-23;
        var textBrush=new SolidColorBrush(Color.FromRgb(164,173,191));
        void Label(string text,double x,double y)=>dc.DrawText(new FormattedText(text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),10,textBrush,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(x,y));
        double max=FixedMax ?? Math.Max(60,Math.Ceiling(Points.SelectMany(p=>new[]{p.A,p.B}).Where(v=>v.HasValue && double.IsFinite(v.Value)).Select(v=>v!.Value).DefaultIfEmpty(60).Max()/10)*10+10);
        for(int i=0;i<4;i++){double y=top+(bottom-top)*i/3;dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(52,60,75)),1),new Point(left,y),new Point(right,y));Label((max*(3-i)/3).ToString("0"),0,y-6);}
        Label(Unit,0,bottom+6);
        if(Points.Count<2){Label("Waiting For Samples",left+10,top+15);return;}
        double duration=Math.Max(1,(Points[^1].Time-Points[0].Time).TotalSeconds);
        void Series(Func<(DateTimeOffset Time,double? A,double? B),double?> selector,Color color,bool dash)
        {
            var pen=new Pen(new SolidColorBrush(color),1.8);if(dash)pen.DashStyle=new DashStyle(new double[]{4,3},0);
            for(int i=1;i<Points.Count;i++)
            {
                var p=Points[i-1];var q=Points[i];if(selector(p) is not double a || selector(q) is not double b || !double.IsFinite(a) || !double.IsFinite(b))continue;
                dc.DrawLine(pen,new Point(left+(right-left)*(p.Time-Points[0].Time).TotalSeconds/duration,bottom-(bottom-top)*Math.Clamp(a/max,0,1)),new Point(left+(right-left)*(q.Time-Points[0].Time).TotalSeconds/duration,bottom-(bottom-top)*Math.Clamp(b/max,0,1)));
            }
        }
        Series(p=>p.A,UiPalette.CpuSeries,false);Series(p=>p.B,UiPalette.MemorySeries,true);
        Label(Points[0].Time.ToString("HH:mm:ss"),left,bottom+6);Label(Points[^1].Time.ToString("HH:mm:ss"),Math.Max(left,right-47),bottom+6);
    }
}
