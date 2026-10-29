namespace HardwareLens;

public static class BenchmarkSuite
{
    public static double Seconds(string profile)=>profile switch {"Quick"=>2,"Standard"=>5,"Extended"=>15,_=>throw new ArgumentException("Unknown benchmark profile.")};
    public static double Variation(IEnumerable<double> values)
    {
        var data=values.ToArray();if(data.Length<2)return 0;
        double mean=data.Average();return Math.Sqrt(data.Sum(x=>Math.Pow(x-mean,2))/(data.Length-1))/mean*100;
    }
    public static BenchmarkResult Aggregate(List<BenchmarkResult> runs,string profile,List<ThermalPoint> trace)
    {
        if(runs.Count==0 || runs.Count%2==0)throw new ArgumentException("Use an odd number of completed runs.");
        BenchmarkMeasurement Median(Func<BenchmarkResult,BenchmarkMeasurement> select)=>runs.Select(select).OrderBy(x=>x.MegabytesPerSecond).ElementAt(runs.Count/2);
        var last=runs[^1];
        return new(last.Version,last.CompletedAt,last.Cpu,last.MemoryTotal,last.Runtime,Median(r=>r.SingleThread),Median(r=>r.MultiThread),Median(r=>r.MemoryCopy))
        {
            Profile=profile,Trials=runs.Select(r=>new BenchmarkTrial(r.SingleThread,r.MultiThread,r.MemoryCopy)).ToList(),ThermalTrace=trace,
            SingleVariation=Variation(runs.Select(r=>r.SingleThread.MegabytesPerSecond)),MultiVariation=Variation(runs.Select(r=>r.MultiThread.MegabytesPerSecond)),MemoryVariation=Variation(runs.Select(r=>r.MemoryCopy.MegabytesPerSecond))
        };
    }
    public static async Task<BenchmarkResult> RunAsync(string cpu,ulong memory,string profile,int repetitions,IProgress<BenchmarkProgress>? progress,CancellationToken token,Func<DateTimeOffset,List<ThermalPoint>> trace,double? secondsOverride=null)
    {
        if(!new[]{1,3,5}.Contains(repetitions))throw new ArgumentException("Choose 1, 3 or 5 repetitions.");
        var start=DateTimeOffset.Now;var runs=new List<BenchmarkResult>();
        for(int i=0;i<repetitions;i++)
        {
            int index=i;
            var p=new Progress<BenchmarkProgress>(x=>progress?.Report(new($"Run {index+1}/{repetitions} · {x.Stage}",(index*100+x.Percent)/repetitions)));
            runs.Add(await BenchmarkService.RunAsync(cpu,memory,p,token,secondsOverride ?? Seconds(profile)));
        }
        token.ThrowIfCancellationRequested();return Aggregate(runs,profile,trace(start));
    }
}
