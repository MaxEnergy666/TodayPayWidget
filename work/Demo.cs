using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TodayPay
{
    // Render only synthetic readings from the real controls. The desktop and
    // the user's settings never enter the demo.
    internal static class Demo
    {
        static readonly string Output = Path.GetFullPath("..\\outputs");
        static readonly DateTime Sample = new DateTime(2024,10,16,11,28,30);
        static readonly List<byte> Delays = new List<byte>();

        static void Prepare(Window window)
        {
            window.ShowActivated = false;
            window.Topmost = false;
            window.IsHitTestVisible = false;
            window.Opacity = 0;
            window.Show();
            window.UpdateLayout();
        }

        static Widget Create(bool compact)
        {
            var plan = new Plan { Since = Sample.Date.AddDays(-1), Example = !compact };
            var widget = new Widget(plan);
            widget.SetCompact(compact);
            Prepare(widget.Window);
            var timer = typeof(Widget).GetField("timer",BindingFlags.Instance|BindingFlags.NonPublic);
            ((DispatcherTimer)timer.GetValue(widget)).Stop();
            widget.Draw(Sample,true);
            widget.VisibleWheels.Finish();
            ((Wheels)typeof(Widget).GetField("total",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(widget)).Finish();
            return widget;
        }

        static void Still(Window window,string name)
        {
            window.UpdateLayout();
            const double scale = 1.5;
            var render = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth*scale),
                (int)Math.Ceiling(window.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            render.Render((Visual)window.Content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(render));
            using (var file = File.Create(Path.Combine(Output,name))) encoder.Save(file);
        }

        static void Frame(GifBitmapEncoder gif,Widget widget,int delay)
        {
            var win = widget.Window;
            win.UpdateLayout();
            const int width = 264, height = 128;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(View.Solid("#F4F1E9"),null,new Rect(0,0,width,height));
                var card = new VisualBrush((Visual)win.Content) { Stretch=Stretch.None };
                var content = (FrameworkElement)win.Content;
                var bounds = VisualTreeHelper.GetDescendantBounds(content);
                dc.DrawRectangle(card,null,new Rect(width-15-bounds.Width,height-14-bounds.Height,bounds.Width,bounds.Height));
            }
            var render = new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);
            render.Render(visual);
            var indexed = new FormatConvertedBitmap(render,PixelFormats.Indexed8,new BitmapPalette(render,256),0);
            Delays.Add(checked((byte)delay));
            gif.Frames.Add(BitmapFrame.Create(indexed));
        }

        static void Animate(Widget w)
        {
            var gif = new GifBitmapEncoder();
            Frame(gif,w,85);
            w.Draw(Sample.AddMinutes(3));
            var wheels = w.VisibleWheels;
            wheels.BeginAnimation(Wheels.TravelProperty,null);
            // Match the production .10 acceleration / .50 deceleration profile.
            for (int frame=0; frame<40; frame++)
            {
                double t=frame/40.0;
                double travel=t<.1 ? 5*t*t : t<.5 ? t-.05 : .7-(1-t)*(1-t);
                wheels.SetValue(Wheels.TravelProperty,travel/.7);
                Frame(gif,w,5);
            }
            wheels.Finish();
            Frame(gif,w,55);
            var edges=w.Find<Grid>("ResizeEdges");
            w.BeginResize((Border)edges.Children[0],new Point());
            double width=w.Window.Width-26, height=w.Window.Height-26;
            for(int i=1;i<=16;i++)
            {
                double fraction=.40*(1-Math.Cos(Math.PI*i/16));
                w.ResizeTo(new Point(-width*fraction,-height*fraction));
                Frame(gif,w,i==16 ? 135 : 5);
            }
            w.EndResize(true);
            using (var stream=new MemoryStream())
            {
                gif.Save(stream);
                byte[] data=stream.ToArray();
                // The WPF encoder ignores the requested delays. Add GIF89a
                // graphic control extensions before the encoded image blocks.
                int at=13+((data[10]&128)==0 ? 0 : 3*(2<<(data[10]&7)));
                using (var file=File.Create(Path.Combine(Output,"mini-demo.gif")))
                {
                    data[4]=(byte)'9';
                    file.Write(data,0,at);
                    var loop=new byte[] {33,255,11,78,69,84,83,67,65,80,69,50,46,48,3,1,0,0,0};
                    file.Write(loop,0,loop.Length);
                    foreach (byte delay in Delays)
                    {
                        if (data[at]==33 && data[at+1]==249) at+=8;
                        if (data[at]!=44) throw new InvalidDataException("Missing GIF frame");
                        var control=new byte[] {33,249,4,4,delay,0,0,0};
                        file.Write(control,0,control.Length);
                        int start=at;
                        int flags=data[at+9];
                        at+=10+((flags&128)==0 ? 0 : 3*(2<<(flags&7)));
                        at++;
                        while (data[at]!=0) at+=1+data[at];
                        at++;
                        file.Write(data,start,at-start);
                    }
                    file.WriteByte(59);
                }
            }
        }

        [STAThread]
        public static void Main()
        {
            Store.FileName = Path.GetFullPath("demo-settings.xml");
            SignIn.Folder = Path.GetFullPath("demo-startup");
            Directory.CreateDirectory(Output);
            var app = new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            View.Init();
            var full = Create(false);
            Still(full.Window,"完整窗口示例.png");
            var editor = new Editor(full.Window,full.Plan,delegate(Plan p){});
            Prepare(editor.Window);
            editor.Find<Slider>("Transparency").Value=25;
            var plan=full.Plan;
            editor.Label("TotalNote").Text="此前已计薪 " + plan.CompletedDays(Sample.Date)
                + " 天，今日起始金额 ¥" + Plan.Price(plan.TotalAt(plan.At(Sample.Date)),true);
            Still(editor.Window,"settings.png");
            editor.Window.Close();
            full.Window.Close();
            var mini = Create(true);
            Still(mini.Window,"迷你模式配色预览.png");
            Animate(mini);
            mini.Window.Close();
            app.Shutdown();
        }
    }
}
