using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace HardwareLens;
public partial class MainWindow
{
    public static readonly string[] SimulationTabs=["System Overview","CPU Inspector","GPU & Graphics","Memory & Storage","Telemetry","Benchmarks","Stress"];
    private SimulationEngine? simulation;
    private readonly DispatcherTimer simulationTimer=new(){Interval=TimeSpan.FromMilliseconds(120)};
    private readonly SimulationAudio simulationAudio=new();
    private string simulationTab="System Overview",comparisonFilter="All";
    private bool simulationReducedMotion=!SystemParameters.ClientAreaAnimation,simulationEvents,simulationFan,simulationOled,simulationObsidian=true,simulationWarned;
    private readonly Dictionary<string,TextBlock> simulationLabels=[];
    private readonly List<ProgressBar> simulationGauges=[];
    private readonly List<SimulationChart> simulationCharts=[];
    private Canvas? simulationCanvas;
    private ProgressBar? phaseProgress,overallProgress;
    private StackPanel? comparisonPanel;
    private DateTime noticeExpires;
    private string simulationNotice="";
    private int savedSimulationTick=-1;
    public bool IsSimulation=>simulation is not null;
    public SimulationEngine? Simulation=>simulation;
    public bool SimulationTimerActive=>simulationTimer.IsEnabled;
    public bool SimulationSoundActive=>simulationAudio.HasBuffer;
    private void ExitSimulationClick(object sender,RoutedEventArgs e)=>ExitSimulation();
    private void InitializeSimulation()
    {
        var button=SimulationButton("◇    Simulation Lab",EnterSimulation);button.HorizontalContentAlignment=HorizontalAlignment.Left;SecondaryNavigation.Children.Add(button);
        simulationTimer.Tick+=(_,_)=>TickSimulation();Closed+=(_,_)=>{simulationTimer.Stop();simulation?.Dispose();simulationAudio.Dispose();};
    }
    public void EnterSimulation()
    {
        if(benchmarkRunning){StatusLabel.Text="Cancel the real benchmark before entering Simulation.";return;}
        simulationNotice="";noticeExpires=DateTime.MinValue;simulation ??=new();category="Simulation Lab";timer.Stop();simulationTimer.Start();Render();
    }
    public void ExitSimulation()
    {
        simulationTimer.Stop();simulation?.Dispose();simulation=null;simulationNotice="";noticeExpires=DateTime.MinValue;RestoreLiveNavigation();simulationAudio.Stop();simulationCanvas=null;simulationGauges.Clear();simulationCharts.Clear();simulationLabels.Clear();
        SimulationBanner.Visibility=Visibility.Collapsed;category="Overview";MachineLabel.Text=Current?.Machine.ToUpperInvariant()+" / System Information";OpenButton.IsEnabled=true;ExportButton.IsEnabled=Current is not null;LiveButton.Visibility=IsSnapshot ? Visibility.Visible : Visibility.Collapsed;
        RestoreSourceStatus();if(!closing)timer.Start();Render();
    }
    public void SelectSimulationTab(string tab){if(!SimulationTabs.Contains(tab))throw new ArgumentException("Unknown simulation tab.");simulationTab=tab;ResetSharedPaging();RenderSimulation();}
    private void RenderSimulation()
    {
        if(simulation is null)return;
        BeginSharedContent();Body.Children.Clear();simulationLabels.Clear();simulationCharts.Clear();simulationGauges.Clear();simulationCanvas=null;comparisonPanel=null;phaseProgress=null;overallProgress=null;
        PageTitle.Text="Simulation Lab";PageSubtitle.Text="Fictional 8C / 16T profile · illustrative indices · no real hardware workload";PageSubtitle.Visibility=Visibility.Visible;PageActions.Visibility=Visibility.Collapsed;SearchRow.Visibility=Visibility.Collapsed;
        OpenButton.IsEnabled=false;ExportButton.IsEnabled=true;LiveButton.Visibility=Visibility.Collapsed;MachineLabel.Text=SimulationEngine.Mode;SimulationBanner.Visibility=Visibility.Visible;
        foreach(var button in navigation.Values){button.Background=Brush("#08080A");button.Foreground=Brush("#FFFFFF");}
        var tabs=new UniformGrid {Columns=7};Navigation.Children.Clear();foreach(string name in SimulationTabs){string selected=name;var tab=SimulationButton(name,()=>SelectSimulationTab(selected));if(name==simulationTab)tab.Background=Brush("#761C29");tabs.Children.Add(tab);}Navigation.Children.Add(tabs);Navigation.Columns=1;
        var options=new WrapPanel();SharedModeControls.Children.Clear();void Toggle(string title,bool initial,Action<bool> change){var box=new CheckBox {Content=title,IsChecked=initial,Foreground=Brush("#FFFFFF"),FontSize=11,Margin=new Thickness(0,3,10,7)};box.Click+=(_,_)=>change(box.IsChecked==true);options.Children.Add(box);}
        Toggle("Reduced Motion",simulationReducedMotion,v=>{simulationReducedMotion=v;RefreshSimulation();});Toggle("Events",simulationEvents,v=>{simulationEvents=v;if(!v)simulationAudio.Stop();});Toggle("Fan",simulationFan,v=>{simulationFan=v;UpdateSimulationAudio();});Toggle("Obsidian",simulationObsidian,v=>{simulationObsidian=v;RenderSimulation();});Toggle("OLED",simulationOled,v=>{simulationOled=v;RenderSimulation();});SharedModeControls.Children.Add(options);
        switch(simulationTab)
        {
            case "System Overview":RenderDenseOverview(true);break;
            case "CPU Inspector":RenderSimulationCpu();break;
            case "GPU & Graphics":RenderSimulationGpu();break;
            case "Memory & Storage":RenderSimulationMemory();break;
            case "Telemetry":AddSimulationChart("CPU Temperature", "°C",p=>p.CpuTemperature,p=>p.GpuTemperature,110,true,false);AddSimulationChart("GPU Temperature", "°C",p=>p.CpuTemperature,p=>p.GpuTemperature,110,false,true);AddSimulationChart("Package Power", "W",p=>p.CpuPowerWatts,p=>p.GpuPowerWatts,350);AddSimulationChart("Clocks", "GHz",p=>p.CpuClockGHz,p=>p.GpuClockGHz,6);Body.Children.Add(Text("120 ms logical cadence · newest 30 modeled seconds · CPU solid crimson / GPU dashed silver",11));break;
            case "Benchmarks":RenderSimulationBenchmark();break;
            case "Stress":RenderSimulationStress();break;
        }
        var exports=new WrapPanel();exports.Children.Add(SimulationButton("Save Simulation JSON",()=>SaveSimulation(false)));exports.Children.Add(SimulationButton("Save Diagnostics",()=>SaveSimulation(true)));exports.Children.Add(SimulationButton("Copy Diagnostics Text",()=>{Clipboard.SetText(simulation.DiagnosticsText());Notice("Privacy-safe modeled diagnostics copied.");}));if(simulationTab!="System Overview")Body.Children.Add(exports);RefreshSimulation();if(simulationTab!="System Overview")FinalizeSharedPaging();
    }
    private Button SimulationButton(string label,Action action){var b=new Button {Content=label,Foreground=Brush("#FFFFFF"),Padding=new Thickness(8,5,8,5),Margin=new Thickness(0,0,5,5),FontSize=11};b.Click+=(_,_)=>{try{action();}catch(Exception ex){Notice("Simulation: "+ex.Message);}};return b;}
    private TextBlock SimulationLabel(string key,double size=12){var label=Text("",size,"#FFFFFF");label.Margin=new Thickness(0,0,0,7);simulationLabels[key]=label;return label;}
    private void SimulationDetail(string title,string detail){var stack=new StackPanel();stack.Children.Add(Text(title,14,"#FFFFFF"));var text=Text(detail,12,"#D0D3DA");text.Margin=new Thickness(0,7,0,0);stack.Children.Add(text);Body.Children.Add(Panel(stack,new Thickness(0,0,0,8)));}
    private void RenderSimulationOverview()
    {
        var cards=new UniformGrid {Columns=2};foreach(string key in new[]{"CPU","GPU","Memory","Cooling"}){var stack=new StackPanel();stack.Children.Add(Text(key+" · Modeled",11));stack.Children.Add(SimulationLabel(key,13));cards.Children.Add(Panel(stack,new Thickness(0,0,7,7)));}Body.Children.Add(cards);
        AddSimulationChart("Thermal Envelope", "°C",p=>p.CpuTemperature,p=>p.GpuTemperature,110);
        Body.Children.Add(Text("Logical Processors · Eight SMT Pairs · C0 T0/T1 share Core 0",11));var grid=new UniformGrid {Columns=8};for(int i=0;i<16;i++){var stack=new StackPanel();stack.Children.Add(Text("C"+i/2+" / T"+i,10));var gauge=new ProgressBar {Maximum=100,Height=7,Foreground=Brush("#8D2638"),Background=Brush("#343844"),Margin=new Thickness(0,4,7,8)};simulationGauges.Add(gauge);stack.Children.Add(gauge);grid.Children.Add(stack);}Body.Children.Add(grid);
        SimulationDetail("Illustrative System Profile","Apex Board X · AM5-style socket · UEFI profile 1.0 · 850 W PSU · fictional Windows 11 x64 profile. Not host OS, motherboard or power detection.");
    }
    private void RenderSimulationCpu()
    {
        Body.Children.Add(Panel(SimulationLabel("CPU",14)));SimulationDetail("Fictional Zen 5-inspired CPU · 8C / 16T","Eight SMT pairs · 5.2 GHz profile boost · 52× multiplier · 1.18 V illustrative. AM5-style socket, 4 nm core / 6 nm I/O illustrative process profile. 120 W TDP / 160 W package envelope. No host affinity or instruction execution verification.");
        SimulationDetail("Illustrative Cache Hierarchy","L1: 32 KB instruction + 48 KB data / core; 64-byte lines; 8-way instruction / 12-way data; 4-cycle latency. L2: 1 MB / core, 64-byte line, 16-way, 14 cycles. L3: 32 MB shared, 64-byte line, 16-way, 45 cycles. These are model assumptions, not verified processor specifications.");
        SimulationDetail("Illustrative Instructions / Reference Facts","Profile capabilities: x86-64, SSE4.2, AVX2, AVX-512, FMA, AES. Never detected or exercised by this simulator. Vendor reference: AMD 9950X has Zen 5 and 16 cores / 32 threads; this fictional profile has 8 / 16. See exported vendor sources for identity facts only.");
    }
    private void RenderSimulationGpu()
    {
        Body.Children.Add(Panel(SimulationLabel("GPU",14)));SimulationDetail("Fictional Ada-style Graphics Profile","24 GB GDDR6X · 384-bit bus · illustrative 1,008 GB/s bandwidth · PCIe 4.0 ×16 link. Profile: 16,384 shader lanes, 512 tensor-style blocks, 128 ray-style blocks; 2.4 GHz clock. These are illustrative configuration values, not detected hardware or measured capabilities.");
        SimulationDetail("Model Boundary","NVIDIA RTX 4090 vendor reference: Ada Lovelace, 24 GB GDDR6X. The model is not a measured RTX 4090. Native WPF Canvas scenes illustrate rays and raster; they do not validate DX12, AVX, affinity, drivers or GPU kernel performance.");AddSimulationChart("GPU / CPU Power Envelope", "W",p=>p.CpuPowerWatts,p=>p.GpuPowerWatts,350);
    }
    private void RenderSimulationMemory()
    {
        Body.Children.Add(Panel(SimulationLabel("Memory",14)));SimulationDetail("Illustrative DIMM Slots / EXPO-style Profile",$"32 GB total · dual channel · A2 16 GB / B2 16 GB · A1/B1 empty. DDR5-6000 · CL30-38-38-96 · 1T · 1.35 V · modeled module temperature {Temperature(41)} / {Temperature(42)}. Timings and EXPO-style status are simulated, never read from SPD.");
        SimulationDetail("Illustrative NVMe SMART / Throughput",$"Apex NVMe 2 TB · PCIe 4.0 ×4 · NVMe 2.0. Health 99%; 12 TB written; 1,420 power-on hours; {Temperature(38)}; 0 media errors. Modeled sequential read/write 7,000 / 6,500 MB/s and random 4K 850,000 / 700,000 IOPS. No disk writes or benchmark I/O are performed.");
    }
    private void AddSimulationChart(string title,string unit,Func<SimulationTelemetry,double> a,Func<SimulationTelemetry,double> b,double maximum,bool first=true,bool second=true)
    {
        if(unit=="°C"){var rawA=a;var rawB=b;a=p=>DisplayTemperatureValue(rawA(p));b=p=>DisplayTemperatureValue(rawB(p));unit=TemperatureUnit;maximum=DisplayTemperatureValue(maximum);}
        var stack=new StackPanel();stack.Children.Add(Text(title+" · "+(first && second ? "CPU solid crimson / GPU dashed silver" : first ? "CPU solid crimson" : "GPU dashed silver"),11));var chart=new SimulationChart {Unit=unit,First=a,Second=b,ShowFirst=first,ShowSecond=second,Maximum=maximum,Height=105,Margin=new Thickness(0,4,0,8)};simulationCharts.Add(chart);stack.Children.Add(chart);Body.Children.Add(stack);
    }
    private void RenderSimulationBenchmark()
    {
        var actions=new WrapPanel();actions.Children.Add(SimulationButton("Run Five Phases",()=>StartSimulation(false)));actions.Children.Add(SimulationButton("Cancel",CancelSimulation));Body.Children.Add(actions);
        Body.Children.Add(SimulationLabel("Phase"));phaseProgress=SimulationProgress();Body.Children.Add(phaseProgress);Body.Children.Add(SimulationLabel("Overall"));overallProgress=SimulationProgress();Body.Children.Add(overallProgress);Body.Children.Add(SimulationLabel("Checklist",11));
        simulationCanvas=new Canvas {Height=85,ClipToBounds=true,Background=Brush(simulationOled ? "#000000" : simulationObsidian ? "#08080A" : "#101012"),Margin=new Thickness(0,5,0,7)};System.Windows.Automation.AutomationProperties.SetName(simulationCanvas,"Illustrative native scene, no measured rendering workload");Body.Children.Add(simulationCanvas);
        var console=SimulationLabel("Console",11);console.FontFamily=new FontFamily("Consolas");console.MaxHeight=72;Body.Children.Add(console);Body.Children.Add(SimulationLabel("Summary"));
        var filter=Picker(new object[]{"All","CPU","GPU","Memory"},comparisonFilter);filter.SelectionChanged+=(_,_)=>{comparisonFilter=filter.SelectedItem?.ToString() ?? "All";RenderComparisonBars();};Body.Children.Add(filter);comparisonPanel=new StackPanel();Body.Children.Add(comparisonPanel);RenderComparisonBars();
    }
    private ProgressBar SimulationProgress()=>new(){Maximum=1,Height=6,Foreground=Brush("#8D2638"),Background=Brush("#343844"),Margin=new Thickness(0,0,0,7)};
    private void RenderComparisonBars()
    {
        if(comparisonPanel is null || simulation is null)return;comparisonPanel.Children.Clear();var run=simulation.Export();
        foreach(string group in SimulationEngine.ComparisonGroups(comparisonFilter))
        {
            double value=group=="CPU" ? run.CpuIndex : group=="GPU" ? run.GpuIndex : run.MemoryIndex;comparisonPanel.Children.Add(Text(group+" · invented comparison coefficients",11));
            foreach((string name,double coefficient) in new[]{("Illustrative A",0.8),("Apex modeled",1.0),("Illustrative B",1.2)})
            {var row=new DockPanel();var label=Text($"{name} · {value*coefficient:0.0}",11);label.Width=155;DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);row.Children.Add(new ProgressBar {Maximum=250,Value=value*coefficient,Height=6,Foreground=Brush("#761C29"),Background=Brush("#343844"),Margin=new Thickness(0,7,0,7)});comparisonPanel.Children.Add(row);}
        }
        comparisonPanel.Children.Add(Text(SimulationEngine.Methodology,11,"#D0D3DA"));
    }
    private void RenderSimulationStress()
    {
        var actions=new WrapPanel();actions.Children.Add(SimulationButton("Start Simulated Stress",()=>StartSimulation(true)));actions.Children.Add(SimulationButton("Abort",CancelSimulation));actions.Children.Add(SimulationButton("Reset Cutoff",ResetSimulation));Body.Children.Add(actions);Body.Children.Add(Panel(SimulationLabel("Stress",14)));AddSimulationChart("Stress Thermal Envelope", "°C",p=>p.CpuTemperature,p=>p.GpuTemperature,110);Body.Children.Add(SimulationLabel("Warning",13));SimulationDetail("Modeled Safety Controller",$"Warning at {Temperature(85)}; exact {Temperature(93.5f)} cutoff latches until Reset Cutoff. No real CPU/GPU stress workload. Benchmarks and stress cannot run simultaneously; abort the active run before starting the other mode.");
    }
    private void Notice(string text){simulationNotice=text.Length>150 ? text[..150] : text;noticeExpires=DateTime.UtcNow.AddSeconds(6);StatusLabel.Text=simulationNotice;}
    private void StartSimulation(bool stress)
    {
        if(simulation is null)return;if(simulation.Running){Notice("A modeled run is active. Cancel / Abort it before starting another.");return;}simulation.Start(stress);savedSimulationTick=-1;simulationWarned=false;if(simulationEvents && !App.SelfTest)simulationAudio.Play(false);else UpdateSimulationAudio();RefreshSimulation();
    }
    private void CancelSimulation(){simulation?.Cancel();simulationAudio.Stop();Notice("Modeled run cancelled; partial results retained.");RefreshSimulation();}
    public void ResetSimulation(){simulationAudio.Stop();simulation?.Reset();savedSimulationTick=-1;simulationWarned=false;Notice("Simulation model reset.");RefreshSimulation();}
    private void UpdateSimulationAudio(){if(simulationFan && simulation?.Running==true && !App.SelfTest)simulationAudio.Play(true);else simulationAudio.Stop();}
    private void TickSimulation()
    {
        if(simulation is null)return;bool running=simulation.Running;simulation.Advance();
        if(simulation.Running && simulation.State.Tick>=2 && simulationFan && !simulationAudio.IsLooping && !App.SelfTest)simulationAudio.Play(true);
        if(simulation.ThermalWarning && !simulationWarned){simulationWarned=true;Notice($"Thermal warning: modeled CPU passed {Temperature(85)}; cutoff is {Temperature(93.5f)}.");}
        if(running && !simulation.Running){simulationAudio.Stop();if(simulationEvents && !App.SelfTest)simulationAudio.Play(false);Notice(simulation.State.Cutoff ? $"Safety cutoff latched at {Temperature(93.5f)}. Reset required." : "Five modeled phases completed.");if(savedSimulationTick!=simulation.State.Tick){try{SimulationEngine.SaveHistory(simulation.Export());savedSimulationTick=simulation.State.Tick;}catch(Exception ex){Notice("Simulation history: "+ex.Message);}}RenderComparisonBars();}
        RefreshSimulation();
    }
    private string SimulationDisplayStatus=>simulation?.State.Cutoff==true ? "Safety Cutoff · "+Temperature(93.5f) : simulation?.Status??"Idle";
    public void RefreshSimulation()
    {
        if(simulation is null)return;var s=simulation.State;var run=simulation.Export();void Label(string key,string text){if(simulationLabels.TryGetValue(key,out var label))label.Text=text;}
        Label("CPU",$"{s.CpuUsage:0}% · {Temperature((float)s.Temperature)} · {s.ClockGHz:0.00} GHz\n{s.CpuPowerWatts:0} W · {s.Multiplier:0.0}× · {s.Voltage:0.00} V");Label("GPU",$"{s.GpuUsage:0}% · {Temperature((float)s.GpuTemperature)} · {s.GpuClockGHz:0.00} GHz\n{s.GpuPowerWatts:0} W · VRAM {s.VramGB:0.0}/24 GB");Label("Memory",$"RAM {s.RamUsedGB:0.0}/32 GB · DDR5-6000\nPSU {s.PsuWatts:0}/850 W · {s.PsuWatts/8.5:0}% modeled load");Label("Cooling",$"Fan {s.FanRpm} RPM · Pump {s.PumpRpm} RPM\nPeaks CPU {Temperature((float)run.PeakCpuTemperature)} / GPU {Temperature((float)run.PeakGpuTemperature)}");
        Label("Phase",simulation.Stress ? "Stress mode selected; benchmark phases are idle." : $"{SimulationDisplayStatus} · phase {simulation.PhaseIndex+1}/5 · {simulation.PhaseProgress:P0}");Label("Overall",$"Overall {simulation.OverallProgress:P0} · {simulation.ElapsedSeconds:0.00} modeled seconds");if(phaseProgress is not null)phaseProgress.Value=simulation.Stress ? 0 : simulation.PhaseProgress;if(overallProgress is not null)overallProgress.Value=simulation.OverallProgress;
        Label("Checklist",simulation.Stress ? "Benchmark checklist idle while the stress profile is selected." : string.Join("  ·  ",SimulationEngine.PhaseNames.Select((p,i)=>(run.Results.Count>i ? "✓ " : simulation.PhaseIndex==i && simulation.Running ? "● " : "○ ")+p)));
        Label("Console","Canonical Model Log (°C)\n"+string.Join("\n",simulation.Console.TakeLast(4)));Label("Summary",$"{SimulationDisplayStatus} · CPU {run.CpuIndex:0.0} · GPU {run.GpuIndex:0.0} · Memory {run.MemoryIndex:0.0} · Storage {run.StorageIndex:0.0}\nComposite {run.CompositeIndex:0.0} · peaks CPU {Temperature((float)run.PeakCpuTemperature)} / GPU {Temperature((float)run.PeakGpuTemperature)} · {run.PeakPowerWatts:0} W");
        Label("Stress",$"{SimulationDisplayStatus} · {simulation.ElapsedSeconds:0.00} modeled seconds\nCPU {Temperature((float)s.Temperature)} (peak {Temperature((float)run.PeakCpuTemperature)}) · GPU {Temperature((float)s.GpuTemperature)} (peak {Temperature((float)run.PeakGpuTemperature)})\nCPU / GPU {s.CpuPowerWatts:0} / {s.GpuPowerWatts:0} W · system {s.PsuWatts:0} W\nFan {s.FanRpm} RPM · Pump {s.PumpRpm} RPM · {s.Voltage:0.00} V");Label("Warning",s.Cutoff ? $"{Temperature(93.5f)} CUTOFF LATCHED — Reset required" : simulation.ThermalWarning ? $"THERMAL WARNING — approaching {Temperature(93.5f)} cutoff" : $"Warning threshold {Temperature(85)} · safety cutoff {Temperature(93.5f)}");
        for(int i=0;i<simulationGauges.Count;i++){simulationGauges[i].Value=s.Loads[i];simulationGauges[i].ToolTip=$"Modeled T{i}: {s.Loads[i]:0}%";}foreach(var chart in simulationCharts){chart.Data=simulation.History;chart.InvalidateVisual();}
        if(simulationCanvas is not null){var canvas=simulationCanvas;canvas.Children.Clear();double width=Math.Max(240,canvas.ActualWidth),time=simulationReducedMotion ? 0 : s.Tick*SimulationEngine.TickSeconds;int phase=Math.Min(4,Math.Max(0,(s.Tick-1)/15));for(int i=0;i<12;i++){double x=20+i*(width-40)/12,y=10+Math.Abs(Math.Sin(time+i))*45;if(phase==1)canvas.Children.Add(new Line {X1=width/2,Y1=3,X2=x,Y2=y+15,Stroke=Brush("#8D2638"),StrokeThickness=1});Shape shape=phase==3 ? new Polygon {Points=new PointCollection([new(0,15),new(8,0),new(16,15)]),Fill=Brush(i%2==0 ? "#761C29" : "#B9BEC8")} : new Ellipse {Width=9,Height=9,Fill=Brush("#761C29")};Canvas.SetLeft(shape,x);Canvas.SetTop(shape,y);canvas.Children.Add(shape);}}
        UpdateSharedHeader();UpdateDenseOverview();
        StatusLabel.Text=DateTime.UtcNow<noticeExpires ? simulationNotice : "Modeled data only · 120 ms logical cadence · real monitoring isolated";
    }
    private void SaveSimulation(bool diagnostics)
    {
        var dialog=new SaveFileDialog {Title=diagnostics ? "Save Simulation Diagnostics" : "Save Modeled Simulation",FileName=diagnostics ? "ApexSys-simulation-diagnostics.json" : "ApexSys-simulation.json",Filter="Simulation JSON (*.json)|*.json",DefaultExt=".json"};if(dialog.ShowDialog(this)!=true)return;
        if(diagnostics)File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(new {Mode=SimulationEngine.Mode,Run=simulation!.Export(),Telemetry=simulation.State,History=simulation.History,Privacy="No host identifiers"},Reports.JsonOptions));else SimulationEngine.Save(simulation!.Export(),dialog.FileName);Notice("Saved privacy-safe "+SimulationEngine.Mode);
    }
}

