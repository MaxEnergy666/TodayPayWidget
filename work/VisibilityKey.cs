using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace TodayPay
{
    // Only F9 belongs to this window. F8 stays with the word widget.
    internal sealed class VisibilityKey : IDisposable
    {
        const int HotKeyMessage = 0x0312, Id = 0x4159;
        const uint F9 = 0x78, NoRepeat = 0x4000;
        [DllImport("user32.dll", SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll", SetLastError=true)]
        static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        readonly Widget widget;
        readonly SharedF8 shared;
        readonly HwndSource source;
        readonly IntPtr handle;
        internal bool F9Registered { get; private set; }
        static ToolTip openTip;
        static ContextMenu openMenu;

        static VisibilityKey()
        {
            // WPF tooltips and text selection menus have separate popup windows.
            EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.OpenedEvent,
                new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) {
                    openTip = (ToolTip)sender; openTip.Opacity = 1;
                }),true);
            EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.ClosedEvent,
                new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) {
                    if (openTip == sender) openTip = null;
                }),true);
            EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent,
                new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) { openMenu = (ContextMenu)sender; }),true);
            EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.ClosedEvent,
                new RoutedEventHandler(delegate(object sender, RoutedEventArgs e) {
                    if (openMenu == sender) openMenu = null;
                }),true);
        }

        internal VisibilityKey(Widget target)
        {
            widget = target;
            handle = new WindowInteropHelper(widget.Window).EnsureHandle();
            source = HwndSource.FromHwnd(handle);
            shared = new SharedF8(SyncWithWords);
            widget.Window.Closing += OnClosing;
            F9Registered = RegisterHotKey(handle,Id,NoRepeat,F9);
            if (F9Registered) source.AddHook(ProcessMessage);
        }

        IntPtr ProcessMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == HotKeyMessage && wParam == (IntPtr)Id && F9Registered)
            {
                handled = true;
                shared.CancelPending();
                SyncWithWords(null);
            }
            return IntPtr.Zero;
        }

        internal void SyncWithWords(bool? visible)
        {
            if (visible.HasValue && widget.Window.IsVisible == visible.Value) return;
            if (widget.Window.IsVisible)
            {
                var tip = openTip;
                if (tip != null) { tip.Opacity = 0; tip.IsOpen = false; }
                if (openMenu != null) openMenu.IsOpen = false;
            }
            widget.ToggleVisibility();
        }

        void OnClosing(object sender, System.ComponentModel.CancelEventArgs e) { if (!e.Cancel) Dispose(); }
        public void Dispose()
        {
            widget.Window.Closing -= OnClosing;
            shared.Dispose();
            if (!F9Registered) return;
            F9Registered = false;
            UnregisterHotKey(handle,Id);
            if (!source.IsDisposed) source.RemoveHook(ProcessMessage);
        }
    }
}
