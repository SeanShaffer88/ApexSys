using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Runtime.InteropServices;

namespace HardwareLens;

public sealed record BenchmarkMeasurement(double MegabytesPerSecond, double Seconds, long BytesProcessed, int Workers, uint Checksum);
public sealed record BenchmarkResult(int Version, DateTimeOffset CompletedAt, string Cpu, ulong MemoryTotal, string Runtime,
    BenchmarkMeasurement SingleThread, BenchmarkMeasurement MultiThread, BenchmarkMeasurement MemoryCopy)
{
    public string Profile { get; init; }="Standard";
    public List<BenchmarkTrial> Trials { get; init; }=[];
    public List<ThermalPoint> ThermalTrace { get; init; }=[];
    public double SingleVariation { get; init; }
    public double MultiVariation { get; init; }
    public double MemoryVariation { get; init; }
}
public sealed record BenchmarkTrial(BenchmarkMeasurement SingleThread,BenchmarkMeasurement MultiThread,BenchmarkMeasurement MemoryCopy);
public sealed record BenchmarkProgress(string Stage, double Percent);

public static class BenchmarkService
{
    public const int Version = 1;
    public const int HashBlockBytes = 64 * 1024;
    public const int MemoryBufferBytes = 32 * 1024 * 1024;
    public static async Task<BenchmarkResult> RunAsync(string cpu, ulong memoryTotal, IProgress<BenchmarkProgress>? progress,
        CancellationToken token, double stageSeconds = 5)
    {
        if(stageSeconds <= 0 || !double.IsFinite(stageSeconds)) throw new ArgumentOutOfRangeException(nameof(stageSeconds));
        var single = await Task.Run(() => Hash(1, stageSeconds, p => progress?.Report(new("Single-thread CPU · SHA-256", p / 3)), token), token);
        var multi = await Task.Run(() => Hash(Environment.ProcessorCount, stageSeconds, p => progress?.Report(new("Multi-thread CPU · SHA-256", (100+p) / 3)), token), token);
        var memory = await Task.Run(() => CopyMemory(stageSeconds, p => progress?.Report(new("Memory copy · 32 MiB buffer", (200+p) / 3)), token), token);
        token.ThrowIfCancellationRequested();
        return new(Version, DateTimeOffset.Now, cpu, memoryTotal, RuntimeInformation.FrameworkDescription + " · " + RuntimeInformation.ProcessArchitecture,
            single, multi, memory);
    }
    private static BenchmarkMeasurement Hash(int workers, double seconds, Action<double> progress, CancellationToken token)
    {
        using var ready = new CountdownEvent(workers);
        using var start = new ManualResetEventSlim();
        long deadline = 0;
        var tasks = Enumerable.Range(0,workers).Select(index => Task.Factory.StartNew(() =>
        {
            byte[] input = new byte[HashBlockBytes]; new Random(1729).NextBytes(input);
            byte[] digest = new byte[32];
            // Warm up JIT and the platform hash implementation before timing.
            for(int i=0;i<16;i++) SHA256.HashData(input,digest);
            ready.Signal(); start.Wait();
            long bytes=0; uint checksum=0;
            while(Stopwatch.GetTimestamp()<Volatile.Read(ref deadline))
            {
                token.ThrowIfCancellationRequested();
                SHA256.HashData(input,digest);bytes+=input.Length;checksum=unchecked(checksum+BitConverter.ToUInt32(digest));
            }
            return (Bytes:bytes,Checksum:checksum);
        },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default)).ToArray();
        ready.Wait();
        var watch=Stopwatch.StartNew();deadline=Stopwatch.GetTimestamp()+(long)(seconds*Stopwatch.Frequency);start.Set();
        try
        {
            while(!Task.WaitAll(tasks,100)) progress(Math.Min(100,watch.Elapsed.TotalSeconds/seconds*100));
        }
        catch(AggregateException e) when(e.InnerExceptions.All(x=>x is OperationCanceledException)) { throw new OperationCanceledException(token); }
        watch.Stop();token.ThrowIfCancellationRequested();
        long total=tasks.Sum(t=>t.Result.Bytes);uint check=tasks.Aggregate(0u,(value,t)=>unchecked(value+t.Result.Checksum));
        progress(100);
        return new(total/1_000_000d/watch.Elapsed.TotalSeconds,watch.Elapsed.TotalSeconds,total,workers,check);
    }
    private static BenchmarkMeasurement CopyMemory(double seconds, Action<double> progress, CancellationToken token)
    {
        byte[] source = new byte[MemoryBufferBytes],destination=new byte[MemoryBufferBytes];
        new Random(1729).NextBytes(source);source.AsSpan().CopyTo(destination);
        long total=0;uint checksum=0;var watch=Stopwatch.StartNew();double nextUpdate=0;
        while(watch.Elapsed.TotalSeconds<seconds)
        {
            token.ThrowIfCancellationRequested();source.AsSpan().CopyTo(destination);total+=source.Length;
            checksum=unchecked(checksum+destination[(int)((total/source.Length)%source.Length)]);
            if(watch.Elapsed.TotalSeconds>=nextUpdate) { progress(Math.Min(100,watch.Elapsed.TotalSeconds/seconds*100));nextUpdate+=0.1; }
        }
        watch.Stop();
        if(!source.AsSpan().SequenceEqual(destination))throw new InvalidDataException("Memory copy verification failed.");
        progress(100);return new(total/1_000_000d/watch.Elapsed.TotalSeconds,watch.Elapsed.TotalSeconds,total,1,checksum);
    }
}

public static class BenchmarkStore
{
    public static string DefaultPath => Path.Combine(AppPaths.ProfileDirectory,"benchmarks.json");
    public static List<BenchmarkResult> Load(string? path=null)
    {
        path??=DefaultPath;if(!File.Exists(path))return [];
        if(new FileInfo(path).Length>4*1024*1024)throw new InvalidDataException("Benchmark history exceeds the 4 MB limit.");
        var items=JsonSerializer.Deserialize<List<BenchmarkResult>>(File.ReadAllText(path),Reports.JsonOptions) ?? throw new InvalidDataException("Invalid benchmark history.");
        foreach(var r in items)
        {
            if(r is null || r.Version!=BenchmarkService.Version || string.IsNullOrWhiteSpace(r.Cpu) || r.Runtime is null ||
                r.Trials is null || r.ThermalTrace is null || r.Trials.Count>5 || r.ThermalTrace.Count>1200 || !new[]{"Quick","Standard","Extended"}.Contains(r.Profile) || new[]{r.SingleVariation,r.MultiVariation,r.MemoryVariation}.Any(x=>!double.IsFinite(x) || x<0) ||
                new[]{r.SingleThread,r.MultiThread,r.MemoryCopy}.Any(x=>x is null || x.Seconds<=0 || !double.IsFinite(x.Seconds) || x.BytesProcessed<=0 || !double.IsFinite(x.MegabytesPerSecond) || x.MegabytesPerSecond<=0 || x.Workers<1))
                throw new InvalidDataException("Unsupported or invalid benchmark result.");
        }
        return items.OrderByDescending(x=>x.CompletedAt).Take(50).ToList();
    }
    public static void Save(BenchmarkResult result,string? path=null)
    {
        path??=DefaultPath;
        // If existing history is corrupt, preserve it rather than overwriting it.
        var items=Load(path);items.Insert(0,result);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { File.WriteAllText(temporary,JsonSerializer.Serialize(items.Take(50),Reports.JsonOptions));File.Move(temporary,path,true); }
        finally { if(File.Exists(temporary))File.Delete(temporary); }
    }
}
