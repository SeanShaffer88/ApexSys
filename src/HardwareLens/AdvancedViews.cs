using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace HardwareLens;

public partial class MainWindow
{
    private UserSettings settings=new();
    private readonly List<LiveSample> telemetrySamples=[];
    private readonly List<HistoryChart> thermalCharts=[];
    private readonly Dictionary<string,HistoryChart> coreCharts=[];
    private readonly Dictionary<string,TextBlock> sensorValueLabels=[];
    private readonly Dictionary<string,Category> healthCache=[];
    private readonly Dictionary<string,List<string>> healthWarningsByCategory=[];
    private readonly Dictionary<string,int> healthRequests=[];
    private int healthGeneration,healthRequestSequence;
    private IEnumerable<string> HealthWarnings=>healthWarningsByCategory.Values.SelectMany(w=>w).Distinct(StringComparer.Ordinal);
    internal IReadOnlyList<string> CategoryHealthWarnings(string requested)=>healthWarningsByCategory.TryGetValue(requested,out var warnings) ? warnings : [];
    internal void ApplyHealthResult(Category result,IEnumerable<string> warnings)
    {
        if(result.Name is not ("Drive Health" or "Battery Health"))throw new ArgumentException("Unknown health category.");
        healthCache[result.Name]=result;healthWarningsByCategory[result.Name]=warnings.Where(w=>!string.IsNullOrWhiteSpace(w)).Distinct(StringComparer.Ordinal).ToList();
    }
    internal Category? CachedHealth(string requested)=>healthCache.GetValueOrDefault(requested);
    internal void ClearHealthResults(){healthGeneration++;healthRequests.Clear();healthCache.Clear();healthWarningsByCategory.Clear();}
    private readonly ThermalAlerts thermalAlerts=new();
    private readonly ThermalNotifier thermalNotifier=new();
    private Snapshot? comparisonBaseline,comparisonTarget;
    public static readonly string[] AdvancedViews=["Usage","Thermal History","CPU Activity","Drive Health","Battery Health","Compare Snapshots","Compare Benchmarks","Settings","Sensor Setup"];
    public IReadOnlyList<LiveSample> TelemetrySamples=>telemetrySamples;
    public int SensorVisualRebuilds { get; private set; }
    public async Task RefreshHardwareHealthAsync(string requested)
    {
        if(requested is not ("Drive Health" or "Battery Health"))throw new ArgumentException("Unknown health view.");
        await LoadHealthAsync(requested);
    }
    public Snapshot ReportSnapshot()
    {
        var source=Current ?? throw new InvalidOperationException("No hardware data is available.");
        return new Snapshot {CapturedAt=source.CapturedAt,Machine=source.Machine,Sample=source.Sample,IsRedacted=source.IsRedacted,Categories=source.Categories.Concat(snapshot is null ? healthCache.Values.Where(c=>c.Devices.Count>0) : []).ToList(),Warnings=source.Warnings.Concat(snapshot is null ? HealthWarnings : []).Distinct().ToList()};
    }
    public void Configure(UserSettings updated,bool persist=true)
    {
        updated.Validate();if(persist)updated.Save();settings=updated;fahrenheit=updated.Fahrenheit;SynchronizeTemperatureSwitch();focusedMetric=null;UpdatePollingInterval();Render();
    }
    private static ComboBox Picker(IEnumerable<object> values,object? selected=null)
    {
        var box=new PagedComboBox {MinWidth=120,Margin=new Thickness(0,6,0,10),Padding=new Thickness(8,5,8,5)};
        foreach(var value in values)box.Items.Add(value);box.SelectedItem=selected ?? box.Items.Cast<object>().FirstOrDefault();return box;
    }
    private void OpenTools(object sender,RoutedEventArgs e)
    {
        var menu=new ContextMenu {Background=Brush("#101012"),Foreground=Brush("#FFFFFF")};
        foreach(string name in AdvancedViews){var item=new MenuItem {Header=name,Padding=new Thickness(12,7,12,7)};item.Click+=(_,_)=>SelectCategory(name);menu.Items.Add(item);}
        ((Button)sender).ContextMenu=menu;menu.PlacementTarget=(Button)sender;menu.IsOpen=true;
    }
    private void UpdatePollingInterval()=>timer.Interval=Telemetry.PollInterval(settings.AdaptivePolling,IsActive,WindowState==WindowState.Minimized,benchmarkRunning);
    private void RecordTelemetry(LiveSample sample)
    {
        telemetrySamples.Add(sample);if(telemetrySamples.Count>600)telemetrySamples.RemoveAt(0);
        var point=Telemetry.Point(live!,settings.SelectedGpu);
        foreach(var alert in thermalAlerts.Evaluate(point,settings))
        {
            StatusLabel.Text=$"{alert.Device} Temperature Alert · {alert.Temperature:0.#} °C";
            if(!App.SelfTest)thermalNotifier.Show(this,alert);
        }
        if(category=="Thermal History")foreach(var chart in thermalCharts)chart.Add(point.Time,ConvertTemperature(point.CpuTemperature),ConvertTemperature(point.GpuTemperature));
        if(category=="CPU Activity")
        {
            var values=CoreLoads(sample);
            if(!values.Select(x=>x.Name).ToHashSet().SetEquals(coreCharts.Keys))Render();
            else foreach(var sensor in values)coreCharts[sensor.Name].Add(sample.Time,sensor.Value);
        }
    }
    private double? ConvertTemperature(float? value)=>value is float t ? fahrenheit ? t*1.8+32 : t : null;
    private static List<SensorReading> CoreLoads(LiveSample sample)=>sample.Sensors.Where(s=>s.Type=="Load" && (s.HardwareType=="Cpu" || s.Name.StartsWith("CPU Core",StringComparison.OrdinalIgnoreCase)) && s.Name.StartsWith("CPU Core #",StringComparison.OrdinalIgnoreCase)).ToList();
    private List<ThermalPoint> TraceSince(DateTimeOffset since)=>telemetrySamples.Where(s=>s.Time>=since).Select(s=>Telemetry.Point(new Snapshot {Categories=live?.Categories ?? [],Sample=s},settings.SelectedGpu)).ToList();
    private void RenderAdvanced()
    {
        if(IsSnapshot && category=="Sensor Setup")
        {
            Body.Children.Add(Panel(Text("Sensor Setup Is Available In Live Monitoring",16)));
            Body.Children.Add(ShellButton("Return To Live",()=>ReturnLive(this,new RoutedEventArgs())));return;
        }
        PageSubtitle.Text=category switch {"Settings"=>"Choose your metrics, alerts, privacy and profile location.","Sensor Setup"=>"Check the sensor driver and administrator access.","Thermal History"=>"CPU and selected GPU temperatures · last 600 samples.","CPU Activity"=>"Individual logical-processor activity · last 60 samples.",_=>"Advanced local hardware tools."};
        if(snapshot is not null && category is "Drive Health" or "Battery Health" or "Thermal History" or "CPU Activity") {Body.Children.Add(Panel(Text("Return To Live To Monitor This Computer",15)));return;}
        switch(category)
        {
            case "Usage":RenderUsage();break;
            case "Settings":RenderSettings();break;
            case "Sensor Setup":RenderSensorSetup();break;
            case "Thermal History":RenderThermalHistory();break;
            case "CPU Activity":RenderCpuActivity();break;
            case "Drive Health":case "Battery Health":RenderHealth();break;
            case "Compare Snapshots":RenderSnapshotComparison();break;
            case "Compare Benchmarks":RenderBenchmarkComparison();break;
        }
    }
    private void RenderUsage()
    {
        var stack=new StackPanel();stack.Children.Add(Text("CPU / Memory Activity History",16));var legend=new StackPanel {Orientation=Orientation.Horizontal};foreach(var item in new[]{("CPU",UiPalette.CpuBrush,false),("Memory",UiPalette.MemoryBrush,true)}){var line=new System.Windows.Shapes.Line {X1=0,X2=22,Y1=4,Y2=4,Width=24,Height=8,Stroke=item.Item2,StrokeThickness=2};if(item.Item3)line.StrokeDashArray=new System.Windows.Media.DoubleCollection([4,3]);legend.Children.Add(line);legend.Children.Add(Text(item.Item1+" · ",12));}stack.Children.Add(legend);var selected=new System.Windows.Controls.Primitives.UniformGrid {Columns=3};foreach(string metric in settings.OverviewCards){var item=new StackPanel();item.Children.Add(Text(metric,12));item.Children.Add(Text(UsageMetric(metric),11));selected.Children.Add(item);}stack.Children.Add(selected);chart.Height=260;stack.Children.Add(chart);stack.Children.Add(Text("Actual provider samples · CPU solid dark crimson / memory dashed silver · up to the last 60 samples.",12));Body.Children.Add(Panel(stack));
    }
    private string UsageMetric(string metric)
    {
        var sample=Current?.Sample;if(sample is null)return "Unavailable";
        return metric switch {"CPU"=>$"{sample.CpuPercent:0.#}% usage","GPU"=>GpuMetrics.Select(Current!,settings.SelectedGpu)?.Usage is float load ? $"{load:0.#}% usage" : "Unavailable","Memory"=>$"{sample.MemoryPercent:0.#}% used","Network"=>$"↓ {Inventory.Bytes((ulong)Math.Max(0,sample.ReceiveBytesPerSecond))}/s · ↑ {Inventory.Bytes((ulong)Math.Max(0,sample.SendBytesPerSecond))}/s","Storage"=>sample.SystemDriveFree is ulong free ? Inventory.Bytes(free)+" free" : "Unavailable","VRAM"=>sample.Sensors.FirstOrDefault(s=>s.Hardware==GpuMetrics.Select(Current!,settings.SelectedGpu)?.Name && s.Name=="GPU Memory Used") is {Value:float value} sensor ? $"{value:0.0} {sensor.Unit}" : "Unavailable",_=>"Unavailable"};
    }
    private void RenderSettings()
    {
        var stack=new StackPanel();stack.Children.Add(Text("Usage Metrics",16));stack.Children.Add(Text("Choose up to three Usage metrics. Use Up / Down to change their order; the four-column hardware overview remains fixed.",11,"#A4ADBF"));
        var cards=new ListBox {Background=Brush("#08080A"),Foreground=Brush("#FFFFFF"),BorderBrush=Brush("#343C4B"),Height=88,Margin=new Thickness(0,8,0,8)};
        foreach(string card in settings.OverviewCards)cards.Items.Add(card);cards.SelectedIndex=0;stack.Children.Add(cards);
        var cardActions=new WrapPanel();var available=Picker(UserSettings.CardOptions.Cast<object>());available.Margin=new Thickness(0,0,8,0);cardActions.Children.Add(available);
        void Action(string name,Action action){var b=new Button {Content=name,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,7,0)};b.Click+=(_,_)=>action();cardActions.Children.Add(b);}
        Action("Add",()=>{if(cards.Items.Count<3 && !cards.Items.Contains(available.SelectedItem))cards.Items.Add(available.SelectedItem);});
        Action("Remove",()=>{if(cards.Items.Count>1 && cards.SelectedIndex>=0)cards.Items.RemoveAt(cards.SelectedIndex);});
        void Move(int direction){int i=cards.SelectedIndex,j=i+direction;if(i<0 || j<0 || j>=cards.Items.Count)return;var item=cards.Items[i];cards.Items.RemoveAt(i);cards.Items.Insert(j,item);cards.SelectedIndex=j;}
        Action("Up",()=>Move(-1));Action("Down",()=>Move(1));stack.Children.Add(cardActions);
        stack.Children.Add(Text("Graphics Adapter",14));var gpuNames=(live?.Sample?.Sensors ?? []).Where(s=>s.HardwareType?.StartsWith("Gpu")==true).Select(s=>s.Hardware).Distinct().Order().ToList();
        var gpu=Picker(new object[]{"Automatic"}.Concat(gpuNames.Cast<object>()),settings.SelectedGpu ?? "Automatic");stack.Children.Add(gpu);
        CheckBox Check(string label,bool value){var box=new CheckBox {Content=label,IsChecked=value,Foreground=Brush("#FFFFFF"),Margin=new Thickness(0,9,0,0)};stack.Children.Add(box);return box;}
        var redact=Check("Redact Identifiers In Reports",settings.RedactReports);var adaptive=Check("Adaptive Background Polling",settings.AdaptivePolling);var alerts=Check("Thermal Alerts",settings.ThermalAlerts);
        var limits=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(0,10,0,0)};limits.Children.Add(Text("CPU Limit (°C) ",11));var cpu=new TextBox {Text=settings.CpuLimit.ToString(),Width=64};limits.Children.Add(cpu);limits.Children.Add(Text("   GPU Limit (°C) ",11));var gpuLimit=new TextBox {Text=settings.GpuLimit.ToString(),Width=64};limits.Children.Add(gpuLimit);stack.Children.Add(limits);
        var portable=Check("Portable Profile · Store Data Beside The App",AppPaths.Portable);
        stack.Children.Add(Text("Profile: "+AppPaths.ProfileDirectory,11,"#A4ADBF"));
        var save=new Button {Content="Save Settings",Background=Brush("#761C29"),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,18,0,0)};
        save.Click+=(_,_)=>
        {
            try
            {
                var updated=new UserSettings {OverviewCards=cards.Items.Cast<string>().ToList(),SelectedGpu=gpu.SelectedItem?.ToString()=="Automatic" ? null : gpu.SelectedItem?.ToString(),RedactReports=redact.IsChecked==true,AdaptivePolling=adaptive.IsChecked==true,ThermalAlerts=alerts.IsChecked==true,CpuLimit=int.Parse(cpu.Text),GpuLimit=int.Parse(gpuLimit.Text),Fahrenheit=fahrenheit,BenchmarkProfile=settings.BenchmarkProfile,BenchmarkRepetitions=settings.BenchmarkRepetitions};
                updated.Validate();if(portable.IsChecked!=AppPaths.Portable)AppPaths.SetPortable(portable.IsChecked==true);Configure(updated);StatusLabel.Text="Settings Saved";
            }
            catch(Exception ex){MessageBox.Show(this,ex.Message,"Settings Could Not Be Saved",MessageBoxButton.OK,MessageBoxImage.Error);}
        };
        stack.Children.Add(save);Body.Children.Add(Panel(stack));
    }
    private void RenderThermalHistory()
    {
        var stack=new StackPanel();stack.Children.Add(Text("Temperature History",16));stack.Children.Add(Text("CPU: Solid Crimson · GPU: Dashed Gray · "+(settings.SelectedGpu ?? "Automatic GPU"),11,"#A4ADBF"));
        var chart=new HistoryChart {Unit=fahrenheit ? "°F" : "°C",Height=210};thermalCharts.Clear();thermalCharts.Add(chart);
        foreach(var sample in telemetrySamples){var p=Telemetry.Point(new Snapshot {Categories=live?.Categories ?? [],Sample=sample},settings.SelectedGpu);chart.Add(p.Time,ConvertTemperature(p.CpuTemperature),ConvertTemperature(p.GpuTemperature));}
        stack.Children.Add(chart);stack.Children.Add(Text("Gaps indicate unavailable sensors. Sampling slows in the background when adaptive polling is enabled.",11,"#A4ADBF"));Body.Children.Add(Panel(stack));
    }
    private void RenderCpuActivity()
    {
        coreCharts.Clear();var grid=new System.Windows.Controls.Primitives.UniformGrid {Columns=2};
        foreach(var sensor in CoreLoads(Current?.Sample ?? new LiveSample(DateTimeOffset.Now,null,0,0,0,0,0,[])))
        {
            var stack=new StackPanel();stack.Children.Add(Text(sensor.Name,12));var chart=new HistoryChart {Height=84,Unit="%",FixedMax=100};
            foreach(var sample in telemetrySamples.TakeLast(60))chart.Add(sample.Time,sample.Sensors.FirstOrDefault(s=>s.Hardware==sensor.Hardware && s.Name==sensor.Name && s.Type=="Load")?.Value);
            coreCharts[sensor.Name]=chart;stack.Children.Add(chart);grid.Children.Add(Panel(stack,new Thickness(0,0,8,8)));
        }
        if(coreCharts.Count==0)Body.Children.Add(Panel(Text("Per-Core Sensors Are Not Available",15)));else Body.Children.Add(grid);
    }
    private string healthSection="Summary";
    private void RenderHealth()
    {
        if(!healthCache.TryGetValue(category,out var data)){string requested=category;healthCache[requested]=new(requested,[]);Body.Children.Add(Panel(Text("Reading Hardware Health…",15)));_=LoadHealthAsync(requested);return;}
        var warnings=CategoryHealthWarnings(category);
        var actions=new WrapPanel();foreach(string section in new[]{"Summary","Components","Warnings"}){string selected=section;var button=ShellButton(section,()=>{healthSection=selected;ResetSharedPaging();Render();});actions.Children.Add(button);}actions.Children.Add(ShellButton("Refresh Health Data",()=>{healthCache.Remove(category);Render();}));Body.Children.Add(actions);
        if(healthRequests.ContainsKey(category) && data.Devices.Count==0){Body.Children.Add(Panel(Text("Reading Hardware Health…",15)));return;}
        if(category=="Battery Health" && data.Devices.Count==0 && healthSection!="Warnings")
        {
            Body.Children.Add(Text(warnings.Count==0 ? "No Battery Reported By Windows" : "Battery Information Unavailable",16));
            Body.Children.Add(Text(warnings.Count==0 ? "Windows Reported No Battery Components. Desktops Commonly Have No Battery." : "The Provider Could Not Supply Battery Information. Open Warnings For Collection Details.",12));
            Body.Children.Add(Text($"{warnings.Count} Collection Warnings",12));return;
        }
        if(healthSection=="Components" && data.Devices.Count>0){RenderDetails([data]);return;}
        if(healthSection=="Warnings"){Body.Children.Add(Text($"Collection Warnings · {warnings.Count} total",15));foreach(string warning in warnings)Body.Children.Add(Text(warning,12));if(warnings.Count==0)Body.Children.Add(Text("No health collection warnings."));return;}
        Body.Children.Add(Text($"{category} · {data.Devices.Count} provider components · {warnings.Count} warnings",16));
        Body.Children.Add(Text(category=="Drive Health" ? "Provider health and vendor S.M.A.R.T. attributes depend on device support. Raw values are vendor-specific; unsupported counters remain unavailable. Open Components for all properties or Warnings for the complete paged log." : "Capacity health is full-charge capacity divided by design capacity. Battery firmware may not report every counter. Open Components for all properties or Warnings for the complete log.",12));
    }
    private async Task LoadHealthAsync(string requested)
    {
        int generation=healthGeneration,request=++healthRequestSequence;healthRequests[requested]=request;
        var warnings=new List<string>();var result=await Task.Run(()=>requested=="Drive Health" ? HardwareHealth.Drives(warnings) : HardwareHealth.Batteries(warnings));
        if(closing || generation!=healthGeneration || !healthRequests.TryGetValue(requested,out int currentRequest) || currentRequest!=request)return;
        healthRequests.Remove(requested);ApplyHealthResult(result,warnings);if(category==requested)Render();
    }
    private void RenderSensorSetup()
    {
        var stack=new StackPanel();stack.Children.Add(Text("Sensor Setup Wizard",17));
        stack.Children.Add(Text("1. Administrator Access: "+(SensorSetup.Administrator ? "Available" : "Required"),13));
        stack.Children.Add(Text("2. PawnIO Driver: "+(SensorSetup.DriverVersion ?? "Not Installed"),13));
        stack.Children.Add(Text("3. Driver Device Access: "+SensorSetup.DeviceAccess(),13));
        stack.Children.Add(Text($"4. Available Sensors: {live?.Sample?.Sensors.Count ?? 0}",13));
        stack.Children.Add(Text("5. CPU Temperature: "+(live?.Sample is { } sample && Telemetry.CpuTemperature(sample) is float temp ? Temperature(temp) : "Unavailable"),13));
        stack.Children.Add(Text("CPU and motherboard sensors need administrator access and the official signed PawnIO driver. Installation downloads the pinned official 2.2.0 release and verifies its SHA-256 before starting it.",12,"#A4ADBF"));
        var state=Text(monitor.SensorWarning ?? "No Sensor Access Errors Reported",12,"#A4ADBF");state.Margin=new Thickness(0,12,0,12);stack.Children.Add(state);
        var install=new Button {Content=SensorSetup.DriverVersion is null ? "Install Sensor Driver" : "Repair Sensor Driver",HorizontalAlignment=HorizontalAlignment.Left,Background=Brush("#761C29")};
        install.Click+=async (_,_)=>{install.IsEnabled=false;try{state.Text="Downloading And Verifying Official Driver…";int exit=await SensorSetup.InstallAsync();state.Text=exit==0 ? "Driver Installed · Restart ApexSys To Enable Sensors" : "Driver Installer Exited With Code "+exit;}catch(Exception ex){state.Text=ex.Message;}finally{install.IsEnabled=true;}};stack.Children.Add(install);
        var restart=new Button {Content="Restart ApexSys",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,10,0,0)};restart.Click+=(_,_)=>{try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=true,Verb="runas"});Close();}catch(Exception ex){state.Text=ex.Message;}};stack.Children.Add(restart);
        foreach(string warning in monitor.DeviceWarnings)stack.Children.Add(Text(warning,11,"#A4ADBF"));Body.Children.Add(Panel(stack));
    }
    private void RenderSnapshotComparison()
    {
        var actions=new WrapPanel {Margin=new Thickness(0,0,0,12)};
        void Choose(string label,bool baseline)
        {
            var button=new Button {Content=label,Margin=new Thickness(0,0,8,0)};button.Click+=(_,_)=>{var dialog=new OpenFileDialog {Filter="ApexSys Snapshot (*.json)|*.json"};if(dialog.ShowDialog(this)!=true)return;try{var data=Reports.Load(dialog.FileName);if(baseline)comparisonBaseline=data;else comparisonTarget=data;Render();}catch(Exception ex){StatusLabel.Text=ex.Message;}};actions.Children.Add(button);
        }
        Choose("Open Baseline",true);Choose("Open Comparison",false);var current=new Button {Content="Compare With Current"};current.Click+=(_,_)=>{comparisonTarget=ReportSnapshot();Render();};actions.Children.Add(current);Body.Children.Add(actions);
        if(comparisonBaseline is null || comparisonTarget is null){Body.Children.Add(Panel(Text("Choose A Baseline And A Comparison Snapshot",15)));return;}
        var changes=SnapshotTools.Compare(comparisonBaseline,comparisonTarget);Body.Children.Add(Text($"Snapshot Changes · {changes.Count}",16));
        if(changes.Count==0)Body.Children.Add(Panel(Text("No Inventory Differences",15)));
        foreach(var change in changes)Body.Children.Add(Panel(new StackPanel {Children={Text(UiLabels.Header(change.Component)+" · "+UiLabels.Header(change.Property),12),Text("Before: "+change.Before,11,"#A4ADBF"),Text("After: "+change.After,11)}}));
    }
    private void RenderBenchmarkComparison()
    {
        List<BenchmarkResult> history;try{history=BenchmarkStore.Load(benchmarkStorePath);}catch(Exception ex){Body.Children.Add(Panel(Text(ex.Message,13)));return;}
        if(history.Count<2){Body.Children.Add(Panel(Text("Complete Two Benchmarks To Compare Results",15)));return;}
        var stack=new StackPanel();stack.Children.Add(Text("Compare Benchmark Runs",17));
        string Name(int i)=>$"{i+1}. {history[i].CompletedAt:g} · {history[i].Profile} · {history[i].Cpu}";
        var names=Enumerable.Range(0,history.Count).Select(i=>(object)Name(i)).ToList();var left=Picker(names,names[1]);var right=Picker(names,names[0]);stack.Children.Add(left);stack.Children.Add(right);
        var results=new StackPanel();stack.Children.Add(results);
        void Compare()
        {
            results.Children.Clear();var a=history[left.SelectedIndex];var b=history[right.SelectedIndex];
            bool matching=a.Version==b.Version && a.Cpu==b.Cpu && a.Runtime==b.Runtime && a.MemoryTotal==b.MemoryTotal && a.MultiThread.Workers==b.MultiThread.Workers;
            results.Children.Add(Text(matching ? "Matching Hardware And Workload" : "Different Hardware Or Workload · Interpret Comparisons Carefully",12,"#A4ADBF"));
            foreach(var row in new[]{("Single-Thread CPU",a.SingleThread,b.SingleThread),("Multi-Thread CPU",a.MultiThread,b.MultiThread),("Memory Copy",a.MemoryCopy,b.MemoryCopy)})results.Children.Add(Panel(Text($"{row.Item1}\nBaseline: {row.Item2.MegabytesPerSecond:N1} MB/s    Comparison: {row.Item3.MegabytesPerSecond:N1} MB/s\nChange: {(row.Item3.MegabytesPerSecond/row.Item2.MegabytesPerSecond-1)*100:+0.0;-0.0;0.0}%",13)));
        }
        left.SelectionChanged+=(_,_)=>Compare();right.SelectionChanged+=(_,_)=>Compare();Compare();Body.Children.Add(Panel(stack));
    }
}
