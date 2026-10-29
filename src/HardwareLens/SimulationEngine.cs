using System.IO;
using System.Text.Json;

namespace HardwareLens;

public sealed record SimulationProfile(string Name,int Cores,int Threads,double BaseClockGHz,double VramGB)
{
    public static SimulationProfile Default { get; }=new("Apex Reference · fictional Zen 5-inspired / Ada-style",8,16,5.2,24);
}
public sealed record SimulationPhase(string Name,double Score,string Unit);
public sealed record SimulationRun(string Mode,int SchemaVersion,string Model,int Seed,string Status,int Ticks,bool Cutoff,List<SimulationPhase> Results,string Methodology,string[] Sources);
public sealed record SimulationState(int Tick,double Temperature,double ClockGHz,double Multiplier,double Voltage,double GpuClockGHz,double VramGB,int FanRpm,int PumpRpm,double[] Loads,bool Cutoff);
public sealed class SimulationEngine : IDisposable
{
    public const string Mode="Simulation — Modeled Data";
    public const string Model="ApexSys illustrative model 1";
    public const string Methodology="Deterministic seed and fixed logical ticks; scores are illustrative coefficients, never measured throughput. CPU index = IPC×0.6 + memory×0.4; GPU index = rays×0.5 + raster×0.5. Synthetic percentile is the fraction of the five disclosed model coefficients strictly below the selected coefficient (0–100); this is not a population ranking. Frame timing and host hardware do not affect scores.";
    public static readonly string[] Sources=["https://www.amd.com/en/products/processors/desktops/ryzen/9000-series/amd-ryzen-9-9950x.html","https://www.intel.com/content/www/us/en/products/sku/241060/intel-core-ultra-9-processor-285k-36m-cache-up-to-5-70-ghz/specifications.html","https://support.apple.com/en-gb/121554","https://www.nvidia.com/en-us/geforce/graphics-cards/40-series/rtx-4090/"];
    public static readonly string[] PhaseNames=["CPU IPC / physics","GPU ray tracing","Memory bandwidth","DX12-style raster","NVMe 4K random"];
    private readonly List<SimulationPhase> results=[];
    public SimulationProfile Profile { get; }
    public int Seed { get; }
    public bool Running { get; private set; }
    public bool Stress { get; private set; }
    public bool Disposed { get; private set; }
    public string Status { get; private set; }="Idle";
    public SimulationState State { get; private set; }
    public Queue<string> Console { get; }=new();
    public SimulationEngine(int seed=4201,SimulationProfile? profile=null)
    {
        Seed=seed;Profile=profile ?? SimulationProfile.Default;State=new(0,38,3.2,32,0.92,0.8,1.2,650,1600,new double[16],false);
    }
    public void Start(bool stress=false)
    {
        ObjectDisposedException.ThrowIf(Disposed,this);
        if(State.Cutoff)throw new InvalidOperationException("Safety cutoff latched. Reset the model before another run.");
        if(Running)return;
        results.Clear();State=State with {Tick=0};Running=true;Stress=stress;Status=stress ? "Simulated Stress" : PhaseNames[0];Log("Started "+Status+"; no hardware workload.");
    }
    public void Advance()
    {
        ObjectDisposedException.ThrowIf(Disposed,this);if(!Running)return;
        int tick=State.Tick+1;double temperature=Stress ? Math.Min(93.5,State.Temperature+0.65) : 49+9*Math.Sin(tick*0.07)+tick*0.06;
        bool cutoff=temperature>=93.5;
        double[] loads=Enumerable.Range(0,16).Select(i=>40d+((uint)Seed+(uint)i*17+(uint)tick*7)%59).ToArray();
        State=new(tick,temperature,5.1+0.12*Math.Sin(tick*0.2),51+1.2*Math.Sin(tick*0.2),1.16+0.025*Math.Sin(tick),2.4+0.1*Math.Sin(tick*0.15),Math.Min(24,2+tick*0.08),Math.Clamp((int)(700+temperature*17),0,2500),2200,loads,cutoff);
        if(cutoff){Running=false;Status="Safety Cutoff · 93.5 °C";Log(Status+" · latched; model stopped.");return;}
        if(Stress){if(tick%10==0)Log($"Stress tick {tick}: modeled {temperature:0.0} °C");return;}
        int phase=Math.Min(4,(tick-1)/15);Status=PhaseNames[phase];
        if(tick%15==0)
        {
            double score=Math.Round((100+((uint)Seed%101)*0.1)*(1+phase*0.15),2);
            results.Add(new(PhaseNames[phase],score,"modeled index"));Log($"{Status}: {score:0.00} modeled index");
            if(phase==4){Running=false;Status="Completed";Log("Five modeled phases completed.");}
        }
    }
    public void Cancel(){if(!Running)return;Running=false;Status="Cancelled";Log("Cancelled; partial modeled results retained.");}
    public void Reset(){ObjectDisposedException.ThrowIf(Disposed,this);Cancel();results.Clear();State=new(0,38,3.2,32,0.92,0.8,1.2,650,1600,new double[16],false);Status="Idle";}
    private void Log(string line){Console.Enqueue(line);while(Console.Count>60)Console.Dequeue();}
    public SimulationRun Export()=>new(Mode,1,Model,Seed,Status,State.Tick,State.Cutoff,results.ToList(),Methodology,Sources.ToArray());
    public static void Save(SimulationRun run,string path)=>File.WriteAllText(path,JsonSerializer.Serialize(run,Reports.JsonOptions));
    public static void SaveHistory(SimulationRun run)
    {
        string path=Path.Combine(AppPaths.ProfileDirectory,"simulation-history.json");Directory.CreateDirectory(AppPaths.ProfileDirectory);
        List<SimulationRun> history=[];
        if(File.Exists(path))
        {
            if(new FileInfo(path).Length>4*1024*1024)throw new InvalidDataException("Simulation history exceeds 4 MB.");
            history=JsonSerializer.Deserialize<List<SimulationRun>>(File.ReadAllText(path)) ?? [];
        }
        history.Add(run);string temp=path+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(history.TakeLast(100),Reports.JsonOptions));File.Move(temp,path,true);
    }
    public void Dispose(){Cancel();Disposed=true;}
}
