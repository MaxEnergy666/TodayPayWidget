using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TodayPay
{
    internal sealed class Editor : View
    {
        readonly Window owner;
        readonly TextBox amount, monthDays, start, end, pauseStart, pauseEnd;
        readonly CheckBox hasPause, autoStart, showTotal;
        readonly Slider transparency;
        readonly TextBox since, opening;
        readonly Plan original;
        readonly RadioButton sinceHire, thisMonth, thisYear;
        bool startedOnSignIn;
        readonly CheckBox[] days = new CheckBox[7];
        readonly RadioButton[] modes = new RadioButton[3];
        readonly string[] values = new string[3];
        readonly Brush error = Solid("#A64032"), normal = Solid("#735E41");
        readonly Action<Plan> apply;
        Basis mode;
        bool ready, moved, saved;
        internal Editor(Window widget, Plan initial, Action<Plan> onSave)
        {
            Window = (Window)Load("Editor.xaml");
            owner = widget;
            Window.Owner = widget;
            apply = onSave;
            original = initial;
            mode = initial.Mode;
            values[0] = PriceInput(initial.Daily);
            values[1] = PriceInput(initial.Hourly);
            values[2] = PriceInput(initial.Daily * initial.MonthDays);
            values[(int)mode] = PriceInput(initial.Amount);

            amount = InitInput("Amount", values[(int)mode]);
            monthDays = InitInput("MonthDays",PriceInput(initial.MonthDays));
            start = InitInput("Start",Plan.Clock(initial.Start));
            end = InitInput("End",Plan.Clock(initial.End));
            pauseStart = InitInput("PauseStart",Plan.Clock(initial.PauseStart));
            pauseEnd = InitInput("PauseEnd",Plan.Clock(initial.PauseEnd));
            hasPause = Find<CheckBox>("HasPause");
            hasPause.IsChecked = initial.HasPause;
            hasPause.Click += delegate { Update(); };
            showTotal = Find<CheckBox>("ShowTotal");
            showTotal.IsChecked = initial.ShowTotal;
            showTotal.Click += delegate { Update(); };
            since = InitInput("Since",DateInput(initial.Since));
            opening = InitInput("Opening",PriceInput(initial.Opening));
            sinceHire = Find<RadioButton>("SinceHire");
            thisMonth = Find<RadioButton>("ThisMonth");
            thisYear = Find<RadioButton>("ThisYear");
            sinceHire.IsChecked = initial.Period == TotalPeriod.Continuous;
            thisMonth.IsChecked = initial.Period == TotalPeriod.Month;
            thisYear.IsChecked = initial.Period == TotalPeriod.Year;
            foreach (var choice in new[] { sinceHire, thisMonth, thisYear })
                choice.Checked += delegate { Update(); };
            var surface = (FrameworkElement)owner.Content;
            double originalOpacity = surface.Opacity;
            transparency = Find<Slider>("Transparency");
            transparency.Maximum = Plan.MaxTransparency;
            transparency.Value = initial.Transparency;
            Label("Percent").Text = initial.Transparency + "%";
            transparency.ValueChanged += delegate {
                int value = (int)Math.Round(transparency.Value);
                Label("Percent").Text = value + "%";
                surface.Opacity = Plan.OpacityAt(value);
            };
            Window.Closed += delegate { if (!saved) surface.Opacity = originalOpacity; };
            autoStart = Find<CheckBox>("AutoStart");
            try
            {
                startedOnSignIn = SignIn.Enabled();
                autoStart.IsChecked = startedOnSignIn;
            }
            catch (Exception)
            {
                autoStart.IsEnabled = false;
                Label("SignInHint").Text = "无法读取启动快捷方式";
            }
            for (int i=0; i<7; i++)
            {
                days[i] = Find<CheckBox>("D"+i);
                days[i].IsChecked = (initial.Days & (1<<i)) != 0;
                days[i].Click += delegate { Update(); };
            }
            for (int i=0; i<3; i++)
            {
                modes[i] = Find<RadioButton>(((Basis)i).ToString());
                modes[i].IsChecked = (int)mode == i;
                modes[i].Checked += Switch;
            }

            Button("Cancel").Click += delegate { Window.Close(); };
            Button("Dismiss").Click += delegate { Window.Close(); };
            Button("Save").Click += delegate { Submit(); };
            Window.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Escape) { e.Handled = true; Window.Close(); }
            };
            Find<Grid>("TitleArea").MouseLeftButtonDown += delegate(object s,MouseButtonEventArgs e) {
                if (!OnControl(e)) { moved = true; Drag(); }
            };
            Window.SizeChanged += delegate { if (!moved) Align(); };
            Window.Loaded += delegate { Align(); amount.Focus(); amount.SelectAll(); };
            ready = true;
            Update();
            if (Store.LoadFailed)
            {
                Label("Summary").Text = "上次的设置无法读取，当前使用示例。请重新保存。";
                Label("Summary").Foreground = error;
            }
        }

        internal void FocusTotals()
        {
            Window.Dispatcher.BeginInvoke(new Action(delegate {
                if (Window.IsVisible && since.IsVisible) { since.Focus(); since.SelectAll(); }
            }),DispatcherPriority.Input);
        }
        static string DateInput(DateTime day) { return day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture); }
        static string PriceInput(decimal d) { return d.ToString("0.##",CultureInfo.InvariantCulture); }
        TextBox InitInput(string name, string text)
        {
            var box = Find<TextBox>(name);
            box.Text = text;
            box.GotKeyboardFocus += delegate { box.SelectAll(); };
            box.PreviewMouseLeftButtonDown += delegate(object sender,MouseButtonEventArgs e) {
                if (!box.IsKeyboardFocusWithin) { e.Handled = true; box.Focus(); box.SelectAll(); }
            };
            box.TextChanged += delegate { if (ready) Update(); };
            box.LostKeyboardFocus += delegate {
                int minutes;
                DateTime date;
                if (box == since && Plan.ParseDate(box.Text,out date))
                    box.Text = DateInput(date);
                else if ((box==start || box==end || box==pauseStart || box==pauseEnd)
                    && Plan.ParseClock(box.Text, box == end || box == pauseEnd, out minutes))
                    box.Text = Plan.Clock(minutes);
            };
            return box;
        }

        void Switch(object sender, RoutedEventArgs e)
        {
            if (!ready) return;
            int index = Array.IndexOf(modes, (RadioButton)sender);
            if (index < 0 || index == (int)mode) return;
            values[(int)mode] = amount.Text;
            mode = (Basis)index;
            amount.Text = values[index];
            Update();
            amount.Focus();
            amount.SelectAll();
        }

        static bool Number(string value, out decimal number)
        {
            return decimal.TryParse(value.Trim().Replace('．','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number);
        }

        string Collect(out Plan p)
        {
            p = new Plan { Mode = mode, HasPause = hasPause.IsChecked == true, Days = 0, Example = false };
            for (int i=0; i<7; i++) if (days[i].IsChecked == true) p.Days |= 1<<i;
            if (!Number(amount.Text,out p.Amount)) return "请填写工资金额，例如 320 或 320.50";
            if (mode == Basis.Month && !Number(monthDays.Text,out p.MonthDays)) return "请填写每月计薪天数";
            if (!Plan.ParseClock(start.Text,false,out p.Start) || !Plan.ParseClock(end.Text,true,out p.End))
                return "请用 24 小时制填写上下班时间，例如 09:00";
            int a, b;
            if (Plan.ParseClock(pauseStart.Text,false,out a) && Plan.ParseClock(pauseEnd.Text,true,out b))
            {
                p.PauseStart = a; p.PauseEnd = b;
            }
            else if (p.HasPause) return "请用 24 小时制填写休息时间，例如 12:00";
            p.ShowTotal = showTotal.IsChecked == true;
            p.Transparency = (int)Math.Round(transparency.Value);
            p.Period = thisMonth.IsChecked == true ? TotalPeriod.Month : thisYear.IsChecked == true ? TotalPeriod.Year : TotalPeriod.Continuous;
            if (!Plan.ParseDate(since.Text,out p.Since) || p.Since > DateTime.Today)
            {
                if (p.ShowTotal) return "请填写有效的入职日期，且不能晚于今天";
                p.Since = original.Since;
            }
            if (!Number(opening.Text,out p.Opening) || p.Opening < 0 || p.Opening > 9999999999.99m || decimal.Round(p.Opening,2)!=p.Opening)
            {
                if (p.ShowTotal && p.Period == TotalPeriod.Continuous && !string.IsNullOrWhiteSpace(opening.Text))
                    return "期初金额应为非负数，最多 10 位整数和 2 位小数";
                p.Opening = p.ShowTotal && p.Period == TotalPeriod.Continuous ? 0m : original.Opening;
            }
            return p.Validate();
        }

        void Update()
        {
            if (!ready) return;
            Find<FrameworkElement>("MonthBox").Visibility = mode == Basis.Month ? Visibility.Visible : Visibility.Collapsed;
            Label("Suffix").Text = mode == Basis.Day ? "元 / 天" : mode == Basis.Hour ? "元 / 小时" : "元 / 月";
            Find<Grid>("PauseRow").Visibility = hasPause.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            Find<FrameworkElement>("TotalSettings").Visibility = showTotal.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            Find<FrameworkElement>("OpeningBox").Visibility = sinceHire.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            Find<FrameworkElement>("BoundaryBox").Visibility = sinceHire.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
            Plan p;
            string message = Collect(out p);
            Label("Overnight").Visibility = p.End < p.Start ? Visibility.Visible : Visibility.Collapsed;
            Button("Save").IsEnabled = message == null;
            var summary = Label("Summary");
            Label("Boundary").Text = "—";
            Label("TotalNote").Text = "按设置的工作日和当前工资估算";
            summary.Foreground = message != null ? error : normal;
            if (message != null) summary.Text = message;
            else
            {
                string pay = mode == Basis.Day ? "时薪 ¥" + Plan.Price(p.Hourly,true) : "日薪 ¥" + Plan.Price(p.Daily,true);
                summary.Text = "每天计薪 " + p.Duration + "    ·    " + pay;
                DateTime shiftDay = p.At(DateTime.Now).ShiftDay;
                int completed = p.CompletedDays(shiftDay);
                Label("Boundary").Text = DateInput(p.CountFrom(shiftDay));
                decimal previous = completed * p.PayForSeconds(p.PaidMinutes*60);
                if (p.Period == TotalPeriod.Continuous) previous += p.Opening;
                Label("TotalNote").Text = "此前已计薪 " + completed + " 天，今日起始金额 ¥" + Plan.Price(previous,true);
            }
        }
        void Submit()
        {
            Plan p;
            if (Collect(out p) != null) { Update(); return; }
            bool next = autoStart.IsChecked == true;
            bool changed = autoStart.IsEnabled && next != startedOnSignIn;
            if (changed)
            {
                try { SignIn.SetEnabled(next); }
                catch (Exception)
                {
                    Label("Summary").Foreground = error;
                    Label("Summary").Text = "无法更新开机自启动，请检查 Windows 启动文件夹。";
                    return;
                }
            }
            try { Store.Write(p); }
            catch (Exception)
            {
                if (changed)
                {
                    try { SignIn.SetEnabled(startedOnSignIn); }
                    catch (Exception) { startedOnSignIn = next; }
                }
                Label("Summary").Foreground = error;
                Label("Summary").Text = "无法保存本机设置，请检查磁盘空间或文件夹权限。";
                return;
            }
            saved = true;
            apply(p);
            Window.Close();
        }
        internal void Align()
        {
            var work = WorkArea(owner);
            double height = Window.ActualHeight;
            double x = owner.Left + owner.Width - Window.Width;
            double y = owner.Top - height + 12;
            if (y < work.Top - 4)
            {
                if (owner.Top + owner.Height + height - 12 < work.Bottom + 4)
                    y = owner.Top + owner.Height - 12;
                else
                {
                    x = owner.Left - Window.Width + 12;
                    if (x < work.Left) x = owner.Left + owner.Width - 12;
                    y = owner.Top + owner.Height - height;
                }
            }
            Position(Window,work,x,y);
        }
    }
}
