using System;
using System.Globalization;
using System.IO;
using System.Xml.Linq;

namespace TodayPay
{
    internal enum Basis { Day, Hour, Month }
    internal enum Phase { Off, Before, Working, Break, Done }
    internal enum TotalPeriod { Continuous, Month, Year }

    internal sealed class Reading
    {
        internal Phase State;
        internal int Seconds;
        internal int Total;
        internal decimal Earned;
        internal decimal DayAmount;
        internal DateTime ShiftDay;
        internal string Elapsed { get { return TimeSpan.FromSeconds(Seconds).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture); } }
        internal double Fraction { get { return (double)Seconds / Total; } }
        internal string Label
        {
            get
            {
                switch (State)
                {
                    case Phase.Off: return "休息日";
                    case Phase.Before: return "未上班";
                    case Phase.Break: return "休息中";
                    case Phase.Done: return "已下班";
                    default: return "计薪中";
                }
            }
        }
    }

    internal sealed class Plan
    {
        // Times are local minutes after midnight. The low bit in Days is Monday.
        internal Basis Mode = Basis.Day;
        internal decimal Amount = 320m, MonthDays = 22m;
        internal int Start = 540, End = 1080, PauseStart = 720, PauseEnd = 780;
        internal bool HasPause = true;
        internal int Days = 31;
        internal bool Example = true;
        internal bool ShowTotal = true;
        internal DateTime Since = DateTime.Today;
        internal decimal Opening;
        internal TotalPeriod Period = TotalPeriod.Continuous;
        internal const int MaxTransparency = 90;
        internal int Transparency;
        internal static double OpacityAt(int percent)
        {
            return (100 - Math.Max(0, Math.Min(MaxTransparency, percent))) / 100.0;
        }

        internal bool SamePaySettings(Plan other)
        {
            return other != null && Mode == other.Mode && Amount == other.Amount &&
                (Mode != Basis.Month || MonthDays == other.MonthDays) &&
                Start == other.Start && End == other.End && Days == other.Days &&
                HasPause == other.HasPause && (!HasPause || PauseStart == other.PauseStart && PauseEnd == other.PauseEnd) &&
                ShowTotal == other.ShowTotal && Since == other.Since && Opening == other.Opening && Period == other.Period;
        }

        internal int Span { get { return End - Start + (End < Start ? 1440 : 0); } }
        internal int Offset(int time) { return time - Start + (time < Start ? 1440 : 0); }
        internal int Unpaid { get { return HasPause ? Offset(PauseEnd) - Offset(PauseStart) : 0; } }
        internal int PaidMinutes { get { return Span - Unpaid; } }
        internal decimal Daily
        {
            get
            {
                if (Mode == Basis.Hour) return Amount * PaidMinutes / 60m;
                if (Mode == Basis.Month) return Amount / MonthDays;
                return Amount;
            }
        }
        internal decimal Hourly { get { return Mode == Basis.Hour ? Amount : Daily * 60m / PaidMinutes; } }
        internal string Unit { get { return Mode == Basis.Day ? "日薪" : Mode == Basis.Hour ? "时薪" : "月薪"; } }
        internal string Duration
        {
            get
            {
                int h = PaidMinutes / 60, m = PaidMinutes % 60;
                return (h > 0 ? h + " 小时" : "") + (m > 0 ? (h > 0 ? " " : "") + m + " 分钟" : "");
            }
        }

        internal string Validate()
        {
            if (!Enum.IsDefined(typeof(Basis), Mode)) return "请选择计薪方式";
            if (Amount <= 0 || Amount > 9999999.99m || decimal.Round(Amount, 2) != Amount)
                return "请输入 0.01 到 9,999,999.99 元，最多两位小数";
            if (MonthDays < 1 || MonthDays > 31 || decimal.Round(MonthDays, 2) != MonthDays)
                return "每月计薪天数应在 1 到 31 之间，最多两位小数";
            if (Start < 0 || Start >= 1440 || End < 0 || End > 1440 || Span <= 0 || Span > 1440)
                return "请检查上下班时间，两者不能相同";
            if (HasPause && (PauseStart < 0 || PauseStart >= 1440 || PauseEnd < 0 || PauseEnd > 1440 ||
                Offset(PauseStart) <= 0 || Offset(PauseEnd) >= Span || Unpaid <= 0))
                return "休息时段须在上下班之间，也可以关闭休息";
            if (Days < 1 || Days > 127) return "请至少选择一个工作日";
            if (!Enum.IsDefined(typeof(TotalPeriod), Period)) return "请选择累积周期";
            if (Opening < 0m || Opening > 9999999999.99m || decimal.Round(Opening,2) != Opening)
                return "期初金额应为 0 到 9,999,999,999.99 元，最多两位小数";
            return null;
        }

        internal bool WorksOn(DateTime date) { return (Days & (1 << (((int)date.DayOfWeek + 6) % 7))) != 0; }

        // Derive each reading from the clock so reopening or sleeping never loses pay.
        internal Reading At(DateTime now)
        {
            var startTime = now.Date.AddMinutes(Start);
            if (End < Start && now < startTime && WorksOn(startTime.AddDays(-1)))
                startTime = startTime.AddDays(-1);
            int total = PaidMinutes * 60;
            var result = new Reading { Total = total, DayAmount = Daily, ShiftDay = startTime.Date };
            if (!WorksOn(startTime)) { result.State = Phase.Off; return result; }
            if (now < startTime) { result.State = Phase.Before; return result; }
            int passed = (int)(now - startTime).TotalSeconds;
            int paid = Math.Min(passed, Span * 60);
            result.State = passed >= Span * 60 ? Phase.Done : Phase.Working;
            if (HasPause)
            {
                int sincePause = passed - Offset(PauseStart) * 60;
                paid -= Math.Min(Unpaid * 60, Math.Max(0, sincePause));
                if (sincePause >= 0 && sincePause < Unpaid * 60) result.State = Phase.Break;
            }
            result.Seconds = paid;
            result.Earned = PayForSeconds(paid);
            return result;
        }
        internal decimal PayForSeconds(int paid)
        {
            decimal money = Mode == Basis.Hour ? Amount * paid / 3600m : Daily * paid / (PaidMinutes * 60);
            return decimal.Round(money, 2, MidpointRounding.AwayFromZero);
        }

        internal DateTime CountFrom(DateTime shiftDay)
        {
            var begin = Since.Date;
            if (Period==TotalPeriod.Continuous) return begin;
            var boundary = new DateTime(shiftDay.Year,Period==TotalPeriod.Month ? shiftDay.Month : 1,1);
            return begin > boundary ? begin : boundary;
        }

        // Use whole weeks plus a partial week. The active shift is excluded here
        // and added only once, including when a night shift crosses midnight.
        internal int CompletedDays(DateTime shiftDay)
        {
            DateTime begin = CountFrom(shiftDay);
            int span = (shiftDay.Date - begin).Days;
            if (span <= 0) return 0;
            int n = 0;
            for (int i=0; i<Math.Min(7,span); i++)
                if (WorksOn(begin.AddDays(i))) n += span/7 + (i < span%7 ? 1 : 0);
            return n;
        }

        internal decimal TotalAt(Reading reading)
        {
            if (reading.ShiftDay < Since.Date) return 0m;
            decimal basePay = Period == TotalPeriod.Continuous ? Opening : 0m;
            return basePay + CompletedDays(reading.ShiftDay) * PayForSeconds(PaidMinutes*60) + reading.Earned;
        }
        internal static bool ParseDate(string value, out DateTime date)
        {
            return DateTime.TryParseExact(value.Trim().Replace('/','-').Replace('.','-'),
                new[] { "yyyy-M-d","yyyy-MM-dd","yyyyMMdd" }, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date);
        }

        internal static string Clock(int time)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", time / 60, time % 60);
        }
        internal static bool ParseClock(string text, bool allow24, out int minutes)
        {
            minutes = 0;
            text = text.Trim().Replace('：', ':');
            if (text.Length > 2 && !text.Contains(":")) text = text.Insert(text.Length - 2, ":");
            string[] parts = text.Split(':');
            int h = 0, m = 0;
            if (parts.Length > 2 || parts[0].Length > 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out h))
                return false;
            if (parts.Length == 2 && (parts[1].Length != 2 || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out m)))
                return false;
            if (h > 23 && !(allow24 && h == 24 && m == 0) || m >= 60) return false;
            minutes = h * 60 + m;
            return true;
        }
        internal static string Price(decimal amount, bool cents)
        {
            return decimal.Round(amount, 2, MidpointRounding.AwayFromZero)
                .ToString(cents ? "#,0.00" : "#,0.##", CultureInfo.InvariantCulture);
        }
    }

    internal static class Store
    {
        internal static string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                                       "TodayPayWidget", "settings.xml");
        internal static bool LoadFailed;
        // Resizing must never replace salary settings or turn the demo into a real plan.
        internal static string SizeFile { get { return Path.ChangeExtension(FileName, "mini.xml"); } }
        internal static int ReadSize()
        {
            try
            {
                if (File.Exists(SizeFile))
                {
                    int percent;
                    if (int.TryParse((string)XElement.Load(SizeFile).Attribute("percent"),out percent))
                        return percent;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Xml.XmlException) { }
            return 100;
        }
        internal static void WriteSize(int percent)
        {
            Save(SizeFile, new XElement("mini", new XAttribute("percent",percent)));
        }
        internal static Plan Read()
        {
            LoadFailed = false;
            if (!File.Exists(FileName)) return new Plan();
            try
            {
                var x = XElement.Load(FileName);
                var p = new Plan {
                    Mode = (Basis)(int)x.Attribute("mode"), Amount = (decimal)x.Attribute("amount"),
                    MonthDays = (decimal)x.Attribute("monthDays"), Start = (int)x.Attribute("start"),
                    End = (int)x.Attribute("end"), HasPause = (bool)x.Attribute("pause"),
                    PauseStart = (int)x.Attribute("pauseStart"), PauseEnd = (int)x.Attribute("pauseEnd"),
                    Days = (int)x.Attribute("days"), Example = false
                };
                DateTime since;
                string start = (string)x.Attribute("since");
                if (start!=null && Plan.ParseDate(start,out since)) p.Since=since;
                else p.Since=File.GetCreationTime(FileName).Date;
                p.Opening=(decimal?)x.Attribute("opening") ?? 0m;
                p.Period=(TotalPeriod)((int?)x.Attribute("totalPeriod") ?? 0);
                p.ShowTotal=(bool?)x.Attribute("showTotal") ?? true;
                int transparency;
                if (int.TryParse((string)x.Attribute("transparency"),out transparency))
                    p.Transparency=Math.Max(0,Math.Min(Plan.MaxTransparency,transparency));
                if (p.Validate() == null) return p;
            }
            catch (Exception) { }
            LoadFailed = true;
            return new Plan();
        }
        internal static void Write(Plan p)
        {
            var x = new XElement("plan",
                new XAttribute("mode", (int)p.Mode), new XAttribute("amount", p.Amount),
                new XAttribute("monthDays", p.MonthDays), new XAttribute("start", p.Start),
                new XAttribute("end", p.End), new XAttribute("pause", p.HasPause),
                new XAttribute("pauseStart", p.PauseStart), new XAttribute("pauseEnd", p.PauseEnd),
                new XAttribute("days", p.Days), new XAttribute("showTotal",p.ShowTotal),
                new XAttribute("transparency", p.Transparency),
                new XAttribute("since",p.Since.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),
                new XAttribute("opening",p.Opening),new XAttribute("totalPeriod",(int)p.Period));
            Save(FileName,x);
            LoadFailed = false;
        }
        static void Save(string file, XElement x)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + ".new";
            try
            {
                x.Save(temp);
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
