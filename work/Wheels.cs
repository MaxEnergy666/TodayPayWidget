using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TodayPay
{
    // Keep a native TextBlock for sizing, accessibility and the entire idle period.
    // The overlay draws the numbered cylinders only while they are moving.
    internal sealed class Wheels : FrameworkElement
    {
        internal static readonly DependencyProperty TravelProperty = DependencyProperty.Register(
            "Travel", typeof(double), typeof(Wheels),
            new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
        readonly TextBlock label;
        readonly Dictionary<char, FormattedText> glyphs = new Dictionary<char, FormattedText>();
        readonly LinearGradientBrush edges;
        string target;
        int[] steps;
        double[] left;
        double advance;
        int serial, changed;
        int leading;
        bool active;
        internal bool Active { get { return active; } }

        internal Wheels(TextBlock text)
        {
            label = text;
            var grid = (Grid)text.Parent;
            IsHitTestVisible = false;
            ClipToBounds = true;
            Visibility = Visibility.Collapsed;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            edges = new LinearGradientBrush {
                StartPoint = new Point(0,0), EndPoint = new Point(0,1),
                GradientStops = new GradientStopCollection {
                    new GradientStop(Colors.Transparent,0),
                    new GradientStop(Colors.White,0.18),
                    new GradientStop(Colors.White,0.82),
                    new GradientStop(Colors.Transparent,1)
                }
            };
            edges.Freeze();
            grid.Children.Add(this);
            label.SizeChanged += delegate { LayoutColumns(); };
            Unloaded += delegate { Finish(); };
        }

        FormattedText Glyph(char c)
        {
            FormattedText g;
            if (!glyphs.TryGetValue(c,out g))
            {
                g = new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(label.FontFamily, label.FontStyle,label.FontWeight,label.FontStretch),
                    label.FontSize,label.Foreground,VisualTreeHelper.GetDpi(label).PixelsPerDip);
                glyphs[c] = g;
            }
            return g;
        }

        internal void Finish()
        {
            if (!active) return;
            active = false;
            ++serial;
            BeginAnimation(TravelProperty,null);
            Visibility = Visibility.Collapsed;
            LayoutColumns();
        }

        internal void Set(string value, bool animate)
        {
            string old = label.Text;
            if (old == value) return;
            Finish();
            label.Text = value;
            if (animate && IsLoaded) Start(old);
        }

        void Start(string before)
        {
            Finish();
            target = label.Text;
            int delta = target.Length - before.Length;
            steps = new int[target.Length];
            leading = Math.Max(0,delta);
            changed = 0;
            for (int i=0; i<target.Length; i++)
            {
                // Right-align the wheels so the decimal point and carries stay in sync.
                char c = target[i];
                if (c < '0' || c > '9') continue;
                if (i < leading) steps[i] = 1;
                else
                {
                    char prev = before[i-delta];
                    if (prev == c) continue;
                    steps[i] = (c - prev + 10) % 10;
                }
                if (steps[i] != 0) changed++;
            }
            if (changed == 0) return;
            int cycle = ++serial;
            active = true;
            LayoutColumns();
            Visibility = Visibility.Visible;
            // Ease in briefly, coast, then spend the last second slowing to rest.
            var anim = new DoubleAnimation(0,1,TimeSpan.FromSeconds(2)) {
                AccelerationRatio = .10,
                DecelerationRatio = .50
            };
            anim.Completed += delegate { if (serial == cycle) Finish(); };
            BeginAnimation(TravelProperty,anim,HandoffBehavior.SnapshotAndReplace);
        }

        static double Unit(double x) { return Math.Min(1,Math.Max(0,x)); }

        // Each digit projects onto a short arc. Its visible height and contrast
        // fall off as it rolls away from the centre of the selection.
        void DrawRow(DrawingContext dc, char digit, double x, double width, double distance)
        {
            double d = Math.Abs(distance);
            if (d >= 1) return;
            var glyph = Glyph(digit);
            double cx = x + width / 2, cy = glyph.Height * .51;
            double a = distance * 1.04;
            double offset = label.FontSize * .96 * Math.Sin(a);
            double fade = Math.Pow(Math.Cos(d * Math.PI * .5),1.17);
            dc.PushOpacity(fade);
            dc.PushTransform(new TranslateTransform(0,offset));
            dc.PushTransform(new ScaleTransform(1 - .08*d*d, Math.Cos(a),cx,cy));
            dc.DrawText(glyph,new Point(cx-glyph.Width/2,0));
            dc.Pop(); dc.Pop(); dc.Pop();
        }

        // The original label stays visible except at the columns being rolled.
        // That preserves its exact tabular spacing and rasterization for all
        // stationary digits and separators on every frame.
        void LayoutColumns()
        {
            // Keep the same clipping geometry for resting columns on a light
            // background, so their antialiased outlines do not change shade.
            string content = active ? target : label.Text;
            if (label.ActualWidth <= 0 || label.ActualHeight <= 0) return;
            int digits = 0;
            double digitWidth = label.ActualWidth;
            foreach(char c in content)
            {
                if (char.IsDigit(c)) digits++;
                else digitWidth -= Glyph(c).Width;
            }
            advance = Math.Max(0,digitWidth)/Math.Max(1,digits);
            left = new double[content.Length];
            double x = 0;
            var fixedPart = new GeometryGroup { FillRule = FillRule.Nonzero };
            for(int i=0; i<content.Length; i++)
            {
                double width = char.IsDigit(content[i]) ? advance : Glyph(content[i]).Width;
                left[i] = x;
                if (!active || steps[i] == 0)
                    fixedPart.Children.Add(new RectangleGeometry(new Rect(x,0,width,label.ActualHeight)));
                x += width;
            }
            fixedPart.Freeze();
            label.Clip = fixedPart;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!active) return;
            double t = Unit((double)GetValue(TravelProperty));
            int column = 0;
            dc.PushOpacityMask(edges);
            dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
            for(int i=0; i<target.Length; i++)
            {
                int n = steps[i];
                if (n == 0) continue;
                // A small offset midway through keeps the columns distinct while
                // preserving the full two-second motion and a shared stop.
                double lag = changed < 2 ? 0 : .14 * column / (changed-1);
                column++;
                double turn = n * (t - lag*t*(1-t));
                int row = (int)Math.Floor(turn);
                for (int k=row; k<=row+1; k++)
                {
                    if (i < leading && k==0) continue;
                    int digit = (target[i]-'0' - n + k + 10) % 10;
                    DrawRow(dc,(char)('0'+digit),left[i],advance,turn-k);
                }
            }
            dc.Pop(); dc.Pop();
        }
    }
}
