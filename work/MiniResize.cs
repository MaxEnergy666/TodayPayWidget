using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TodayPay
{
    internal sealed partial class Widget
    {
        // The shadow margin (12) and the border (1) on each side stay unscaled.
        const double FrameSize = 26;
        const int MinPercent = 60, MaxPercent = 300;
        int miniPercent;
        Grid resizeEdges;
        ResizeDrag sizing;

        sealed class ResizeDrag
        {
            internal Border Edge;
            internal Point Start;
            internal Rect Bounds, Work;
            internal int Percent, X, Y;

            internal int PercentAt(Point current)
            {
                // Project the pointer movement onto the edge or corner's path.
                // Always use the original bounds so rounding cannot accumulate.
                var direction = new Vector(X * (Bounds.Width - FrameSize), Y * (Bounds.Height - FrameSize));
                double delta = Vector.Multiply(current - Start,direction) / direction.LengthSquared;
                return (int)Math.Round(Percent * (1 + delta));
            }
        }

        void InitMiniResize()
        {
            miniPercent = LimitPercent(Store.ReadSize());
            resizeEdges = Find<Grid>("ResizeEdges");
            resizeEdges.MouseLeftButtonDown += delegate(object sender,MouseButtonEventArgs e) {
                var edge = e.OriginalSource as Border;
                if (!Compact || edge == null) return;
                e.Handled = true;
                if (e.ClickCount == 2)
                {
                    ResetMiniSize();
                    return;
                }
                if (edge.CaptureMouse()) BeginResize(edge,ScreenPoint(e));
            };
            resizeEdges.MouseMove += delegate(object sender,MouseEventArgs e) {
                if (sizing != null) ResizeTo(ScreenPoint(e));
            };
            resizeEdges.MouseLeftButtonUp += delegate(object sender,MouseButtonEventArgs e) {
                if (sizing == null) return;
                e.Handled = true;
                ResizeTo(ScreenPoint(e));
                EndResize(false);
            };
            resizeEdges.LostMouseCapture += delegate { EndResize(false); };
            resizeEdges.MouseRightButtonUp += delegate { if (sizing == null) Dock(); };
            Window.PreviewKeyDown += delegate(object sender,KeyEventArgs e) {
                if (sizing == null || e.Key != Key.Escape) return;
                e.Handled = true;
                EndResize(true);
            };
        }

        Point ScreenPoint(MouseEventArgs e)
        {
            // The widget itself moves while dragging its left or top edge.
            Point pixels = Window.PointToScreen(e.GetPosition(Window));
            return PresentationSource.FromVisual(Window).CompositionTarget.TransformFromDevice.Transform(pixels);
        }

        static int LimitPercent(int value)
        {
            return Math.Max(MinPercent,Math.Min(MaxPercent,value));
        }

        void ScaleCard()
        {
            double scale = Compact ? miniPercent / 100.0 : 1;
            Find<Grid>("CardContent").LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale,scale);
            var radius = new CornerRadius(17 * scale);
            Find<Border>("Face").CornerRadius = radius;
            Find<Border>("CardShadow").CornerRadius = radius;
        }

        internal void BeginResize(Border edge,Point pointer)
        {
            sizing = new ResizeDrag {
                Edge = edge, Start = pointer, Percent = miniPercent, Work = WorkArea(Window),
                X = Grid.GetColumn(edge) - 1, Y = Grid.GetRow(edge) - 1,
                Bounds = new Rect(Window.Left,Window.Top,Window.Width,Window.Height)
            };
        }

        internal void ResizeTo(Point pointer)
        {
            int next = LimitPercent(sizing.PercentAt(pointer));
            if (next == miniPercent) return;
            miniPercent = next;
            ScaleCard();
            FitWindow();
        }

        internal void EndResize(bool cancel)
        {
            var drag = sizing;
            if (drag == null) return;
            sizing = null;
            if (drag.Edge.IsMouseCaptured) drag.Edge.ReleaseMouseCapture();
            if (cancel)
            {
                miniPercent = drag.Percent;
                ScaleCard();
                FitWindow();
                if (!anchored) Position(Window,drag.Work,drag.Bounds.Left,drag.Bounds.Top);
            }
            else
            {
                if (anchored && Window.IsVisible) Dock();
                if (miniPercent != drag.Percent) SaveMiniSize();
            }
        }

        internal void ResetMiniSize()
        {
            if (!Compact || miniPercent == 100) return;
            miniPercent = 100;
            ScaleCard();
            FitWindow();
            SaveMiniSize();
        }

        void SaveMiniSize()
        {
            try
            {
                Store.WriteSize(miniPercent);
                resizeEdges.ToolTip = "拖动调整大小，双击恢复默认大小";
                return;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            resizeEdges.ToolTip = "当前大小已应用，但无法保存到本机";
        }
    }
}
