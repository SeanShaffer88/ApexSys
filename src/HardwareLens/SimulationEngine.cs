using System.IO;
using System.Text.Json;

namespace HardwareLens;

public sealed record SimulationProfile(string Name,int Cores,int Threads,double BaseClockGHz,double VramGB)
{
    public static SimulationProfile Default { get; }=new("Apex Reference · fictional Zen 5-inspired / Ada-style",8,16,5.2,24);
}
public sealed record SimulationPhase(string Name,double Score,string Unit);
public sealed record SimulationRun(string Mode,int SchemaVersion,string Model,int Seed,string Status,int Ticks,bool Cutoff,List<SimulationPhase> Results,string Methodology,string[] Sources)
{
    public double ElapsedSeconds { get; init; }
    public double PeakCpuTemperature { get; init; }
    public double PeakGpuTemperature { get; init; }
    public double PeakPowerWatts { get; init; }
    public double CpuIndex { get; init; }
    public double GpuIndex { get; init; }
    public double MemoryIndex { get; init; }
    public double StorageIndex { get; init; }
    public double CompositeIndex { get; init; }
    public string Profile { get; init; }="Apex fictional 8C/16T";
}
public sealed record SimulationTelemetry(DateTimeOffset Time,double CpuUsage,double GpuUsage,double CpuTemperature,double GpuTemperature,double CpuPowerWatts,double GpuPowerWatts,double RamUsedGB,double CpuClockGHz=0,double GpuClockGHz=0);
public sealed record SimulationState(int Tick,double Temperature,double ClockGHz,double Multiplier,double Voltage,double GpuClockGHz,double VramGB,int FanRpm,int PumpRpm,double[] Loads,bool Cutoff)
{
    public double CpuUsage { get; init; }
    public double GpuUsage { get; init; }
    public double GpuTemperature { get; init; }=34;
    public double CpuPowerWatts { get; init; }=25;
    public double GpuPowerWatts { get; init; }=35;
    public double RamUsedGB { get; init; }=4;
    public double PsuWatts=>CpuPowerWatts+GpuPowerWatts+46;
}
public sealed class SimulationEngine : IDisposable
{
    public const string Mode="Simulation — Modeled Data";
    public const string Model="ApexSys illustrative model 2";
    public const double TickSeconds=0.12;
    public const string Methodology="Deterministic seed and 0.12-second logical ticks; indices are illustrative, never measured throughput. CPU = IPC×0.6 + memory×0.4; GPU = rays×0.5 + raster×0.5; memory and storage use their phase index. Composite = CPU×0.35 + GPU×0.35 + memory×0.20 + storage×0.10. Comparisons use invented coefficients, not measured baselines or population rankings. Timestamps are logical Unix-epoch time; cadence is 120 modeled milliseconds, independent of animation frames.";
    public static readonly string[] Sources=["https://www.amd.com/en/products/processors/desktops/ryzen/9000-series/amd-ryzen-9-9950x.html","https://www.intel.com/content/www/us/en/products/sku/241060/intel-core-ultra-9-processor-285k-36m-cache-up-to-5-70-ghz/specifications.html","https://support.apple.com/en-gb/121554","https://www.nvidia.com/en-us/geforce/graphics-cards/40-series/rtx-4090/"];
    public static readonly string[] PhaseNames=["CPU IPC / physics","GPU ray tracing","Memory bandwidth","DX12-style raster","NVMe 4K random"];
    private readonly List<SimulationPhase> results=[];
    private readonly List<SimulationTelemetry> history=[];
    public IReadOnlyList<SimulationTelemetry> History=>history.AsReadOnly();
    public double ElapsedSeconds=>State.Tick*TickSeconds;
    public int PhaseIndex=>Math.Min(4,State.Tick/15);
    public double PhaseProgress=>Status=="Completed" ? 1 : State.Tick%15/15d;
    public double OverallProgress=>Stress ? 0 : Math.Min(1,State.Tick/75d);
    public double PeakCpuTemperature { get; private set; }=38;
    public double PeakGpuTemperature { get; private set; }=34;
    public double PeakPowerWatts { get; private set; }
    public bool ThermalWarning=>State.Temperature>=85 && !State.Cutoff;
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
        Reset();Running=true;Stress=stress;Status=stress ? "Simulated Stress" : PhaseNames[0];Log("Started "+Status+"; no hardware workload.");
    }
    public void Advance()
    {
        ObjectDisposedException.ThrowIf(Disposed,this);if(!Running)return;
        int tick=State.Tick+1;double temperature=Stress ? Math.Min(93.5,State.Temperature+0.12) : 49+9*Math.Sin(tick*0.07)+tick*0.06;
        bool cutoff=temperature>=93.5;
        double[] loads=Enumerable.Range(0,16).Select(i=>40d+((uint)Seed+(uint)i*17+(uint)tick*7)%59).ToArray();
        State=new(tick,temperature,5.1+0.12*Math.Sin(tick*0.2),51+1.2*Math.Sin(tick*0.2),1.16+0.025*Math.Sin(tick),2.4+0.1*Math.Sin(tick*0.15),Math.Min(24,2+tick*0.08),Math.Clamp((int)(700+temperature*17),0,2500),2200,loads,cutoff)
        {CpuUsage=loads.Average(),GpuUsage=Stress ? 99 : 58+24*Math.Sin(tick*0.06),GpuTemperature=Stress ? 35+0.075*tick : 42+temperature*0.27,CpuPowerWatts=Stress ? 145 : 35+loads.Average()*1.1,GpuPowerWatts=Stress ? 320 : 180+45*Math.Sin(tick*0.06),RamUsedGB=10+2*Math.Sin(tick*0.03)};
        PeakCpuTemperature=Math.Max(PeakCpuTemperature,State.Temperature);PeakGpuTemperature=Math.Max(PeakGpuTemperature,State.GpuTemperature);PeakPowerWatts=Math.Max(PeakPowerWatts,State.PsuWatts);
        var time=DateTimeOffset.UnixEpoch.AddMilliseconds(tick*120L);history.Add(new(time,State.CpuUsage,State.GpuUsage,State.Temperature,State.GpuTemperature,State.CpuPowerWatts,State.GpuPowerWatts,State.RamUsedGB,State.ClockGHz,State.GpuClockGHz));
        history.RemoveAll(p=>(time-p.Time).TotalSeconds>30);
        if(cutoff){Running=false;Status="Safety Cutoff · 93.5 °C";Log(Status+" · latched; model stopped.");return;}
        if(Stress){if(tick%10==0)Log($"Stress tick {tick}: modeled {temperature:0.0} °C");return;}
        int phase=Math.Min(4,(tick-1)/15);Status=PhaseNames[phase];
        if(tick%15==0)
        {
            double score=Math.Round((100+((uint)Seed%101)*0.1)*(1+phase*0.15),2);
            results.Add(new(PhaseNames[phase],score,"modeled index"));Log($"{Status}: {score:0.00} modeled index");
            if(phase==4){Running=false;Status="Completed";Log("Five modeled phases completed.");}
            else Status=PhaseNames[phase+1];
        }
    }
    public void Cancel(){if(!Running)return;Running=false;Status="Cancelled";Log("Cancelled; partial modeled results retained.");}
    public void Reset(){ObjectDisposedException.ThrowIf(Disposed,this);Cancel();results.Clear();history.Clear();State=new(0,38,3.2,32,0.92,0.8,1.2,650,1600,new double[16],false);PeakCpuTemperature=38;PeakGpuTemperature=34;PeakPowerWatts=0;Status="Idle";}
    private void Log(string line){Console.Enqueue(line);while(Console.Count>60)Console.Dequeue();}
    public SimulationRun Export()
    {
        double Score(int index)=>results.Count>index ? results[index].Score : 0;
        double cpu=Score(0)*0.6+Score(2)*0.4,gpu=(Score(1)+Score(3))*0.5,memory=Score(2),storage=Score(4);
        return new(Mode,2,Model,Seed,Status,State.Tick,State.Cutoff,results.ToList(),Methodology,Sources.ToArray()) {ElapsedSeconds=ElapsedSeconds,PeakCpuTemperature=PeakCpuTemperature,PeakGpuTemperature=PeakGpuTemperature,PeakPowerWatts=PeakPowerWatts,CpuIndex=cpu,GpuIndex=gpu,MemoryIndex=memory,StorageIndex=storage,CompositeIndex=cpu*0.35+gpu*0.35+memory*0.20+storage*0.10,Profile=Profile.Name};
    }
    public string DiagnosticsText()=>Mode+"\nProfile: "+Profile.Name+"\n"+JsonSerializer.Serialize(new {Run=Export(),Telemetry=State,History=History},Reports.JsonOptions);
    public static string[] ComparisonGroups(string filter)=>filter switch {"CPU"=>["CPU"],"GPU"=>["GPU"],"Memory"=>["Memory"],_=>["CPU","GPU","Memory"]};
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
