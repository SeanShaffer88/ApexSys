using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace HardwareLens;

public sealed record DashboardEvent(DateTimeOffset Time,string Event,string Source,string Status);
public sealed class DashboardEvents
{
    private readonly List<DashboardEvent> entries=[];
    private bool? highMemory;
    public IReadOnlyList<DashboardEvent> Entries=>entries;
    public void Add(string message,string source,string status,DateTimeOffset? time=null)
    { entries.Insert(0,new(time??DateTimeOffset.Now,message,source,status));if(entries.Count>30)entries.RemoveAt(entries.Count-1); }
    public void ObserveMemory(LiveSample sample)
    {
        var percent=DashboardReadings.MemoryPercent(sample);if(percent is null)return;
        bool high=percent>=80;
        if(high && highMemory!=true)Add("Memory Above 80%","Memory","Review",sample.Time);
        else if(!high && highMemory==true)Add("Memory Below 80%","Memory","Recovered",sample.Time);
        highMemory=high;
    }
}
public static class DashboardReadings
{
    public static ThermalPoint HistoryPoint(Snapshot snapshot,string? selectedGpu)
    {
        var point=Telemetry.Point(snapshot,selectedGpu);
        var adapter=GpuMetrics.Select(snapshot,selectedGpu);
        return point with {GpuTemperature=selectedGpu is not null && adapter?.Name==selectedGpu ? adapter.Temperature : null};
    }
    public static double? Percent(double? value)=>value is double v && double.IsFinite(v) && v>=0 && v<=100 ? v : null;
    public static double? MemoryPercent(LiveSample? sample)=>sample is {MemoryTotal:>0} && sample.MemoryUsed<=sample.MemoryTotal ? sample.MemoryUsed*100d/sample.MemoryTotal : null;
    public static double? StoragePercent(LiveSample? sample)=>sample is {SystemDriveTotal:>0,SystemDriveFree:ulong free} && free<=sample.SystemDriveTotal.Value ? 100d*(sample.SystemDriveTotal.Value-free)/sample.SystemDriveTotal.Value : null;
    public static double? GpuPower(LiveSample? sample,string? gpu)=>sample?.Sensors.FirstOrDefault(s=>s.Hardware==gpu && s.Type=="Power" && s.Value is float v && float.IsFinite(v) && v>=0)?.Value;
}

