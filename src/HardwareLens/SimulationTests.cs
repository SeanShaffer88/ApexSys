using System.IO;
using System.Text.Json;
using System.Windows;

namespace HardwareLens;
public partial class App
{
    private void SimulationChecks(MainWindow window,string folder,Action<string,bool> check)
    {
        using var first=new SimulationEngine();using var second=new SimulationEngine();first.Start();second.Start();
        for(int i=0;i<75;i++){first.Advance();second.Advance();}
        check("Simulation scores are deterministic and complete five sequential phases",JsonSerializer.Serialize(first.Export())==JsonSerializer.Serialize(second.Export()) && first.Export().Results.Count==5 && first.Status=="Completed");
        using var cancelled=new SimulationEngine();cancelled.Start();cancelled.Advance();cancelled.Cancel();int stopped=cancelled.State.Tick;cancelled.Advance();check("Simulation cancellation stops logical advancement",cancelled.Status=="Cancelled" && cancelled.State.Tick==stopped);
        using var stress=new SimulationEngine();stress.Start(true);for(int i=0;i<1000;i++)stress.Advance();bool latched=false;try{stress.Start();}catch(InvalidOperationException){latched=true;}
        check("Simulation stress latches the exact 93.5 Celsius cutoff",stress.State.Cutoff && stress.State.Temperature==93.5 && !stress.Running && latched);
        stress.Reset();stress.Start();check("Simulation cutoff requires explicit reset",stress.Running && !stress.State.Cutoff);
        var disposed=new SimulationEngine();disposed.Start();disposed.Dispose();bool rejects=false;try{disposed.Advance();}catch(ObjectDisposedException){rejects=true;}check("Simulation disposal cancels and rejects further advancement",disposed.Disposed && !disposed.Running && rejects);
        using(var audio=new SimulationAudio())
        {
            audio.Play(true);audio.Stop();check("Native simulation audio stop releases its pinned buffer and loop state",!audio.HasBuffer && !audio.IsLooping);
            audio.Play(false);audio.Dispose();check("Native simulation audio disposal releases event sound resources",!audio.HasBuffer && !audio.IsLooping);
        }
        string export=Path.Combine(folder,"simulation-model.json");SimulationEngine.Save(first.Export(),export);string json=File.ReadAllText(export);
        check("Simulation export discloses model mode seed methodology and sources without host identifiers",json.Contains("Modeled Data") && json.Contains("4201") && json.Contains("Methodology") && json.Contains("Sources") && !json.Contains(Environment.MachineName,StringComparison.OrdinalIgnoreCase));
        string migration=Path.Combine(folder,"migration"),legacy=Path.Combine(migration,"HardwareLens"),target=Path.Combine(migration,"ApexSys");Directory.CreateDirectory(legacy);Directory.CreateDirectory(target);File.WriteAllText(Path.Combine(legacy,"settings.json"),"legacy");File.WriteAllText(Path.Combine(legacy,"benchmarks.json"),"history");File.WriteAllText(Path.Combine(target,"settings.json"),"new");AppPaths.Migrate(legacy,target);
        check("ApexSys migration preserves source and existing destination while copying missing history",File.ReadAllText(Path.Combine(legacy,"settings.json"))=="legacy" && File.ReadAllText(Path.Combine(target,"settings.json"))=="new" && File.ReadAllText(Path.Combine(target,"benchmarks.json"))=="history");
        string old=Path.Combine(folder,"legacy-snapshot.json");Reports.Save(new Snapshot {Machine="Legacy fixture"},old);check("Legacy Hardware Lens snapshots remain compatible",Reports.Load(old).Application=="Hardware Lens");
        Snapshot? live=window.Current;string before=JsonSerializer.Serialize(live);int history=window.TelemetrySamples.Count;window.EnterSimulation();window.UpdateLayout();
        check("Simulation enters with persistent modeled labels",window.IsSimulation && FindText(window,SimulationEngine.Mode) && FindText(window,"Return To Live"));
        window.Simulation!.Start();for(int i=0;i<20;i++)window.Simulation.Advance();
        window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"simulation-default.png"));
        window.WindowState=WindowState.Maximized;window.ApplyWindowModeLayout();window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"simulation-minimum.png"));
        var engine=window.Simulation;window.ExitSimulation();window.UpdateLayout();
        check("Mode switch disposes simulation and leaves real snapshot and history unchanged",!window.IsSimulation && engine.Disposed && ReferenceEquals(live,window.Current) && before==JsonSerializer.Serialize(window.Current) && history==window.TelemetrySamples.Count);
        window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();
        SimulationSuiteChecks(window,folder,check);
    }
    private void SimulationSuiteChecks(MainWindow window,string folder,Action<string,bool> check)
    {
        using var model=new SimulationEngine();model.Start();for(int i=0;i<75;i++)model.Advance();var run=model.Export();
        check("Component and composite indices use disclosed deterministic weights",Math.Abs(run.CpuIndex-(run.Results[0].Score*0.6+run.Results[2].Score*0.4))<0.00001 && Math.Abs(run.CompositeIndex-(run.CpuIndex*0.35+run.GpuIndex*0.35+run.MemoryIndex*0.2+run.StorageIndex*0.1))<0.00001 && run.SchemaVersion==2 && run.Model.EndsWith("2"));
        using(var boundary=new SimulationEngine())
        {
            boundary.Start();bool consistent=true;for(int i=1;i<=75;i++){boundary.Advance();if(i%15==0 && i<75)consistent &= boundary.Status==SimulationEngine.PhaseNames[i/15] && boundary.PhaseIndex==i/15 && boundary.PhaseProgress==0 && boundary.Export().Results.Count==i/15;}
            check("Phase boundary status index checklist and progress transition together",consistent && boundary.Status=="Completed" && boundary.PhaseProgress==1);
        }
        check("Modeled progress duration and phase completion are exact",model.OverallProgress==1 && model.PhaseProgress==1 && model.PhaseIndex==4 && model.ElapsedSeconds==9 && run.PeakCpuTemperature>=model.State.Temperature && run.PeakGpuTemperature>=model.State.GpuTemperature);
        check("New modeled telemetry contains bounded usage power and memory metrics",model.State.CpuUsage is >=0 and <=100 && model.State.GpuUsage is >=0 and <=100 && model.State.CpuPowerWatts>0 && model.State.GpuPowerWatts>0 && model.State.RamUsedGB is >0 and <32 && model.State.PsuWatts==model.State.CpuPowerWatts+model.State.GpuPowerWatts+46);
        model.Reset();model.Start(true);for(int i=0;i<350;i++)model.Advance();var history=model.History;var firstPoint=history[0];
        check("Telemetry retains only thirty seconds of immutable timestamped logical samples",history.Count==251 && (history[^1].Time-history[0].Time).TotalSeconds==30 && history.Zip(history.Skip(1),(a,b)=>(b.Time-a.Time).TotalMilliseconds).All(ms=>ms==120) && history[^1].Time==DateTimeOffset.UnixEpoch.AddMilliseconds(model.State.Tick*120L));
        string retained=JsonSerializer.Serialize(firstPoint);model.Advance();check("Retained telemetry records are unchanged as new samples arrive",retained==JsonSerializer.Serialize(firstPoint));
        double x=SimulationChart.TimePosition(DateTimeOffset.UnixEpoch.AddSeconds(15),DateTimeOffset.UnixEpoch,DateTimeOffset.UnixEpoch.AddSeconds(30),38,538);check("Chart coordinates follow timestamps rather than sample indices",x==288 && SimulationChart.TimePosition(DateTimeOffset.UnixEpoch.AddSeconds(-1),DateTimeOffset.UnixEpoch,DateTimeOffset.UnixEpoch.AddSeconds(30),38,538)==38);
        check("Comparison filters select All CPU GPU and Memory groups",SimulationEngine.ComparisonGroups("All").SequenceEqual(new[]{"CPU","GPU","Memory"}) && SimulationEngine.ComparisonGroups("CPU").Single()=="CPU" && SimulationEngine.ComparisonGroups("GPU").Single()=="GPU" && SimulationEngine.ComparisonGroups("Memory").Single()=="Memory");
        int tick=model.State.Tick;model.Start(false);check("Stress and benchmark execution are mutually exclusive",model.Stress && model.Running && model.State.Tick==tick);
        bool warned=false;for(int i=0;i<200;i++){model.Advance();warned|=model.ThermalWarning;}check("Stress warns before exact latched cutoff and retains peaks",warned && model.State.Cutoff && model.State.Temperature==93.5 && model.PeakCpuTemperature==93.5 && model.PeakPowerWatts>0);model.Reset();check("Reset clears modeled progress history peaks and cutoff",model.History.Count==0 && model.ElapsedSeconds==0 && !model.State.Cutoff && model.PeakCpuTemperature==38);
        string legacy="[{\"Mode\":\"Simulation — Modeled Data\",\"SchemaVersion\":1,\"Model\":\"ApexSys illustrative model 1\",\"Seed\":4201,\"Status\":\"Completed\",\"Ticks\":75,\"Cutoff\":false,\"Results\":[],\"Methodology\":\"Legacy\",\"Sources\":[]}]";var old=JsonSerializer.Deserialize<List<SimulationRun>>(legacy)!;check("Schema one simulation history remains readable without fabricated new values",old.Single().SchemaVersion==1 && old[0].CompositeIndex==0 && old[0].ElapsedSeconds==0);
        string diagnostics=model.DiagnosticsText();check("Diagnostic text labels mode profile telemetry methodology without host identifiers",diagnostics.Contains(SimulationEngine.Mode) && diagnostics.Contains("Profile:") && diagnostics.Contains("Telemetry") && diagnostics.Contains("Methodology") && !diagnostics.Contains(Environment.MachineName,StringComparison.OrdinalIgnoreCase));
        window.EnterSimulation();window.Simulation!.Start();for(int i=0;i<75;i++)window.Simulation.Advance();
        foreach(string tab in HardwareLens.MainWindow.SimulationTabs)
        {
            if(tab=="Stress"){window.Simulation.Reset();window.Simulation.Start(true);for(int i=0;i<400;i++)window.Simulation.Advance();}
            window.SelectSimulationTab(tab);window.RefreshSimulation();
            foreach((int width,int height) in new[]{(1240,720),(1920,1040)})
            {
                window.WindowState=width==1240 ? WindowState.Normal : WindowState.Maximized;window.ApplyWindowModeLayout();window.UpdateLayout();string name=tab.Replace(" & ","-").Replace(" ","-").ToLowerInvariant();SaveScreenshot(window,Path.Combine(folder,$"suite-{name}-{width}.png"));
                check($"Simulation {tab} page renders at {width}x{height} with persistent banner",FindText(window,SimulationEngine.Mode) && FindText(window,"Return To Live"));
            }
        }
        window.SelectSimulationTab("Benchmarks");window.RefreshSimulation();check("Benchmark checklist stays idle while stress mode is selected",FindText(window,"Benchmark checklist idle while the stress profile is selected."));
        window.ExitSimulation();check("Leaving simulation stops its timer and releases audio",!window.SimulationTimerActive && !window.SimulationSoundActive && !window.IsSimulation);window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();
    }
}
