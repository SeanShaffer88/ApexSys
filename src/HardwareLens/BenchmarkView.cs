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
    private ComboBox? benchmarkProfilePicker,benchmarkRepetitionPicker;
    public bool BenchmarkRunning => benchmarkRunning;
    public BenchmarkResult? LatestBenchmark => benchmarkSelected;
    private void RenderBenchmark()
    {
        var intro=new StackPanel();intro.Children.Add(Text("CPU + Memory Benchmark",17));
        var description=Text("Three measured tests: single-thread SHA-256, all-thread SHA-256, and a 32 MiB memory copy. Higher throughput is better. Close other busy apps for more consistent comparisons.",12,"#A0A8BA");description.Margin=new Thickness(0,12,0,12);intro.Children.Add(description);
        intro.Children.Add(Text("Uses all logical processors during the multi-thread test. Memory-copy results include CPU and cache effects; they are not a measurement of raw DRAM bandwidth.",11,"#969DAE"));
        var options=new WrapPanel {Margin=new Thickness(0,12,0,0)};options.Children.Add(Text("Profile  ",12));
        var profile=Picker(new object[]{"Quick","Standard","Extended"},settings.BenchmarkProfile);benchmarkProfilePicker=profile;profile.IsEnabled=!benchmarkRunning;options.Children.Add(profile);options.Children.Add(Text("   Repetitions  ",12));
        var repeats=Picker(new object[]{1,3,5},settings.BenchmarkRepetitions);benchmarkRepetitionPicker=repeats;repeats.IsEnabled=!benchmarkRunning;options.Children.Add(repeats);intro.Children.Add(options);
        var estimate=Text("",11,"#A4ADBF");
        void SaveOptions(){settings.BenchmarkProfile=(string)profile.SelectedItem;settings.BenchmarkRepetitions=(int)repeats.SelectedItem;try{settings.Save();}catch(Exception e){StatusLabel.Text=e.Message;}estimate.Text=$"About {BenchmarkSuite.Seconds(settings.BenchmarkProfile)*3*settings.BenchmarkRepetitions:0} Seconds Plus Warmup · Higher Throughput Is Better";}
        profile.SelectionChanged+=(_,_)=>SaveOptions();repeats.SelectionChanged+=(_,_)=>SaveOptions();
        estimate.Text=$"About {BenchmarkSuite.Seconds(settings.BenchmarkProfile)*3*settings.BenchmarkRepetitions:0} Seconds Plus Warmup · Higher Throughput Is Better";intro.Children.Add(estimate);
        var actions=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(0,18,0,12)};
        benchmarkStartButton=new Button {Content="Start Benchmark",Background=Brush("#761C29"),IsEnabled=!benchmarkRunning && snapshot is null && live is not null,Name="BenchmarkStartButton"};
        benchmarkStartButton.Click+=async (_,_)=>await RunBenchmarkAsync(useProfile:true);actions.Children.Add(benchmarkStartButton);
        benchmarkCancelButton=new Button {Content="Cancel",Margin=new Thickness(8,0,0,0),IsEnabled=benchmarkRunning};benchmarkCancelButton.Click+=(_,_)=>CancelBenchmark();actions.Children.Add(benchmarkCancelButton);intro.Children.Add(actions);
        var compare=new Button {Content="Compare Runs",Margin=new Thickness(8,0,0,0)};compare.Click+=(_,_)=>SelectCategory("Compare Benchmarks");actions.Children.Add(compare);
        benchmarkProgressBar=new ProgressBar {Minimum=0,Maximum=100,Value=benchmarkPercent,Height=5,Foreground=Brush("#8D2638"),Background=Brush("#353A48"),BorderThickness=new Thickness(0)};intro.Children.Add(benchmarkProgressBar);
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
            summary.Children.Add(Text($"{result.Profile} · {Math.Max(1,result.Trials.Count)} Run(s) · Median Throughput · Variation (CV): CPU {result.MultiVariation:0.0}% / Memory {result.MemoryVariation:0.0}%",11,"#A4ADBF"));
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
                var dialog=new SaveFileDialog {Filter="Benchmark result (*.json)|*.json",FileName=$"ApexSys-Benchmark-{result.CompletedAt:yyyyMMdd-HHmmss}.json"};
                if(dialog.ShowDialog(this)!=true)return;
                try { File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(result,Reports.JsonOptions));StatusLabel.Text="Benchmark result saved."; }
                catch(Exception e) when(e is IOException or UnauthorizedAccessException) { StatusLabel.Text="Could not export result: "+e.Message; }
            };
            summary.Children.Add(export);Body.Children.Add(Panel(summary));
            if(result.ThermalTrace.Count>0)
            {
                var trace=new StackPanel();trace.Children.Add(Text("Benchmark Thermal Trace",15));trace.Children.Add(Text("CPU: Solid Crimson · GPU: Dashed Gray · Temperature ("+(fahrenheit ? "°F" : "°C")+")",11,"#A4ADBF"));var historyChart=new HistoryChart {Unit=fahrenheit ? "°F" : "°C"};
                foreach(var p in result.ThermalTrace)historyChart.Add(p.Time,ConvertTemperature(p.CpuTemperature),ConvertTemperature(p.GpuTemperature));trace.Children.Add(historyChart);
                var cpuPeak=result.ThermalTrace.Where(p=>p.CpuTemperature.HasValue).Select(p=>p.CpuTemperature!.Value).DefaultIfEmpty().Max();var clocks=result.ThermalTrace.Where(p=>p.CpuClockMHz.HasValue).Select(p=>p.CpuClockMHz!.Value).ToList();
                trace.Children.Add(Text($"CPU Peak: {(cpuPeak>0 ? Temperature(cpuPeak) : "Unavailable")} · Average CPU Clock: {(clocks.Count>0 ? clocks.Average().ToString("N0")+" MHz" : "Unavailable")}",11,"#A4ADBF"));Body.Children.Add(Panel(trace));
            }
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
        if(benchmarkProfilePicker is not null)benchmarkProfilePicker.IsEnabled=!benchmarkRunning;
        if(benchmarkRepetitionPicker is not null)benchmarkRepetitionPicker.IsEnabled=!benchmarkRunning;
        if(benchmarkProgressBar is not null)benchmarkProgressBar.Value=benchmarkPercent;
        if(benchmarkStageLabel is not null)benchmarkStageLabel.Text=benchmarkStatus;
        if(benchmarkStartButton is not null)benchmarkStartButton.IsEnabled=!benchmarkRunning && snapshot is null && live is not null;
        if(benchmarkCancelButton is not null)benchmarkCancelButton.IsEnabled=benchmarkRunning;
    }
    public void CancelBenchmark() => benchmarkCancellation?.Cancel();
    public async Task RunBenchmarkAsync(double stageSeconds=5,string? historyPath=null,bool useProfile=false)
    {
        if(benchmarkRunning || live is null || snapshot is not null || closing)return;
        benchmarkStorePath=historyPath;benchmarkRunning=true;benchmarkPercent=0;benchmarkStatus="Preparing benchmark…";
        UpdatePollingInterval();
        using var cancellation=new CancellationTokenSource();benchmarkCancellation=cancellation;UpdateBenchmarkProgress();
        try
        {
            var progress=new Progress<BenchmarkProgress>(p=> {if(closing || benchmarkCancellation!=cancellation)return;benchmarkPercent=p.Percent;benchmarkStatus=$"{p.Stage} · {p.Percent:0}%";UpdateBenchmarkProgress();});
            var cpu=live.Categories.FirstOrDefault(c=>c.Name=="Processor")?.Devices.FirstOrDefault()?.Name ?? "Unknown CPU";
            var result=await BenchmarkSuite.RunAsync(cpu,live.Sample?.MemoryTotal ?? 0,useProfile ? settings.BenchmarkProfile : "Standard",useProfile ? settings.BenchmarkRepetitions : 1,progress,cancellation.Token,TraceSince,useProfile ? null : stageSeconds);
            if(closing)return;
            benchmarkSelected=result;benchmarkPercent=100;benchmarkStatus="Complete · result saved locally";
            try { BenchmarkStore.Save(result,historyPath); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException) { benchmarkStatus="Complete · history could not be saved: "+e.Message; }
        }
        catch(OperationCanceledException) { benchmarkPercent=0;benchmarkStatus="Cancelled · partial results were not saved"; }
        catch(Exception e) { benchmarkPercent=0;benchmarkStatus="Benchmark failed: "+e.Message; }
        finally {benchmarkRunning=false;benchmarkCancellation=null;if(!closing) {UpdatePollingInterval();UpdateBenchmarkProgress();if(category=="Benchmark")Render();}}
    }
}
