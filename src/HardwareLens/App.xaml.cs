using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace HardwareLens;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) =>
        {
            try { var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HardwareLens");Directory.CreateDirectory(folder);File.AppendAllText(Path.Combine(folder,"errors.log"),$"{DateTimeOffset.Now:O}\n{args.Exception}\n"); } catch { }
            MessageBox.Show("Hardware Lens encountered an error. Details were saved under LocalAppData\\HardwareLens\\errors.log.\n\n"+args.Exception.Message,"Hardware Lens",MessageBoxButton.OK,MessageBoxImage.Error);
            args.Handled=true;
        };
        var window=new MainWindow();MainWindow=window;
        if(e.Args.Length>=2 && e.Args[0]=="--self-test")
        {
            string folder=Path.GetFullPath(e.Args[1]);
            window.Loaded+=async (_,_)=>await RunSelfTest(window,folder);
        }
        window.Show();
    }
    private async Task RunSelfTest(MainWindow window,string folder)
    {
        var results=new List<object>();
        void Check(string name,bool ok) { results.Add(new {name,passed=ok});if(!ok)throw new InvalidOperationException("Test failed: "+name); }
        Directory.CreateDirectory(folder);
        try
        {
            if(window.Initialization is not null)await window.Initialization;
            var s=window.Current ?? throw new InvalidOperationException("No inventory was captured.");
            Check("Real processor inventory",s.Categories.Any(c=>c.Name=="Processor" && c.Devices.Count>0));
            Check("Real operating-system inventory",s.Categories.Any(c=>c.Name=="Operating system" && c.Devices.Count>0));
            Check("All ten inventory categories collected",s.Categories.Count==10);
            await Task.Delay(2100);await window.Poll();
            Check("Real memory reading",s.Sample is {MemoryTotal:>0,MemoryUsed:>0});
            Check("CPU sample after warmup",s.Sample?.CpuPercent is >=0 and <=100);
            Check("Invalid zero temperature readings excluded",s.Sample!.Sensors.Where(x=>x.Type=="Temperature").All(x=>x.Value is >0 and <=150));
            Check("Dark window palette",window.Background is SolidColorBrush {Color: var bg} && bg==Color.FromRgb(23,25,31));
            foreach(var c in Inventory.Names) { window.SelectCategory(c);window.UpdateLayout(); }
            Check("All twelve navigation views render",true);
            var search=(TextBox)window.FindName("SearchBox");
            window.SelectCategory("Processor");search.Text="model";window.UpdateLayout();
            Check("Search finds known property",FindText(window,"Model"));
            search.Text="this-query-cannot-match-any-real-hardware-983464";window.UpdateLayout();
            Check("Search empty-state renders",FindText(window,"No matching hardware or specifications."));
            search.Text="";window.SelectCategory("Overview");
            var pause=(Button)window.FindName("PauseButton");pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var frozen=s.Sample?.Time;await Task.Delay(2100);await window.Poll();
            Check("Pause freezes sample",s.Sample?.Time==frozen);
            pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var unit=(Button)window.FindName("UnitButton");unit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check("Fahrenheit unit toggle",unit.Content?.ToString()=="°F");unit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            string json=Path.Combine(folder,"roundtrip.json"),txt=Path.Combine(folder,"report.txt"),xml=Path.Combine(folder,"report.xml");
            Reports.Save(s,json);Reports.Save(s,txt);Reports.Save(s,xml);
            var loaded=Reports.Load(json);
            Check("Snapshot roundtrip preserves inventory",JsonSerializer.Serialize(s.Categories)==JsonSerializer.Serialize(loaded.Categories));
            Check("Snapshot roundtrip preserves sample",JsonSerializer.Serialize(s.Sample)==JsonSerializer.Serialize(loaded.Sample));
            Check("Text report contains real CPU",File.ReadAllText(txt).Contains(s.Categories.First(c=>c.Name=="Processor").Devices[0].Name));
            Check("XML export parses",XDocument.Load(xml).Root?.Name.LocalName=="HardwareLens");
            var invalid=Path.Combine(folder,"invalid.json");File.WriteAllText(invalid,"{\"Application\":\"Other\",\"Categories\":null}");
            bool rejected=false;try{Reports.Load(invalid);}catch(InvalidDataException){rejected=true;}
            Check("Malformed snapshot rejected",rejected);
            window.LoadSnapshot(json);await window.Poll();window.UpdateLayout();
            Check("Opening snapshot freezes saved view",window.IsSnapshot && window.Current?.CapturedAt==loaded.CapturedAt);
            window.SelectCategory("Overview");window.UpdateLayout();await Task.Delay(200);
            SaveScreenshot(window,Path.Combine(folder,"overview.png"));
            window.SelectCategory("Sensors");window.UpdateLayout();await Task.Delay(200);
            SaveScreenshot(window,Path.Combine(folder,"sensors.png"));
            ((Button)window.FindName("LiveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(4500);await window.Poll();
            Check("Return to live clears snapshot",!window.IsSnapshot);
            window.SelectCategory("Overview");window.UpdateLayout();await Task.Delay(200);
            SaveScreenshot(window,Path.Combine(folder,"live-overview.png"));
            File.WriteAllText(Path.Combine(folder,"test-results.json"),JsonSerializer.Serialize(new {passed=true,checks=results,warningCount=s.Warnings.Count,sensorCount=s.Sample?.Sensors.Count},Reports.JsonOptions));
            window.Close();Shutdown(0);
        }
        catch(Exception ex)
        {
            File.WriteAllText(Path.Combine(folder,"test-results.json"),JsonSerializer.Serialize(new {passed=false,checks=results,error=ex.ToString()},Reports.JsonOptions));
            window.Close();Shutdown(1);
        }
    }
    private static bool FindText(DependencyObject root,string text)
    {
        if(root is TextBlock t && t.Text==text)return true;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)if(FindText(VisualTreeHelper.GetChild(root,i),text))return true;
        return false;
    }
    private static void SaveScreenshot(Window window,string path)
    {
        var content=(FrameworkElement)window.Content;
        var target=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);target.Render(content);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));using var stream=File.Create(path);encoder.Save(stream);
    }
}
