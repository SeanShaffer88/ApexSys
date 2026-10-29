using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace HardwareLens;
public partial class MainWindow
{
    private HwndSource? fixedSource;
    private bool applyingFixedLayout,manualPaging;
    private int sharedPage,sensorPage,detailDevice,detailPropertyPage;
    private const int SensorPageSize=16,PropertyPageSize=10;
    private readonly List<List<FrameworkElement>> sharedPages=[];
    private double lastPagingWidth,lastPagingHeight;
    private readonly Grid measurementHost=new(){Visibility=Visibility.Hidden,IsHitTestVisible=false};
    private Action? previousPageAction,nextPageAction;
    public int SharedPageCount=>Math.Max(1,sharedPages.Count);
    public int SharedPageIndex=>sharedPage;
    public string PagingDebug=>$"manual={manualPaging}; pages={sharedPages.Count}; measured={lastPagingWidth:0}x{lastPagingHeight:0}; units="+string.Join("|",sharedPages.SelectMany(p=>p).Select(e=>$"{e.GetType().Name}:{e.DesiredSize.Height:0}/{e.ActualHeight:0}"));
    public bool HasPagedText(string value)
    {
        bool Matches(DependencyObject element){if(element is TextBlock text && text.Text.Contains(value,StringComparison.OrdinalIgnoreCase))return true;for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)if(Matches(VisualTreeHelper.GetChild(element,i)))return true;return false;}
        return sharedPages.SelectMany(p=>p).Any(Matches);
    }
    public bool BodyFits=>Body.ActualHeight<=ContentHost.ActualHeight+1;
    public static bool SupportsFixedNormal(double width,double height)=>width>=1240 && height>=720;
    public static bool BlocksManualResize(int message,nint command)=>message==0x0214 || message==0x0112 && ((long)command&0xFFF0)==0xF000;
    private static string CompactNavigation(string name)=>name switch {"Operating system"=>"OS","Processor"=>"CPU","Graphics"=>"GPU","Memory"=>"Memory","Motherboard"=>"Board","Optical Drives"=>"Optical","Peripherals"=>"Devices","Benchmark"=>"Benchmarks",_=>UiLabels.Header(name)};
    private void InitializeFixedShell()
    {
        SharedMain.Children.Add(measurementHost);Grid.SetRow(measurementHost,1);
        SourceInitialized+=(_,_)=>{fixedSource=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);fixedSource?.AddHook(FixedWindowHook);ApplyWindowModeLayout();};
        Loaded+=(_,_)=>{RestoreLiveNavigation();ApplyWindowModeLayout();};
        SizeChanged+=(_,_)=>ApplyWindowModeLayout();Closed+=(_,_)=>fixedSource?.RemoveHook(FixedWindowHook);
        SecondaryNavigation.Columns=AdvancedViews.Length+1;foreach(string name in AdvancedViews){string selected=name;var b=ShellButton(name,()=>SelectCategory(selected));SecondaryNavigation.Children.Add(b);}
    }
    private Button ShellButton(string name,Action action){var b=new Button {Content=name,ToolTip=name,FontSize=10,Padding=new Thickness(5,3,5,3),Margin=new Thickness(2,0,2,2),Foreground=Brushes.White};b.Click+=(_,_)=>action();return b;}
    private void SwitchShellMode(object sender,RoutedEventArgs e){if(IsSimulation)ExitSimulation();else EnterSimulation();}
    private void RestoreLiveNavigation()
    {
        RestoreDashboardNavigation();
        SharedModeControls.Children.Clear();
        if(SearchBox.Parent is Grid searchParent)searchParent.Children.Remove(SearchBox);
        if(UnitButton.Parent is StackPanel actionParent)actionParent.Children.Clear();
        foreach(var control in new UIElement[]{SearchBox,UnitButton,PauseButton,RefreshButton}){if(control is FrameworkElement f){f.Margin=new Thickness(3,0,3,0);if(control is Button b){b.Padding=new Thickness(7,3,7,3);b.FontSize=10;}}SharedModeControls.Children.Add(control);}
        ShellModeButton.Content="Simulation Lab";
    }
    public void ApplyWindowModeLayout()
    {
        if(applyingFixedLayout || ContentHost is null)return;applyingFixedLayout=true;
        try
        {
            var area=SystemParameters.WorkArea;double width=area.Width,height=area.Height;
            if(fixedSource is not null){nint monitor=MonitorFromWindow(fixedSource.Handle,2);var info=new MonitorInfo {Size=Marshal.SizeOf<MonitorInfo>()};if(GetMonitorInfo(monitor,ref info)){double dpi=Math.Max(96,GetDpiForWindow(fixedSource.Handle))/96d;width=(info.Work.Right-info.Work.Left)/dpi;height=(info.Work.Bottom-info.Work.Top)/dpi;}}
            bool supported=SupportsFixedNormal(width,height);MinimumDisplayNotice.Visibility=supported ? Visibility.Collapsed : Visibility.Visible;
            if(!supported && WindowState!=WindowState.Minimized)WindowState=WindowState.Maximized;
            if(supported && WindowState==WindowState.Normal){if(Width!=1240)Width=1240;if(Height!=720)Height=720;}
            if(dashboardFrame is not null)dashboardFrame.Height=Math.Max(300,ContentHost.ActualHeight);
            else if(denseFrame is not null)denseFrame.Height=Math.Max(300,ContentHost.ActualHeight);
            else if(!manualPaging && sharedPages.Count>0 && (Math.Abs(lastPagingHeight-SharedMain.ActualHeight)>1 || Math.Abs(lastPagingWidth-ContentHost.ActualWidth)>1))
            {
                var retained=sharedPages.SelectMany(p=>p).ToList();Body.Children.Clear();foreach(var unit in retained)Body.Children.Add(unit);FinalizeSharedPaging();
            }
        }
        finally{applyingFixedLayout=false;}
    }
    private nint FixedWindowHook(nint hwnd,int message,nint wParam,nint lParam,ref bool handled)
    {
        if(BlocksManualResize(message,wParam)){handled=true;return 1;}
        if(message==0x0084 && WindowState==WindowState.Normal && GetWindowRect(hwnd,out var rect)){int x=(short)((long)lParam&0xFFFF),y=(short)(((long)lParam>>16)&0xFFFF);if(x<rect.Left+5 || x>=rect.Right-5 || y<rect.Top+5 || y>=rect.Bottom-5){handled=true;return 1;}}
        if(message==0x0024){var monitor=MonitorFromWindow(hwnd,2);var info=new MonitorInfo {Size=Marshal.SizeOf<MonitorInfo>()};if(GetMonitorInfo(monitor,ref info)){var limits=Marshal.PtrToStructure<MinMaxInfo>(lParam);limits.MaxPosition=new(info.Work.Left-info.Monitor.Left,info.Work.Top-info.Monitor.Top);limits.MaxSize=new(info.Work.Right-info.Work.Left,info.Work.Bottom-info.Work.Top);Marshal.StructureToPtr(limits,lParam,false);handled=true;}return 0;}
        if(message is 0x02E0 or 0x007E)Dispatcher.BeginInvoke(ApplyWindowModeLayout);
        return 0;
    }
    private void ResetSharedPaging(){sharedPage=0;sensorPage=0;detailDevice=0;detailPropertyPage=0;sharedPages.Clear();}
    private void PreviousSharedPage(object sender,RoutedEventArgs e){if(previousPageAction is not null){previousPageAction();return;}sharedPage=Math.Max(0,sharedPage-1);ShowSharedPage();}
    private void NextSharedPage(object sender,RoutedEventArgs e){if(nextPageAction is not null){nextPageAction();return;}sharedPage=Math.Min(sharedPages.Count-1,sharedPage+1);ShowSharedPage();}
    private void SetManualPager(string range,bool previous,bool next,Action prev,Action forward)
    {manualPaging=true;SharedPager.Visibility=Visibility.Visible;PageRange.Text=range;PreviousPage.IsEnabled=previous;NextPage.IsEnabled=next;previousPageAction=prev;nextPageAction=forward;}
    private void BeginSharedContent(){manualPaging=false;previousPageAction=nextPageAction=null;SharedPager.Visibility=Visibility.Collapsed;denseFrame=null;dashboardFrame=null;}
    private void FinalizeSharedPaging()
    {
        if(manualPaging)return;
        double width=Math.Max(600,ContentHost.ActualWidth),height=Math.Max(350,SharedMain.ActualHeight-42);
        lastPagingWidth=ContentHost.ActualWidth;lastPagingHeight=SharedMain.ActualHeight;
        var roots=Body.Children.Cast<FrameworkElement>().ToList();Body.Children.Clear();var units=roots.SelectMany(e=>SplitForPages(e,width,height)).ToList();sharedPages.Clear();var page=new List<FrameworkElement>();double used=0;
        foreach(var unit in units){double size=MeasureForPaging(unit,width);if(page.Count>0 && used+size>height){sharedPages.Add(page);page=[];used=0;}page.Add(unit);used+=size;}
        if(page.Count>0)sharedPages.Add(page);if(sharedPages.Count==0)sharedPages.Add([]);sharedPage=Math.Clamp(sharedPage,0,sharedPages.Count-1);ShowSharedPage();
    }
    private IEnumerable<FrameworkElement> SplitForPages(FrameworkElement element,double width,double height)
    {
        double measured=MeasureForPaging(element,width);if(measured<=height){yield return element;yield break;}
        if(element is Border border && border.Child is StackPanel stack){border.Child=null;foreach(var item in SplitForPages(stack,width-28,height))yield return item;yield break;}
        if(element is StackPanel vertical && vertical.Orientation==Orientation.Vertical){var children=vertical.Children.Cast<FrameworkElement>().ToList();vertical.Children.Clear();foreach(var child in children)foreach(var item in SplitForPages(child,width,height))yield return item;yield break;}
        if(element is UniformGrid grid){int columns=Math.Max(1,grid.Columns);var children=grid.Children.Cast<FrameworkElement>().ToList();grid.Children.Clear();foreach(var batch in children.Chunk(columns)){var row=new UniformGrid {Columns=columns,Margin=new Thickness(0,0,0,5)};foreach(var child in batch)row.Children.Add(child);yield return row;}yield break;}
        if(element is TextBlock text){string value=text.Text;foreach(var chunk in MeasuredTextPages(value,width,height-15,text.FontSize)){var row=Text(chunk,text.FontSize,text.Foreground.ToString());row.Margin=new Thickness(0,0,0,10);yield return row;}yield break;}
        yield return element;
    }
    private double MeasureForPaging(FrameworkElement element,double width)
    {
        bool attach=element.Parent is null;if(attach)measurementHost.Children.Add(element);element.ApplyTemplate();element.InvalidateMeasure();element.Measure(new Size(width,double.PositiveInfinity));double height=element.DesiredSize.Height;if(attach)measurementHost.Children.Remove(element);return height;
    }
    private void ShowSharedPage(){Body.Children.Clear();if(sharedPages.Count==0)return;foreach(var element in sharedPages[sharedPage])Body.Children.Add(element);SharedPager.Visibility=sharedPages.Count>1 ? Visibility.Visible : Visibility.Collapsed;PageRange.Text=$"{(IsSimulation ? simulationTab : UiLabels.Header(category))} · Page {sharedPage+1} of {sharedPages.Count} · all sections available";PreviousPage.IsEnabled=sharedPage>0;NextPage.IsEnabled=sharedPage+1<sharedPages.Count;}
    public static string[] TextPages(string text,int size=600)
    {
        if(text.Length==0)return [""];var pages=new List<string>();int start=0,lines=0;for(int i=0;i<text.Length;i++){if(text[i]=='\n' || text[i]=='\r' && (i+1==text.Length || text[i+1]!='\n'))lines++;if(i-start+1>=size || lines>=12){pages.Add(text.Substring(start,i-start+1));start=i+1;lines=0;}}if(start<text.Length)pages.Add(text[start..]);return pages.ToArray();
    }
    public static string[] MeasuredTextPages(string text,double width,double height,double fontSize=13)
    {
        var result=new List<string>();var pending=new Queue<string>(TextPages(text));while(pending.Count>0){string chunk=pending.Dequeue();var measure=new TextBlock {Text=chunk,FontFamily=new FontFamily("Segoe UI"),FontSize=fontSize,TextWrapping=TextWrapping.Wrap};measure.Measure(new Size(width,double.PositiveInfinity));if(measure.DesiredSize.Height>height && chunk.Length>1){int middle=chunk.Length/2;var first=MeasuredTextPages(chunk[..middle],width,height,fontSize);var second=MeasuredTextPages(chunk[middle..],width,height,fontSize);result.AddRange(first);result.AddRange(second);}else result.Add(chunk);}return result.ToArray();
    }
    private void ShowPagedText(string title,string value)
    {
        var dialog=new Window {Title=title,Owner=this,Width=760,Height=360,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#000000"),Foreground=Brushes.White};var grid=new Grid {Margin=new Thickness(18)};grid.RowDefinitions.Add(new RowDefinition());grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});var text=Text("",13);grid.Children.Add(text);var controls=new DockPanel();Grid.SetRow(controls,1);var previous=ShellButton("Previous",()=>{});var next=ShellButton("Next",()=>{});var label=Text("",11);controls.Children.Add(previous);controls.Children.Add(next);controls.Children.Add(label);grid.Children.Add(controls);var pages=MeasuredTextPages(value,700,235);int page=0;void Update(){text.Text=pages[page];label.Text=$"  {page+1}/{pages.Length}";previous.IsEnabled=page>0;next.IsEnabled=page+1<pages.Length;}previous.Click+=(_,_)=>{page--;Update();};next.Click+=(_,_)=>{page++;Update();};Update();dialog.Content=grid;dialog.ShowDialog();
    }
    private TextBlock BoundedText(string value,int size=12){var text=Text(value,size);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.ToolTip=value;return text;}
    private List<SensorReading> FilteredSensors(LiveSample sample){string q=SearchBox.Text.Trim();return sample.Sensors.Where(s=>s.Hardware.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||s.Type.Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();}
    private void RenderSensors()
    {
        SensorVisualRebuilds++;sensorValueLabels.Clear();var all=Current?.Sample is { } sample ? FilteredSensors(sample) : [];sensorPage=Math.Clamp(sensorPage,0,Math.Max(0,(all.Count-1)/SensorPageSize));Body.Children.Add(Text($"Sensor Readings · {all.Count} available · select Details for full text",15));
        foreach(var item in all.Select((s,i)=>(s,i)).Skip(sensorPage*SensorPageSize).Take(SensorPageSize))
        {var row=new Grid {Height=25,Margin=new Thickness(0,2,0,0)};foreach(var width in new[]{2d,3d,1d,1d,0.5})row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(width,GridUnitType.Star)});string[] values=[item.s.Hardware,item.s.Name,item.s.Type,SensorText(item.s)];for(int i=0;i<4;i++){var label=BoundedText(values[i],11);Grid.SetColumn(label,i);row.Children.Add(label);if(i==3)sensorValueLabels[SensorKey(item.s,item.i)]=label;}var details=ShellButton("Details",()=>ShowPagedText(item.s.Name,string.Join("\n",values)));Grid.SetColumn(details,4);row.Children.Add(details);Body.Children.Add(row);}
        SetManualPager($"Sensors {(all.Count==0 ? 0 : sensorPage*SensorPageSize+1)}–{Math.Min(all.Count,(sensorPage+1)*SensorPageSize)} of {all.Count}",sensorPage>0,(sensorPage+1)*SensorPageSize<all.Count,()=>{sensorPage--;Render();},()=>{sensorPage++;Render();});
    }
    private void RenderDetails(IEnumerable<Category> categories)
    {
        string query=SearchBox.Text.Trim();var devices=categories.SelectMany(c=>c.Devices).Where(d=>d.Name.Contains(query,StringComparison.OrdinalIgnoreCase)||d.Details.Any(p=>p.Name.Contains(query,StringComparison.OrdinalIgnoreCase)||p.Value.Contains(query,StringComparison.OrdinalIgnoreCase))).ToList();
        if(devices.Count==0){Body.Children.Add(Panel(Text(query.Length>0 ? "No matching hardware or specifications." : "No devices reported in this category.",15)));return;}detailDevice=Math.Clamp(detailDevice,0,devices.Count-1);var device=devices[detailDevice];
        var header=new DockPanel {Height=38};var next=ShellButton("Next Component",()=>{detailDevice=(detailDevice+1)%devices.Count;detailPropertyPage=0;Render();});DockPanel.SetDock(next,Dock.Right);header.Children.Add(next);var prev=ShellButton("Previous Component",()=>{detailDevice=(detailDevice+devices.Count-1)%devices.Count;detailPropertyPage=0;Render();});DockPanel.SetDock(prev,Dock.Right);header.Children.Add(prev);header.Children.Add(BoundedText($"Component {detailDevice+1}/{devices.Count} · {device.Name}",14));Body.Children.Add(header);
        var properties=query.Length==0 || device.Name.Contains(query,StringComparison.OrdinalIgnoreCase) ? device.Details : device.Details.Where(p=>p.Name.Contains(query,StringComparison.OrdinalIgnoreCase)||p.Value.Contains(query,StringComparison.OrdinalIgnoreCase)).ToList();detailPropertyPage=Math.Clamp(detailPropertyPage,0,Math.Max(0,(properties.Count-1)/PropertyPageSize));foreach(var property in properties.Skip(detailPropertyPage*PropertyPageSize).Take(PropertyPageSize)){var row=new Grid {Height=30};row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(230)});row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(70)});row.Children.Add(BoundedText(UiLabels.Header(property.Name)));var value=BoundedText(property.Value);Grid.SetColumn(value,1);row.Children.Add(value);var detail=ShellButton("Details",()=>ShowPagedText(property.Name,property.Value));Grid.SetColumn(detail,2);row.Children.Add(detail);Body.Children.Add(row);}
        var copy=ShellButton("Copy Component",()=>{var safe=settings.RedactReports ? SnapshotTools.Redact(new Snapshot {Machine=Current?.Machine ?? "",Categories=[new("Copied Device",[device])]}).Categories[0].Devices[0] : device;Clipboard.SetText(safe.Name+"\n"+string.Join("\n",safe.Details.Select(p=>p.Name+": "+p.Value)));});Body.Children.Add(copy);
        SetManualPager($"Properties {(properties.Count==0 ? 0 : detailPropertyPage*PropertyPageSize+1)}–{Math.Min(properties.Count,(detailPropertyPage+1)*PropertyPageSize)} of {properties.Count} · Component {detailDevice+1} of {devices.Count}",detailPropertyPage>0,(detailPropertyPage+1)*PropertyPageSize<properties.Count,()=>{detailPropertyPage--;Render();},()=>{detailPropertyPage++;Render();});
    }
    [StructLayout(LayoutKind.Sequential)]private struct NativePoint {public int X,Y;public NativePoint(int x,int y){X=x;Y=y;}}
    [StructLayout(LayoutKind.Sequential)]private struct NativeRect {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct MonitorInfo {public int Size;public NativeRect Monitor,Work;public uint Flags;}
    [StructLayout(LayoutKind.Sequential)]private struct MinMaxInfo {public NativePoint Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack;}
    [DllImport("user32.dll")]private static extern nint MonitorFromWindow(nint hwnd,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool GetMonitorInfo(nint monitor,ref MonitorInfo info);
    [DllImport("user32.dll")]private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(nint hwnd,out NativeRect rect);
}
