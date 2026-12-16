using System;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Threading;

namespace TodayPay
{
    // TinyLex already owns F8. Never register or consume that shortcut here,
    // even when this program happens to start first at sign-in.
    internal sealed class SharedF8 : IDisposable
    {
        const int F8 = 0x77;
        const string HubTitle = "TinyLex.Taskbar.23DD45F5B1";
        const string WordTitle = "拾词 · 随手记";
        readonly DispatcherTimer keyTimer, settle;
        readonly Action<bool?> sync;
        bool down;

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string caption);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string caption);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);

        internal SharedF8(Action<bool?> onChange)
        {
            sync = onChange;
            // Query the state of this one key only. A held key fires once.
            down = GetAsyncKeyState(F8) < 0;
            keyTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval=TimeSpan.FromMilliseconds(14) };
            keyTimer.Tick += delegate {
                short state = GetAsyncKeyState(F8);
                if (!down && state==0) return;
                Sample(state,Keyboard.Modifiers);
            };
            // Give TinyLex time to handle its own hotkey before reading the
            // resulting visibility.
            settle = new DispatcherTimer(DispatcherPriority.Input) { Interval=TimeSpan.FromMilliseconds(45) };
            settle.Tick += delegate { settle.Stop(); sync(WordVisible()); };
            keyTimer.Start();
        }

        internal void Sample(short state, ModifierKeys modifiers)
        {
            bool held = state < 0;
            bool pressed = !down && (held || (state & 1)!=0);
            down = held;
            if (!pressed || modifiers!=ModifierKeys.None) return;
            settle.Stop();
            settle.Start();
        }

        internal static bool? WordVisible()
        {
            IntPtr hub = FindWindow(null,HubTitle);
            uint owner, pid;
            if (hub == IntPtr.Zero || GetWindowThreadProcessId(hub,out owner)==0) return null;
            IntPtr tray = FindWindow("Shell_TrayWnd",null);
            if (tray!=IntPtr.Zero)
            {
                IntPtr bar = FindWindowEx(tray,IntPtr.Zero,"ReBarWindow32",null);
                if (bar!=IntPtr.Zero)
                {
                    IntPtr word=FindWindowEx(bar,IntPtr.Zero,null,WordTitle);
                    if (word!=IntPtr.Zero && GetWindowThreadProcessId(word,out pid)!=0 && pid==owner)
                        return IsWindowVisible(word);
                }
            }
            IntPtr floating=FindWindow(null,WordTitle);
            if (floating!=IntPtr.Zero && GetWindowThreadProcessId(floating,out pid)!=0 && pid==owner)
                return IsWindowVisible(floating);
            // A word window may not exist yet when TinyLex is hidden at startup.
            return false;
        }

        internal void CancelPending() { settle.Stop(); }
        public void Dispose() { keyTimer.Stop(); settle.Stop(); }
    }
}
