using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace HardwareLens;

// Native keyboard checks send real input, which Windows routes to the foreground window and the UI thread
// processes later. These helpers wait for the observable effect instead of sleeping a fixed time, and record
// which window held the foreground when a check could not proceed.
public partial class App
{
    private const int KeyboardWaitMs=3000;

    /// <summary>Polls a UI condition after letting queued input and layout run, until it holds or the timeout passes.</summary>
    private static async Task<bool> WaitUntil(Func<bool> condition,int timeoutMs=KeyboardWaitMs)
    {
        var clock=Stopwatch.StartNew();
        while(true)
        {
            await Dispatcher.CurrentDispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);
            if(condition())return true;
            if(clock.ElapsedMilliseconds>=timeoutMs)return false;
            await Task.Delay(15);
        }
    }

    /// <summary>Brings a window to the foreground so native input reaches it; false if Windows kept another window there.</summary>
    private static async Task<bool> EnsureForeground(Window target)
    {
        nint hwnd=new WindowInteropHelper(target).Handle;
        if(GetForegroundWindow()==hwnd)return true;
        target.Activate();SetForegroundWindow(hwnd);
        return await WaitUntil(()=>GetForegroundWindow()==hwnd);
    }

    /// <summary>Title and handle of the current foreground window, for check messages.</summary>
    private static string ForegroundDescription()
    {
        nint hwnd=GetForegroundWindow();var title=new StringBuilder(256);GetWindowText(hwnd,title,title.Capacity);
        return $"0x{hwnd:X} \"{title}\"";
    }

    [DllImport("user32.dll")]private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")][return:MarshalAs(UnmanagedType.Bool)]private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(nint hwnd,StringBuilder text,int count);
}
