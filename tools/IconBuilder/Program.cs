using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

if(args.Length!=2)throw new ArgumentException("Provide source PNG and asset output directory.");
var source=new BitmapImage(new Uri(Path.GetFullPath(args[0])));string directory=Path.GetFullPath(args[1]);Directory.CreateDirectory(directory);
int[] sizes=[16,20,24,32,40,48,64,96,128,256];var frames=new List<byte[]>();
foreach(int size in sizes)
{
    var drawing=new DrawingVisual();RenderOptions.SetBitmapScalingMode(drawing,BitmapScalingMode.HighQuality);
    using(var context=drawing.RenderOpen())context.DrawImage(source,new Rect(0,0,size,size));
    var target=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);target.Render(drawing);
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));using var bytes=new MemoryStream();encoder.Save(bytes);frames.Add(bytes.ToArray());
    if(size==64)File.WriteAllBytes(Path.Combine(directory,"Brand.png"),bytes.ToArray());
}
using var stream=File.Create(Path.Combine(directory,"HardwareLens.ico"));using var writer=new BinaryWriter(stream);
writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
for(int i=0;i<sizes.Length;i++)
{
    writer.Write((byte)(sizes[i]==256 ? 0 : sizes[i]));writer.Write((byte)(sizes[i]==256 ? 0 : sizes[i]));writer.Write((byte)0);writer.Write((byte)0);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(frames[i].Length);writer.Write(offset);offset+=frames[i].Length;
}
foreach(var frame in frames)writer.Write(frame);
Console.WriteLine("Created 10-resolution Windows ICO and 64px title-bar image.");
