using System.IO;
using System.Runtime.InteropServices;
using System.Text;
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
    private SimulationEngine? simulation;
    private readonly DispatcherTimer simulationTimer=new(){Interval=TimeSpan.FromMilliseconds(120)};
    private readonly SimulationAudio simulationAudio=new();
    private string simulationTab="Dashboard";
    private bool simulationReducedMotion=!SystemParameters.ClientAreaAnimation,simulationEvents,simulationFan,simulationOled,simulationObsidian=true;
    private TextBlock? simulationMetrics,simulationConsole,simulationStatus;
    private readonly List<ProgressBar> simulationGauges=[];
    private Canvas? simulationCanvas;
    private int savedSimulationTick=-1;
    public bool IsSimulation=>simulation is not null;
    public SimulationEngine? Simulation=>simulation;
    private void ExitSimulationClick(object sender,RoutedEventArgs e)=>ExitSimulation();
    private void InitializeSimulation()
    {
        var button=new Button {Content="◇    Simulation Lab",HorizontalContentAlignment=HorizontalAlignment.Left,FontSize=12,Padding=new Thickness(10,8,4,8),Margin=new Thickness(0,0,0,3)};
        button.Click+=(_,_)=>EnterSimulation();Navigation.Children.Add(button);
        simulationTimer.Tick+=(_,_)=>TickSimulation();
        Closed+=(_,_)=>{simulationTimer.Stop();simulation?.Dispose();simulationAudio.Dispose();};
    }
    public void EnterSimulation()
    {
        if(benchmarkRunning){StatusLabel.Text="Cancel the real benchmark before entering Simulation.";return;}
        simulation ??=new();category="Simulation Lab";timer.Stop();simulationTimer.Start();Render();
    }
    public void ExitSimulation()
    {
        simulationTimer.Stop();simulation?.Dispose();simulation=null;simulationAudio.Stop();simulationCanvas=null;simulationGauges.Clear();
        SimulationBanner.Visibility=Visibility.Collapsed;category="Overview";MachineLabel.Text=Current?.Machine.ToUpperInvariant()+" / System Information";OpenButton.IsEnabled=true;ExportButton.IsEnabled=Current is not null;LiveButton.Visibility=IsSnapshot ? Visibility.Visible : Visibility.Collapsed;
        if(!closing)timer.Start();Render();
    }
    private void RenderSimulation()
    {
        if(simulation is null)return;
        Body.Children.Clear();PageTitle.Text="Simulation Lab";PageSubtitle.Text="Fictional system · illustrative coefficients · never measured hardware results";PageSubtitle.Visibility=Visibility.Visible;
        PageActions.Visibility=Visibility.Collapsed;SearchRow.Visibility=Visibility.Collapsed;OpenButton.IsEnabled=false;ExportButton.IsEnabled=false;
        LiveButton.Visibility=Visibility.Collapsed;MachineLabel.Text=SimulationEngine.Mode;LiveLabel.Text="MODELED";StatusLabel.Text="Simulation is isolated from real monitoring, alerts and benchmark history.";
        SimulationBanner.Visibility=Visibility.Visible;
        var tabs=new WrapPanel();foreach(string name in new[]{"Dashboard","Inspector","Benchmarks","Comparisons"}){string selected=name;tabs.Children.Add(SimulationButton(name,()=>{simulationTab=selected;RenderSimulation();}));}Body.Children.Add(tabs);
        var options=new WrapPanel();
        void Toggle(string title,bool initial,Action<bool> changed){var box=new CheckBox {Content=title,IsChecked=initial,Foreground=Brush("#ECEEF4"),Margin=new Thickness(0,7,12,7)};box.Click+=(_,_)=>changed(box.IsChecked==true);options.Children.Add(box);}
        Toggle("Reduced Motion",simulationReducedMotion,v=>{simulationReducedMotion=v;UpdateSimulationVisuals();});
        Toggle("Event Sounds",simulationEvents,v=>{simulationEvents=v;if(!v)simulationAudio.Stop();});
        Toggle("Fan Sound",simulationFan,v=>{simulationFan=v;UpdateSimulationAudio();});
        Toggle("Obsidian",simulationObsidian,v=>{simulationObsidian=v;RenderSimulation();});
        Toggle("OLED",simulationOled,v=>{simulationOled=v;RenderSimulation();});Body.Children.Add(options);
        simulationMetrics=null;simulationConsole=null;simulationStatus=null;simulationCanvas=null;simulationGauges.Clear();
        if(simulationTab=="Inspector")RenderSimulationInspector();
        else if(simulationTab=="Comparisons")RenderSimulationComparisons();
        else
        {
            simulationMetrics=Text("",13);simulationMetrics.TextWrapping=TextWrapping.Wrap;Body.Children.Add(Panel(simulationMetrics,new Thickness(0,0,0,8)));
            if(simulationTab=="Dashboard")
            {
                Body.Children.Add(Text("Logical Processors · Eight SMT Pairs · T0/T1 share Core 0",11,"#A4ADBF"));
                var cores=new UniformGrid {Columns=8};for(int i=0;i<16;i++){var stack=new StackPanel();stack.Children.Add(Text("C"+(i/2)+" / T"+i,10));var gauge=new ProgressBar {Maximum=100,Height=7,Foreground=Brush("#A43242"),Background=Brush("#343844"),Margin=new Thickness(0,3,7,7)};simulationGauges.Add(gauge);stack.Children.Add(gauge);cores.Children.Add(stack);}Body.Children.Add(cores);
            }
            simulationStatus=Text(simulation.Status,12);Body.Children.Add(simulationStatus);
            simulationCanvas=new Canvas {Height=100,ClipToBounds=true,Background=Brush(simulationOled ? "#000000" : simulationObsidian ? "#13151A" : "#252B35"),Margin=new Thickness(0,6,0,8)};
            System.Windows.Automation.AutomationProperties.SetName(simulationCanvas,"Illustrative physics, rays and raster animation; no measured rendering workload");Body.Children.Add(simulationCanvas);
            var actions=new WrapPanel();actions.Children.Add(SimulationButton("Run Five Phases",()=>StartSimulation(false)));actions.Children.Add(SimulationButton("Simulated Stress",()=>StartSimulation(true)));actions.Children.Add(SimulationButton("Cancel",()=>{simulation.Cancel();simulationAudio.Stop();UpdateSimulationVisuals();}));actions.Children.Add(SimulationButton("Reset Cutoff",ResetSimulation));Body.Children.Add(actions);
            simulationConsole=Text("",11,"#A4ADBF");simulationConsole.FontFamily=new FontFamily("Consolas");simulationConsole.MaxHeight=70;Body.Children.Add(simulationConsole);
        }
        var exports=new WrapPanel();exports.Children.Add(SimulationButton("Save Simulation JSON",()=>SaveSimulation(false)));exports.Children.Add(SimulationButton("Save Diagnostics",()=>SaveSimulation(true)));Body.Children.Add(exports);
        UpdateSimulationVisuals();
    }
    private Button SimulationButton(string label,Action action)
    {
        var button=new Button {Content=label,Padding=new Thickness(9,6,9,6),Margin=new Thickness(0,0,6,6),FontSize=11};button.Click+=(_,_)=>{try{action();}catch(Exception ex){StatusLabel.Text="Simulation: "+ex.Message;}};return button;
    }
    private void StartSimulation(bool stress)
    {
        simulation!.Start(stress);savedSimulationTick=-1;
        if(simulationEvents && !App.SelfTest)simulationAudio.Play(false);else UpdateSimulationAudio();
        UpdateSimulationVisuals();
    }
    public void ResetSimulation(){simulationAudio.Stop();simulation?.Reset();savedSimulationTick=-1;UpdateSimulationVisuals();}
    private void UpdateSimulationAudio()
    {
        if(simulationFan && simulation?.Running==true && !App.SelfTest)simulationAudio.Play(true);else simulationAudio.Stop();
    }
    private void TickSimulation()
    {
        if(simulation is null)return;
        bool running=simulation.Running;simulation.Advance();
        if(simulation.Running && simulation.State.Tick>=2 && simulationFan && !simulationAudio.IsLooping && !App.SelfTest)simulationAudio.Play(true);
        if(running && !simulation.Running)
        {
            simulationAudio.Stop();if(simulationEvents && !App.SelfTest)simulationAudio.Play(false);
            if(savedSimulationTick!=simulation.State.Tick){try{SimulationEngine.SaveHistory(simulation.Export());savedSimulationTick=simulation.State.Tick;}catch(Exception ex){StatusLabel.Text="Simulation history: "+ex.Message;}}
        }
        UpdateSimulationVisuals();
    }
    private void UpdateSimulationVisuals()
    {
        if(simulation is null)return;var state=simulation.State;
        if(simulationMetrics is not null)simulationMetrics.Text=$"CPU {state.ClockGHz:0.00} GHz · {state.Multiplier:0.0}× · {state.Voltage:0.00} V · {state.Temperature:0.0} °C\nGPU {state.GpuClockGHz:0.00} GHz · VRAM {state.VramGB:0.0}/24 GB · Fan {state.FanRpm} RPM · Pump {state.PumpRpm} RPM";
        for(int i=0;i<simulationGauges.Count;i++){simulationGauges[i].Value=state.Loads[i];simulationGauges[i].ToolTip=$"Modeled T{i}: {state.Loads[i]:0}%";}
        if(simulationStatus is not null)simulationStatus.Text=simulation.Status+" · "+state.Tick+" logical ticks · "+(state.Cutoff ? "93.5 °C cutoff latched" : "Modeled data");
        if(simulationConsole is not null)simulationConsole.Text=string.Join("\n",simulation.Console.TakeLast(4));
        if(simulationCanvas is not null)
        {
            var canvas=simulationCanvas;canvas.Children.Clear();double width=Math.Max(240,canvas.ActualWidth);double time=simulationReducedMotion ? 0 : state.Tick*0.12;
            int phase=Math.Min(4,Math.Max(0,(state.Tick-1)/15));
            for(int i=0;i<12;i++)
            {
                double x=20+i*(width-40)/12,y=20+Math.Abs(Math.Sin(time+i))*55;
                if(phase==1){var ray=new Line {X1=width/2,Y1=8,X2=x,Y2=y+20,Stroke=Brush("#D48690"),StrokeThickness=1};canvas.Children.Add(ray);}
                Shape shape=phase==3 ? new Polygon {Points=new PointCollection([new(0,18),new(10,0),new(20,18)]),Fill=Brush(i%2==0 ? "#A43242" : "#939DAC")} : new Ellipse {Width=10,Height=10,Fill=Brush("#A43242")};Canvas.SetLeft(shape,x);Canvas.SetTop(shape,y);canvas.Children.Add(shape);
            }
        }
    }
    private void RenderSimulationInspector()
    {
        var stack=new StackPanel();
        foreach((string title,string detail) in new[]{
            ("Fictional CPU · Zen 5-inspired","8 cores / 16 threads · eight SMT pairs. Illustrative: 5.2 GHz, 52×, 1.18 V; L1 80 KB/core, L2 1 MB/core, L3 32 MB; cache latency 4/14/45 cycles. SSE4.2 / AVX2 / AVX-512 shown as profile capabilities, never host detection."),
            ("Fictional Ada-style GPU","24 GB GDDR6X · PCIe 4.0 ×16 · illustrative 2.4 GHz. Vendor reference: NVIDIA RTX 4090 uses Ada Lovelace and 24 GB GDDR6X. This profile is not an RTX 4090 measurement."),
            ("Illustrative DIMM / NVMe Health","2 × 16 GB DDR5-6000 EXPO-style profile · CL30-38-38-96 · 1.35 V. NVMe: illustrative 99% health, 12 TB written, 0 media errors; not a real SMART report."),
            ("Vendor Facts / Model Boundary","AMD 9950X: Zen 5, 16 cores / 32 threads. Intel 285K: 24 cores / 24 threads (8P+16E). Apple M4 Max: up to 16-core CPU / 40-core GPU. These are reference specifications, not modeled performance evidence.")})
        {stack.Children.Add(Text(title,14));stack.Children.Add(Text(detail,12,"#A4ADBF"));stack.Children.Add(new Border {Height=12});}
        stack.Children.Add(Text("Sources: "+string.Join("\n",SimulationEngine.Sources),10,"#A4ADBF"));Body.Children.Add(Panel(stack));
    }
    private void RenderSimulationComparisons()
    {
        var stack=new StackPanel();stack.Children.Add(Text("CPU · Illustrative Comparison Coefficients",15));
        double[] cpu=[0.75,1,1.2,1.5,1.65];double[] gpu=[0.65,0.85,1,1.3,1.6];
        void Group(string[] names,double[] coefficients)
        {
            for(int i=0;i<names.Length;i++){double coefficient=coefficients[i];stack.Children.Add(Text($"{names[i]} · coefficient {coefficient:0.00} · synthetic percentile {100.0*coefficients.Count(x=>x<coefficient)/coefficients.Length:0}",12));}
        }
        Group(["Fictional entry CPU","Apex fictional 8C","Apple M4 Max reference model","Intel 285K reference model","AMD 9950X reference model"],cpu);
        stack.Children.Add(Text("GPU · Separate Illustrative Comparison",15));Group(["Fictional entry GPU","Fictional middle GPU","Apex Ada-style 24GB","Fictional upper GPU","RTX 4090 reference model"],gpu);
        stack.Children.Add(Text(SimulationEngine.Methodology,11,"#A4ADBF"));stack.Children.Add(Text("The named references use invented comparison coefficients; no benchmark data or real-user population is implied.",12,"#F1B4BE"));Body.Children.Add(Panel(stack));
    }
    private void SaveSimulation(bool diagnostics)
    {
        var dialog=new SaveFileDialog {Title=diagnostics ? "Save Simulation Diagnostics" : "Save Modeled Simulation",FileName=diagnostics ? "ApexSys-simulation-diagnostics.json" : "ApexSys-simulation.json",Filter="Simulation JSON (*.json)|*.json",DefaultExt=".json"};
        if(dialog.ShowDialog(this)!=true)return;
        if(diagnostics)File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(new {Simulation=simulation!.Export(),Diagnostics=new {Mode=SimulationEngine.Mode,Privacy="No machine identifiers, inventory or paths",ReducedMotion=simulationReducedMotion,EventSound=simulationEvents,FanSound=simulationFan,Console=simulation.Console.ToArray()}},Reports.JsonOptions));
        else SimulationEngine.Save(simulation!.Export(),dialog.FileName);StatusLabel.Text="Saved privacy-safe "+SimulationEngine.Mode;
    }
}

public sealed class SimulationAudio : IDisposable
{
    [DllImport("winmm.dll",EntryPoint="PlaySoundW",SetLastError=true)]private static extern bool PlaySound(IntPtr data,IntPtr module,uint flags);
    private GCHandle buffer;
    public bool IsLooping { get; private set; }
    public bool HasBuffer=>buffer.IsAllocated;
    public void Play(bool fan)
    {
        Stop();const int rate=8000;int count=fan ? rate : rate/6;using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.ASCII,true);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
        for(int i=0;i<count;i++)writer.Write((short)((fan ? 700 : 1400)*Math.Sin(2*Math.PI*(fan ? 90 : 660)*i/rate)*(fan ? 1 : 1.0-(double)i/count)));
        buffer=GCHandle.Alloc(stream.ToArray(),GCHandleType.Pinned);
        if(!PlaySound(buffer.AddrOfPinnedObject(),IntPtr.Zero,0x0004|0x0001|0x0002|(fan ? 0x0008u : 0)))Stop();else IsLooping=fan;
    }
    public void Stop(){PlaySound(IntPtr.Zero,IntPtr.Zero,0);if(buffer.IsAllocated)buffer.Free();IsLooping=false;}
    public void Dispose()=>Stop();
}
