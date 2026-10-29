using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace HardwareLens;

public sealed class ThermalNotifier : IDisposable
{
    private nint handle;
    private nint ownedIcon;
    public void Show(Window window,ThermalAlert alert)
    {
        handle=new WindowInteropHelper(window).Handle;
        if(ownedIcon==0 && Environment.ProcessPath is { } path)
        {
            nint[] large=new nint[1],small=new nint[1];
            if(ExtractIconEx(path,0,large,small,1)>0){ownedIcon=small[0]!=0 ? small[0] : large[0];if(large[0]!=0 && large[0]!=ownedIcon)DestroyIcon(large[0]);}
        }
        var data=Data();data.Flags=2|4;data.Tip="Hardware Lens";data.Icon=ownedIcon!=0 ? ownedIcon : LoadIcon(0,(nint)32515);Shell_NotifyIcon(0,ref data);
        data.Flags=0x10;data.InfoTitle="Hardware Lens Thermal Alert";data.Info=$"{alert.Device}: {alert.Temperature:0.#} °C · Limit: {alert.Limit} °C";data.InfoFlags=2;Shell_NotifyIcon(1,ref data);
    }
    private NotifyData Data()=>new(){Size=(uint)Marshal.SizeOf<NotifyData>(),Window=handle,Id=1986,Tip="",Info="",InfoTitle=""};
    public void Dispose(){if(handle!=0){var data=Data();Shell_NotifyIcon(2,ref data);handle=0;}if(ownedIcon!=0){DestroyIcon(ownedIcon);ownedIcon=0;}}
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern uint ExtractIconEx(string file,int index,nint[] large,nint[] small,uint count);
    [DllImport("user32.dll")]private static extern bool DestroyIcon(nint icon);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern bool Shell_NotifyIcon(uint message,ref NotifyData data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern nint LoadIcon(nint instance,nint icon);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct NotifyData
    {
        public uint Size;public nint Window;public uint Id,Flags,Callback;public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Tip;
        public uint State,StateMask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string Info;
        public uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string InfoTitle;
        public uint InfoFlags;public Guid Guid;public nint BalloonIcon;
    }
}
