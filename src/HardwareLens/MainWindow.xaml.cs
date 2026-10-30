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
        ApplyWindowModeLayout();
    }
    private readonly MonitorService monitor = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<string, Button> navigation = [];
    private readonly ActivityChart chart = new();
    private Snapshot? live, snapshot;
    private string category = "Overview";
    private bool paused, busy, scanning, fahrenheit, closing;
    public Task? Initialization { get; private set; }
    public Snapshot? Current => snapshot ?? live;
    public bool IsSnapshot => snapshot is not null;
    public ActivityChart Chart => chart;
    private static Brush Brush(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    private static TextBlock Text(string text, double size = 13, string color = "#FFFFFF") => new() { Text = text, FontSize = size, Foreground = Brush(color), VerticalAlignment = VerticalAlignment.Center };
    private static Border Panel(UIElement child, Thickness? margin = null) => new() { Background = Brush("#101012"), BorderBrush = SurfaceBorder(), BorderThickness = new Thickness(0,0,0,1), CornerRadius = new CornerRadius(0), Padding = new Thickness(14), Margin = margin ?? new Thickness(0,0,0,12), Child = child, Effect = null };
    public MainWindow()
    {
        InitializeComponent();
        InitializeSimulation();
        InitializeFixedShell();
        try{settings=UserSettings.Load();}catch(Exception ex){StatusLabel.Text="Settings: "+ex.Message;}
        fahrenheit=settings.Fahrenheit;SynchronizeTemperatureSwitch();
        SearchBox.Text = "";
        SearchBox.Tag = "Search hardware…";
        string[] icons = ["▦","▤","▣","▥","▧","▱","◫","◉","♫","⌘","⌁","∿","◴"];
        for (int i=0;i<Inventory.Names.Length;i++)
        {
            string name = Inventory.Names[i];
            var button = new Button { Content = $"{icons[i]}    {name}", HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10,8,4,8), Margin = new Thickness(0,0,0,3), FontSize = 12, BorderBrush = Brushes.Transparent, Background = Brushes.Transparent };
            // A stretching content panel preserves left alignment inside the shared rounded template.
            button.Content = new TextBlock { Text = CompactNavigation(name), TextTrimming=TextTrimming.CharacterEllipsis, TextWrapping=TextWrapping.NoWrap };button.ToolTip=UiLabels.Header(name);button.FontSize=10;button.Padding=new Thickness(4,4,4,4);button.Margin=new Thickness(2,0,2,2);
            button.Click += (_,_) => SelectCategory(name);
            navigation.Add(name, button); Navigation.Children.Add(button);
        }
        timer.Tick += async (_,_) => await Poll();
        ContentHost.SizeChanged += (_,_) => ApplyWindowModeLayout();
        Activated+=(_,_)=>UpdatePollingInterval();Deactivated+=(_,_)=>UpdatePollingInterval();
        Loaded += (_,_) => Initialization = InitializeAsync();
        Closed += (_,_) => { closing = true; thermalNotifier.Dispose();benchmarkCancellation?.Cancel(); timer.Stop(); if (!busy && !scanning) monitor.Dispose(); };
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
            AddDashboardEvent("Monitoring Started","Sensors","Active");
            if(monitor.SensorWarning is not null) live.Warnings.Add(monitor.SensorWarning);
            if(snapshot is null) MachineLabel.Text = $"{live.Machine.ToUpperInvariant()} / System Information";
            ExportButton.IsEnabled = true; RefreshButton.IsEnabled = true;
        }
        catch (Exception e) { StatusLabel.Text = "Scan failed: " + e.Message; }
        finally { scanning = false; if(closing) monitor.Dispose(); }
        if(closing) return;
        Render(); await Poll(); timer.Start();
    }
    public async Task Poll()
    {
        UpdatePollingInterval();
        if (busy || scanning || paused || snapshot is not null || closing || live is null || IsSimulation) return;
        busy = true;
        try
        {
            var sample = await Task.Run(monitor.Read);
            if (closing || paused || snapshot is not null || IsSimulation) return;
            live.Sample = sample; live.CapturedAt = sample.Time;
            chart.Add(sample);RecordTelemetry(sample);dashboardEvents.ObserveMemory(sample);UpdateSharedHeader();UpdateDenseOverview();UpdateDashboardOverview();
            if(category == "Overview" && string.IsNullOrWhiteSpace(SearchBox.Text)) UpdateMetrics();
            else if(category == "Sensors") UpdateSensorView(sample);
            LiveLabel.Text = $"●  Live · {timer.Interval.TotalSeconds:0} Sec";
            StatusLabel.Text = $"Updated {sample.Time:HH:mm:ss}  ·  {sample.Sensors.Count} available sensors  ·  Reports include device identifiers and network addresses.";
        }
        catch(Exception e) { LiveLabel.Text = "●  READ ERROR"; StatusLabel.Text = "Live readings: " + e.Message; }
        finally { busy = false; if(closing) monitor.Dispose(); }
    }
    public void SelectCategory(string name)
    {
        if(IsSimulation){ExitSimulation();}
        category = name; SearchBox.Text = ""; ResetSharedPaging(); Render();
    }
    private void Render()
    {
        if(Body is null) return;
        if(IsSimulation){RenderSimulation();return;}
        foreach(var n in navigation) { n.Value.Background = Brush(n.Key == category ? "#681824" : "#08080A"); n.Value.Foreground = Brush(n.Key == category ? "#D48690" : "#A3AABB"); }
        UpdateDashboardNavigation();
        PageTitle.Text = category == "Overview" ? "System Overview" : UiLabels.Header(category);
        PageSubtitle.Text = snapshot is not null ? $"Saved snapshot · {snapshot.Machine} · {snapshot.CapturedAt:g}" : category == "Overview" ? "A closer look at what powers your PC." : category == "Sensors" ? "Live readings reported by your hardware. Unsupported sensors stay unavailable." : "Device specifications reported by Windows.";
        if(category=="Benchmark") PageSubtitle.Text="Measure CPU and memory performance. Compare your runs on this PC.";
        if(chart.Parent is System.Windows.Controls.Panel chartParent) chartParent.Children.Remove(chart);
        BeginSharedContent();Body.Children.Clear();
        if(Current is null) { Body.Children.Add(Panel(Text("Scanning your computer… Hardware details will appear here.",16))); return; }
        bool compactOverview=category=="Overview" && string.IsNullOrWhiteSpace(SearchBox.Text);
        PageSubtitle.Visibility=compactOverview ? Visibility.Collapsed : Visibility.Visible;
        PageTitle.FontSize=11;
        PageHeader.Margin=compactOverview ? new Thickness(0,3,0,6) : new Thickness(0,7,0,14);
        SearchRow.Margin=compactOverview ? new Thickness(0,8,0,0) : new Thickness(0);
        ToolbarRow.Height=new GridLength(0);
        ContentHost.Padding=new Thickness(0);
        SearchBox.IsEnabled=category!="Benchmark" && !AdvancedViews.Contains(category);
        PageActions.Visibility=category=="Benchmark" || (AdvancedViews.Contains(category) && category!="Thermal History") ? Visibility.Collapsed : Visibility.Visible;
        SearchRow.Visibility=category=="Benchmark" || AdvancedViews.Contains(category) ? Visibility.Collapsed : Visibility.Visible;
        UpdateSharedHeader();
        if(AdvancedViews.Contains(category))RenderAdvanced();
        else if(category=="Benchmark") RenderBenchmark();
        else if(category == "Overview" && string.IsNullOrWhiteSpace(SearchBox.Text)) RenderOverview();
        else if(category == "Sensors") RenderSensors();
        else RenderDetails(category == "Overview" ? Current.Categories : Current.Categories.Where(c => c.Name == category));
        if(category!="Overview" || !string.IsNullOrWhiteSpace(SearchBox.Text))FinalizeSharedPaging();
    }
    private string First(string name)
    {
        var list=Current?.Categories.FirstOrDefault(c=>c.Name==name)?.Devices;
        if(list is null || list.Count==0) return "No device reported";
        if(name=="Memory") return string.Join(" · ",list.Where(d=>d.Details.Any(p=>p.Name=="Capacity")).Select(d=>d.Details.First(p=>p.Name=="Capacity").Value)) is { Length: >0 } sizes ? sizes : "See memory details";
        return list[0].Name;
    }
    private string Temperature(float value) => fahrenheit ? $"{value*1.8+32:0.#} °F" : $"{value:0.#} °C";
    private void UpdateMetrics()=>UpdateDashboardOverview();
    private void LegacyRenderDetails(IEnumerable<Category> categories)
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
            copy.Click+=(_,_)=> { try { var copied=settings.RedactReports ? SnapshotTools.Redact(new Snapshot {Machine=Current?.Machine ?? Environment.MachineName,Categories=[new Category("Copied Device",[d])]}).Categories[0].Devices[0] : d; Clipboard.SetText(copied.Name+Environment.NewLine+string.Join(Environment.NewLine,copied.Details.Select(p=>$"{p.Name}: {p.Value}")));StatusLabel.Text=settings.RedactReports ? "Redacted device details copied." : "Device details copied."; } catch(Exception e) { StatusLabel.Text="Clipboard: "+e.Message; } };
            DockPanel.SetDock(copy,Dock.Right);header.Children.Add(copy);header.Children.Add(Text(d.Name,16));stack.Children.Add(header);
            foreach(var p in details)
            {
                var row=new Grid { Margin=new Thickness(0,14,0,0) };row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(170) });row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(Text(UiLabels.Header(p.Name),12,"#969DAE"));var value=Text(p.Value,13);Grid.SetColumn(value,1);row.Children.Add(value);stack.Children.Add(row);
            }
            Body.Children.Add(Panel(stack));count++;
        }
        if(count==0) Body.Children.Add(Panel(Text(query.Length>0 ? "No matching hardware or specifications." : "No devices reported in this category.",15,"#A3ABBD")));
    }
    private void LegacyRenderSensors()
    {
        SensorVisualRebuilds++;sensorValueLabels.Clear();
        var readings=Current?.Sample?.Sensors ?? [];
        string q=SearchBox.Text.Trim();
        var groups=readings.Where(s=>s.Hardware.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Type.Contains(q,StringComparison.OrdinalIgnoreCase)).GroupBy(s=>s.Hardware);
        var cats=groups.Select(g=>new Category("Sensors",[new Device(g.Key,g.Select(s=>new Detail($"{s.Name} · {s.Type}",s.Value is float v ? s.Type=="Temperature" ? Temperature(v) : $"{v:0.##} {s.Unit}" : "Unavailable")).ToList())])).ToList();
        if(cats.Count==0) { Body.Children.Add(Panel(Text(q.Length>0 ? "No sensors match this search." : "No sensors reported. Your hardware may require administrator access or may not expose compatible sensors.",15,"#A3ABBD")));return; }
        foreach(var group in readings.Where(s=>s.Hardware.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Type.Contains(q,StringComparison.OrdinalIgnoreCase)).GroupBy(s=>s.Hardware))
        {
            var stack=new StackPanel();stack.Children.Add(Text(group.Key,16));
            int index=0;
            foreach(var sensor in group)
            {
                var row=new Grid {Margin=new Thickness(0,14,0,0)};row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(160)});
                row.Children.Add(Text(sensor.Name+" · "+sensor.Type,12,"#A0A8BA"));var value=Text(SensorText(sensor),13);Grid.SetColumn(value,1);row.Children.Add(value);stack.Children.Add(row);
                sensorValueLabels[SensorKey(sensor,index++)]=value;
            }
            Body.Children.Add(Panel(stack));
        }
    }
    private string SensorText(SensorReading s)=>s.Value is float v ? s.Type=="Temperature" ? Temperature(v) : $"{v:0.##} {s.Unit}" : "Unavailable";
    private static string SensorKey(SensorReading s,int index)=>$"{s.Hardware}|{s.Name}|{s.Type}|{index}";
    public void UpdateSensorView(LiveSample sample)
    {
        var readings=FilteredSensors(sample).Select((sensor,index)=>(sensor,index)).Skip(sensorPage*SensorPageSize).Take(SensorPageSize).ToList();
        if(!readings.Select(x=>SensorKey(x.sensor,x.index)).ToHashSet().SetEquals(sensorValueLabels.Keys)){Render();return;}
        foreach(var row in readings)sensorValueLabels[SensorKey(row.sensor,row.index)].Text=SensorText(row.sensor);
    }
    private void SearchChanged(object sender,TextChangedEventArgs e) {ResetSharedPaging();sensorPage=0;Render();}
    private void SynchronizeTemperatureSwitch()
    {
        UnitButton.IsChecked=fahrenheit;
        UnitButton.ToolTip=fahrenheit ? "Current Units: Fahrenheit (°F). Turn Off To Use Celsius (°C)." : "Current Units: Celsius (°C). Turn On To Use Fahrenheit (°F).";
    }
    public string FormatTemperature(float value)=>Temperature(value);
    private double DisplayTemperatureValue(double celsius)=>fahrenheit ? celsius*1.8+32 : celsius;
    private string TemperatureUnit=>fahrenheit ? "°F" : "°C";
    private void ToggleUnits(object sender,RoutedEventArgs e) { fahrenheit=!fahrenheit;settings.Fahrenheit=fahrenheit;try{settings.Save();}catch(Exception ex){StatusLabel.Text=ex.Message;}SynchronizeTemperatureSwitch();Render(); }
    private void RestoreSourceStatus()
    {
        UpdatePollingInterval();PauseButton.Content=paused ? "Resume" : "Pause";
        if(snapshot is not null)
        {
            MachineLabel.Text="Saved Snapshot · "+snapshot.Machine;LiveLabel.Text="● Saved Snapshot";
            StatusLabel.Text=$"Viewing Saved Data · Frozen Snapshot · Captured {snapshot.CapturedAt:g}";return;
        }
        MachineLabel.Text="Live Monitoring · "+(live?.Machine??Environment.MachineName);
        LiveLabel.Text=paused ? "● Paused" : $"● Live · {timer.Interval.TotalSeconds:0} Sec";
        StatusLabel.Text=paused ? "Live Monitoring Paused · Readings Frozen" : live?.Sample is { } sample ? $"Live Monitoring · Latest Reading {sample.Time:HH:mm:ss}" : "Live Monitoring · Waiting For Readings";
    }
    private void TogglePause(object sender,RoutedEventArgs e)
    {
        paused=!paused;AddDashboardEvent(paused ? "Monitoring Paused" : "Monitoring Resumed","Manual",paused ? "Paused" : "Active");RestoreSourceStatus();
    }
    private async void Rescan(object sender,RoutedEventArgs e)
    {
        if(scanning || busy || snapshot is not null) return;
        scanning=true;RefreshButton.IsEnabled=false;StatusLabel.Text="Rescanning hardware…";
        try { ClearHealthResults();live=await Task.Run(Inventory.Capture);if(closing)return;Render();StatusLabel.Text="Hardware inventory refreshed."; }
        catch(Exception ex) { StatusLabel.Text="Rescan failed: "+ex.Message; }
        finally { scanning=false;RefreshButton.IsEnabled=true;if(closing)monitor.Dispose(); }
        await Poll();
    }
    private void ExportReport(object sender,RoutedEventArgs e)
    {
        if(IsSimulation){SaveSimulation(false);return;}
        if(Current is null)return;
        var dialog=new SaveFileDialog { FileName=$"ApexSys-{Current.CapturedAt:yyyyMMdd-HHmmss}",Filter="ApexSys snapshot (*.json)|*.json|Text report (*.txt)|*.txt|XML report (*.xml)|*.xml",DefaultExt=".json",Title=settings.RedactReports ? "Save Privacy-Safe Report" : "Save Full Report · Includes Identifiers" };
        if(dialog.ShowDialog(this)!=true)return;
        try { SaveReportTo(dialog.FileName);StatusLabel.Text="Saved report to "+dialog.FileName; }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"Could Not Save Report",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    private void OpenSnapshot(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFileDialog { Filter="ApexSys snapshot (*.json)|*.json",Title="Open ApexSys Snapshot" };
        if(dialog.ShowDialog(this)!=true)return;
        try { LoadSnapshot(dialog.FileName); }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"Could Not Open Snapshot",MessageBoxButton.OK,MessageBoxImage.Error); }
    }
    public void LoadSnapshot(string path)
    {
        var data=Reports.Load(path);AddDashboardEvent("Snapshot Opened","Snapshot","Frozen");snapshot=data;chart.Clear();LiveButton.Visibility=Visibility.Visible;PauseButton.IsEnabled=false;RefreshButton.IsEnabled=false;ExportButton.IsEnabled=true;
        RestoreSourceStatus();Render();
    }
    private async void ReturnLive(object sender,RoutedEventArgs e)
    {
        snapshot=null;AddDashboardEvent("Returned To Live","Sensors",paused ? "Paused" : "Active");chart.Clear();LiveButton.Visibility=Visibility.Collapsed;PauseButton.IsEnabled=true;RefreshButton.IsEnabled=live is not null;MachineLabel.Text=$"{Environment.MachineName.ToUpperInvariant()} / System Information";
        RestoreSourceStatus();Render();await Poll();
    }
    internal List<string> CollectionNotes()
    {
        IEnumerable<string> notes=Current?.Warnings??[];
        if(snapshot is null)notes=notes.Concat(HealthWarnings).Concat(monitor.DeviceWarnings).Concat(monitor.SensorWarning is null ? [] : [monitor.SensorWarning]);
        return notes.Distinct(StringComparer.Ordinal).ToList();
    }
    private void ShowDiagnostics(object sender,RoutedEventArgs e)
    {
        if(IsSimulation){ShowPagedText("Modeled Diagnostics",simulation!.DiagnosticsText());return;}
        var notes=CollectionNotes();
        ShowPagedText("Collection Notes",notes.Count>0 ? string.Join("\n\n",notes) : "No collection errors were reported.\n\nHardware and Windows permissions determine which sensors are available. Windows device status is not a full S.M.A.R.T. health assessment.\n\nApexSys is an independent app inspired by Speccy; it is not affiliated with Piriform or CCleaner.");
    }
}
