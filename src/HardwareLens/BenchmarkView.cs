using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace HardwareLens;

public partial class MainWindow
{
    private CancellationTokenSource? benchmarkCancellation;
    private bool benchmarkRunning;
    private string benchmarkStatus="Ready · about 15 seconds";
    private double benchmarkPercent;
    private BenchmarkResult? benchmarkSelected;
    private string? benchmarkStorePath;
    private ProgressBar? benchmarkProgressBar;
    private TextBlock? benchmarkStageLabel;
    private Button? benchmarkStartButton,benchmarkCancelButton;
    public bool BenchmarkRunning => benchmarkRunning;
    public BenchmarkResult? LatestBenchmark => benchmarkSelected;
    private void RenderBenchmark()
    {
        var intro=new StackPanel();intro.Children.Add(Text("CPU + Memory Benchmark",17));
        var description=Text("Three measured tests: single-thread SHA-256, all-thread SHA-256, and a 32 MiB memory copy. Higher throughput is better. Close other busy apps for more consistent comparisons.",12,"#A0A8BA");description.Margin=new Thickness(0,12,0,12);intro.Children.Add(description);
        intro.Children.Add(Text("Uses all logical processors during the multi-thread test. Memory-copy results include CPU and cache effects; they are not a measurement of raw DRAM bandwidth.",11,"#969DAE"));
        var actions=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(0,18,0,12)};
        benchmarkStartButton=new Button {Content="Start Benchmark",Background=Brush("#A43242"),IsEnabled=!benchmarkRunning && snapshot is null && live is not null,Name="BenchmarkStartButton"};
        benchmarkStartButton.Click+=async (_,_)=>await RunBenchmarkAsync();actions.Children.Add(benchmarkStartButton);
        benchmarkCancelButton=new Button {Content="Cancel",Margin=new Thickness(8,0,0,0),IsEnabled=benchmarkRunning};benchmarkCancelButton.Click+=(_,_)=>CancelBenchmark();actions.Children.Add(benchmarkCancelButton);intro.Children.Add(actions);
        benchmarkProgressBar=new ProgressBar {Minimum=0,Maximum=100,Value=benchmarkPercent,Height=5,Foreground=Brush("#A73543"),Background=Brush("#353A48"),BorderThickness=new Thickness(0)};intro.Children.Add(benchmarkProgressBar);
        benchmarkStageLabel=Text(snapshot is not null ? "Return to live to benchmark this computer." : benchmarkStatus,11,"#A0A8BA");benchmarkStageLabel.Margin=new Thickness(0,10,0,0);intro.Children.Add(benchmarkStageLabel);
        Body.Children.Add(Panel(intro));
        List<BenchmarkResult> history=[];
        try { history=BenchmarkStore.Load(benchmarkStorePath); }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException) { Body.Children.Add(Panel(Text("History could not be read: "+e.Message,12,"#D48690"))); }
        var result=benchmarkSelected ?? history.FirstOrDefault();
        if(result is not null)
        {
            var summary=new StackPanel();summary.Children.Add(Text("Results",16));
            summary.Children.Add(Text($"{result.CompletedAt:g} · {result.Cpu}",11,"#969DAE"));
            var previous=history.Where(r=>r.CompletedAt<result.CompletedAt && r.Cpu==result.Cpu && r.MemoryTotal==result.MemoryTotal && r.Runtime==result.Runtime && r.Version==result.Version && r.MultiThread.Workers==result.MultiThread.Workers).FirstOrDefault();
            void Row(string label,BenchmarkMeasurement m,BenchmarkMeasurement? baseline,bool memory=false)
            {
                var row=new Grid {Margin=new Thickness(0,17,0,0)};row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(145)});
                var names=new StackPanel();names.Children.Add(Text(label,12));names.Children.Add(Text($"{m.Workers} worker{(m.Workers==1?"":"s")} · {m.Seconds:0.00} s",10,"#969DAE"));row.Children.Add(names);
                var values=new StackPanel();values.Children.Add(Text(memory ? $"{m.MegabytesPerSecond/1000:0.00} GB/s" : $"{m.MegabytesPerSecond:N1} MB/s",19));
                if(baseline is not null) values.Children.Add(Text($"{(m.MegabytesPerSecond/baseline.MegabytesPerSecond-1)*100:+0.0;-0.0;0.0}% vs prior run",10,"#969DAE"));Grid.SetColumn(values,1);row.Children.Add(values);summary.Children.Add(row);
            }
            Row("Single-Thread CPU · SHA-256",result.SingleThread,previous?.SingleThread);
            Row("Multi-Thread CPU · SHA-256",result.MultiThread,previous?.MultiThread);
            Row("Memory Copy · 32 MiB Buffer",result.MemoryCopy,previous?.MemoryCopy,true);
            var export=new Button {Content="Export Result JSON",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,18,0,0)};
            export.Click+=(_,_)=>
            {
                var dialog=new SaveFileDialog {Filter="Benchmark result (*.json)|*.json",FileName=$"HardwareLens-Benchmark-{result.CompletedAt:yyyyMMdd-HHmmss}.json"};
                if(dialog.ShowDialog(this)!=true)return;
                try { File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(result,Reports.JsonOptions));StatusLabel.Text="Benchmark result saved."; }
                catch(Exception e) when(e is IOException or UnauthorizedAccessException) { StatusLabel.Text="Could not export result: "+e.Message; }
            };
            summary.Children.Add(export);Body.Children.Add(Panel(summary));
        }
        var historyPanel=new StackPanel();historyPanel.Children.Add(Text($"Run History · {history.Count} saved",14));
        historyPanel.Children.Add(Text("Stored locally · last 50 runs · compare only the same benchmark version and similar test conditions.",11,"#969DAE"));
        foreach(var item in history)
        {
            var entry=new Button {Content=new TextBlock {Text=$"{item.CompletedAt:g}   ·   CPU {item.MultiThread.MegabytesPerSecond:N0} MB/s   ·   Memory {item.MemoryCopy.MegabytesPerSecond/1000:0.00} GB/s",FontSize=11,TextWrapping=TextWrapping.Wrap},Margin=new Thickness(0,8,0,0)};
            entry.Click+=(_,_)=> {benchmarkSelected=item;Render();};historyPanel.Children.Add(entry);
        }
        if(history.Count==0)historyPanel.Children.Add(Text("No completed runs yet.",12,"#969DAE"));
        Body.Children.Add(Panel(historyPanel));
    }
    private void UpdateBenchmarkProgress()
    {
        if(benchmarkProgressBar is not null)benchmarkProgressBar.Value=benchmarkPercent;
        if(benchmarkStageLabel is not null)benchmarkStageLabel.Text=benchmarkStatus;
        if(benchmarkStartButton is not null)benchmarkStartButton.IsEnabled=!benchmarkRunning && snapshot is null && live is not null;
        if(benchmarkCancelButton is not null)benchmarkCancelButton.IsEnabled=benchmarkRunning;
    }
    public void CancelBenchmark() => benchmarkCancellation?.Cancel();
    public async Task RunBenchmarkAsync(double stageSeconds=5,string? historyPath=null)
    {
        if(benchmarkRunning || live is null || snapshot is not null || closing)return;
        benchmarkStorePath=historyPath;benchmarkRunning=true;benchmarkPercent=0;benchmarkStatus="Preparing benchmark…";
        using var cancellation=new CancellationTokenSource();benchmarkCancellation=cancellation;UpdateBenchmarkProgress();
        try
        {
            var progress=new Progress<BenchmarkProgress>(p=> {if(closing || benchmarkCancellation!=cancellation)return;benchmarkPercent=p.Percent;benchmarkStatus=$"{p.Stage} · {p.Percent:0}%";UpdateBenchmarkProgress();});
            var cpu=live.Categories.FirstOrDefault(c=>c.Name=="Processor")?.Devices.FirstOrDefault()?.Name ?? "Unknown CPU";
            var result=await BenchmarkService.RunAsync(cpu,live.Sample?.MemoryTotal ?? 0,progress,cancellation.Token,stageSeconds);
            if(closing)return;
            benchmarkSelected=result;benchmarkPercent=100;benchmarkStatus="Complete · result saved locally";
            try { BenchmarkStore.Save(result,historyPath); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException) { benchmarkStatus="Complete · history could not be saved: "+e.Message; }
        }
        catch(OperationCanceledException) { benchmarkPercent=0;benchmarkStatus="Cancelled · partial results were not saved"; }
        catch(Exception e) { benchmarkPercent=0;benchmarkStatus="Benchmark failed: "+e.Message; }
        finally {benchmarkRunning=false;benchmarkCancellation=null;if(!closing) {UpdateBenchmarkProgress();if(category=="Benchmark")Render();}}
    }
}
