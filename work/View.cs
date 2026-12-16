using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace TodayPay
{
    internal class View
    {
        internal Window Window;
        internal T Find<T>(string name) where T : class { return (T)Window.FindName(name); }
        internal Button Button(string name) { return Find<Button>(name); }
        internal TextBlock Label(string name) { return Find<TextBlock>(name); }
        internal static object Load(string filename)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(filename))
            {
                if (stream == null) throw new InvalidOperationException(filename);
                return XamlReader.Load(stream);
            }
        }
        internal static void Init()
        {
            foreach (string file in new[] {"Theme.xaml", "Fields.xaml"})
                Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)Load(file));
        }
        internal static Brush Solid(string value)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            return brush;
        }
        internal static Rect WorkArea(Window window)
        {
            var source = PresentationSource.FromVisual(window);
            if (source == null || source.CompositionTarget == null) return SystemParameters.WorkArea;
            var screen = Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).WorkingArea;
            Matrix m = source.CompositionTarget.TransformFromDevice;
            return new Rect(m.Transform(new Point(screen.Left,screen.Top)),m.Transform(new Point(screen.Right,screen.Bottom)));
        }
        internal static void Position(Window window, Rect work, double x, double y)
        {
            window.Left = Math.Max(work.Left - 4, Math.Min(work.Right - window.Width + 4, x));
            window.Top = Math.Max(work.Top - 4, Math.Min(work.Bottom - window.ActualHeight + 4, y));
        }
        internal static bool OnControl(MouseButtonEventArgs e)
        {
            var target = e.OriginalSource as DependencyObject;
            while (target != null)
            {
                if (target is ButtonBase || target is TextBoxBase) return true;
                if (!(target is Visual)) return false;
                target = VisualTreeHelper.GetParent(target);
            }
            return false;
        }
        internal void Drag()
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed) return;
            try { Window.DragMove(); } catch (InvalidOperationException) { }
            Position(Window, WorkArea(Window), Window.Left, Window.Top);
        }
    }
}