public partial class MainWindow
{
    private Grid? dashboardFrame;
    private readonly Dictionary<string,(TextBlock Value,TextBlock Hint,ProgressBar Bar)> dashboardCards=[];
    private readonly Dictionary<Button,string[]> dashboardNavigation=[];
    private readonly Dictionary<string,(TextBlock Value,ProgressBar Bar)> dashboardResources=[];
    private readonly DashboardEvents dashboardEvents=new();
    private readonly List<(TextBlock Time,TextBlock Event,TextBlock Source,TextBlock Status)> dashboardEventRows=[];
    private DashboardTemperatureChart? dashboardChart;
    private TextBlock? dashboardMode,dashboardAttention,dashboardAttentionDetail,dashboardSubtitle,dashboardCadence;
    private Button? dashboardAttentionButton;
    private PagedComboBox? dashboardRange;
    private int dashboardRangeSeconds=60;
    public IReadOnlyList<DashboardEvent> RecentDashboardEvents=>dashboardEvents.Entries;
    public IReadOnlyList<(DateTimeOffset Time,double? Cpu,double? Gpu)> DashboardPoints=>dashboardChart?.Points ?? [];
    public string[] DashboardMetricKeys=>dashboardCards.Keys.ToArray();
    public string DashboardMode=>dashboardMode?.Text??"";
    public string DashboardAttentionText=>(dashboardAttention?.Text??"")+" "+(dashboardAttentionDetail?.Text??"");
    private static Border DashboardPanel(UIElement child)=>new(){Background=Brush("#191B20"),BorderBrush=Brush("#2C3039"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Padding=new Thickness(14),Child=child};
    private void AddDashboardEvent(string message,string source,string status)
    {if(IsSimulation)return;dashboardEvents.Add(message,source,status);UpdateDashboardOverview();}
    public void SaveReportTo(string path)
    {
        var report=ReportSnapshot();Reports.Save(settings.RedactReports ? SnapshotTools.Redact(report) : report,path);
        AddDashboardEvent("Report Saved",IsSnapshot ? "Snapshot" : "Manual","Complete");
    }
    private void RestoreDashboardNavigation()
    {
        Navigation.Children.Clear();dashboardNavigation.Clear();Navigation.Columns=5;
        var overview=ShellButton("Overview",()=>SelectCategory("Overview"));Navigation.Children.Add(overview);dashboardNavigation[overview]=["Overview"];
        void Group(string title,IEnumerable<string> views)
        {
            var button=ShellButton(title,()=>{});button.FontSize=12;button.Padding=new Thickness(8,6,8,6);
            button.Click+=(_,_)=>{var menu=new ContextMenu {Background=Brush("#191B20"),Foreground=Brushes.White};foreach(var view in views){string selected=view;var item=new MenuItem {Header=UiLabels.Header(view)};item.Click+=(_,_)=>SelectCategory(selected);menu.Items.Add(item);}button.ContextMenu=menu;menu.PlacementTarget=button;menu.IsOpen=true;};Navigation.Children.Add(button);dashboardNavigation[button]=views.ToArray();
        }
        overview.FontSize=12;overview.Padding=new Thickness(8,6,8,6);
        Group("Hardware",Inventory.Names.Where(n=>n is not "Overview" and not "Sensors" and not "Benchmark"));
        Group("Telemetry",new[]{"Usage","Thermal History","CPU Activity","Sensors","Drive Health","Battery Health"});
        Group("Benchmarks",new[]{"Benchmark","Compare Benchmarks"});
        Group("Reports And Tools",new[]{"Compare Snapshots","Settings","Sensor Setup"});
        UpdateDashboardNavigation();
    }
    private void UpdateDashboardNavigation()
    {
        foreach(var (button,views) in dashboardNavigation)
        {
            bool active=views.Contains(category);button.Background=Brush(active ? "#681824" : "#101114");button.BorderBrush=Brush(active ? "#B83C58" : "#2C3039");
            System.Windows.Automation.AutomationProperties.SetName(button,button.Content+(active ? " · Selected" : ""));
        }
    }
    private void RenderDashboardOverview()
    {
        dashboardCards.Clear();dashboardResources.Clear();dashboardEventRows.Clear();overviewTiles.Clear();
        dashboardFrame=new Grid {Height=Math.Max(300,ContentHost.ActualHeight)};
        foreach(var height in new[]{GridLength.Auto,new GridLength(8),new GridLength(112),new GridLength(8),new GridLength(1,GridUnitType.Star)})dashboardFrame.RowDefinitions.Add(new(){Height=height});
        var heading=new Grid {Margin=new Thickness(0,0,0,7)};heading.ColumnDefinitions.Add(new());heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var title=new StackPanel();title.Children.Add(Text("System Overview",24));dashboardSubtitle=BoundedText("",12);dashboardSubtitle.Foreground=Brush("#BBC0CB");title.Children.Add(dashboardSubtitle);heading.Children.Add(title);
        dashboardMode=Text("",11);var badge=new Border {BorderBrush=Brush("#8D2638"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Padding=new Thickness(10,5,10,5),VerticalAlignment=VerticalAlignment.Center,Child=dashboardMode};Grid.SetColumn(badge,1);heading.Children.Add(badge);dashboardFrame.Children.Add(heading);
        var cards=new UniformGrid {Columns=4};Grid.SetRow(cards,2);int index=0;
        foreach(var key in new[]{"CPU","CPU Temperature","Memory","GPU"})
        {
            var stack=new Grid();foreach(var height in new[]{new GridLength(20),new GridLength(33),new GridLength(23),new GridLength(8)})stack.RowDefinitions.Add(new(){Height=height});
            stack.Children.Add(Text(key=="CPU" ? "CPU Usage" : key=="GPU" ? "GPU Usage" : key,12,"#CFD2DC"));
            var value=BoundedText("Unavailable",24);value.FontWeight=FontWeights.SemiBold;Grid.SetRow(value,1);stack.Children.Add(value);
            var hint=BoundedText("Reading Hardware…",10);hint.Foreground=Brush("#BBC0CB");Grid.SetRow(hint,2);stack.Children.Add(hint);
            var bar=new ProgressBar {Height=5,Maximum=100,Foreground=UiPalette.CpuBrush,Background=Brush("#30343D")};Grid.SetRow(bar,3);stack.Children.Add(bar);
            var panel=DashboardPanel(stack);panel.Padding=new Thickness(13,10,13,10);panel.Margin=new Thickness(index++==0 ? 0 : 4,0,index==4 ? 0 : 4,0);cards.Children.Add(MetricTile(key,panel));dashboardCards[key]=(value,hint,bar);
        }dashboardFrame.Children.Add(cards);
        var lower=new Grid();lower.ColumnDefinitions.Add(new(){Width=new GridLength(70,GridUnitType.Star)});lower.ColumnDefinitions.Add(new(){Width=new GridLength(8)});lower.ColumnDefinitions.Add(new(){Width=new GridLength(30,GridUnitType.Star)});Grid.SetRow(lower,4);dashboardFrame.Children.Add(lower);
        var left=new Grid();left.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});left.RowDefinitions.Add(new(){Height=new GridLength(8)});left.RowDefinitions.Add(new(){Height=new GridLength(140)});lower.Children.Add(left);
        var history=new Grid();history.RowDefinitions.Add(new(){Height=new GridLength(32)});history.RowDefinitions.Add(new());history.RowDefinitions.Add(new(){Height=new GridLength(20)});
        var historyHeading=new DockPanel();dashboardRange=new PagedComboBox {MinWidth=140,Width=140,Padding=new Thickness(8,3,8,3),Margin=new Thickness(4,0,0,0)};foreach(string label in new[]{"Last 60 Seconds","Last 5 Minutes","Retained History"})dashboardRange.Items.Add(label);dashboardRange.SelectedIndex=dashboardRangeSeconds==60 ? 0 : dashboardRangeSeconds==300 ? 1 : 2;System.Windows.Automation.AutomationProperties.SetName(dashboardRange,"Temperature History Range");dashboardRange.SelectionChanged+=(_,_)=>{dashboardRangeSeconds=dashboardRange.SelectedIndex==0 ? 60 : dashboardRange.SelectedIndex==1 ? 300 : int.MaxValue;UpdateDashboardOverview();};DockPanel.SetDock(dashboardRange,Dock.Right);historyHeading.Children.Add(dashboardRange);historyHeading.Children.Add(Text("Temperature History",17));history.Children.Add(historyHeading);
        dashboardChart=new DashboardTemperatureChart();Grid.SetRow(dashboardChart,1);history.Children.Add(dashboardChart);
        var legend=new StackPanel {Orientation=Orientation.Horizontal};void Legend(string label,Brush brush,bool dashed){var line=new System.Windows.Shapes.Line {X1=0,X2=16,Y1=4,Y2=4,Width=20,Height=8,Stroke=brush,StrokeThickness=2,VerticalAlignment=VerticalAlignment.Center};if(dashed)line.StrokeDashArray=new([4,3]);legend.Children.Add(line);legend.Children.Add(Text(label+"    ",11,"#CFD2DC"));}Legend("CPU",UiPalette.CpuBrush,false);Legend("GPU",UiPalette.MemoryBrush,true);Grid.SetRow(legend,2);history.Children.Add(legend);left.Children.Add(DashboardPanel(history));
        var events=new Grid();events.RowDefinitions.Add(new(){Height=new GridLength(25)});events.RowDefinitions.Add(new(){Height=new GridLength(20)});for(int i=0;i<3;i++)events.RowDefinitions.Add(new(){Height=new GridLength(21)});events.Children.Add(Text("Recent Events",16));
        Grid EventRow(int row){var grid=new Grid {Margin=new Thickness(0,0,0,1)};foreach(double weight in new[]{1d,2.8,1.2,1.1})grid.ColumnDefinitions.Add(new(){Width=new GridLength(weight,GridUnitType.Star)});Grid.SetRow(grid,row);events.Children.Add(grid);return grid;}
        void Cell(Grid row,TextBlock text,int col){Grid.SetColumn(text,col);row.Children.Add(text);}var labels=EventRow(1);int col=0;foreach(string label in new[]{"Time","Event","Source","Status"})Cell(labels,Text(label,10,"#A9AFBE"),col++);
        for(int i=0;i<3;i++){var row=EventRow(i+2);var cells=Enumerable.Range(0,4).Select(_=>BoundedText("",11)).ToArray();for(int c=0;c<4;c++)Cell(row,cells[c],c);dashboardEventRows.Add((cells[0],cells[1],cells[2],cells[3]));}var eventsPanel=DashboardPanel(events);eventsPanel.Padding=new Thickness(14,9,14,9);Grid.SetRow(eventsPanel,2);left.Children.Add(eventsPanel);
        var resources=new Grid();resources.RowDefinitions.Add(new(){Height=new GridLength(30)});for(int i=0;i<4;i++)resources.RowDefinitions.Add(new(){Height=new GridLength(32)});resources.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});resources.RowDefinitions.Add(new(){Height=GridLength.Auto});resources.Children.Add(Text("Resource Usage",17));int r=1;
        foreach(string key in new[]{"CPU","GPU","Memory","System Drive"}){var stack=new Grid();stack.ColumnDefinitions.Add(new());stack.ColumnDefinitions.Add(new(){Width=GridLength.Auto});stack.RowDefinitions.Add(new(){Height=new GridLength(24)});stack.RowDefinitions.Add(new(){Height=new GridLength(8)});stack.Children.Add(Text(key,12));var value=Text("Unavailable",12);Grid.SetColumn(value,1);stack.Children.Add(value);var bar=new ProgressBar {Height=5,Foreground=UiPalette.CpuBrush,Background=Brush("#30343D"),Maximum=100};Grid.SetRow(bar,1);Grid.SetColumnSpan(bar,2);stack.Children.Add(bar);Grid.SetRow(stack,r++);resources.Children.Add(stack);dashboardResources[key]=(value,bar);}
        var attention=new StackPanel {Margin=new Thickness(0,10,0,0)};attention.Children.Add(new Border {Height=1,Background=Brush("#343844"),Margin=new Thickness(0,0,0,10)});attention.Children.Add(Text("Attention",16));dashboardAttention=Text("",13);dashboardAttention.Margin=new Thickness(0,8,0,4);attention.Children.Add(dashboardAttention);dashboardAttentionDetail=Text("",11,"#BBC0CB");attention.Children.Add(dashboardAttentionDetail);dashboardAttentionButton=new Button {Content="View Memory Details",Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,9,0,0),HorizontalAlignment=HorizontalAlignment.Left,FontSize=11};dashboardAttentionButton.Click+=(_,_)=>SelectCategory(dashboardAttentionButton.Tag?.ToString()??"Memory");attention.Children.Add(dashboardAttentionButton);dashboardCadence=Text("",10,"#A9AFBE");dashboardCadence.Margin=new Thickness(0,10,0,0);attention.Children.Add(dashboardCadence);Grid.SetRow(attention,6);resources.Children.Add(attention);var side=DashboardPanel(resources);Grid.SetColumn(side,2);lower.Children.Add(side);
        Body.Children.Add(dashboardFrame);UpdateDashboardOverview();ApplyMetricFocus();
    }
    private List<(DateTimeOffset Time,double? Cpu,double? Gpu)> DashboardHistory()
    {
        if(Current?.Sample is not { } current)return [];
        IEnumerable<LiveSample> samples=IsSnapshot ? [current] : telemetrySamples.Where(s=>s.Time<=current.Time && (current.Time-s.Time).TotalSeconds<=dashboardRangeSeconds);
        return samples.Select(s=>{var point=DashboardReadings.HistoryPoint(new Snapshot {Sample=s,Categories=Current.Categories},GpuMetrics.Select(Current,settings.SelectedGpu)?.Name);return(s.Time,ConvertTemperature(point.CpuTemperature),ConvertTemperature(point.GpuTemperature));}).ToList();
    }
    private void UpdateDashboardOverview()
    {
        if(dashboardFrame is null || IsSimulation || category!="Overview" || !string.IsNullOrWhiteSpace(SearchBox.Text))return;
        var sample=Current?.Sample;var point=sample is null ? null : Telemetry.Point(Current!,settings.SelectedGpu);var gpu=Current is null ? null : GpuMetrics.Select(Current,settings.SelectedGpu);
        double? cpu=DashboardReadings.Percent(sample?.CpuPercent),memory=DashboardReadings.MemoryPercent(sample),gpuLoad=DashboardReadings.Percent(gpu?.Usage),storage=DashboardReadings.StoragePercent(sample);
        string F(double? value,string unit,string format="0")=>value is double v && double.IsFinite(v) ? v.ToString(format)+unit : "Unavailable";
        var history=DashboardHistory();double? peak=history.Select(p=>p.Cpu).Where(v=>v.HasValue).DefaultIfEmpty(null).Max();string unit=fahrenheit ? " °F" : " °C";
        void Card(string key,string value,string hint,double? load){var fields=dashboardCards[key];fields.Value.Text=value;fields.Value.ToolTip=value;fields.Hint.Text=hint;fields.Hint.ToolTip=hint;fields.Bar.Value=load??0;fields.Bar.Visibility=load.HasValue ? Visibility.Visible : Visibility.Hidden;}
        Card("CPU",F(cpu,"%"),First("Processor")+" · "+F(point?.CpuClockMHz/1000," GHz","0.00"),cpu);
        Card("CPU Temperature",F(ConvertTemperature(point?.CpuTemperature),unit,"0.#"),"Peak "+F(peak,unit,"0.#")+" · Selected History",point?.CpuTemperature is float temp ? temp/1.5 : null);
        Card("Memory",memory.HasValue ? $"{sample!.MemoryUsed/1073741824d:0.0} / {sample.MemoryTotal/1073741824d:0.0} GB" : "Unavailable",F(memory,"% In Use"),memory);
        Card("GPU",F(gpuLoad,"%"),(gpu?.Name??First("Graphics"))+" · "+F(ConvertTemperature(gpu?.Temperature),unit,"0.#")+" · "+F(DashboardReadings.GpuPower(sample,gpu?.Name)," W"),gpuLoad);
        foreach(var (key,value) in new[]{("CPU",cpu),("GPU",gpuLoad),("Memory",memory),("System Drive",storage)}){var fields=dashboardResources[key];fields.Value.Text=F(value,"%");fields.Bar.Value=value??0;fields.Bar.Visibility=value.HasValue ? Visibility.Visible : Visibility.Hidden;}
        dashboardMode!.Text=IsSnapshot ? "Saved Snapshot · Frozen" : paused ? "Monitoring Paused" : "Live Monitoring";
        dashboardSubtitle!.Text=(Current?.Machine??"")+" · "+First("Operating system");dashboardSubtitle.ToolTip=dashboardSubtitle.Text;
        bool high=memory>=80,missing=point?.CpuTemperature is null || gpu?.Temperature is null;
        dashboardAttention!.Text=memory is null ? "Memory Reading Is Unavailable" : high ? "Memory Usage Is Elevated" : missing ? "Some Sensors Are Unavailable" : "No Resource Alerts";dashboardAttention.Foreground=Brush(memory is null || high || missing ? "#E4B956" : "#CFD2DC");
        dashboardAttentionDetail!.Text=memory is null ? "A Valid Memory Total And Used Reading Are Required." : high ? $"{sample!.MemoryUsed/1073741824d:0.0} GB Of {sample.MemoryTotal/1073741824d:0.0} GB In Use" : missing ? "Hardware And Permissions Determine Sensor Availability." : "Memory Usage Is Below 80%.";
        dashboardAttentionButton!.Tag=memory is null || high || !missing ? "Memory" : "Sensor Setup";dashboardAttentionButton.Content=memory is null || high || !missing ? "View Memory Details" : "Open Sensor Setup";dashboardAttentionButton.IsEnabled=!IsSnapshot || memory is null || high || !missing;
        dashboardCadence!.Text=IsSnapshot ? "Captured "+sample?.Time.ToString("HH:mm:ss") : paused ? "Readings Frozen While Paused" : $"Refresh Every {timer.Interval.TotalSeconds:0}s · {(settings.AdaptivePolling ? "Adaptive Polling" : "Fixed Polling")}";
        dashboardChart!.EndLabel=IsSnapshot ? "Captured" : paused ? "Paused" : "Now";dashboardChart.Unit=fahrenheit ? "°F" : "°C";dashboardChart.Points=history;dashboardChart.InvalidateVisual();
        var entries=IsSnapshot ? new[]{new DashboardEvent(Current!.CapturedAt,"Saved Snapshot Readings","Snapshot","Frozen")} : dashboardEvents.Entries.Take(3).ToArray();
        for(int i=0;i<3;i++){var row=dashboardEventRows[i];var entry=entries.ElementAtOrDefault(i);row.Time.Text=entry?.Time.ToString("HH:mm:ss")??"";row.Event.Text=entry?.Event??"";row.Source.Text=entry?.Source??"";row.Status.Text=entry?.Status??"";row.Status.Foreground=Brush(entry?.Status=="Review" ? "#E4B956" : "#AFC8B6");}
    }
}

