using System;
using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace TodayPay
{
    internal sealed partial class Widget : View
    {
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
        readonly Brush working = Solid("#8B6027"), resting = Solid("#9A5539"), neutral = Solid("#776B56"), done = Solid("#666176");
        readonly Brush gold = Solid("#C69548"), terra = Solid("#BF7959");
        readonly Border bar, track;
        readonly TextBlock money, time, state, smallMoney;
        readonly Wheels regular, mini, total;
        double ExpandedHeight { get { return Plan.ShowTotal ? 215 : 170; } }
        DateTime lastShift;
        internal Wheels VisibleWheels { get { return Compact ? mini : regular; } }
        const int UpdateSeconds = 180;
        long lastAutoSecond;
        readonly Ellipse light;
        internal Plan Plan;
        internal Editor Editor;
        internal bool Compact { get; private set; }
        bool anchored = true;
        bool started;
        double progress;
        Phase? lastState;

        internal Widget(Plan plan)
        {
            Window = (Window)Load("Widget.xaml");
            bar = Find<Border>("Bar"); track = Find<Border>("Track");
            money = Label("Money"); smallMoney = Label("SmallMoney");
            regular = new Wheels(money);
            mini = new Wheels(smallMoney);
            total = new Wheels(Label("TotalMoney"));
            state = Label("State"); time = Label("Time");
            light = Find<Ellipse>("Light");
            track.SizeChanged += delegate { bar.Width = Math.Max(0, track.ActualWidth * progress); };
            Button("Fold").Click += delegate { SetCompact(true); };
            Button("Unfold").Click += delegate { SetCompact(false); };
            Button("Settings").Click += delegate { Edit(); };
            Button("RateEdit").Click += delegate { Edit(); };
            Button("Demo").Click += delegate { Edit(); };
            Button("EditTotal").Click += delegate { Edit(); Editor.FocusTotals(); };
            Button("RefreshTotal").Click += delegate { Draw(DateTime.Now, true); };
            Button("Exit").Click += delegate { Window.Close(); };
            var face = Find<Border>("Face");
            face.MouseLeftButtonDown += OnPress;
            Find<StackPanel>("DailyAmount").MouseLeftButtonDown += OnPress;
            Find<StackPanel>("MiniAmount").MouseLeftButtonDown += OnPress;
            face.MouseRightButtonUp += delegate { Dock(); };
            InitMiniResize();
            Window.KeyDown += delegate(object s,KeyEventArgs e) {
                if (e.Key == Key.Escape) SetCompact(true);
                if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control) Edit();
            };
            timer.Tick += delegate { Refresh(); };
            Window.Loaded += delegate { StartClock(); };
            Window.Closed += delegate { EndResize(false); timer.Stop(); SystemParameters.StaticPropertyChanged -= OnEnvironmentChange; };
            SystemParameters.StaticPropertyChanged += OnEnvironmentChange;
            Apply(plan);
            Dock();
        }

        void OnPress(object sender, MouseButtonEventArgs e)
        {
            if (OnControl(e)) return;
            e.Handled = true;
            if (e.ClickCount > 1) { SetCompact(!Compact); return; }
            double x = Window.Left, y = Window.Top;
            Drag();
            if (Math.Abs(x-Window.Left) > 1 || Math.Abs(y-Window.Top) > 1)
            {
                anchored = false;
                if (Editor != null) Editor.Align();
            }
            else if (sender is StackPanel) Draw(DateTime.Now, true);
        }

        internal void StartClock()
        {
            if (!started) { started = true; Dock(); timer.Start(); }
            Refresh();
        }
        void OnEnvironmentChange(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "WorkArea" || e.PropertyName == "PrimaryScreenWidth" ||
                e.PropertyName == "PrimaryScreenHeight" || string.IsNullOrEmpty(e.PropertyName))
                Window.Dispatcher.BeginInvoke(new Action(Dock));
        }
        internal void Dock()
        {
            anchored = true;
            var work = SystemParameters.WorkArea;
            Window.Left = work.Right - Window.Width - 4;
            Window.Top = work.Bottom - Window.Height - 4;
            if (Editor != null) Editor.Align();
        }
        internal void SetCompact(bool small)
        {
            if (Compact == small) return;
            EndResize(false);
            VisibleWheels.Finish();
            total.Finish();
            Compact = small;
            Find<Grid>("Full").Visibility = small ? Visibility.Collapsed : Visibility.Visible;
            Find<StackPanel>("Small").Visibility = small ? Visibility.Visible : Visibility.Collapsed;
            resizeEdges.Visibility = small ? Visibility.Visible : Visibility.Collapsed;
            ScaleCard();
            FitWindow();
            Refresh();
        }
        void FitWindow()
        {
            // Keep the expand button fixed when the amount gains or loses a digit.
            double right = Window.Left + Window.Width, bottom = Window.Top + Window.Height;
            Window.Height = Compact ? FrameSize + 44 * miniPercent / 100.0 : ExpandedHeight;
            if (Compact)
            {
                var root = Find<Grid>("WidgetRoot");
                // Flush pending TextBlock measurements before sizing the whole card.
                root.UpdateLayout();
                root.Measure(new Size(double.PositiveInfinity, Window.Height));
                Window.Width = Math.Ceiling(root.DesiredSize.Width);
            }
            else Window.Width = 304;
            Window.UpdateLayout();
            if (sizing != null)
            {
                Position(Window,sizing.Work,
                    sizing.X > 0 ? sizing.Bounds.Left : sizing.Bounds.Right - Window.Width,
                    sizing.Y > 0 ? sizing.Bounds.Top : sizing.Bounds.Bottom - Window.Height);
                if (Editor != null) Editor.Align();
            }
            else if (anchored) Dock();
            else
            {
                Position(Window,WorkArea(Window),right - Window.Width,bottom - Window.Height);
                if (Editor != null) Editor.Align();
            }
        }
        internal void ToggleVisibility()
        {
            if (Window.IsVisible)
            {
                EndResize(false);
                if (Editor != null) Editor.Window.Hide();
                Window.Hide();
                VisibleWheels.Finish();
                total.Finish();
                return;
            }
            // Refresh the hidden controls before revealing them, without
            // activating the widget over the user's current application.
            Refresh();
            Window.WindowState = WindowState.Normal;
            Window.Show();
            if (Editor != null)
            {
                Editor.Window.ShowActivated = false;
                Editor.Window.Show();
            }
        }
        internal void Restore()
        {
            if (!Window.IsVisible) { ToggleVisibility(); return; }
            Window.WindowState = WindowState.Normal;
            if (Editor == null) SetCompact(true);
            Dock();
            Window.Activate();
            if (Editor != null) Editor.Window.Activate();
        }
        internal void Edit()
        {
            if (Editor != null) { Editor.Window.Activate(); return; }
            Editor = new Editor(Window, Plan, Apply);
            Editor.Window.Closed += delegate { Editor = null; };
            Editor.Window.Show();
            Editor.Window.Activate();
        }

        void UpdateHints()
        {
            string common = "\n每 3 分钟自动刷新，单击金额立即刷新";
            Find<StackPanel>("DailyAmount").ToolTip = "时薪 ¥" + Plan.Price(Plan.Hourly,true) + "   ·   每天 " + Plan.Duration
                + common + "\n拖动可移动，右键回到右下角";
            Find<StackPanel>("Small").ToolTip = state.Text + "   ·   " + Plan.Unit + " ¥" + Plan.Price(Plan.Amount,false)
                + common + "\n拖动边缘调整大小，双击边缘恢复默认大小\n双击金额展开，右键回到右下角";
        }

        internal void Apply(Plan plan)
        {
            bool keepReading = plan.SamePaySettings(Plan) && Plan.Example == plan.Example;
            Plan = plan;
            Find<Grid>("WidgetRoot").Opacity = Plan.OpacityAt(plan.Transparency);
            if (keepReading) return;
            total.Finish();
            Find<Border>("TotalRow").Visibility = plan.ShowTotal ? Visibility.Visible : Visibility.Collapsed;
            if (!Compact && Window.Height != ExpandedHeight) FitWindow();
            var show = plan.Example ? Visibility.Visible : Visibility.Collapsed;
            Button("Demo").Visibility = show;
            Label("SmallDemo").Visibility = show;
            Label("Unit").Text = plan.Unit;
            Label("Rate").Text = "¥" + Plan.Price(plan.Amount,false);
            string period = Plan.Clock(plan.Start) + " – " + (plan.End < plan.Start ? "次日 " : "") + Plan.Clock(plan.End);
            if (plan.HasPause) period += "  ·  休息 " + Plan.Clock(plan.PauseStart) + " – " + Plan.Clock(plan.PauseEnd);
            Find<FrameworkElement>("Duration").ToolTip = "已计薪时长，每天 " + plan.Duration + "\n" + period;
            Find<FrameworkElement>("StateGroup").ToolTip = period;
            track.ToolTip = "当日计薪进度   ·   日薪 ¥" + Plan.Price(plan.Daily,true);
            lastState = null;
            if (Compact) SetCompact(false);
            Refresh();
        }
        internal void Refresh()
        {
            DateTime now = DateTime.Now;
            Draw(now);
            timer.Interval = TimeSpan.FromMilliseconds(1010 - now.Millisecond);
        }
        internal void Draw(DateTime now, bool manual = false)
        {
            var r = Plan.At(now);
            bool initial = !lastState.HasValue;
            bool changed = r.State != lastState || r.ShiftDay != lastShift;
            if (changed)
            {
                lastState = r.State;
                lastShift = r.ShiftDay;
                state.Text = r.Label;
                Brush b = r.State == Phase.Working ? working : r.State == Phase.Break ? resting : r.State == Phase.Done ? done : neutral;
                state.Foreground = b;
                light.Fill = r.State == Phase.Working ? gold : r.State == Phase.Break ? terra : b;
                UpdateHints();
                if (Plan.ShowTotal)
                {
                    string from = Plan.CountFrom(r.ShiftDay).ToString("yyyy-MM-dd");
                    string balance = Plan.Period==TotalPeriod.Continuous && Plan.Opening>0m
                        ? "期初 ¥" + Plan.Price(Plan.Opening,true) + " + " : "";
                    Button("EditTotal").ToolTip = "从 " + from + " 起，按当前工资和工作日计算\n" +
                        balance + Plan.CompletedDays(r.ShiftDay) + " 个工作日的工资 + 今日已赚\n单击修改累积设置";
                }
            }
            // A click samples the same clock without postponing the next timed update.
            long second = now.Ticks / TimeSpan.TicksPerSecond;
            bool due = changed || second < lastAutoSecond || second - lastAutoSecond >= UpdateSeconds;
            if (due) lastAutoSecond = second;
            if (due || manual)
            {
                string display = Plan.Price(r.Earned,true);
                bool animate = Window.IsVisible && r.Earned > 0;
                regular.Set(display,animate && !Compact);
                bool resize = Compact && smallMoney.Text.Length != display.Length;
                mini.Set(display,animate && Compact);
                if (resize) FitWindow();
                if (Plan.ShowTotal)
                    total.Set(Plan.Price(Plan.TotalAt(r),true),animate && !Compact && !initial);
            }
            if (time.Text != r.Elapsed) time.Text = r.Elapsed;
            progress = r.Fraction;
            if (track.ActualWidth > 0) bar.Width = track.ActualWidth * progress;
        }
    }
}