public sealed class SimulationChart : FrameworkElement
{
    public IReadOnlyList<SimulationTelemetry> Data { get; set; }=[];
    public Func<SimulationTelemetry,double> First { get; set; }=p=>p.CpuTemperature;
    public Func<SimulationTelemetry,double> Second { get; set; }=p=>p.GpuTemperature;
    public string Unit { get; set; }="°C";
    public string TimeAxisLabel { get; set; }="Modeled Time (s)";
    public double Maximum { get; set; }=110;
    public bool ShowFirst { get; set; }=true;
    public bool ShowSecond { get; set; }=true;
    public static double TimePosition(DateTimeOffset value,DateTimeOffset start,DateTimeOffset end,double left,double right)=>left+(right-left)*Math.Clamp((value-start).TotalSeconds/Math.Max(0.12,(end-start).TotalSeconds),0,1);
    protected override void OnRender(DrawingContext dc)
    {
        double left=38,right=Math.Max(50,ActualWidth-8),top=8,bottom=Math.Max(20,ActualHeight-22);var white=Brushes.White;
        void Label(string text,double x,double y)=>dc.DrawText(new FormattedText(text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,white,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(x,y));
        for(int i=0;i<3;i++){double y=top+(bottom-top)*i/2;dc.DrawLine(new Pen(Brushes.DimGray,0.5),new Point(left,y),new Point(right,y));Label((Maximum*(2-i)/2).ToString("0"),0,y-5);}Label(Unit,0,bottom+6);Label(TimeAxisLabel,Math.Max(left,(left+right)/2-40),bottom+5);
        if(Data.Count<2){Label("Run a modeled benchmark / stress to collect telemetry",left+3,top+15);return;}
        var end=Data[^1].Time;var start=Data[0].Time;double span=(end-start).TotalSeconds;Label("−"+span.ToString("0.0"),left,bottom+5);Label("0",right-8,bottom+5);
        void Series(Func<SimulationTelemetry,double> selector,Brush brush,bool dashed){var points=Data.Where(p=>double.IsFinite(selector(p))).Select(p=>new Point(TimePosition(p.Time,start,end,left,right),bottom-(bottom-top)*Math.Clamp(selector(p)/Maximum,0,1))).ToArray();if(points.Length<2)return;var geometry=new StreamGeometry();using(var context=geometry.Open()){context.BeginFigure(points[0],false,false);context.PolyLineTo(points.Skip(1).ToArray(),true,false);}geometry.Freeze();var pen=new Pen(brush,1.6);if(dashed)pen.DashStyle=new DashStyle([5d,3d],0);dc.DrawGeometry(null,pen,geometry);}
        if(ShowFirst)Series(First,new SolidColorBrush(Color.FromRgb(141,38,56)),false);if(ShowSecond)Series(Second,new SolidColorBrush(Color.FromRgb(185,190,200)),true);
    }
}
