using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace HardwareLens;

public sealed class SimulationAudio : IDisposable
{
    [DllImport("winmm.dll",EntryPoint="PlaySoundW",SetLastError=true)]private static extern bool PlaySound(IntPtr data,IntPtr module,uint flags);
    private GCHandle buffer;
    public bool IsLooping { get; private set; }
    public bool HasBuffer=>buffer.IsAllocated;
    public void Play(bool fan)
    {
        Stop();const int rate=8000;int count=fan ? rate : rate/6;using var stream=new MemoryStream();using var writer=new BinaryWriter(stream,Encoding.ASCII,true);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
        for(int i=0;i<count;i++)writer.Write((short)((fan ? 700 : 1400)*Math.Sin(2*Math.PI*(fan ? 90 : 660)*i/rate)*(fan ? 1 : 1.0-(double)i/count)));
        buffer=GCHandle.Alloc(stream.ToArray(),GCHandleType.Pinned);
        if(!PlaySound(buffer.AddrOfPinnedObject(),IntPtr.Zero,0x0004|0x0001|0x0002|(fan ? 0x0008u : 0)))Stop();else IsLooping=fan;
    }
    public void Stop(){PlaySound(IntPtr.Zero,IntPtr.Zero,0);if(buffer.IsAllocated)buffer.Free();IsLooping=false;}
    public void Dispose()=>Stop();
}
