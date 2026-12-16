using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class MakeIcon
{
    static Color ColorOf(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    static Brush Fill(string color) { return new SolidColorBrush(ColorOf(color)); }
    static byte[] Create(int size)
    {
        var v = new DrawingVisual();
        using (var g = v.RenderOpen())
        {
            g.PushTransform(new ScaleTransform(size/64.0,size/64.0));
            var bg = new LinearGradientBrush(ColorOf("#FFFBED"),ColorOf("#FAEBC7"),65);
            g.DrawRoundedRectangle(bg,new Pen(Fill("#D2BA8B"),1.3),new Rect(2,2,60,60),15,15);
            g.DrawGeometry(Fill("#AC7D40"),null,Geometry.Parse("M 10,26 Q 10,18 18,17 L 40,12 Q 46,11 46,16 L 46,25 Z"));
            var body = new LinearGradientBrush(ColorOf("#F2D397"),ColorOf("#D6A252"),65);
            g.DrawRoundedRectangle(body,new Pen(Fill("#FFF6DE"),2),new Rect(10,20,44,31),6,6);
            g.DrawRoundedRectangle(Fill("#855A2A"),null,new Rect(37,29,19,13),5.5,5.5);
            g.DrawEllipse(Fill("#FFFAE8"),null,new Point(43.5,35.5),2.5,2.5);
            if (size >= 32)
            {
                var pen = new Pen(Fill("#714C1D"),2.4) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
                g.DrawGeometry(null,pen,Geometry.Parse("M 17.5,27 L 23.5,34 29.5,27 M 18,34.5 L 29,34.5 M 18,39 L 29,39 M 23.5,34 L 23.5,44"));
            }
            g.Pop();
        }
        var r = new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
        r.Render(v);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(r));
        using(var stream=new MemoryStream())
        {
            encoder.Save(stream);
            return stream.ToArray();
        }
    }
    [STAThread]
    public static void Main()
    {
        int[] sizes = {16,20,24,32,40,48,64,96,128,256};
        List<byte[]> items = new List<byte[]>();
        using(var w = new BinaryWriter(File.Create("widget.ico")))
        {
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
            int offset = 6+sizes.Length*16;
            foreach(int n in sizes)
            {
                byte[] data = Create(n);
                items.Add(data);
                w.Write((byte)n); w.Write((byte)n); w.Write((ushort)0);
                w.Write((ushort)1); w.Write((ushort)32);
                w.Write(data.Length); w.Write(offset); offset+=data.Length;
            }
            foreach(byte[] item in items) w.Write(item);
        }
    }
}