public sealed class DashboardTemperatureChart:FrameworkElement
{
    public IReadOnlyList<(DateTimeOffset Time,double? Cpu,double? Gpu)> Points {get;set;}=[];
    public string Unit {get;set;}="°C";
    public string EndLabel {get;set;}="Now";
    protected override void OnRender(DrawingContext dc)
    {
        double left=35,right=Math.Max(40,ActualWidth-10),top=15,bottom=Math.Max(top+1,ActualHeight-23);double max=Math.Max(Unit=="°F" ? 212 : 100,Math.Ceiling(Points.SelectMany(p=>new[]{p.Cpu,p.Gpu}).Where(v=>v is double d && double.IsFinite(d)).Select(v=>v!.Value).DefaultIfEmpty(0).Max()/20)*20);
        void Label(string value,double x,double y)=>dc.DrawText(new FormattedText(value,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),10,Brushes.LightGray,VisualTreeHelper.GetDpi(this).PixelsPerDip),new(x,y));
        for(int i=0;i<=4;i++){double y=top+(bottom-top)*i/4;dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(48,52,61)),1),new(left,y),new(right,y));Label((max*(4-i)/4).ToString("0"),0,y-7);}Label(Unit,0,0);
        if(Points.Count<2){Label(Points.Count==1 ? EndLabel=="Captured" ? "Saved Snapshot · One Frozen Reading" : "One Sample · Waiting For History" : "Waiting For Hardware Samples",left+10,top+20);return;}
        var start=Points[0].Time;double duration=Math.Max(1,(Points[^1].Time-start).TotalSeconds);
        void Series(Func<(DateTimeOffset Time,double? Cpu,double? Gpu),double?> selector,bool dashed){var pen=new Pen(dashed ? UiPalette.MemoryBrush : UiPalette.CpuBrush,1.8);if(dashed)pen.DashStyle=new DashStyle([4,3],0);for(int i=1;i<Points.Count;i++){var a=Points[i-1];var b=Points[i];if(selector(a) is not double av || selector(b) is not double bv || !double.IsFinite(av) || !double.IsFinite(bv))continue;dc.DrawLine(pen,new(left+(right-left)*(a.Time-start).TotalSeconds/duration,bottom-(bottom-top)*Math.Clamp(av/max,0,1)),new(left+(right-left)*(b.Time-start).TotalSeconds/duration,bottom-(bottom-top)*Math.Clamp(bv/max,0,1)));}}
        Series(p=>p.Cpu,false);Series(p=>p.Gpu,true);for(int i=0;i<=4;i++){double x=left+(right-left)*i/4;Label(i==4 ? EndLabel : $"−{duration*(4-i)/4:0}s",Math.Min(x,right-26),bottom+6);}
    }
}
