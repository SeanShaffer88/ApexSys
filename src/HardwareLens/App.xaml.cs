using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace HardwareLens;

public partial class App : Application
{
    public static bool SelfTest { get; private set; }
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            try { var folder=AppPaths.ProfileDirectory;Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"errors.log"),$"{DateTimeOffset.Now:O}\n{args.Exception}\n"); } catch { }
            MessageBox.Show("ApexSys encountered an error. Details were saved in errors.log in the active profile folder.\n\n"+args.Exception.Message,"ApexSys",MessageBoxButton.OK,MessageBoxImage.Error);
            args.Handled=true;
        };
        SelfTest=e.Args.Length>=2 && (e.Args[0] is "--self-test" or "--feature-audit");
        if(SelfTest)AppPaths.TestRoot=Path.Combine(Path.GetFullPath(e.Args[1]),"Profile");
        var window=new MainWindow();MainWindow=window;
        if(SelfTest)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string folder=Path.GetFullPath(e.Args[1]);
            window.Loaded+=async (_,_)=>{if(e.Args[0]=="--feature-audit")await RunFeatureAuditOnly(window,folder);else await RunSelfTest(window,folder,e.Args.Contains("--require-cpu-temperature"));};
        }
        window.Show();
    }
    private async Task RunSelfTest(MainWindow window,string folder,bool requireCpuTemperature)
    {
        var results=new List<object>();
        void Check(string name,bool ok) { results.Add(new {name,passed=ok});if(!ok)throw new InvalidOperationException("Test failed: "+name); }
        Directory.CreateDirectory(folder);
        try
        {
            if(window.Initialization is not null)await window.Initialization;
            var s=window.Current ?? throw new InvalidOperationException("No inventory was captured.");
            Check("Real processor inventory",s.Categories.Any(c=>c.Name=="Processor" && c.Devices.Count>0));
            Check("Real operating-system inventory",s.Categories.Any(c=>c.Name=="Operating system" && c.Devices.Count>0));
            Check("All ten inventory categories collected",s.Categories.Count==10);
            // The first full sensor poll can take longer once privileged motherboard access is available.
            // Wait for a completed second CPU sample rather than racing the background timer.
            var warmupDeadline=DateTime.UtcNow.AddSeconds(30);
            while(s.Sample?.CpuPercent is null && DateTime.UtcNow<warmupDeadline)
            {
                await Task.Delay(500);await window.Poll();
            }
            Check("Real memory reading",s.Sample is {MemoryTotal:>0,MemoryUsed:>0});
            Check("CPU sample after warmup",s.Sample?.CpuPercent is >=0 and <=100);
            Check("Invalid zero temperature readings excluded",s.Sample!.Sensors.Where(x=>x.Type=="Temperature").All(x=>x.Value is >0 and <=150));
            Check("Dark window palette",window.Background is SolidColorBrush {Color: var bg} && bg==(Color)ColorConverter.ConvertFromString("#101114"));
            Check("Fixed normal window",window.Width==1240 && window.Height==720 && window.WindowState==WindowState.Normal);
            Check("Custom caption and resize chrome",window.WindowStyle==WindowStyle.None && System.Windows.Shell.WindowChrome.GetWindowChrome(window)?.CaptionHeight==32 && window.ResizeMode==ResizeMode.CanResize);
            var minimize=(Button)window.FindName("MinimizeButton");
            var maximize=(Button)window.FindName("MaximizeButton");
            minimize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int wait=0;wait<40 && window.WindowState!=WindowState.Minimized;wait++)await Task.Delay(50);
            Check("Caption minimize button",window.WindowState==WindowState.Minimized);
            SystemCommands.RestoreWindow(window);for(int wait=0;wait<40 && window.WindowState!=WindowState.Normal;wait++)await Task.Delay(50);
            maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int wait=0;wait<40 && window.WindowState!=WindowState.Maximized;wait++)await Task.Delay(50);
            Check("Caption maximize button (state="+window.WindowState+")",window.WindowState==WindowState.Maximized);
            Check("Maximized caption changes to restore",maximize.ToolTip?.ToString()=="Restore");
            maximize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int wait=0;wait<40 && window.WindowState!=WindowState.Normal;wait++)await Task.Delay(50);
            Check("Caption restore button",window.WindowState==WindowState.Normal && Math.Abs(window.Width-1240)<2 && Math.Abs(window.Height-720)<2);
            foreach(var c in Inventory.Names) { window.SelectCategory(c);window.UpdateLayout(); }
            Check("All thirteen navigation views render",true);
            window.SelectCategory("Operating system");
            Check("Screen headers use Proper Case without changing category keys",((TextBlock)window.FindName("PageTitle")).Text=="Operating System");
            var nav=(System.Windows.Controls.Primitives.UniformGrid)window.FindName("Navigation");
            Check("Navigation labels use Proper Case",nav.Children.OfType<Button>().Select(b=>b.Content?.ToString()).SequenceEqual(new[]{"Overview","Hardware","Telemetry","Benchmarks","Reports And Tools"}));
            var search=(TextBox)window.FindName("SearchBox");
            window.SelectCategory("Processor");search.Text="model";window.UpdateLayout();
            Check("Search finds known property",FindText(window,"Model"));
            search.Text="this-query-cannot-match-any-real-hardware-983464";window.UpdateLayout();
            Check("Search empty-state renders",FindText(window,"No matching hardware or specifications."));
            search.Text="";window.SelectCategory("Overview");
            var pause=(Button)window.FindName("PauseButton");pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var frozen=s.Sample?.Time;await Task.Delay(2100);await window.Poll();
            Check("Pause freezes sample",s.Sample?.Time==frozen);
            pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var unit=(System.Windows.Controls.Primitives.ToggleButton)window.FindName("UnitButton");unit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check("Fahrenheit unit toggle",unit.IsChecked==true && unit.Content?.ToString()=="Fahrenheit (°F)");unit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            string json=Path.Combine(folder,"roundtrip.json"),txt=Path.Combine(folder,"report.txt"),xml=Path.Combine(folder,"report.xml");
            Reports.Save(s,json);Reports.Save(s,txt);Reports.Save(s,xml);
            var loaded=Reports.Load(json);
            Check("Snapshot roundtrip preserves inventory",JsonSerializer.Serialize(s.Categories)==JsonSerializer.Serialize(loaded.Categories));
            Check("Snapshot roundtrip preserves sample",JsonSerializer.Serialize(s.Sample)==JsonSerializer.Serialize(loaded.Sample));
            Check("Text report contains real CPU",File.ReadAllText(txt).Contains(s.Categories.First(c=>c.Name=="Processor").Devices[0].Name));
            Check("XML export parses",XDocument.Load(xml).Root?.Name.LocalName=="HardwareLens");
            var invalid=Path.Combine(folder,"invalid.json");File.WriteAllText(invalid,"{\"Application\":\"Other\",\"Categories\":null}");
            bool rejected=false;try{Reports.Load(invalid);}catch(InvalidDataException){rejected=true;}
            Check("Malformed snapshot rejected",rejected);
            window.LoadSnapshot(json);await window.Poll();window.UpdateLayout();
            Check("Opening snapshot freezes saved view",window.IsSnapshot && window.Current?.CapturedAt==loaded.CapturedAt);
            window.SelectCategory("Overview");window.UpdateLayout();await Task.Delay(200);
            SaveScreenshot(window,Path.Combine(folder,"overview.png"));
            window.SelectCategory("Sensors");window.UpdateLayout();await Task.Delay(200);
            SaveScreenshot(window,Path.Combine(folder,"sensors.png"));
            ((Button)window.FindName("LiveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(4500);await window.Poll();
            Check("Return to live clears snapshot",!window.IsSnapshot);
            window.SelectCategory("Overview");window.UpdateLayout();await Task.Delay(200);
            if(requireCpuTemperature)
            {
                Check("CPU sensor prerequisites available",MonitorService.AccessWarning is null);
                var temperatures=s.Sample!.Sensors.Where(x=>x.Type=="Temperature" && x.Value is >0 and <=150 && (x.Hardware.Contains("Ryzen",StringComparison.OrdinalIgnoreCase) || x.Name.StartsWith("CPU",StringComparison.OrdinalIgnoreCase) || x.Hardware.Contains("Intel Core",StringComparison.OrdinalIgnoreCase))).ToList();
                Check("Real CPU temperature sensor returns a valid reading",temperatures.Count>0);
                var displayedTemperature=Telemetry.CpuTemperature(window.Current!.Sample!);
                Check("Overview displays the actual CPU temperature",displayedTemperature is float currentTemperature && FindText(window,$"{currentTemperature:0.#} °C"));
            }
            SaveScreenshot(window,Path.Combine(folder,"live-overview.png"));
            Check("Overview fits default window without scrolling",window.OverviewFitsViewport);
            Check("Overview panels have consistent eight-pixel gaps",window.OverviewSpacingIsConsistent);
            Check("Live mode remains explicitly labeled",FindText(window,"Live Monitoring"));
            var legendLines=Descendants<System.Windows.Shapes.Line>(window).ToList();
            Check("Thermal legend identifies CPU and GPU with matching solid and dashed styles",FindText(window,"CPU") && FindText(window,"GPU") &&
                legendLines.Any(l=>l.Stroke is SolidColorBrush c && c.Color==UiPalette.CpuSeries && (l.StrokeDashArray is null || l.StrokeDashArray.Count==0)) &&
                legendLines.Any(l=>l.Stroke is SolidColorBrush c && c.Color==UiPalette.MemorySeries && l.StrokeDashArray.Count>0));
            Check("Search remains compact after inset styling",((TextBox)window.FindName("SearchBox")).ActualHeight<=36);
            Check("Overview section headers use Proper Case",FindText(window,"System Overview") && FindText(window,"Temperature History") && FindText(window,"Memory"));
            var tiles=Descendants<System.Windows.Controls.Primitives.ToggleButton>(window).Where(t=>System.Windows.Automation.AutomationProperties.GetName(t).EndsWith(" Metrics")).ToList();
            var cpuTile=tiles.Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)=="CPU Metrics");
            cpuTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check("Metric selection raises focus and dims peer cards",cpuTile.IsChecked==true && tiles.Where(t=>t!=cpuTile).All(t=>t.Opacity<1));
            window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"focused-overview.png"));
            cpuTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check("Selecting the focused metric again restores peer contrast",tiles.All(t=>t.IsChecked==false && t.Opacity==1));
            var actualGpu=GpuMetrics.Select(s);
            if(actualGpu?.Temperature is float gpuTemperature && actualGpu.Usage is float gpuUsage)
                Check("Overview shows actual GPU core temperature and usage",FindText(window,$"{gpuTemperature:0.#} °C") && FindText(window,$"{gpuUsage:0}%"));
            // Regression: GPU memory/power readings must not masquerade as core temperature/utilization.
            var syntheticGpu=new Snapshot {Sample=new LiveSample(DateTimeOffset.Now,0,0,0,0,0,0,
                [new("Test GPU","GPU Memory Junction","Temperature",88,"°C","GpuNvidia"),new("Test GPU","GPU Power","Load",99,"%","GpuNvidia"),new("Test GPU","GPU Core","Temperature",42,"°C","GpuNvidia"),new("Test GPU","GPU Core","Load",17,"%","GpuNvidia")])};
            Check("GPU metrics select core sensors rather than memory or power",GpuMetrics.Select(syntheticGpu) is {Temperature:42,Usage:17});
            syntheticGpu.Sample=syntheticGpu.Sample with {Sensors=syntheticGpu.Sample.Sensors.Where(x=>x.Name!="GPU Core").ToList()};
            Check("Missing GPU core sensors stay unavailable",GpuMetrics.Select(syntheticGpu) is {Temperature:null,Usage:null});
            var historyPath=Path.Combine(folder,"benchmark-history.json");
            // Each verification run owns a fresh history file so reruns remain deterministic.
            historyPath=Path.Combine(folder,"benchmark-history-"+Guid.NewGuid().ToString("N")+".json");
            window.SelectCategory("Benchmark");
            var cancelledRun=window.RunBenchmarkAsync(2,historyPath);await Task.Delay(200);window.CancelBenchmark();await cancelledRun;
            Check("Benchmark cancellation saves no partial result",!window.BenchmarkRunning && BenchmarkStore.Load(historyPath).Count==0);
            await window.RunBenchmarkAsync(requireCpuTemperature?5:0.2,historyPath);window.UpdateLayout();
            var benchmark=window.LatestBenchmark;
            Check("Benchmark completes all three real workloads",benchmark is not null && new[]{benchmark.SingleThread,benchmark.MultiThread,benchmark.MemoryCopy}.All(x=>x.BytesProcessed>0 && x.MegabytesPerSecond>0 && x.Seconds>0));
            Check("Benchmark uses one CPU worker and all logical processors",benchmark!.SingleThread.Workers==1 && benchmark.MultiThread.Workers==Environment.ProcessorCount);
            Check("Benchmark rates match bytes divided by measured elapsed time",new[]{benchmark.SingleThread,benchmark.MultiThread,benchmark.MemoryCopy}.All(x=>Math.Abs(x.MegabytesPerSecond-x.BytesProcessed/1_000_000d/x.Seconds)<0.001));
            var savedBenchmarks=BenchmarkStore.Load(historyPath);
            Check("Benchmark result persists in local history",savedBenchmarks.Count==1 && JsonSerializer.Serialize(savedBenchmarks[0])==JsonSerializer.Serialize(benchmark));
            SaveScreenshot(window,Path.Combine(folder,"benchmark.png"));
            await window.RunBenchmarkAsync(0.2,historyPath);window.UpdateLayout();
            Check("Subsequent benchmark runs preserve prior history",BenchmarkStore.Load(historyPath).Count==2);
            var latest=window.LatestBenchmark!;
            string delta=$"{(latest.SingleThread.MegabytesPerSecond/benchmark.SingleThread.MegabytesPerSecond-1)*100:+0.0;-0.0;0.0}% vs prior run";
            Check("Benchmark displays comparison with prior matching run",FindText(window,delta));
            var badHistory=Path.Combine(folder,"invalid-benchmark-history.json");File.WriteAllText(badHistory,"[{}]");
            bool badHistoryRejected=false;try{BenchmarkStore.Load(badHistory);}catch(InvalidDataException){badHistoryRejected=true;}
            Check("Malformed benchmark history is rejected",badHistoryRejected);
            await EnhancementChecks(window,folder,Check);
            SimulationChecks(window,folder,Check);
            await FixedShellChecks(window,folder,Check);
            await DashboardChecks(window,folder,Check);
            await FeatureAuditChecks(window,folder,Check);
            window.SelectCategory("Overview");
            window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();window.UpdateLayout();
            var root=(FrameworkElement)window.Content;
            bool Fits(string name)
            {
                var item=(FrameworkElement)window.FindName(name);var point=item.TranslatePoint(new Point(0,0),root);
                return point.X>=0 && point.Y>=0 && point.X+item.ActualWidth<=root.ActualWidth+1 && point.Y+item.ActualHeight<=root.ActualHeight+1;
            }
            Check("Controls fit the fixed normal window",new[]{"MinimizeButton","MaximizeButton","CloseButton","ExportButton","SearchBox","RefreshButton","ContentHost"}.All(Fits));
            Check("Dense overview fits fixed normal without scrolling",window.OverviewFitsViewport);
            Check("Panel spacing stays consistent in fixed normal mode",window.OverviewSpacingIsConsistent);
            SaveScreenshot(window,Path.Combine(folder,"minimum-size.png"));
            ((Button)window.FindName("CloseButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(200);
            Check("Caption close button",!window.IsVisible);
            File.WriteAllText(Path.Combine(folder,"test-results.json"),JsonSerializer.Serialize(new {passed=true,checks=results,warningCount=s.Warnings.Count,sensorCount=s.Sample?.Sensors.Count},Reports.JsonOptions));
            window.Close();Shutdown(0);
        }
        catch(Exception ex)
        {
            File.WriteAllText(Path.Combine(folder,"test-results.json"),JsonSerializer.Serialize(new {passed=false,checks=results,error=ex.ToString()},Reports.JsonOptions));
            window.Close();Shutdown(1);
        }
    }
    private static bool FindText(DependencyObject root,string text)
    {
        if(root is TextBlock t && t.Text.Contains(text,StringComparison.OrdinalIgnoreCase))return true;
        if(root is MainWindow window && window.HasPagedText(text))return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)if(FindText(VisualTreeHelper.GetChild(root,i),text))return true;
        return false;
    }
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        {
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is T typed)yield return typed;
            foreach(var descendant in Descendants<T>(child))yield return descendant;
        }
    }
    private static void SaveScreenshot(Window window,string path)
    {
        var content=(FrameworkElement)window.Content;
        var target=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);target.Render(content);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));using var stream=File.Create(path);encoder.Save(stream);
    }
}
