using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation;
using Microsoft.Win32;

namespace HardwareLens;

public partial class MainWindow : Window
{
    private void MinimizeWindow(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    private void MaximizeWindow(object sender, RoutedEventArgs e)
    {
        if(WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    private void CloseWindow(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);
    private void WindowStateChanged(object? sender, EventArgs e)
    {
        if(MaximizeGlyph is null) return;
        bool maximized = WindowState == WindowState.Maximized;
        MaximizeGlyph.Text = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
        AutomationProperties.SetName(MaximizeButton, maximized ? "Restore" : "Maximize");
    }
    private readonly MonitorService monitor = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<string, Button> navigation = [];
    private readonly ActivityChart chart = new();
    private Snapshot? live, snapshot;
    private string category = "Overview";
    private bool paused, busy, scanning, fahrenheit, closing;
    private TextBlock? cpuValue, memoryValue, temperatureValue, memoryHint, temperatureHint, netValue, gpuTemperatureValue, gpuUsageValue, gpuHint;
    public Task? Initialization { get; private set; }
    public Snapshot? Current => snapshot ?? live;
    public bool IsSnapshot => snapshot is not null;
    public ActivityChart Chart => chart;
    private static Brush Brush(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    private static TextBlock Text(string text, double size = 13, string color = "#EBEDF4") => new() { Text = text, FontSize = size, Foreground = Brush(color), VerticalAlignment = VerticalAlignment.Center };
    private static Border Panel(UIElement child, Thickness? margin = null) => new() { Background = Brush("#22252E"), BorderBrush = Brush("#303440"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(14), Margin = margin ?? new Thickness(0,0,0,12), Child = child };
    public MainWindow()
    {
        InitializeComponent();
        SearchBox.Text = "";
        SearchBox.Tag = "Search hardware…";
        string[] icons = ["▦","▤","▣","▥","▧","▱","◫","◉","♫","⌘","⌁","∿","◴"];
        for (int i=0;i<Inventory.Names.Length;i++)
        {
            string name = Inventory.Names[i];
            var button = new Button { Content = $"{icons[i]}    {name}", HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10,8,4,8), Margin = new Thickness(0,0,0,3), FontSize = 12, Background = Brushes.Transparent };
            // A stretching content panel preserves left alignment inside the shared rounded template.
            button.Content = new TextBlock { Text = $"{icons[i]}    {name}", Width = 136 };
            button.Click += (_,_) => SelectCategory(name);
            navigation.Add(name, button); Navigation.Children.Add(button);
        }
        timer.Tick += async (_,_) => await Poll();
        Loaded += (_,_) => Initialization = InitializeAsync();
        Closed += (_,_) => { closing = true; benchmarkCancellation?.Cancel(); timer.Stop(); if (!busy && !scanning) monitor.Dispose(); };
        Render();
    }
    private async Task InitializeAsync()
    {
        scanning = true;
        try
        {
            var captured = await Task.Run(() => { var result = Inventory.Capture(); monitor.Initialize(); return result; });
            if (closing) return;
            live = captured;
            if(monitor.SensorWarning is not null) live.Warnings.Add(monitor.SensorWarning);
            if(snapshot is null) MachineLabel.Text = $"{live.Machine.ToUpperInvariant()} / SYSTEM INFORMATION";
            ExportButton.IsEnabled = true; RefreshButton.IsEnabled = true;
        }
        catch (Exception e) { StatusLabel.Text = "Scan failed: " + e.Message; }
        finally { scanning = false; if(closing) monitor.Dispose(); }
        if(closing) return;
        Render(); await Poll(); timer.Start();
    }
    public async Task Poll()
    {
        if (busy || scanning || paused || snapshot is not null || closing || live is null) return;
        busy = true;
        try
        {
            var sample = await Task.Run(monitor.Read);
            if (closing || paused || snapshot is not null) return;
            live.Sample = sample; live.CapturedAt = sample.Time;
            chart.Add(sample);
            if(category == "Overview" && string.IsNullOrWhiteSpace(SearchBox.Text)) UpdateMetrics();
            else if(category == "Sensors") Render();
            LiveLabel.Text = "●  LIVE · 2 SEC";
            StatusLabel.Text = $"Updated {sample.Time:HH:mm:ss}  ·  {sample.Sensors.Count} available sensors  ·  Reports include device identifiers and network addresses.";
        }
        catch(Exception e) { LiveLabel.Text = "●  READ ERROR"; StatusLabel.Text = "Live readings: " + e.Message; }
        finally { busy = false; if(closing) monitor.Dispose(); }
    }
    public void SelectCategory(string name)
    {
        category = name; SearchBox.Text = ""; ContentScroll.ScrollToTop(); Render();
    }
    private void Render()
    {
        if(Body is null) return;
        foreach(var n in navigation) { n.Value.Background = Brush(n.Key == category ? "#3B252E" : "#1D2028"); n.Value.Foreground = Brush(n.Key == category ? "#FF7B89" : "#A3AABB"); }
        PageTitle.Text = category == "Overview" ? "System overview" : category;
        PageSubtitle.Text = snapshot is not null ? $"Saved snapshot · {snapshot.Machine} · {snapshot.CapturedAt:g}" : category == "Overview" ? "A closer look at what powers your PC." : category == "Sensors" ? "Live readings reported by your hardware. Unsupported sensors stay unavailable." : "Device specifications reported by Windows.";
        if(category=="Benchmark") PageSubtitle.Text="Measure CPU and memory performance. Compare your runs on this PC.";
        if(chart.Parent is System.Windows.Controls.Panel chartParent) chartParent.Children.Remove(chart);
        Body.Children.Clear();
        if(Current is null) { Body.Children.Add(Panel(Text("Scanning your computer… Hardware details will appear here.",16))); return; }
        SearchBox.IsEnabled=category!="Benchmark";
        PageActions.Visibility=category=="Benchmark" ? Visibility.Collapsed : Visibility.Visible;
        SearchRow.Visibility=category=="Benchmark" ? Visibility.Collapsed : Visibility.Visible;
        if(category=="Benchmark") RenderBenchmark();
        else if(category == "Overview" && string.IsNullOrWhiteSpace(SearchBox.Text)) RenderOverview();
        else if(category == "Sensors") RenderSensors();
        else RenderDetails(category == "Overview" ? Current.Categories : Current.Categories.Where(c => c.Name == category));
    }
    private void RenderOverview()
    {
        var metrics = new Grid { Margin = new Thickness(0,0,0,2) };
        for(int i=0;i<3;i++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
        (Border Card,TextBlock Value,TextBlock Hint) Metric(string title)
        {
            var stack = new StackPanel(); stack.Children.Add(Text(title,10,"#A0A7B9"));
            var value = Text("—",28); value.Margin = new Thickness(0,9,0,7); stack.Children.Add(value);
            var hint = Text("Waiting for first reading",11,"#969DAE"); stack.Children.Add(hint);
            return (Panel(stack,new Thickness(0,0,8,12)),value,hint);
        }
        var cpu = Metric("CPU UTILIZATION"); cpuValue=cpu.Value; cpu.Hint.Text = "Across all logical processors";
        var mem = Metric("MEMORY IN USE"); memoryValue=mem.Value; memoryHint=mem.Hint;
        var temp = Metric("CPU TEMPERATURE"); temperatureValue=temp.Value; temperatureHint=temp.Hint;
        metrics.Children.Add(cpu.Card); Grid.SetColumn(mem.Card,1);metrics.Children.Add(mem.Card);Grid.SetColumn(temp.Card,2);metrics.Children.Add(temp.Card);
        Body.Children.Add(metrics);
        var gpuRow = new Grid();gpuRow.ColumnDefinitions.Add(new ColumnDefinition());gpuRow.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(2,GridUnitType.Star)});
        var gpuTemp=Metric("GPU TEMPERATURE");gpuTemperatureValue=gpuTemp.Value;gpuTemp.Hint.Text="GPU core sensor";
        var gpuLoad=Metric("GPU USAGE");gpuUsageValue=gpuLoad.Value;gpuHint=gpuLoad.Hint;
        gpuRow.Children.Add(gpuTemp.Card);Grid.SetColumn(gpuLoad.Card,1);gpuRow.Children.Add(gpuLoad.Card);Body.Children.Add(gpuRow);
        var activityGrid = new Grid();activityGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5,GridUnitType.Star) });activityGrid.ColumnDefinitions.Add(new ColumnDefinition());
        var activity = new StackPanel(); var head = new DockPanel();head.Children.Add(Text("Activity",14)); var legend = Text("CPU / MEMORY",9,"#9DA5BA"); legend.HorizontalAlignment=HorizontalAlignment.Right;head.Children.Add(legend);activity.Children.Add(head);
        chart.Margin = new Thickness(0,14,0,8);activity.Children.Add(chart);
        activity.Children.Add(Text(snapshot is null ? "CPU in red · memory in gray · 2-second sampling" : "Snapshot view · historical chart is not recorded",10,"#969DAE"));
        activityGrid.Children.Add(Panel(activity,new Thickness(0,0,12,12)));
        var glance = new StackPanel();glance.Children.Add(Text("At a glance",14));
        void Glance(string label,string value) { var l=Text(label,10,"#969DAE");l.Margin=new Thickness(0,17,0,5);glance.Children.Add(l);glance.Children.Add(Text(value,12)); }
        Glance("PROCESSOR",First("Processor")); Glance("OPERATING SYSTEM",First("Operating system"));
        var netLabel = Text("NETWORK · RECEIVE / SEND",10,"#969DAE");netLabel.Margin = new Thickness(0,17,0,5);glance.Children.Add(netLabel);netValue=Text("—",12);glance.Children.Add(netValue);
        var glancePanel=Panel(glance);Grid.SetColumn(glancePanel,1);activityGrid.Children.Add(glancePanel);Body.Children.Add(activityGrid);
        var inventory = new StackPanel();inventory.Children.Add(Text("Hardware inventory",14));
        foreach(var name in new[]{"Processor","Memory","Motherboard","Graphics","Storage","Operating system"})
        {
            var row=new Grid { Margin = new Thickness(0,12,0,0) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
            row.Children.Add(Text(name,12,"#969DAE"));var value=Text(First(name),13);Grid.SetColumn(value,1);row.Children.Add(value);
            var button=new Button { Content="View  →",Padding=new Thickness(10,5,10,5),FontSize=11,Margin=new Thickness(12,0,0,0) };button.Click+=(_,_)=>SelectCategory(name);Grid.SetColumn(button,2);row.Children.Add(button);inventory.Children.Add(row);
        }
        Body.Children.Add(Panel(inventory));
        var benchmarkButton=new Button {Content="Open CPU + memory benchmark  →",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};
        benchmarkButton.Click+=(_,_)=>SelectCategory("Benchmark");Body.Children.Add(benchmarkButton);
        Body.Children.Add(Text("Sensor access depends on your hardware and Windows permissions. CPU temperatures may require running as administrator. Windows device status is not a full S.M.A.R.T. health assessment.",11,"#9299AA"));
        UpdateMetrics();
    }
    private string First(string name)
    {
        var list=Current?.Categories.FirstOrDefault(c=>c.Name==name)?.Devices;
        if(list is null || list.Count==0) return "No device reported";
        if(name=="Memory") return string.Join(" · ",list.Where(d=>d.Details.Any(p=>p.Name=="Capacity")).Select(d=>d.Details.First(p=>p.Name=="Capacity").Value)) is { Length: >0 } sizes ? sizes : "See memory details";
        return list[0].Name;
    }
    private string Temperature(float value) => fahrenheit ? $"{value*1.8+32:0.#} °F" : $"{value:0.#} °C";
    private void UpdateMetrics()
    {
        if(Current?.Sample is not { } s || cpuValue is null) return;
        cpuValue.Text=s.CpuPercent is double c ? $"{c:0.#} %" : "—";
        memoryValue!.Text=Inventory.Bytes(s.MemoryUsed);memoryHint!.Text=$"{s.MemoryPercent:0.#}% of {Inventory.Bytes(s.MemoryTotal)} usable";
        var cpuNames=Current.Categories.FirstOrDefault(c=>c.Name=="Processor")?.Devices.Select(d=>d.Name).ToHashSet() ?? [];
        var temps=s.Sensors.Where(x=>x.Type=="Temperature" && x.Value.HasValue && cpuNames.Contains(x.Hardware)).ToList();
        // Hardware monitor and WMI names can differ slightly, so also recognize explicit CPU sensor labels.
        if(temps.Count==0) temps=s.Sensors.Where(x=>x.Type=="Temperature" && x.Value.HasValue && (x.Name.StartsWith("CPU",StringComparison.OrdinalIgnoreCase) || x.Hardware.Contains("Ryzen",StringComparison.OrdinalIgnoreCase) || x.Hardware.Contains("Intel Core",StringComparison.OrdinalIgnoreCase))).ToList();
        temperatureValue!.Text=temps.Count>0 ? Temperature(temps.Max(x=>x.Value!.Value)) : "Unavailable";
        temperatureValue.FontSize=temps.Count>0 ? 28 : 20;
        temperatureHint!.Text=temps.Count>0 ? "Hottest reported CPU sensor" : snapshot is not null ? "Not recorded in this snapshot" : MonitorService.AccessWarning is { } warning ? warning.Contains("driver") ? "PawnIO driver missing · see Collection notes" : "Administrator access required" : "No compatible CPU temperature reported";
        var gpu=GpuMetrics.Select(Current);
        gpuTemperatureValue!.Text=gpu?.Temperature is float gpuTemp ? Temperature(gpuTemp) : "Unavailable";
        gpuTemperatureValue.FontSize=gpu?.Temperature is not null ? 28 : 20;
        gpuUsageValue!.Text=gpu?.Usage is float load ? $"{load:0.#} %" : "Unavailable";
        gpuUsageValue.FontSize=gpu?.Usage is not null ? 28 : 20;
        gpuHint!.Text=gpu?.Name ?? "No compatible GPU core sensor reported";
        if(netValue is not null) netValue.Text=$"↓ {Inventory.Bytes((ulong)Math.Max(0,s.ReceiveBytesPerSecond))}/s   ↑ {Inventory.Bytes((ulong)Math.Max(0,s.SendBytesPerSecond))}/s";
    }
    private void RenderDetails(IEnumerable<Category> categories)
    {
        int count=0;string query=SearchBox.Text.Trim();
        foreach(var c in categories)
        foreach(var d in c.Devices)
        {
            bool deviceMatch=d.Name.Contains(query,StringComparison.OrdinalIgnoreCase) || c.Name.Contains(query,StringComparison.OrdinalIgnoreCase);
            var details=d.Details.Where(p=>deviceMatch || p.Name.Contains(query,StringComparison.OrdinalIgnoreCase) || p.Value.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();
            if(details.Count==0) continue;
            var stack=new StackPanel(); var header=new DockPanel();
            var copy=new Button { Content="Copy",FontSize=11,Padding=new Thickness(10,5,10,5),HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(12,0,0,0) };
            copy.Click+=(_,_)=> { try { Clipboard.SetText(d.Name+Environment.NewLine+string.Join(Environment.NewLine,d.Details.Select(p=>$"{p.Name}: {p.Value}")));StatusLabel.Text="Device details copied."; } catch(Exception e) { StatusLabel.Text="Clipboard: "+e.Message; } };
            DockPanel.SetDock(copy,Dock.Right);header.Children.Add(copy);header.Children.Add(Text(d.Name,16));stack.Children.Add(header);
            foreach(var p in details)
            {
                var row=new Grid { Margin=new Thickness(0,14,0,0) };row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(170) });row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(Text(p.Name,12,"#969DAE"));var value=Text(p.Value,13);Grid.SetColumn(value,1);row.Children.Add(value);stack.Children.Add(row);
            }
            Body.Children.Add(Panel(stack));count++;
        }
        if(count==0) Body.Children.Add(Panel(Text(query.Length>0 ? "No matching hardware or specifications." : "No devices reported in this category.",15,"#A3ABBD")));
    }
    private void RenderSensors()
    {
        var readings=Current?.Sample?.Sensors ?? [];
        string q=SearchBox.Text.Trim();
        var groups=readings.Where(s=>s.Hardware.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Type.Contains(q,StringComparison.OrdinalIgnoreCase)).GroupBy(s=>s.Hardware);
        var cats=groups.Select(g=>new Category("Sensors",[new Device(g.Key,g.Select(s=>new Detail($"{s.Name} · {s.Type}",s.Value is float v ? s.Type=="Temperature" ? Temperature(v) : $"{v:0.##} {s.Unit}" : "Unavailable")).ToList())])).ToList();
        if(cats.Count==0) { Body.Children.Add(Panel(Text(q.Length>0 ? "No sensors match this search." : "No sensors reported. Your hardware may require administrator access or may not expose compatible sensors.",15,"#A3ABBD")));return; }
        // Already filtered by sensor name/type above; render all surviving properties.
        foreach(var c in cats)
        {
            var stack=new StackPanel();stack.Children.Add(Text(c.Devices[0].Name,16));
            foreach(var p in c.Devices[0].Details)
            {
                var row=new Grid { Margin=new Thickness(0,14,0,0) };row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(160) });row.Children.Add(Text(p.Name,12,"#A0A8BA"));var value=Text(p.Value,13);Grid.SetColumn(value,1);row.Children.Add(value);stack.Children.Add(row);
            }
            Body.Children.Add(Panel(stack));
        }
    }
    private void SearchChanged(object sender,TextChangedEventArgs e) => Render();
    private void ToggleUnits(object sender,RoutedEventArgs e) { fahrenheit=!fahrenheit;UnitButton.Content=fahrenheit ? "°F" : "°C";Render(); }
    private void TogglePause(object sender,RoutedEventArgs e)
    {
        paused=!paused;PauseButton.Content=paused ? "Resume" : "Pause";LiveLabel.Text=paused ? "●  PAUSED" : "●  LIVE · 2 SEC";
    }
    private async void Rescan(object sender,RoutedEventArgs e)
    {
        if(scanning || busy || snapshot is not null) return;
        scanning=true;RefreshButton.IsEnabled=false;StatusLabel.Text="Rescanning hardware…";
        try { live=await Task.Run(Inventory.Capture);if(closing)return;Render();StatusLabel.Text="Hardware inventory refreshed."; }
        catch(Exception ex) { StatusLabel.Text="Rescan failed: "+ex.Message; }
        finally { scanning=false;RefreshButton.IsEnabled=true;if(closing)monitor.Dispose(); }
        await Poll();
    }
    private void ExportReport(object sender,RoutedEventArgs e)
    {
        if(Current is null)return;
        var dialog=new SaveFileDialog { FileName=$"HardwareLens-{Current.CapturedAt:yyyyMMdd-HHmmss}",Filter="Hardware Lens snapshot (*.json)|*.json|Text report (*.txt)|*.txt|XML report (*.xml)|*.xml",DefaultExt=".json",Title="Save report · includes serial numbers and network addresses" };
        if(dialog.ShowDialog(this)!=true)return;
        try { Reports.Save(Current,dialog.FileName);StatusLabel.Text="Saved report to "+dialog.FileName; }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"Could not save report",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    private void OpenSnapshot(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFileDialog { Filter="Hardware Lens snapshot (*.json)|*.json",Title="Open Hardware Lens snapshot" };
        if(dialog.ShowDialog(this)!=true)return;
        try { LoadSnapshot(dialog.FileName); }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"Could not open snapshot",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    public void LoadSnapshot(string path)
    {
        var data=Reports.Load(path);snapshot=data;chart.Clear();LiveButton.Visibility=Visibility.Visible;PauseButton.IsEnabled=false;RefreshButton.IsEnabled=false;ExportButton.IsEnabled=true;
        MachineLabel.Text=$"{data.Machine} / SAVED SNAPSHOT";LiveLabel.Text="●  SNAPSHOT";StatusLabel.Text="Viewing saved data. Live monitoring resumes when you return to live.";Render();
    }
    private async void ReturnLive(object sender,RoutedEventArgs e)
    {
        snapshot=null;chart.Clear();LiveButton.Visibility=Visibility.Collapsed;PauseButton.IsEnabled=true;RefreshButton.IsEnabled=live is not null;MachineLabel.Text=$"{Environment.MachineName.ToUpperInvariant()} / SYSTEM INFORMATION";
        LiveLabel.Text=paused ? "●  PAUSED" : "●  LIVE · 2 SEC";Render();await Poll();
    }
    private void ShowDiagnostics(object sender,RoutedEventArgs e)
    {
        var notes=Current?.Warnings.ToList() ?? [];
        if(monitor.SensorWarning is not null && snapshot is null && !notes.Contains(monitor.SensorWarning))notes.Add(monitor.SensorWarning);
        MessageBox.Show(this,notes.Count>0 ? string.Join("\n\n",notes) : "No collection errors were reported.\n\nHardware and Windows permissions determine which sensors are available. Windows device status is not a full S.M.A.R.T. health assessment.\n\nHardware Lens is an independent app inspired by Speccy; it is not affiliated with Piriform or CCleaner.","Collection notes",MessageBoxButton.OK,MessageBoxImage.Information);
    }
}
