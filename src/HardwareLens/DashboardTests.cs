using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace HardwareLens;
public partial class App
{
    private async Task DashboardChecks(MainWindow window,string folder,Action<string,bool> check)
    {
        var sample=new LiveSample(DateTimeOffset.Now,null,90,90,100,0,0,[]);
        check("Dashboard rejects nonfinite and out-of-range CPU loads",DashboardReadings.Percent(double.NaN) is null && DashboardReadings.Percent(double.PositiveInfinity) is null && DashboardReadings.Percent(-1) is null && DashboardReadings.Percent(101) is null && DashboardReadings.Percent(0)==0);
        check("Dashboard derives memory from actual bytes and rejects invalid totals",DashboardReadings.MemoryPercent(sample)==90 && DashboardReadings.MemoryPercent(sample with {MemoryTotal=0}) is null && DashboardReadings.MemoryPercent(sample with {MemoryUsed=101}) is null);
        check("Dashboard rejects invalid volume capacities rather than displaying zero",DashboardReadings.StoragePercent(sample) is null && DashboardReadings.StoragePercent(sample with {SystemDriveTotal=100,SystemDriveFree=101}) is null && DashboardReadings.StoragePercent(sample with {SystemDriveTotal=100,SystemDriveFree=0})==100);
        var events=new DashboardEvents();events.ObserveMemory(sample);events.ObserveMemory(sample);events.ObserveMemory(sample with {MemoryUsed=70});events.ObserveMemory(sample with {MemoryUsed=70});events.ObserveMemory(sample with {MemoryUsed=85});
        check("Memory threshold events deduplicate and record recovery and recrossing",events.Entries.Select(e=>e.Event).SequenceEqual(new[]{"Memory Above 80%","Memory Below 80%","Memory Above 80%"}));
        for(int i=0;i<100;i++)events.Add("Event "+i,"Test","Complete");check("Dashboard event memory is bounded",events.Entries.Count==30 && events.Entries[0].Event=="Event 99");
        var sensors=new List<SensorReading>{new("Adapter A","GPU Core","Load",12,"%","GpuNvidia"),new("Adapter A","GPU Core","Temperature",42,"°C","GpuNvidia"),new("Adapter A","GPU Power","Power",22,"W","GpuNvidia"),new("Adapter B","GPU Core","Load",88,"%","GpuNvidia"),new("Adapter B","GPU Core","Temperature",72,"°C","GpuNvidia"),new("Adapter B","GPU Power","Power",122,"W","GpuNvidia")};
        var selected=new Snapshot {Sample=sample with {Sensors=sensors}};var gpu=GpuMetrics.Select(selected,"Adapter B");check("Dashboard GPU identity temperature usage and power share the selected adapter",gpu is {Name:"Adapter B",Temperature:72,Usage:88} && DashboardReadings.GpuPower(selected.Sample,gpu.Name)==122);
        var oldAdapterOnly=new Snapshot {Sample=sample with {Sensors=sensors.Where(s=>s.Hardware=="Adapter A").ToList()}};
        check("GPU history leaves a gap rather than substituting another adapter",DashboardReadings.HistoryPoint(oldAdapterOnly,"Adapter B").GpuTemperature is null && DashboardReadings.HistoryPoint(selected,"Adapter B").GpuTemperature==72);
        check("Dashboard missing and invalid power readings remain unavailable",DashboardReadings.GpuPower(sample,"Adapter B") is null && DashboardReadings.GpuPower(sample with {Sensors=[new("Adapter B","GPU Power","Power",float.NaN,"W","GpuNvidia") ]},"Adapter B") is null);
        string original=Path.Combine(folder,"dashboard-original.json");Reports.Save(window.Current!,original);
        string fixture=Path.Combine(folder,"dashboard-missing.json");Reports.Save(new Snapshot {Machine="Fixture",Categories=[new("Processor",[new("Fixture CPU",[])])],Sample=sample with {MemoryTotal=0,MemoryUsed=0,Sensors=[]}},fixture);window.LoadSnapshot(fixture);window.SelectCategory("Overview");window.UpdateLayout();
        check("Frozen snapshot dashboard excludes host history and missing metrics stay unavailable",window.DashboardMode=="Saved Snapshot · Frozen" && window.DashboardPoints.Count==1 && window.DashboardPoints[0].Cpu is null && window.DashboardPoints[0].Gpu is null && FindText(window,"Unavailable") && FindText(window,"Frozen"));
        var memoryUnavailable=new Snapshot {Machine="Fixture",Sample=sample with {MemoryTotal=0,MemoryUsed=0,Sensors=[new("Fixture CPU","CPU Package","Temperature",50,"°C","Cpu"),new("Fixture GPU","GPU Core","Temperature",40,"°C","GpuNvidia")]}};
        Reports.Save(memoryUnavailable,fixture);window.LoadSnapshot(fixture);window.SelectCategory("Overview");window.UpdateLayout();
        check("Unknown memory cannot produce a below-threshold or healthy memory claim",window.DashboardAttentionText.Contains("Memory Reading Is Unavailable") && !window.DashboardAttentionText.Contains("Below 80%"));
        SaveScreenshot(window,Path.Combine(folder,"dashboard-unavailable-snapshot.png"));
        int count=window.RecentDashboardEvents.Count;bool saveFailed=false;try{window.SaveReportTo(Path.Combine(folder,"missing-directory","report.json"));}catch(DirectoryNotFoundException){saveFailed=true;}
        check("Failed report save never records a completed event",saveFailed && window.RecentDashboardEvents.Count==count);
        window.SaveReportTo(Path.Combine(folder,"dashboard-export.json"));check("Completed report save records actual success",File.Exists(Path.Combine(folder,"dashboard-export.json")) && window.RecentDashboardEvents[0] is {Event:"Report Saved",Source:"Snapshot",Status:"Complete"});
        window.LoadSnapshot(original);((Button)window.FindName("LiveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(100);await window.Poll();window.SelectCategory("Overview");window.UpdateLayout();
        var range=Descendants<PagedComboBox>(window).Single(p=>System.Windows.Automation.AutomationProperties.GetName(p)=="Temperature History Range");range.SelectedIndex=1;window.UpdateLayout();check("Native temperature range selector changes history without losing timestamp provenance",range.SelectedItem?.ToString()=="Last 5 Minutes" && window.DashboardPoints.All(p=>p.Time<=window.Current!.Sample!.Time));
        window.Activate();range.Focus();await Task.Delay(100);
        void Key(ushort key){var input=new[]{new KeyInput(key,0),new KeyInput(key,2)};if(SendInput(2,input,System.Runtime.InteropServices.Marshal.SizeOf<KeyInput>())!=2)throw new InvalidOperationException("Keyboard input was not delivered.");}
        Key(0x73);await Task.Delay(150);bool rangeOpened=range.IsPickerOpen;Key(0x20);await Task.Delay(100);
        check("Temperature range supports F4 and Space keyboard selection",rangeOpened && range.SelectedIndex==0 && !range.IsPickerOpen);
        var nav=(System.Windows.Controls.Primitives.UniformGrid)window.FindName("Navigation");var hardware=nav.Children.OfType<Button>().Single(b=>b.Content?.ToString()=="Hardware");hardware.Focus();
        Key(0x20);await Task.Delay(120);var memoryItem=hardware.ContextMenu!.Items.OfType<MenuItem>().Single(m=>m.Header?.ToString()=="Memory");memoryItem.Focus();Key(0x0D);await Task.Delay(100);hardware.ContextMenu.IsOpen=false;window.UpdateLayout();
        check("Grouped hardware menu reaches Memory and exposes active section",((TextBlock)window.FindName("PageTitle")).Text=="Memory" && System.Windows.Automation.AutomationProperties.GetName(hardware).Contains("Selected"));
        window.SelectCategory("Overview");window.UpdateLayout();
        var temperatureSwitch=(System.Windows.Controls.Primitives.ToggleButton)window.FindName("UnitButton");
        var rawSample=window.Current!.Sample!;var rawTemperatures=rawSample.Sensors.Where(s=>s.Type=="Temperature").Select(s=>s.Value).ToArray();var originalLimits=UserSettings.Load();
        temperatureSwitch.Focus();Key(0x20);await Task.Delay(100);window.UpdateLayout();
        check("Fahrenheit switch is discoverable accessible and keyboard-operable",temperatureSwitch.IsChecked==true && temperatureSwitch.Content?.ToString()=="Fahrenheit (°F)" && temperatureSwitch.ToolTip?.ToString()?.Contains("Current Units: Fahrenheit")==true && System.Windows.Automation.AutomationProperties.GetHelpText(temperatureSwitch).Contains("Space"));
        check("Fahrenheit converts freezing and boiling points correctly",window.FormatTemperature(0)=="32 °F" && window.FormatTemperature(100)=="212 °F");
        check("Fahrenheit preference persists to the profile",UserSettings.Load().Fahrenheit);
        var reloadedWindow=new MainWindow();check("Reloading persisted settings restores the checked Fahrenheit switch",((System.Windows.Controls.Primitives.ToggleButton)reloadedWindow.FindName("UnitButton")).IsChecked==true);reloadedWindow.Close();
        check("Display units leave raw Celsius readings and alert limits unchanged",rawTemperatures.SequenceEqual(rawSample.Sensors.Where(s=>s.Type=="Temperature").Select(s=>s.Value)) && UserSettings.Load().CpuLimit==originalLimits.CpuLimit && UserSettings.Load().GpuLimit==originalLimits.GpuLimit);
        temperatureSwitch.Focus();Key(0x20);await Task.Delay(100);window.UpdateLayout();
        check("Keyboard switch returns to Celsius and persists the unchecked state",temperatureSwitch.IsChecked==false && !UserSettings.Load().Fahrenheit && window.FormatTemperature(0)=="0 °C" && window.FormatTemperature(100)=="100 °C");
        window.Configure(new UserSettings {Fahrenheit=true},false);check("Configuring temperature preferences synchronizes the switch and formatter",temperatureSwitch.IsChecked==true && window.FormatTemperature(0)=="32 °F");
        var traceFixture=window.LatestBenchmark!;var storedTrace=traceFixture.ThermalTrace.ToArray();traceFixture.ThermalTrace.Clear();traceFixture.ThermalTrace.AddRange([new(DateTimeOffset.Now.AddSeconds(-1),0,10,null,null),new(DateTimeOffset.Now,100,20,null,null)]);
        window.SelectCategory("Benchmark");window.UpdateLayout();
        var nextTrace=(Button)window.FindName("NextPage");for(int page=0;page<20 && !Descendants<HistoryChart>(window).Any() && nextTrace.IsEnabled;page++){nextTrace.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();}
        check("Benchmark displayed trace uses Fahrenheit without changing raw Celsius history",Descendants<HistoryChart>(window).SingleOrDefault() is {Unit:"°F"} benchmarkChart && benchmarkChart.Points[0].A==32 && benchmarkChart.Points[1].A==212 && FindText(window,"CPU Peak: 212 °F") && traceFixture.ThermalTrace[0].CpuTemperature==0 && traceFixture.ThermalTrace[1].CpuTemperature==100);
        traceFixture.ThermalTrace.Clear();traceFixture.ThermalTrace.AddRange(storedTrace);
        window.Configure(new UserSettings(),false);window.SelectCategory("Overview");window.UpdateLayout();
        ((System.Windows.Controls.Primitives.ToggleButton)window.FindName("UnitButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));window.UpdateLayout();check("Dashboard Fahrenheit changes chart units and actual temperatures",Descendants<DashboardTemperatureChart>(window).Single().Unit=="°F");SaveScreenshot(window,Path.Combine(folder,"dashboard-fahrenheit.png"));((System.Windows.Controls.Primitives.ToggleButton)window.FindName("UnitButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Configure(new UserSettings {Fahrenheit=true},false);window.EnterSimulation();window.Simulation!.Start(true);for(int tick=0;tick<500;tick++)window.Simulation.Advance();window.SelectSimulationTab("Telemetry");window.RefreshSimulation();window.UpdateLayout();
        var modeledChart=Descendants<SimulationChart>(window).First();var modeledPoint=modeledChart.Data.Last();
        check("Modeled Fahrenheit chart converts display exactly once and preserves raw cutoff",modeledChart.Unit=="°F" && modeledChart.Maximum==230 && Math.Abs(modeledChart.First(modeledPoint)-200.3)<0.001 && window.Simulation.State.Temperature==93.5 && window.Simulation.Export().PeakCpuTemperature==93.5);
        window.SelectSimulationTab("Stress");window.RefreshSimulation();window.UpdateLayout();check("Modeled cutoff caption uses Fahrenheit while the safety model stays Celsius",(window.HasPagedText("200.3 °F CUTOFF LATCHED") || FindText(window,"200.3 °F CUTOFF LATCHED")) && window.HasPagedText("Safety Cutoff · 200.3 °F") && !window.HasPagedText("Safety Cutoff · 93.5 °C") && window.Simulation.Status=="Safety Cutoff · 93.5 °C");SaveScreenshot(window,Path.Combine(folder,"simulation-fahrenheit-stress.png"));
        window.SelectSimulationTab("System Overview");window.RefreshSimulation();window.UpdateLayout();check("Modeled overview and header follow the selected temperature units",FindText(window,"200.3 °F") && Descendants<SimulationChart>(window).Single().Unit=="°F");SaveScreenshot(window,Path.Combine(folder,"simulation-fahrenheit-overview.png"));window.ExitSimulation();window.Configure(new UserSettings(),false);
        window.SelectCategory("Memory");window.UpdateLayout();check("Dashboard memory destination retains actual inventory",FindText(window,"Memory") && window.BodyFits);window.SelectCategory("Overview");window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"dashboard-live-normal.png"));window.WindowState=WindowState.Maximized;await Task.Delay(80);window.UpdateLayout();check("Dashboard reflows maximized without body overflow",window.OverviewFitsViewport);SaveScreenshot(window,Path.Combine(folder,"dashboard-live-maximized.png"));window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();
    }
}
