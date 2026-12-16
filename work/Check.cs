using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Globalization;
using System.Reflection;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace TodayPay {
internal class Check
{
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr handle,int msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    static void VisibilityTest()
    {
        var w=new Widget(new Plan { Example=false });
        w.SetCompact(true);
        using(var shortcut=new VisibilityKey(w))
        {
            w.Window.Opacity=0;
            w.Window.Topmost=false;
            w.Window.IsHitTestVisible=false;
            IntPtr handle=new WindowInteropHelper(w.Window).EnsureHandle();
            w.StartClock();
            Expect(!IsWindowVisible(handle) && !w.Window.IsVisible,"hidden update preserves privacy");
            shortcut.SyncWithWords(true); Pump(w.Window);
            Expect(w.Window.IsVisible && w.Compact && IsWindowVisible(handle),"F8 restores");
            Expect(shortcut.F9Registered,"F9 owned by wage app");
            Action pressF9=delegate {
                SendMessage(handle,0x312,(IntPtr)0x4159,(IntPtr)0x00780000);
                Pump(w.Window);
            };
            pressF9();
            Expect(!w.Window.IsVisible,"F9 hides only wages");
            shortcut.SyncWithWords(false);
            Expect(!w.Window.IsVisible,"subsequent F8 hide leaves wages hidden");
            pressF9();
            Expect(w.Window.IsVisible && w.Compact,"F9 restores mini");
            w.Window.Left-=80; w.Window.Top-=32;
            double x=w.Window.Left,y=w.Window.Top;
            shortcut.SyncWithWords(false);
            Expect(!w.Window.IsVisible && !IsWindowVisible(handle),"mini hidden");
            Expect(((DispatcherTimer)typeof(Widget).GetField("timer",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w)).IsEnabled,"timer runs when hidden");
            w.Draw(new DateTime(2024,10,16,8,0,0));
            w.Draw(new DateTime(2024,10,16,10,0,0));
            Expect(!w.Window.IsVisible && w.Label("SmallMoney").Text=="40.00" && !w.VisibleWheels.Active,"pay accrues invisibly");
            shortcut.SyncWithWords(false); Expect(!w.Window.IsVisible,"already hidden stays hidden");
            shortcut.SyncWithWords(true); Pump(w.Window);
            Expect(w.Window.IsVisible && IsWindowVisible(handle) && w.Compact,"mini restored");
            Expect(Math.Abs(w.Window.Left-x)<1 && Math.Abs(w.Window.Top-y)<1,"same position");
            shortcut.SyncWithWords(null); Expect(!w.Window.IsVisible,"F8 standalone hide");
            shortcut.SyncWithWords(null); Expect(w.Window.IsVisible,"F8 standalone show");
            w.SetCompact(false);
            w.Editor=new Editor(w.Window,w.Plan,delegate(Plan p){});
            Prepare(w.Editor.Window);
            Expect(w.Editor.Window.FindName("ShortcutHint")==null,"no keyboard hint");
            w.Editor.Find<TextBox>("Amount").Text="876.50";
            pressF9();
            Expect(!w.Window.IsVisible && !w.Editor.Window.IsVisible,"F9 hides widget and settings");
            pressF9();
            Expect(w.Window.IsVisible && w.Editor.Window.IsVisible && !w.Compact,"F9 restores expanded widget and settings");
            Expect(w.Editor.Find<TextBox>("Amount").Text=="876.50","F9 keeps unsaved values");
            shortcut.SyncWithWords(false);
            Expect(!w.Window.IsVisible && !w.Editor.Window.IsVisible,"F8 hides both windows");
            shortcut.SyncWithWords(true);
            Expect(w.Window.IsVisible && w.Editor.Window.IsVisible,"F8 restores both windows");
            Expect(w.Editor.Find<TextBox>("Amount").Text=="876.50","unsaved input preserved");
            w.Editor.Window.Close(); w.Editor=null;
            shortcut.SyncWithWords(false); w.Restore(); Expect(w.Window.IsVisible,"relaunch restores window");
            w.Window.Close();
        }
        Console.WriteLine("PASS F8 linked and standalone, F9 independent in both modes and settings, no keyboard hint");
    }
    static void Expect(bool ok,string name) { if (!ok) throw new Exception(name); }
    static void Prepare(Window win)
    {
        win.Opacity = 0;
        win.ShowActivated = false;
        win.Topmost = false;
        win.IsHitTestVisible = false;
        win.Show();
        Pump(win);
    }
    static void Pump(Window win)
    {
        win.UpdateLayout();
        win.Dispatcher.Invoke(new Action(()=>{}), DispatcherPriority.ApplicationIdle);
    }
    static void Snap(Window win,string name)
    {
        Pump(win);
        var root = (FrameworkElement)win.Content;
        double d = PresentationSource.FromVisual(win).CompositionTarget.TransformToDevice.M11;
        Console.WriteLine(name+" bounds "+win.Left+" "+win.Top+" "+win.ActualWidth+"x"+win.ActualHeight+" "+d+"x");
        var r = new RenderTargetBitmap((int)Math.Ceiling(win.ActualWidth*d),(int)Math.Ceiling(win.ActualHeight*d),96*d,96*d,PixelFormats.Pbgra32);
        r.Render(root);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(r));
        using (var file=File.Create(name+".png")) encoder.Save(file);
    }
    static void Click(View view,string key)
    {
        view.Button(key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Freeze(Widget widget)
    {
        ((DispatcherTimer)typeof(Widget).GetField("timer",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(widget)).Stop();
        widget.VisibleWheels.Finish();
    }
    static void Settle(Widget w)
    {
        w.VisibleWheels.Finish();
        ((Wheels)typeof(Widget).GetField("total",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w)).Finish();
    }
    static void Frame(Widget widget,double progress,string name)
    {
        var wheel=widget.VisibleWheels;
        Expect(wheel.Active,"wheel should be moving "+name);
        wheel.BeginAnimation(Wheels.TravelProperty,null);
        wheel.SetValue(Wheels.TravelProperty,progress);
        wheel.InvalidateVisual();
        Snap(widget.Window,name);
    }
    static void RunClock(int ms)
    {
        var frame=new DispatcherFrame();
        var timer=new DispatcherTimer(DispatcherPriority.Normal) { Interval=TimeSpan.FromMilliseconds(ms) };
        timer.Tick+=delegate { timer.Stop(); frame.Continue=false; };
        timer.Start(); Dispatcher.PushFrame(frame);
    }
    static void CheckMotion(Widget widget, string name)
    {
        var wheels=widget.VisibleWheels;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        double previous=0, seconds=0, previousSpeed=double.MaxValue;
        foreach (int time in new [] {240,1000,1250,1500,1750,1930})
        {
            RunClock(Math.Max(1,time-(int)watch.ElapsedMilliseconds));
            var elapsed=watch.Elapsed.TotalSeconds;
            double travel=(double)wheels.GetValue(Wheels.TravelProperty);
            double speed=(travel-previous)/(elapsed-seconds);
            Console.WriteLine("{0} at {1:F3}s, travel {2:F4}, speed {3:F3}/s",name,elapsed,travel,speed);
            Expect(wheels.Active && travel>previous && travel<=1,"smooth two-second movement");
            if(time>=1250) Expect(speed<previousSpeed,"deceleration near the end");
            if(time==240 && name=="automatic") Snap(widget.Window,"live-moving");
            previousSpeed=speed; seconds=elapsed; previous=travel;
        }
        while(wheels.Active && watch.ElapsedMilliseconds<2450) RunClock(10);
        Console.WriteLine(name+" completed at "+watch.ElapsedMilliseconds+" ms");
        Expect(!wheels.Active && watch.ElapsedMilliseconds>=1950 && watch.ElapsedMilliseconds<=2200,"two-second stop");
    }
    static byte[] Pixels(string name, out int stride)
    {
        using (var file=File.OpenRead(name+".png")) {
            var frame=new PngBitmapDecoder(file,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
            var rgb=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
            stride=rgb.PixelWidth*4;
            var bytes=new byte[stride*rgb.PixelHeight];
            rgb.CopyPixels(bytes,stride,0);
            return bytes;
        }
    }
    static void OneDigit(bool compact)
    {
        var w=new Widget(new Plan {Example=false});
        if(compact) w.SetCompact(true);
        Prepare(w.Window); Freeze(w);
        string id=compact ? "mini4" : "full4";
        var wheel=w.VisibleWheels;
        wheel.Set("142.30",false); Pump(w.Window);
        Snap(w.Window,id+"-before");
        wheel.Set("144.30",true);
        Frame(w,.22,id+"-auto");
        var label=w.Label(compact?"SmallMoney":"Money");
        double[] left=(double[])typeof(Wheels).GetField("left",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(wheel);
        var toDevice=PresentationSource.FromVisual(w.Window).CompositionTarget.TransformToDevice;
        var toWindow=label.TransformToAncestor(w.Window);
        double edge1=toDevice.Transform(toWindow.Transform(new Point(left[2],0))).X;
        double edge2=toDevice.Transform(toWindow.Transform(new Point(left[3],0))).X;
        wheel.Finish(); Snap(w.Window,id+"-after");
        int width;
        var first=Pixels(id+"-before",out width);
        foreach (string key in new []{"auto","after"})
        {
            var test=Pixels(id+"-"+key,out width);
            int changes=0, other=0, maximum=0;
            for (int i=0;i<test.Length;i++)
            {
                if (test[i]==first[i]) continue;
                changes++;
                int x=(i%width)/4;
                if (x < Math.Floor(edge1) || x >= Math.Ceiling(edge2)) {
                    // WPF rounds antialiased glyph edges again when it clips
                    // the text run. Allow two 8-bit levels for that rounding.
                    int diff=Math.Abs((int)test[i]-first[i]);
                    maximum=Math.Max(maximum,diff);
                    if(diff>2) other++;
                }
            }
            Console.WriteLine(id+" "+key+" outside units column: max channel delta "+maximum+", beyond tolerance "+other);
            Expect(changes>0 && other==0,id+" "+key+" should only animate the units digit");
        }
        wheel.Set("144.30",true); Expect(!wheel.Active,"unchanged must stay still");
        wheel.Finish(); w.Window.Close();
    }
    static void CompactLayout()
    {
        var w=new Widget(new Plan {Example=false,Amount=86400,Start=0,End=1440,HasPause=false,Days=127});
        w.SetCompact(true);
        Prepare(w.Window); Freeze(w);
        var panel=w.Find<StackPanel>("MiniAmount");
        var money=w.Label("SmallMoney");
        var icon=(FrameworkElement)w.Button("Unfold").Content;
        var face=w.Find<Border>("Face");
        Expect(w.Window.FindName("SmallLight")==null,"no mini status dot");
        double right=SystemParameters.WorkArea.Right-4;
        double iconX=double.NaN, previous=0;
        foreach(var seconds in new[]{0,9,10,99,100,120,999,1000,10000,0})
        {
            w.Draw(new DateTime(2024,10,16).AddSeconds(seconds),true);
            Settle(w); Pump(w.Window);
            double x=icon.TranslatePoint(new Point(),w.Window).X;
            double gap=x-money.TranslatePoint(new Point(money.ActualWidth,0),w.Window).X;
            double inset=panel.TranslatePoint(new Point(),face).X;
            Expect(inset>=11 && inset<=16 && gap>=1 && gap<=5,"currency visible and tight icon spacing "+inset+" "+gap);
            Expect(Math.Abs(w.Window.Left+w.Window.ActualWidth-right)<1,"anchored after digit change");
            double screenX=w.Window.Left+x;
            if (!double.IsNaN(iconX)) Expect(Math.Abs(screenX-iconX)<1.1,"stable expand position");
            iconX=screenX;
            if(seconds>0) Expect(w.Window.ActualWidth>=previous,"grows to fit digits");
            previous=w.Window.ActualWidth;
            if(seconds==120 || seconds==10000 || seconds==0) Snap(w.Window,"mini-"+seconds);
        }
        Expect(previous<130,"shrinks at reset");
        w.Window.Hide();
        w.Draw(new DateTime(2024,10,16,3,0,0),true);
        Expect(!w.Window.IsVisible,"hidden resize stays hidden");
        w.Window.Show(); Pump(w.Window);
        Expect(panel.TranslatePoint(new Point(),face).X>=11,"currency after hidden resize");
        Click(w,"Unfold"); Pump(w.Window);
        Expect(!w.Compact && w.Find<System.Windows.Shapes.Ellipse>("Light").IsVisible,"full view keeps status dot");
        w.Window.Close();
        Console.WriteLine("PASS mini spacing, fixed expand position, rollover, hidden resize and full mode");
    }
    static void MiniSizing()
    {
        string salary=File.ReadAllText(Store.FileName);
        var p=new Plan {Example=false,Amount=86400,Start=0,End=1440,HasPause=false,Days=127};
        var when=new DateTime(2024,10,16,0,2,0);
        var w=new Widget(p);
        w.SetCompact(true); Prepare(w.Window); Freeze(w);
        w.Draw(when,true); Settle(w); Pump(w.Window);
        var edges=w.Find<Grid>("ResizeEdges");
        var text=w.Label("SmallMoney");
        var icon=(FrameworkElement)w.Button("Unfold").Content;
        var face=w.Find<Border>("Face");
        var corner=(Border)edges.Children[0];
        double normalWidth=w.Window.Width;
        Point origin=new Point(600,500);
        w.Window.IsHitTestVisible=true;
        Expect(edges.IsVisible && edges.Children.Count==8 && Store.ReadSize()==100,"eight handles and original size");
        if (Mouse.LeftButton==MouseButtonState.Released)
        {
            corner.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left)
                {RoutedEvent=Mouse.MouseDownEvent});
            Expect(corner.IsMouseCaptured,"corner starts a drag via mouse input");
            corner.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left)
                {RoutedEvent=Mouse.MouseUpEvent});
            Expect(!corner.IsMouseCaptured,"releasing the edge ends the drag");
        }
        foreach (Border edge in edges.Children)
        {
            var centre=edge.TranslatePoint(new Point(edge.ActualWidth/2,edge.ActualHeight/2),w.Window);
            Expect(w.Window.InputHitTest(centre)==edge,"edge accepts input");
            int x=Grid.GetColumn(edge)-1,y=Grid.GetRow(edge)-1;
            w.BeginResize(edge,origin);
            w.ResizeTo(origin+new Vector(x*(normalWidth-26)*.5,y*22));
            Pump(w.Window);
            Expect(Math.Abs(w.Window.Height-92)<1 && w.Window.Width>normalWidth,"drag grows in every direction");
            w.EndResize(true); Pump(w.Window);
            Expect(Math.Abs(w.Window.Height-70)<1 && Math.Abs(w.Window.Width-normalWidth)<=1 && Store.ReadSize()==100,
                "escape cancels drag "+w.Window.Height+" "+w.Window.Width+" normal "+normalWidth+" "+Store.ReadSize());
        }
        foreach (int percent in new[]{60,83,100,135,180,300,160})
        {
            double startScale=Store.ReadSize()/100.0,scale=percent/100.0;
            var delta=new Vector(w.Window.Width-26,w.Window.Height-26)*(1-scale/startScale);
            w.BeginResize(corner,origin);
            w.ResizeTo(origin+delta); w.EndResize(false); Pump(w.Window);
            Expect(Store.ReadSize()==percent,"size persists "+percent);
            Expect(Math.Abs(w.Window.Left+w.Window.ActualWidth-SystemParameters.WorkArea.Right+4)<1 &&
                Math.Abs(w.Window.Top+w.Window.ActualHeight-SystemParameters.WorkArea.Bottom+4)<1,"docked at "+percent);
            double h=text.TranslatePoint(new Point(0,text.FontSize),w.Window).Y-text.TranslatePoint(new Point(),w.Window).Y;
            double gap=icon.TranslatePoint(new Point(),w.Window).X-text.TranslatePoint(new Point(text.ActualWidth,0),w.Window).X;
            double inset=w.Find<StackPanel>("MiniAmount").TranslatePoint(new Point(),face).X;
            Expect(Math.Abs(h-20*scale)<.01 && gap>0 && gap<6*scale && inset>=10*scale-1,"scaled font, icon, and currency "+percent);
            foreach (FrameworkElement part in new FrameworkElement[]{icon,text})
            {
                Point pt=part.TranslatePoint(new Point(part.ActualWidth/2,part.ActualHeight/2),w.Window);
                var hit=(DependencyObject)w.Window.InputHitTest(pt);
                Expect(hit!=null && !edges.IsAncestorOf(hit),"content hit target "+percent);
            }
            Snap(w.Window,"size-"+percent);
        }
        w.Draw(when.AddSeconds(880),true);
        Frame(w,.44,"size-roll"); Settle(w); Pump(w.Window);
        Expect(w.Find<StackPanel>("MiniAmount").TranslatePoint(new Point(),face).X>16 && text.Text=="1,000.00","rollover at custom scale");
        Snap(w.Window,"size-carry");
        Click(w,"Unfold"); Pump(w.Window);
        Expect(!edges.IsVisible && Math.Abs(w.Window.Width-304)<1 && Math.Abs(w.Window.Height-215)<1 &&
            w.Find<Grid>("CardContent").LayoutTransform.Value.IsIdentity,"normal full layout "+w.Window.Width+"x"+w.Window.Height);
        Click(w,"Fold"); Pump(w.Window);
        Expect(edges.IsVisible && Math.Abs(w.Window.Height-96.4)<1,"size after fold");
        w.Window.Close();
        var reopened=new Widget(p);
        reopened.SetCompact(true); Prepare(reopened.Window); Freeze(reopened);
        Expect(Math.Abs(reopened.Window.Height-96.4)<1,"restored on startup");
        var top=(Border)reopened.Find<Grid>("ResizeEdges").Children[1];
        reopened.BeginResize(top,origin);
        reopened.ResizeTo(new Point(600,-5000)); reopened.EndResize(false);
        Expect(Store.ReadSize()==300,"upper limit");
        reopened.BeginResize(top,origin);
        reopened.ResizeTo(new Point(600,5000)); reopened.EndResize(false);
        Expect(Store.ReadSize()==60,"lower limit");
        reopened.ResetMiniSize(); Pump(reopened.Window);
        Expect(Store.ReadSize()==100 && Math.Abs(reopened.Window.Height-70)<1,"default restored");
        Expect(salary==File.ReadAllText(Store.FileName),"resizing preserves salary file");
        reopened.Window.Close();
        Console.WriteLine("PASS 8 edges, scale 60-300%, font, click areas, animation, fold, restore, reset, salary preserved");
    }
    static void ClickAmounts()
    {
        var p=new Plan {Example=false, Amount=86400, Days=127, HasPause=false, Start=0, End=1440, Since=DateTime.Today.AddDays(-1)};
        var w=new Widget(p);
        Prepare(w.Window); Freeze(w);
        foreach (string target in new[]{"Money","RefreshTotal","SmallMoney"})
        {
            w.SetCompact(target=="SmallMoney");
            w.Draw(DateTime.Now.AddSeconds(-60),true); Settle(w); Pump(w.Window);
            var before=w.Label("Money").Text;
            DateTime start=DateTime.Now;
            if(target=="RefreshTotal") Click(w,target);
            else w.Label(target).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left)
                {RoutedEvent=Mouse.MouseDownEvent});
            string amount=w.Label("Money").Text;
            Expect(amount!=before && w.Editor==null && w.Label("SmallMoney").Text==amount,"click applies to both modes "+target);
            var current=p.At(start);
            if(amount!=Plan.Price(current.Earned,true)) current=p.At(DateTime.Now);
            Expect(amount==Plan.Price(current.Earned,true) && w.Label("TotalMoney").Text==Plan.Price(p.TotalAt(current),true),"one clock sample "+target);
        }
        w.Window.Close();
        Console.WriteLine("PASS click on full, cumulative and mini amounts");
    }
    static void Timing()
    {
        var w=new Widget(new Plan {Example=false});
        w.SetCompact(true);
        Prepare(w.Window);
        Freeze(w);
        var morning = new DateTime(2024,10,16,9,0,0);
        var tick=morning.AddMinutes(148).AddSeconds(30);
        w.Draw(morning.AddSeconds(-1));
        w.Draw(tick);
        w.VisibleWheels.Finish();
        Expect(w.Compact && w.Label("SmallMoney").Text=="99.00","opening value");
        var appearance=new Editor(w.Window,w.Plan,w.Apply);
        Prepare(appearance.Window);
        appearance.Find<Slider>("Transparency").Value=26;
        Click(appearance,"Save");
        Expect(w.Compact && w.Plan.Transparency==26 && ((FrameworkElement)w.Window.Content).Opacity==.74,"appearance only preserves mini mode");
        Expect(w.Label("SmallMoney").Text=="99.00","appearance only preserves current amount");
        var restore=new Editor(w.Window,w.Plan,w.Apply);
        Prepare(restore.Window);
        restore.Find<Slider>("Transparency").Value=0;
        Click(restore,"Save");
        Snap(w.Window,"tiny-99");
        for(int i=1;i<180;i++)
        {
            w.Draw(tick.AddSeconds(i));
            Expect(w.Label("Money").Text=="99.00" && w.Label("SmallMoney").Text=="99.00" && !w.VisibleWheels.Active,"early refresh "+i);
        }
        Expect(w.Label("Time").Text=="02:31:29","continuous seconds");
        w.Draw(tick.AddSeconds(180));
        Expect(w.Label("SmallMoney").Text=="101.00","three-minute amount");
        int k=0;
        foreach(double t in new double[] {0,.07,.16,.23,.31,.4,.58,.77,.99}) Frame(w,t,"tiny"+(k++));
        w.VisibleWheels.Finish(); Snap(w.Window,"tiny-101");
        w.Draw(tick.AddSeconds(181));
        w.SetCompact(false);
        w.Draw(morning.AddSeconds(-1));
        w.Draw(tick.AddSeconds(180)); w.VisibleWheels.Finish();
        w.Draw(tick.AddSeconds(360));
        k=0;
        foreach(double t in new double[] {0,.12,.22,.33,.45,.61,.93}) Frame(w,t,"roll"+(k++));
        w.VisibleWheels.Finish(); Snap(w.Window,"settled");
        w.Draw(morning.AddMinutes(179)); w.VisibleWheels.Finish();
        w.Draw(morning.AddMinutes(180));
        Expect(w.Label("Money").Text=="120.00" && w.VisibleWheels.Active,"settle on break");
        w.VisibleWheels.Finish();
        w.Draw(morning.AddMinutes(230)); Expect(!w.VisibleWheels.Active,"still while on break");
        w.Draw(morning.AddMinutes(231),true);
        Expect(!w.VisibleWheels.Active && w.Label("Money").Text=="120.00","manual click on break holds the same amount");
        w.Draw(morning.AddMinutes(240)); w.Draw(morning.AddMinutes(242).AddSeconds(59));
        Expect(w.Label("Money").Text=="120.00","resume timing");
        w.Draw(morning.AddMinutes(243)); Expect(w.Label("Money").Text=="122.00","afternoon update");
        w.VisibleWheels.Finish();
        w.Draw(morning.AddMinutes(539)); w.VisibleWheels.Finish();
        w.Draw(morning.AddMinutes(540)); Expect(w.Label("Money").Text=="320.00","settle on end");
        w.VisibleWheels.Finish();
        w.Draw(morning.AddDays(1).Date); Expect(w.Label("Money").Text=="0.00","midnight");
        w.Window.Close();
        var live=new Widget(new Plan {Amount=387.29m,Example=false});
        live.SetCompact(true); Prepare(live.Window); Freeze(live);
        live.Draw(morning.AddSeconds(-1)); live.Draw(tick); live.VisibleWheels.Finish();
        live.Draw(tick.AddSeconds(180)); Expect(live.VisibleWheels.Active,"animated update");
        CheckMotion(live,"automatic");
        Expect(!live.VisibleWheels.Active && live.Label("SmallMoney").Opacity==1,"animation settles");
        Snap(live.Window,"live-done");
        string before=live.Label("SmallMoney").Text;
        live.Draw(tick.AddSeconds(240),true);
        string exact=Plan.Price(live.Plan.At(tick.AddSeconds(240)).Earned,true);
        Expect(live.VisibleWheels.Active && before!=exact && exact==live.Label("SmallMoney").Text,"manual value");
        CheckMotion(live,"manual");
        live.Draw(tick.AddSeconds(359)); Expect(exact==live.Label("SmallMoney").Text,"manual preserves schedule");
        live.Draw(tick.AddSeconds(360));
        Expect(Plan.Price(live.Plan.At(tick.AddSeconds(360)).Earned,true)==live.Label("SmallMoney").Text && live.VisibleWheels.Active,"original deadline");
        live.Window.Close();
        Console.WriteLine("PASS 180-second cadence, rollover, pause, end, midnight, live animation, manual refresh");
    }
    [STAThread] public static int Main()
    {
        try {
            Store.FileName=Path.GetFullPath("ui-test-settings.xml");
            SignIn.Folder=Path.GetFullPath("check-sign-in");
            SignIn.Installed=Assembly.GetExecutingAssembly().Location;
            if (File.Exists(SignIn.LinkPath)) SignIn.SetEnabled(false);
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            View.Init();
            if(System.Diagnostics.Process.GetProcessesByName("实时工资").Length==0) VisibilityTest();
            else Console.WriteLine("SKIP global key registration while the installed widget is running");
            ClickAmounts();
            CompactLayout();
            var w=new Widget(new Plan {Since=new DateTime(2024,10,15)});
            Prepare(w.Window); Freeze(w);
            Console.WriteLine("Work area "+SystemParameters.WorkArea+" / "+View.WorkArea(w.Window));
            Expect(Math.Abs(w.Window.Top+w.Window.Height+4-SystemParameters.WorkArea.Bottom)<1, "bottom area");
            var now=new DateTime(2024,10,16,11,47,26);
            w.Draw(now.AddHours(-6)); w.Draw(now); Settle(w);
            Snap(w.Window,"widget");
            Expect(w.Label("Money").Text=="111.62" && w.Label("TotalMoney").Text=="431.62","hire date calculation");
            Expect(w.Label("TotalMoney").IsVisible,"total visible");
            Expect(w.Label("Time").Text=="02:47:26","time");
            w.Draw(now.AddSeconds(1));
            Expect(w.Label("Time").Text=="02:47:27","update");
            w.Draw(now.AddSeconds(60),true);
            w.Draw(now.AddSeconds(90),true);
            Expect(w.Label("Money").Text=="112.62" && w.Label("TotalMoney").Text=="432.62","manual refresh both");
            w.Draw(now.AddSeconds(179)); Expect(w.Label("TotalMoney").Text=="432.62","total 179 s hold");
            w.Draw(now.AddSeconds(180)); Expect(w.Label("TotalMoney").Text=="433.62","total 180 s update");
            w.Draw(now.AddHours(1)); Settle(w); Snap(w.Window,"lunch");
            Expect(w.Label("TotalMoney").Text=="440.00","lunch total");
            Click(w,"Fold"); Expect(w.Compact,"compact");
            Expect(!w.Label("TotalMoney").IsVisible,"compact mode excludes total");
            w.VisibleWheels.Finish(); Snap(w.Window,"compact");
            Click(w,"Unfold"); Expect(!w.Compact,"expanded");
            var p = w.Plan;
            var ed = new Editor(w.Window,p,delegate(Plan plan){ p=plan; });
            Prepare(ed.Window);
            Expect(ed.Find<CheckBox>("AutoStart").IsChecked==false,"initially disabled");
            ed.Find<CheckBox>("AutoStart").IsChecked=true;
            Snap(ed.Window,"edit");
            var slider=ed.Find<Slider>("Transparency");
            var track=(Track)slider.Template.FindName("PART_Track",slider);
            var surface=(FrameworkElement)w.Window.Content;
            Expect(slider.Value==0 && ed.Label("Percent").Text=="0%" && surface.Opacity==1,"opaque by default");
            Expect(track.Maximum==90 && track.Thumb.ActualWidth>0,"connected slider");
            track.Thumb.RaiseEvent(new DragDeltaEventArgs(55,0){RoutedEvent=Thumb.DragDeltaEvent});
            Pump(ed.Window);
            Expect(slider.Value>0 && slider.Value<slider.Maximum && surface.Opacity==Plan.OpacityAt((int)slider.Value),"thumb previews transparency");
            slider.Value=35;
            Expect(ed.Label("Percent").Text=="35%" && surface.Opacity==.65 && ((FrameworkElement)ed.Window.Content).Opacity==1,"live preview only changes the widget");
            Snap(ed.Window,"edit-preview");
            Snap(w.Window,"translucent");
            Expect(ed.Find<TextBox>("Since").Text=="2024-10-15","hire date input");
            ed.Find<TextBox>("Since").Text="2024-02-30";
            Expect(!ed.Button("Save").IsEnabled,"invalid date");
            ed.Find<TextBox>("Since").Text="20241015";
            ed.Find<TextBox>("Opening").Text="-10";
            Expect(!ed.Button("Save").IsEnabled,"negative opening");
            ed.Find<TextBox>("Opening").Text="50.45";
            ed.Find<RadioButton>("ThisMonth").IsChecked=true;
            var startOfMonth = new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
            var effective = startOfMonth > p.Since ? startOfMonth : p.Since;
            Expect(ed.Button("Save").IsEnabled && ed.Label("Boundary").Text==effective.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),"monthly start excludes earlier months and pre-hire days");
            Snap(ed.Window,"period");
            ed.Find<RadioButton>("SinceHire").IsChecked=true;
            Expect(ed.Find<RadioButton>("Day").IsChecked==true,"independent radio choices");
            ed.Find<TextBox>("Amount").Text="0";
            Expect(!ed.Button("Save").IsEnabled,"zero");
            ed.Find<TextBox>("Amount").Text="283.79";
            ed.Find<TextBox>("Start").Text="14:00";
            Expect(!ed.Button("Save").IsEnabled,"bad pause");
            ed.Find<TextBox>("Start").Text="09:00";
            ed.Find<RadioButton>("Month").IsChecked=true;
            Snap(ed.Window,"month");
            Expect(ed.Button("Save").IsEnabled,"month input");
            ed.Find<RadioButton>("Day").IsChecked=true;
            Expect(ed.Find<TextBox>("Amount").Text=="283.79","form remembers value");
            ed.Find<CheckBox>("HasPause").IsChecked=false;
            ed.Find<CheckBox>("HasPause").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Snap(ed.Window,"nobreak");
            Click(ed,"Save");
            Expect(p.Transparency==35 && Store.Read().Transparency==35 && surface.Opacity==.65,"persist transparency");
            Expect(!ed.Window.IsVisible && p.Amount==283.79m && Store.Read().Amount==283.79m && !p.Example && !p.HasPause,"save");
            Expect(Store.Read().Opening==50.45m && Store.Read().Since==new DateTime(2024,10,15),"save values");
            Expect(SignIn.Enabled() && File.Exists(SignIn.LinkPath),"save creates link");
            SignIn.SetEnabled(true);
            Expect(Directory.GetFiles(SignIn.Folder,"*.lnk").Length==1,"single link");
            var cancel=new Editor(w.Window,p,delegate(Plan plan){});
            Prepare(cancel.Window);
            Expect(cancel.Find<Slider>("Transparency").Value==35 && cancel.Label("Percent").Text=="35%","reopen transparency");
            cancel.Find<Slider>("Transparency").Value=90;
            Expect(surface.Opacity==.1,"visible at maximum transparency");
            Expect(cancel.Find<CheckBox>("AutoStart").IsChecked==true,"read enabled link");
            cancel.Find<CheckBox>("AutoStart").IsChecked=false;
            Click(cancel,"Cancel"); Expect(SignIn.Enabled(),"cancel leaves shortcut alone");
            Expect(surface.Opacity==.65 && Store.Read().Transparency==35,"cancel restores transparency");
            var dismiss=new Editor(w.Window,p,delegate(Plan plan){});
            Prepare(dismiss.Window);
            dismiss.Find<Slider>("Transparency").Value=0;
            Expect(surface.Opacity==1,"opaque preview");
            Click(dismiss,"Dismiss");
            Expect(surface.Opacity==.65 && Store.Read().Transparency==35,"close restores transparency");
            var disable=new Editor(w.Window,p,delegate(Plan plan){});
            Prepare(disable.Window);
            disable.Find<CheckBox>("AutoStart").IsChecked=false;
            Click(disable,"Save");
            Expect(!SignIn.Enabled() && !File.Exists(SignIn.LinkPath),"switch off removes link");
            Console.WriteLine("PASS startup switch, shortcut creation, readback, no duplicates, cancel, removal");
            var final=new Widget(Store.Read()); Prepare(final.Window); final.Draw(now.AddHours(8)); Settle(final); Snap(final.Window,"personal");
            Expect(final.Label("TotalMoney").Text=="618.03","reopened amount");
            Expect(((FrameworkElement)final.Window.Content).Opacity==.65,"relaunch applies transparency");
            final.SetCompact(true);
            Expect(((FrameworkElement)final.Window.Content).Opacity==.65,"mini applies transparency");
            Snap(final.Window,"translucent-mini");
            Console.WriteLine("PASS slider thumb, live opacity, cancel, dismiss, save, relaunch, mini and full");
            var off=new Widget(new Plan {ShowTotal=false});
            Prepare(off.Window);
            Snap(off.Window,"withouttotal");
            Expect(!off.Label("TotalMoney").IsVisible && Math.Abs(off.Window.ActualHeight-170)<1,"optional row off");
            off.Window.Close();
            Console.WriteLine("PASS cumulative full & mini layout, settings, date validation, math and refresh");
            var big=new Widget(new Plan {Amount=9999999.99m,Mode=Basis.Hour,Example=false});
            Prepare(big.Window); big.Draw(now.AddHours(8)); Settle(big); Snap(big.Window,"huge");
            big.Window.Close(); final.Window.Close(); w.Window.Close();
            Timing();
            OneDigit(false); OneDigit(true);
            MiniSizing();
            Console.WriteLine("PASS UI"); app.Shutdown(); return 0;
        }
        catch (Exception ex) {Console.WriteLine(ex);return 1;}
        finally {
            if(File.Exists(Store.SizeFile)) File.Delete(Store.SizeFile);
            if(File.Exists(Store.FileName)) File.Delete(Store.FileName);
        }
    }
}
}
