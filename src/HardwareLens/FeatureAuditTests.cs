using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace HardwareLens;
public partial class App
{
    private async Task RunFeatureAuditOnly(MainWindow window,string folder)
    {
        Directory.CreateDirectory(folder);var checks=new List<object>();
        void Check(string name,bool passed){checks.Add(new{name,passed});if(!passed)throw new InvalidOperationException("Test failed: "+name);}
        try
        {
            if(window.Initialization is not null)await window.Initialization;
            await FeatureAuditChecks(window,folder,Check);
            File.WriteAllText(Path.Combine(folder,"test-results.json"),System.Text.Json.JsonSerializer.Serialize(new{passed=true,checks},Reports.JsonOptions));window.Close();Shutdown(0);
        }
        catch(Exception ex){File.WriteAllText(Path.Combine(folder,"test-results.json"),System.Text.Json.JsonSerializer.Serialize(new{passed=false,checks,error=ex.ToString()},Reports.JsonOptions));window.Close();Shutdown(1);}
    }
    private async Task FeatureAuditChecks(MainWindow window,string folder,Action<string,bool> check)
    {
        if(AppPaths.TestRoot is null)throw new InvalidOperationException("Feature audit requires an isolated test profile.");
        Button Button(string label)=>Descendants<Button>((DependencyObject)window.FindName("Body")).Single(b=>b.Content?.ToString()==label && b.IsVisible);
        void Click(string label)=>Button(label).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        var original=window.Current!;string originalPath=Path.Combine(folder,"feature-original.json");Reports.Save(original,originalPath);var savedSnapshotTime=original.Sample?.Time;
        string Footer()=>((TextBlock)window.FindName("StatusLabel")).Text;
        bool RealFooter()=>!Footer().Contains("Modeled",StringComparison.OrdinalIgnoreCase) && !Footer().Contains("120 ms",StringComparison.OrdinalIgnoreCase);
        window.SelectCategory("Overview");window.UpdateLayout();var bodyHost=(DependencyObject)window.FindName("Body");var cpuTile=Descendants<System.Windows.Controls.Primitives.ToggleButton>(bodyHost).Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)=="CPU Metrics");var metricTop=cpuTile.TranslatePoint(new Point(0,0),(UIElement)window.FindName("ContentHost")).Y;
        check("Overview removes duplicate title identity and badge row with metrics at content top",!Descendants<TextBlock>(bodyHost).Any(t=>t.Text=="System Overview" || t.Text=="Live Monitoring" || t.Text.Contains(original.Machine)) && metricTop>=0 && metricTop<=1 && ((TextBlock)window.FindName("PageTitle")).Text=="System Overview" && window.OverviewSpacingIsConsistent);
        SaveScreenshot(window,Path.Combine(folder,"mockup-overview-header-removed.png"));
        window.WindowState=WindowState.Maximized;window.ApplyWindowModeLayout();await Task.Delay(80);window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"mockup-overview-header-removed-maximized.png"));window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();await Task.Delay(80);window.UpdateLayout();
        var sourceTime=window.Current!.Sample?.Time;window.EnterSimulation();window.ResetSimulation();window.ExitSimulation();
        check("Exit Simulation immediately restores truthful live footer without changing the sample",RealFooter() && Footer().StartsWith("Live Monitoring · Latest Reading") && window.Current.Sample?.Time==sourceTime);
        window.EnterSimulation();window.RefreshSimulation();check("New simulation session cannot reuse the previous session notice",!Footer().Contains("Simulation model reset."));window.ExitSimulation();
        ((Button)window.FindName("PauseButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));window.EnterSimulation();window.ExitSimulation();
        check("Exit Simulation immediately restores paused source status",RealFooter() && Footer().StartsWith("Live Monitoring Paused") && ((Button)window.FindName("PauseButton")).Content?.ToString()=="Resume" && window.Current.Sample?.Time==sourceTime);
        window.LoadSnapshot(originalPath);window.EnterSimulation();window.ExitSimulation();
        check("Exit Simulation preserves frozen snapshot provenance and captured reading",RealFooter() && Footer().StartsWith("Viewing Saved Data · Frozen Snapshot") && ((TextBlock)window.FindName("MachineLabel")).Text.StartsWith("Saved Snapshot") && window.IsSnapshot && window.Current!.Sample?.Time==savedSnapshotTime);
        ((Button)window.FindName("LiveButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        check("Return To Live while paused does not claim resumed monitoring or an Active event",RealFooter() && Footer().StartsWith("Live Monitoring Paused") && window.RecentDashboardEvents[0] is {Event:"Returned To Live",Status:"Paused"} && ((TextBlock)window.FindName("LiveLabel")).Text.Contains("Paused"));
        ((Button)window.FindName("PauseButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        await window.RefreshHardwareHealthAsync("Drive Health");window.SelectCategory("Drive Health");window.UpdateLayout();
        var actualDrive=window.CachedHealth("Drive Health")!;
        check("Actual drive-health content matches completed provider collection",RealFooter() && FindText(window,$"Drive Health · {actualDrive.Devices.Count} provider components · {window.CategoryHealthWarnings("Drive Health").Count} warnings"));
        SaveScreenshot(window,Path.Combine(folder,"feature-drive-health-actual.png"));
        await window.RefreshHardwareHealthAsync("Battery Health");window.SelectCategory("Battery Health");window.UpdateLayout();
        var actualBattery=window.CachedHealth("Battery Health")!;
        check("Actual battery collection displays truthful completed content",RealFooter() && (actualBattery.Devices.Count>0 ? FindText(window,$"Battery Health · {actualBattery.Devices.Count} provider components") : FindText(window,window.CategoryHealthWarnings("Battery Health").Count==0 ? "No Battery Reported By Windows" : "Battery Information Unavailable")));
        SaveScreenshot(window,Path.Combine(folder,"feature-battery-health-actual.png"));
        window.SelectCategory("Sensor Setup");window.UpdateLayout();
        check("Actual Sensor Setup reports prerequisites without installing or downloading",RealFooter() && FindText(window,"Sensor Setup Wizard") && window.HasPagedText("CPU Temperature:"));
        SaveScreenshot(window,Path.Combine(folder,"feature-sensor-setup-actual.png"));

        window.ApplyHealthResult(new("Drive Health",[]),["HOST_DRIVE_WARNING","HOST_DRIVE_WARNING"," "]);
        window.ApplyHealthResult(new("Battery Health",[]),[]);window.SelectCategory("Battery Health");window.UpdateLayout();
        check("Battery warnings exclude drive warnings and successful empty query is explicit",window.CategoryHealthWarnings("Drive Health").Count==1 && window.CategoryHealthWarnings("Battery Health").Count==0 && FindText(window,"No Battery Reported By Windows") && !FindText(window,"HOST_DRIVE_WARNING"));
        SaveScreenshot(window,Path.Combine(folder,"mockup-battery-empty.png"));
        Click("Components");window.UpdateLayout();check("Empty battery components retain the honest no-battery state",FindText(window,"No Battery Reported By Windows"));Click("Summary");
        window.ApplyHealthResult(new("Battery Health",[]),["HOST_BATTERY_WARNING","HOST_BATTERY_WARNING"]);window.SelectCategory("Battery Health");window.UpdateLayout();
        check("Failed empty battery collection says unavailable rather than absent",FindText(window,"Battery Information Unavailable") && !FindText(window,"No Battery Reported By Windows"));
        Click("Warnings");window.UpdateLayout();check("Battery warning page shows only current battery warnings",FindText(window,"HOST_BATTERY_WARNING") && !FindText(window,"HOST_DRIVE_WARNING") && FindText(window,"Collection Warnings · 1 total"));Click("Summary");
        window.ApplyHealthResult(new("Drive Health",[]),["HOST_DRIVE_WARNING"]);window.ApplyHealthResult(new("Drive Health",[]),["HOST_DRIVE_WARNING"]);
        check("Repeated category results replace and deduplicate warning state",window.CategoryHealthWarnings("Drive Health").Count==1 && window.ReportSnapshot().Warnings.Count(w=>w=="HOST_DRIVE_WARNING")==1);
        check("Live reports and Notes include current warning union",window.ReportSnapshot().Warnings.Contains("HOST_BATTERY_WARNING") && window.CollectionNotes().Contains("HOST_DRIVE_WARNING") && window.CollectionNotes().Contains("HOST_BATTERY_WARNING"));
        window.ApplyHealthResult(new("Drive Health",[]),[]);check("Successful refresh removes stale category warnings",!window.ReportSnapshot().Warnings.Contains("HOST_DRIVE_WARNING") && !window.CollectionNotes().Contains("HOST_DRIVE_WARNING"));
        window.ApplyHealthResult(new("Drive Health",[]),["HOST_DRIVE_WARNING"]);
        string snapshotPath=Path.Combine(folder,"feature-frozen.json");Reports.Save(new Snapshot {Machine="Frozen Feature Fixture",Categories=original.Categories,Sample=original.Sample,Warnings=["SNAPSHOT_ONLY_WARNING"]},snapshotPath);window.LoadSnapshot(snapshotPath);
        check("Frozen Notes and report warnings exclude current host health and sensor warnings",window.CollectionNotes().SequenceEqual(new[]{"SNAPSHOT_ONLY_WARNING"}) && window.ReportSnapshot().Warnings.SequenceEqual(new[]{"SNAPSHOT_ONLY_WARNING"}));
        window.SelectCategory("Sensor Setup");window.UpdateLayout();check("Frozen Sensor Setup cannot show current-host prerequisites",FindText(window,"Sensor Setup Is Available In Live Monitoring") && !FindText(window,"CPU Temperature:") && !FindText(window,"Sensor Setup Wizard"));SaveScreenshot(window,Path.Combine(folder,"mockup-snapshot-sensor-setup.png"));
        Click("Return To Live");await Task.Delay(100);await window.Poll();
        var pending=window.RefreshHardwareHealthAsync("Drive Health");window.ClearHealthResults();await pending;
        check("Invalidating health cache rejects stale asynchronous results and warnings",window.CachedHealth("Drive Health") is null && window.CategoryHealthWarnings("Drive Health").Count==0 && window.CategoryHealthWarnings("Battery Health").Count==0);

        window.SelectCategory("Settings");window.UpdateLayout();
        var beforeSettings=UserSettings.Load();var metrics=Descendants<ListBox>(window).Single();var beforeOrder=metrics.Items.Cast<string>().ToArray();Click("Down");
        CheckBox? adaptive=null;for(int page=0;page<40;page++){adaptive??=Descendants<CheckBox>(window).SingleOrDefault(c=>c.Content?.ToString()=="Adaptive Background Polling");if(Descendants<Button>(window).Any(b=>b.Content?.ToString()=="Save Settings" && b.IsVisible))break;var next=(Button)window.FindName("NextPage");if(!next.IsEnabled || !next.IsVisible)break;next.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));window.UpdateLayout();}if(adaptive is null)throw new InvalidOperationException("Adaptive polling checkbox was not available across Settings pages.");adaptive.IsChecked=false;Click("Save Settings");window.UpdateLayout();var saved=UserSettings.Load();
        check("Native Settings Save persists actual metric order and polling selection in isolated profile",saved.OverviewCards.SequenceEqual(beforeOrder.Skip(1).Take(1).Concat(beforeOrder.Take(1)).Concat(beforeOrder.Skip(2))) && !saved.AdaptivePolling && saved.Fahrenheit==beforeSettings.Fahrenheit);
        var reloaded=new MainWindow();check("Settings reload preserves actual saved temperature preference",((System.Windows.Controls.Primitives.ToggleButton)reloaded.FindName("UnitButton")).IsChecked==saved.Fahrenheit);reloaded.Close();window.Configure(beforeSettings);

        string longValue="LONG_DETAIL_FIXTURE "+new string('X',7000);string longPath=Path.Combine(folder,"feature-long-detail.json");Reports.Save(new Snapshot {Machine="Details Fixture",Categories=[new("Processor",[new("Feature Fixture Processor",[new("Long Fixture Property",longValue)])])]},longPath);window.LoadSnapshot(longPath);window.SelectCategory("Processor");window.UpdateLayout();
        var search=(TextBox)window.FindName("SearchBox");search.Text="Long Fixture Property";window.UpdateLayout();check("Property search retains matching long detail",FindText(window,"Long Fixture Property"));search.Text="feature-no-match-983462";window.UpdateLayout();check("Property no-match view remains explicit",FindText(window,"No matching hardware or specifications."));search.Text="";window.UpdateLayout();
        bool ownedDetail=false,detailControlsFit=false,detailPaging=false;string detailBounds="";var detailDeadline=DateTime.UtcNow.AddSeconds(8);var detailTimer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(80)};detailTimer.Tick+=(_,_)=>{var matches=Current.Windows.Cast<Window>().Where(w=>w.Owner==window && w.Title=="Long Fixture Property").ToArray();if(matches.Length!=1){if(DateTime.UtcNow>detailDeadline){detailTimer.Stop();File.WriteAllText(Path.Combine(folder,"test-results.json"),"{\"passed\":false,\"error\":\"Exact owned WPF detail dialog was not observed before timeout.\"}");Environment.Exit(1);}return;}ownedDetail=true;detailTimer.Stop();var dialog=matches[0];dialog.UpdateLayout();var content=(FrameworkElement)dialog.Content;var next=Descendants<Button>(dialog).Single(b=>b.Content?.ToString()=="Next");var previous=Descendants<Button>(dialog).Single(b=>b.Content?.ToString()=="Previous");var indicator=Descendants<TextBlock>(dialog).Single(t=>System.Text.RegularExpressions.Regex.IsMatch(t.Text,@"^\s*\d+/\d+$"));
            var bounds=new FrameworkElement[]{next,previous,indicator}.Select(control=>{var point=control.TranslatePoint(new Point(0,0),content);return new Rect(point,new Size(control.ActualWidth,control.ActualHeight));}).ToArray();detailControlsFit=bounds.All(b=>b.Left>=0 && b.Top>=0 && b.Right<=content.ActualWidth+1 && b.Bottom<=content.ActualHeight+1);detailBounds=$"content={content.ActualWidth:0}x{content.ActualHeight:0}; "+string.Join("; ",bounds.Select(b=>b.ToString()));
            var body=Descendants<TextBlock>(dialog).Single(t=>t.Text.StartsWith("LONG_DETAIL_FIXTURE"));string firstPage=body.Text;next.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));bool changed=body.Text!=firstPage && indicator.Text.TrimStart().StartsWith("2/");previous.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));detailPaging=changed && body.Text==firstPage && indicator.Text.TrimStart().StartsWith("1/");dialog.UpdateLayout();SaveDialogClient(dialog,Path.Combine(folder,"feature-long-detail-dialog.png"));dialog.Close();};
        try{detailTimer.Start();Click("Details");}finally{detailTimer.Stop();}
        check("Long Details opens and closes the exact owned native WPF dialog",ownedDetail && string.Concat(HardwareLens.MainWindow.MeasuredTextPages(longValue,700,235))==longValue);
        check("Long Details controls fit actual client bounds and Next/Previous preserve text ("+detailBounds+")",detailControlsFit && detailPaging);
        window.LoadSnapshot(originalPath);((Button)window.FindName("LiveButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Task.Delay(100);await window.Poll();window.SelectCategory("Overview");window.UpdateLayout();

        void CancelNativeDialog(string name,Action show)
        {
            bool found=false;int matches=0;uint thread=GetCurrentThreadId();nint owner=new WindowInteropHelper(window).Handle;var deadline=DateTime.UtcNow.AddSeconds(8);var cancel=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(80)};
            cancel.Tick+=(_,_)=>
            {
                var dialogs=new List<nint>();EnumThreadWindows(thread,(hwnd,_)=>{var cls=new StringBuilder(64);GetClassName(hwnd,cls,cls.Capacity);if(cls.ToString()=="#32770" && GetWindow(hwnd,4)==owner)dialogs.Add(hwnd);return true;},0);
                matches=dialogs.Count;if(matches==1){found=true;cancel.Stop();PostMessage(dialogs[0],0x0010,0,0);}
                else if(DateTime.UtcNow>deadline){cancel.Stop();File.WriteAllText(Path.Combine(folder,"test-results.json"),$"{{\"passed\":false,\"error\":\"Exact owned native {name} dialog timed out.\"}}");File.WriteAllText(Path.Combine(folder,"native-dialog-timeout.json"),$"{{\"dialog\":\"{name}\",\"exactOwnerMatches\":{matches},\"failed\":true}}");Environment.Exit(1);}
            };
            try{cancel.Start();show();}finally{cancel.Stop();}
            check($"Actual {name} dialog cancels only the exact owned native window",found && matches==1 && window.IsVisible);
        }
        int eventCount=window.RecentDashboardEvents.Count;bool snapshotBefore=window.IsSnapshot;
        CancelNativeDialog("Open Snapshot",()=>((Button)window.FindName("OpenButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)));
        CancelNativeDialog("Export Report",()=>((Button)window.FindName("ExportButton")).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)));
        check("Cancelling native open/save dialogs leaves snapshot and completed-event state unchanged",window.IsSnapshot==snapshotBefore && window.RecentDashboardEvents.Count==eventCount);
        window.SelectCategory("Compare Snapshots");window.UpdateLayout();CancelNativeDialog("Open Baseline",()=>Click("Open Baseline"));CancelNativeDialog("Open Comparison",()=>Click("Open Comparison"));check("Cancelled snapshot comparison dialogs leave the empty state intact",FindText(window,"Choose A Baseline And A Comparison Snapshot"));
        window.SelectCategory("Overview");window.UpdateLayout();
    }
    private static void SaveDialogClient(Window dialog,string path)
    {
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(dialog.ActualWidth),(int)Math.Ceiling(dialog.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(dialog);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
    }
    private delegate bool ThreadWindowCallback(nint hwnd,nint parameter);
    [DllImport("kernel32.dll")]private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]private static extern bool EnumThreadWindows(uint thread,ThreadWindowCallback callback,nint parameter);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(nint hwnd,StringBuilder name,int size);
    [DllImport("user32.dll")]private static extern nint GetWindow(nint hwnd,uint command);
    [DllImport("user32.dll")]private static extern bool PostMessage(nint hwnd,uint message,nint wParam,nint lParam);
}

