using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly: AssemblyTitle("实时工资")]
[assembly: AssemblyDescription("桌面实时工资计算器")]
[assembly: AssemblyProduct("实时工资")]
[assembly: AssemblyVersion("1.10.0.0")]
[assembly: AssemblyFileVersion("1.10.0.0")]
namespace TodayPay
{
    internal class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                bool first;
                using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\TodayPayWidget_1F073254_Activate", out first))
                {
                    if (!first)
                    {
                        // A late sign-in launch must not reveal a hidden widget.
                        if (Array.IndexOf(args, "--startup") < 0) signal.Set();
                        return 0;
                    }
                    var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    View.Init();
                    var widget = new Widget(Store.Read());
                    widget.SetCompact(Array.IndexOf(args, "--expanded") < 0);
                    app.MainWindow = widget.Window;
                    var wait = ThreadPool.RegisterWaitForSingleObject(signal, delegate {
                        if (!app.Dispatcher.HasShutdownStarted)
                            app.Dispatcher.BeginInvoke(new Action(widget.Restore));
                    }, null, Timeout.Infinite, false);
                    try
                    {
                        using (var shortcut = new VisibilityKey(widget))
                        {
                            // A live update may replace an already hidden widget.
                            // Ordinary launches and Windows sign-in still show it.
                            if (Array.IndexOf(args, "--keep-hidden") < 0) return app.Run(widget.Window);
                            widget.StartClock();
                            return app.Run();
                        }
                    }
                    finally { wait.Unregister(null); }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法启动实时工资。\n" + ex.GetBaseException().Message, "实时工资", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
