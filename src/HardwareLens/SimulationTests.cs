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
        using var stress=new SimulationEngine();stress.Start(true);for(int i=0;i<200;i++)stress.Advance();bool latched=false;try{stress.Start();}catch(InvalidOperationException){latched=true;}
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
        window.Width=900;window.Height=680;window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"simulation-default.png"));
        window.Width=800;window.Height=600;window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"simulation-minimum.png"));
        var engine=window.Simulation;window.ExitSimulation();window.UpdateLayout();
        check("Mode switch disposes simulation and leaves real snapshot and history unchanged",!window.IsSimulation && engine.Disposed && ReferenceEquals(live,window.Current) && before==JsonSerializer.Serialize(window.Current) && history==window.TelemetrySamples.Count);
        window.Width=900;window.Height=680;
    }
}
