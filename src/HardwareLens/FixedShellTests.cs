using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace HardwareLens;
public partial class App
{
    private async Task FixedShellChecks(MainWindow window,string folder,Action<string,bool> check)
    {
        window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();window.SelectCategory("Overview");window.UpdateLayout();
        check("Fixed normal geometry and black base",window.Width==1240 && window.Height==720 && window.Background is SolidColorBrush b && b.Color==(Color)ColorConverter.ConvertFromString("#101114"));
        check("Dashboard has four requested real metrics",window.DashboardMetricKeys.SequenceEqual(new[]{"CPU","CPU Temperature","Memory","GPU"}));
        check("Live dashboard labels real hardware and timestamp history",FindText(window,"Temperature History") && FindText(window,"Resource Usage") && FindText(window,"Recent Events") && window.DashboardMode=="Live Monitoring" && window.DashboardPoints.Count>0);
        var fallbackFixture=new Snapshot {Categories=[new("Storage",[new("Actual Fixture Disk",[new("Model","Actual Fixture Disk")])])]};var fallback=HardwareLens.MainWindow.StorageModel(fallbackFixture);check("Unmapped storage selection is explicitly labeled as a fallback",fallback.Model=="Actual Fixture Disk" && !fallback.Mapped && fallback.Source.Contains("Fallback"));
        window.EnterSimulation();window.SelectSimulationTab("System Overview");window.UpdateLayout();check("Simulation hardware strip keeps fictional provenance and modeled axis",window.OverviewHardwareKeys.SequenceEqual(new[]{"CPU","GPU","Memory","Storage"}) && window.OverviewHardwareModels[0].StartsWith("Fictional") && window.OverviewTimeAxisLabel=="Modeled Time (s)");window.ExitSimulation();
        check("Native resize policy blocks SC_SIZE and WM_SIZING but retains maximize",HardwareLens.MainWindow.BlocksManualResize(0x0112,(nint)0xF000) && HardwareLens.MainWindow.BlocksManualResize(0x0214,0) && !HardwareLens.MainWindow.BlocksManualResize(0x0112,(nint)0xF030));
        check("Minimum logical work-area policy is explicit across DPI scenarios",HardwareLens.MainWindow.SupportsFixedNormal(1920,1040) && HardwareLens.MainWindow.SupportsFixedNormal(1240,720) && !HardwareLens.MainWindow.SupportsFixedNormal(1239,720) && !HardwareLens.MainWindow.SupportsFixedNormal(1280,693));
        check("Full text paging preserves every character",string.Concat(HardwareLens.MainWindow.TextPages(new string('X',5003)))==new string('X',5003));
        string newlineText=string.Concat(Enumerable.Repeat("Long line with content\r\n",600));var textPages=HardwareLens.MainWindow.MeasuredTextPages(newlineText,700,235);check("Newline-rich measured text pages preserve all content and fit",string.Concat(textPages)==newlineText && textPages.All(value=>{var label=new TextBlock {Text=value,FontSize=13,FontFamily=new FontFamily("Segoe UI"),TextWrapping=TextWrapping.Wrap};label.Measure(new Size(700,double.PositiveInfinity));return label.DesiredSize.Height<=235;}));
        var picker=new PagedComboBox();for(int i=0;i<257;i++)picker.Items.Add("History entry "+i);var selected=new HashSet<int>();for(int i=0;i<picker.PageCount;i++){picker.SetPage(i);selected.UnionWith(picker.VisibleIndices);}check("Paged result selectors preserve every entry across boundaries",selected.SetEquals(Enumerable.Range(0,257)) && picker.VisibleIndices.Count()==1);
        var pickerWindow=new Window {Owner=window,Title="Keyboard paging verification",Width=600,Height=400,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brushes.Black};var pickerHost=new StackPanel {Margin=new Thickness(30)};pickerHost.Children.Add(picker);pickerWindow.Content=pickerHost;pickerWindow.Show();
        void PressNativeKey(ushort key){var input=new[]{new KeyInput(key,0),new KeyInput(key,2)};if(SendInput(2,input,Marshal.SizeOf<KeyInput>())!=2)throw new InvalidOperationException("Native keyboard input was not delivered.");}
        // Each step waits for its effect instead of a fixed delay; the message records where a failure stopped.
        bool foreground=await EnsureForeground(pickerWindow);string foregroundAtStart=ForegroundDescription();
        picker.Focus();bool pickerFocused=await WaitUntil(()=>picker.IsKeyboardFocused);
        PressNativeKey(0x73);bool focusTransferred=await WaitUntil(()=>picker.IsPickerOpen && Keyboard.FocusedElement is Button);
        int tabsMoved=0;
        for(int i=0;i<8 && focusTransferred;i++){var focusedBefore=Keyboard.FocusedElement;PressNativeKey(0x09);if(await WaitUntil(()=>!ReferenceEquals(Keyboard.FocusedElement,focusedBefore)))tabsMoved++;}
        bool nextFocused=await WaitUntil(()=>Keyboard.FocusedElement is Button nextItem && nextItem.Content?.ToString()=="Next");
        PressNativeKey(0x20);bool pagedForward=await WaitUntil(()=>picker.VisibleIndices.FirstOrDefault()==8 && Keyboard.FocusedElement is Button {Content:TextBlock {Text:var label}} && label.StartsWith("9. "));
        SaveScreenshot(pickerWindow,Path.Combine(folder,"paged-picker-keyboard.png"));
        PressNativeKey(0x20);bool selectedAndClosed=await WaitUntil(()=>picker.SelectedIndex==8 && !picker.IsPickerOpen);
        check($"F4 popup transfers keyboard focus and selects an entry from the next page (foreground={foreground} {foregroundAtStart}, pickerFocus={pickerFocused}, focus={focusTransferred}, tabs={tabsMoved}/8, next={nextFocused}, paged={pagedForward}, selected={picker.SelectedIndex}, open={picker.IsPickerOpen})",foreground && pickerFocused && focusTransferred && nextFocused && pagedForward && selectedAndClosed);pickerWindow.Close();window.Activate();
        var original=window.Current!;string originalPath=Path.Combine(folder,"before-large-fixture.json");Reports.Save(original,originalPath);
        var fixture=new Snapshot {Machine="Fixture",Sample=new(DateTimeOffset.Now,30,40,1,2,0,0,Enumerable.Range(0,513).Select(i=>new SensorReading("Fixture Hardware",$"Fixture Sensor {i}","Load",i%100,"%","Cpu")).ToList()),Categories=[new("Processor",Enumerable.Range(0,31).Select(i=>new Device("Fixture Device "+i+new string('N',600),Enumerable.Range(0,121).Select(j=>new Detail("Fixture Property "+j,j==0 ? newlineText : "Value "+j)).ToList())).ToList())]};string fixturePath=Path.Combine(folder,"large-fixture.json");Reports.Save(fixture,fixturePath);window.LoadSnapshot(fixturePath);window.SelectCategory("Sensors");var seen=new HashSet<string>();bool allFit=true;var next=(Button)window.FindName("NextPage");
        for(int page=0;page<100;page++){window.UpdateLayout();allFit&=window.BodyFits;foreach(var label in Descendants<TextBlock>((DependencyObject)window.FindName("Body")))if(label.Text.StartsWith("Fixture Sensor "))seen.Add(label.Text);if(!next.IsEnabled)break;next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        check("Large sensor inventory is completely paged without lost entries or overflow",seen.Count==513 && allFit && !next.IsEnabled);
        window.SelectCategory("Processor");window.UpdateLayout();check("Large component properties and long names fit the fixed shell",window.BodyFits && FindText(window,"Fixture Device 0"));
        window.LoadSnapshot(originalPath);((Button)window.FindName("LiveButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(200);await window.Poll();
        foreach(var state in new[]{WindowState.Normal,WindowState.Maximized})
        {
            window.WindowState=state;window.ApplyWindowModeLayout();await Task.Delay(60);string mode=state==WindowState.Normal ? "normal" : "maximized";
            foreach(string view in Inventory.Names.Concat(HardwareLens.MainWindow.AdvancedViews))
            {
                window.SelectCategory(view);window.UpdateLayout();bool fits=true,noBars=true;int pages=0;
                for(int page=0;page<100;page++)
                {
                    window.UpdateLayout();fits&=window.BodyFits;noBars&=!Descendants<System.Windows.Controls.Primitives.ScrollBar>(window).Any(bar=>bar.IsVisible);pages++;
                    SaveScreenshot(window,Path.Combine(folder,"fixed-live-"+view.Replace(" ","-").ToLowerInvariant()+"-"+mode+"-page"+pages+".png"));
                    var advance=(Button)window.FindName("NextPage");if(!advance.IsEnabled || !advance.IsVisible)break;advance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                check($"All {pages} live {view} pages fit {mode}",fits);check($"No visible scrollbar in live {view} {mode}",noBars);
            }
            window.EnterSimulation();foreach(string view in HardwareLens.MainWindow.SimulationTabs)
            {
                window.SelectSimulationTab(view);window.UpdateLayout();bool fits=true,noBars=true;int pages=0;
                for(int page=0;page<100;page++){window.UpdateLayout();fits&=window.BodyFits;noBars&=!Descendants<System.Windows.Controls.Primitives.ScrollBar>(window).Any(bar=>bar.IsVisible);pages++;SaveScreenshot(window,Path.Combine(folder,"fixed-sim-"+view.Replace(" & ","-").Replace(" ","-").ToLowerInvariant()+"-"+mode+"-page"+pages+".png"));var advance=(Button)window.FindName("NextPage");if(!advance.IsEnabled || !advance.IsVisible)break;advance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
                check($"All {pages} simulation {view} pages fit {mode}",fits);check($"No visible scrollbar in simulation {view} {mode}",noBars);
            }window.ExitSimulation();
        }
        window.SelectCategory("Overview");window.WindowState=WindowState.Maximized;window.UpdateLayout();SaveScreenshot(window,Path.Combine(folder,"fixed-maximized-live.png"));window.WindowState=WindowState.Normal;window.ApplyWindowModeLayout();window.UpdateLayout();check("Normal restore is fixed without global scaling",window.Width==1240 && window.Height==720 && window.LayoutTransform==Transform.Identity);
        nint hwnd=new WindowInteropHelper(window).Handle;var before=window.ActualWidth;SendMessage(hwnd,0x0112,(nint)0xF000,0);SendMessage(hwnd,0x0214,0,0);check("Actual native sizing messages cannot resize the main window",window.ActualWidth==before && window.Width==1240 && window.Height==720);
        window.Activate();await Task.Delay(100);var keys=new[]{new KeyInput(0x5B,0),new KeyInput(0x26,0),new KeyInput(0x26,2),new KeyInput(0x5B,2)};uint sent=SendInput((uint)keys.Length,keys,Marshal.SizeOf<KeyInput>());await Task.Delay(200);check("Windows Up keyboard maximize remains available",sent==4 && window.WindowState==WindowState.Maximized);SystemCommands.RestoreWindow(window);await Task.Delay(100);check("Keyboard maximize restores to fixed normal dimensions",window.WindowState==WindowState.Normal && window.Width==1240 && window.Height==720);
    }
    [DllImport("user32.dll")]private static extern nint SendMessage(nint hwnd,int message,nint wParam,nint lParam);
    [StructLayout(LayoutKind.Explicit,Size=40)]private struct KeyInput
    {
        [FieldOffset(0)]public uint Type;[FieldOffset(8)]public ushort VirtualKey;[FieldOffset(10)]public ushort Scan;[FieldOffset(12)]public uint Flags;[FieldOffset(16)]public uint Time;[FieldOffset(24)]public nuint Extra;
        public KeyInput(ushort key,uint flags){this=default;Type=1;VirtualKey=key;Flags=flags;}
    }
    [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,[In] KeyInput[] inputs,int size);
}
