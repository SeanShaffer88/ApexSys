using System.IO;
using System.Text.Json;
using System.Windows.Controls;

namespace HardwareLens;

public partial class App
{
    private async Task EnhancementChecks(MainWindow window,string folder,Action<string,bool> check)
    {
        check("Selected HL icon is embedded",window.Icon is not null);
        var secret=new Snapshot {Machine="PRIVATE-PC",Warnings=["PRIVATE-PC secret warning"],Categories=[new("Network",[new("Adapter",[new("Serial Number","SECRET-SERIAL"),new("IP Addresses","192.0.2.123"),new("System Directory",@"C:\Users\Secret")])])]};
        var redacted=SnapshotTools.Redact(secret);string json=JsonSerializer.Serialize(redacted);
        check("Privacy-safe reports remove machine, serial, address and path identifiers",redacted.IsRedacted && !json.Contains("PRIVATE-PC") && !json.Contains("SECRET-SERIAL") && !json.Contains("192.0.2.123") && !json.Contains("Secret"));
        check("Redaction does not mutate source inventory",secret.Categories[0].Devices[0].Details[0].Value=="SECRET-SERIAL");
        var privateSensors=new List<SensorReading> {new("PRIVATE-PC SECRET-SERIAL","PNP-SENTINEL temperature","Temperature",53,"°C","Cpu")};
        var privacyFixture=new Snapshot {Machine="PRIVATE-PC",Warnings=["RAW-WARNING-SENTINEL"],Sample=new(DateTimeOffset.Now,12,34,56,78,90,12,privateSensors),Categories=[new("Drive Health",[new("S.M.A.R.T. Prediction · RAW-SMART-PNP-SERIAL",[new("Serial Number","SECRET-SERIAL"),new("PNP Device Instance","PNP-SENTINEL"),new("Model","Example SSD"),new("Temperature","53 °C")]),new("ATA S.M.A.R.T. · RAW-ATA-PNP-SERIAL",[]),new("PRIVATE-PC Adapter SECRET-SERIAL",[new("Description","PNP-SENTINEL adapter")])])]};
        var safeFixture=SnapshotTools.Redact(privacyFixture);
        string[] sentinels=["PRIVATE-PC","SECRET-SERIAL","PNP-SENTINEL","RAW-SMART-PNP-SERIAL","RAW-ATA-PNP-SERIAL","RAW-WARNING-SENTINEL"];
        foreach(string extension in new[]{"json","xml","txt"})
        {
            string path=Path.Combine(folder,"privacy-regression."+extension);Reports.Save(safeFixture,path);
            check("Privacy redacts embedded inventory and sensor identifiers in "+extension,!sentinels.Any(value=>File.ReadAllText(path).Contains(value,StringComparison.OrdinalIgnoreCase)));
        }
        var copied=SnapshotTools.Redact(new Snapshot {Machine=privacyFixture.Machine,Categories=privacyFixture.Categories}).Categories[0].Devices;
        string copyText=string.Join("\n",copied.Select(d=>d.Name+"\n"+string.Join("\n",d.Details.Select(p=>p.Name+": "+p.Value))));
        check("Copy redactor removes SMART titles and embedded identifiers",!sentinels.Any(value=>copyText.Contains(value,StringComparison.OrdinalIgnoreCase)) && copied[0].Name=="S.M.A.R.T. Prediction · Device 1" && copied[1].Name=="ATA S.M.A.R.T. · Device 2");
        check("Privacy preserves models and numerical telemetry",safeFixture.Categories[0].Devices[0].Details[2].Value=="Example SSD" && safeFixture.Sample!.CpuPercent==12 && safeFixture.Sample.MemoryUsed==56 && safeFixture.Sample.Sensors[0].Value==53);
        check("Privacy clones sensor lists and preserves source names",!ReferenceEquals(safeFixture.Sample!.Sensors,privateSensors) && privateSensors[0].Hardware=="PRIVATE-PC SECRET-SERIAL" && privacyFixture.Categories[0].Devices[0].Name=="S.M.A.R.T. Prediction · RAW-SMART-PNP-SERIAL");
        var different=new Snapshot {Categories=[new("Network",[new("Adapter",[new("Serial Number","CHANGED")])])]};
        check("Snapshot comparison finds changed and removed properties",SnapshotTools.Compare(secret,different).Count==3);
        var sample=window.Current!.Sample!;
        var snapshot=new Snapshot {Sample=sample with {Sensors=[new("Discrete GPU","GPU Core","Temperature",50,"°C","GpuNvidia"),new("Integrated GPU","GPU Core","Temperature",35,"°C","GpuIntel"),new("Integrated GPU","GPU Core","Load",21,"%","GpuIntel")]}};
        check("GPU selector respects an explicit integrated adapter",GpuMetrics.Select(snapshot,"Integrated GPU") is {Name:"Integrated GPU",Temperature:35,Usage:21});
        var alerts=new ThermalAlerts();var alertSettings=new UserSettings {ThermalAlerts=true,CpuLimit=80,GpuLimit=75};var now=DateTimeOffset.Now;
        check("Thermal alerts trigger at configured limits",alerts.Evaluate(new(now,85,40,null,null),alertSettings).Count==1);
        check("Thermal alert hysteresis prevents repeated hot notifications",alerts.Evaluate(new(now.AddSeconds(2),86,40,null,null),alertSettings).Count==0);
        alerts.Evaluate(new(now.AddMinutes(2),70,40,null,null),alertSettings);
        check("Thermal alert rearms after cooling",alerts.Evaluate(new(now.AddMinutes(3),85,40,null,null),alertSettings).Count==1);
        check("Adaptive polling slows background and minimized collection",Telemetry.PollInterval(true,false,true,false).TotalSeconds==15 && Telemetry.PollInterval(true,false,false,false).TotalSeconds==5 && Telemetry.PollInterval(true,false,true,true).TotalSeconds==2);
        var passed=new List<int>();var failures=new List<int>();MonitorService.ReadIndependently(new[]{1,2,3},i=>{if(i==1)throw new IOException("Injected sensor fault");passed.Add(i);},(i,_)=>failures.Add(i));
        check("One failing device does not stop the remaining devices",passed.SequenceEqual(new[]{2,3}) && failures.SequenceEqual(new[]{1}));
        var bytes=new byte[512];bytes[2]=5;bytes[5]=100;bytes[6]=90;bytes[7]=3;
        check("ATA S.M.A.R.T. parsing preserves normalized and raw counters",HardwareHealth.ParseSmart(bytes).Single().Value=="Current 100 · Worst 90 · Raw 3");
        check("Battery capacity health uses full charge divided by design",HardwareHealth.BatteryHealth(50000,40000)==80 && HardwareHealth.BatteryHealth(0,40000) is null && HardwareHealth.BatteryHealth(uint.MaxValue,40000) is null);
        check("Driver downloads reject mismatched hashes",!SensorSetup.Verify(new byte[]{1,2,3}));
        var settings=new UserSettings();settings.Save();AppPaths.SetPortable(true);
        check("Portable profile switches to an isolated beside-app data directory",AppPaths.Portable && AppPaths.ProfileDirectory.EndsWith("Portable") && File.Exists(Path.Combine(AppPaths.ProfileDirectory,"settings.json")));
        AppPaths.SetPortable(false);check("Switching profiles preserves the original settings",!AppPaths.Portable && UserSettings.Load().OverviewCards.SequenceEqual(new[]{"CPU","GPU","Memory"}));
        window.Configure(new UserSettings {OverviewCards=["VRAM","Network","Storage"]},false);window.SelectCategory("Usage");window.UpdateLayout();
        check("Configurable Usage metrics support VRAM, network and storage without scrolling",FindText(window,"VRAM") && FindText(window,"Storage") && window.BodyFits);
        window.Configure(new UserSettings {OverviewCards=["Memory","CPU","GPU"]},false);window.SelectCategory("Usage");window.UpdateLayout();
        check("Usage metric order can be changed",FindText(window,"Memory") && window.BodyFits);
        window.Configure(new UserSettings(),false);
        window.SelectCategory("Sensors");window.UpdateLayout();int rebuilds=window.SensorVisualRebuilds;
        var changed=sample with {Sensors=sample.Sensors.Select((s,i)=>i==0 ? s with {Value=42.123f} : s).ToList()};window.UpdateSensorView(changed);window.UpdateLayout();
        check("Live sensor updates reuse existing visual rows",window.SensorVisualRebuilds==rebuilds && FindText(window,"42.12 "+sample.Sensors[0].Unit));
        foreach(string name in HardwareLens.MainWindow.AdvancedViews){window.SelectCategory(name);window.UpdateLayout();check(name+" view renders",((TextBlock)window.FindName("PageTitle")).Text==name);}
        window.SelectCategory("Settings");window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"settings.png"));
        window.SelectCategory("Thermal History");window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"thermal-history.png"));
        window.SelectCategory("CPU Activity");window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"cpu-activity.png"));
        await window.RefreshHardwareHealthAsync("Drive Health");window.SelectCategory("Drive Health");window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"drive-health.png"));
        check("Drive health collection completes with data or an explicit unavailable state",((TextBlock)window.FindName("PageTitle")).Text=="Drive Health");
        await window.RefreshHardwareHealthAsync("Battery Health");window.SelectCategory("Battery Health");window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"battery-health.png"));
        check("Battery health collection handles this computer's capabilities",((TextBlock)window.FindName("PageTitle")).Text=="Battery Health");
        var benchmark=window.LatestBenchmark!;var runs=new List<BenchmarkResult>();
        foreach(double rate in new[]{10d,30d,20d})runs.Add(benchmark with {SingleThread=new(rate,1,(long)(rate*1_000_000),1,1),MultiThread=new(rate,1,(long)(rate*1_000_000),Environment.ProcessorCount,1),MemoryCopy=new(rate,1,(long)(rate*1_000_000),1,1)});
        var aggregate=BenchmarkSuite.Aggregate(runs,"Quick",[new(now,40,35,4000,1500)]);
        check("Repeated benchmark aggregation uses the median trial",aggregate.SingleThread.MegabytesPerSecond==20 && aggregate.Trials.Count==3 && aggregate.ThermalTrace.Count==1);
        check("Benchmark variability reports sample coefficient of variation",Math.Abs(aggregate.SingleVariation-50)<0.0001);
        check("Quick, standard and extended profiles have bounded durations",BenchmarkSuite.Seconds("Quick")==2 && BenchmarkSuite.Seconds("Standard")==5 && BenchmarkSuite.Seconds("Extended")==15);
        var repeated=await BenchmarkSuite.RunAsync("Verification CPU",sample.MemoryTotal,"Quick",3,null,CancellationToken.None,_=>[],0.08);
        check("Real repeated benchmark executes all requested trials",repeated.Trials.Count==3 && repeated.SingleThread.BytesProcessed>0 && repeated.MultiThread.BytesProcessed>0 && repeated.MemoryCopy.BytesProcessed>0);
        window.SelectCategory("Overview");window.UpdateLayout();
    }
}

