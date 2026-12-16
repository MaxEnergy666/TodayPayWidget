using System;
using System.IO;
using System.Globalization;
namespace TodayPay {
internal class Verify {
    static int count;
    static void Expect(bool ok, string why) {
        if (!ok) throw new Exception(why);
        count++;
    }
    static void Check(Plan p, string when, Phase phase, int seconds, decimal money) {
        var reading = p.At(DateTime.ParseExact("2020-12-" + when,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture));
        Console.WriteLine(when+" "+reading.State+" "+reading.Elapsed+" "+reading.Earned.ToString("F2",CultureInfo.InvariantCulture));
        Expect(reading.State==phase && reading.Seconds==seconds && reading.Earned==money, "Wrong reading at "+when);
    }
    static void WholeDay(Plan plan) {
        var day = new DateTime(2020,12,16);
        decimal previous = 0;
        for (int i=0; i<86400; i++) {
            var at = plan.At(day.AddSeconds(i));
            Expect(at.Earned>=previous && at.Earned<=plan.Amount && at.Fraction>=0 && at.Fraction<=1,"out of bounds at "+i);
            previous = at.Earned;
        }
    }
    static void Cumulative()
    {
        DateTime first=new DateTime(2020,12,15);
        var p=new Plan {Since=first};
        Expect(p.TotalAt(p.At(first.AddDays(-1).AddHours(15)))==0m,"never pay before hiring");
        Expect(p.TotalAt(p.At(first.AddHours(10)))==40m,"first day only");
        Expect(p.TotalAt(p.At(first.AddHours(18)))==320m,"first day done");
        Expect(p.TotalAt(p.At(first.AddDays(1)))==320m,"next day before shift");
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(12)))==440m,"today lunch");
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(14)))==480m,"prior day plus current");
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(18)))==640m,"two days complete");
        Expect(p.TotalAt(p.At(first.AddDays(5).AddHours(17)))==1280m,"weekend");
        Expect(p.TotalAt(p.At(first.AddDays(6).AddHours(10)))==1320m,"next Monday");
        p.Opening=54.32m;
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(14)))==534.32m,"opening balance");
        p.Period=TotalPeriod.Month;
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(14)))==480m,"month before hire excluded");
        Expect(p.TotalAt(p.At(new DateTime(2021,1,1,10,0,0)))==40m,"month boundary");
        p.Period=TotalPeriod.Year;
        Expect(p.TotalAt(p.At(new DateTime(2021,1,1)))==0m,"annual boundary");
        Expect(p.TotalAt(p.At(new DateTime(2021,2,1,9,0,0)))==6720m,"year includes Jan");
        p.Period=TotalPeriod.Continuous;
        p.Since=new DateTime(2024,2,28);
        p.Days=127;
        Expect(p.CompletedDays(new DateTime(2024,3,1))==2,"leap year");
        for(int mask=1;mask<=127;mask++)
        {
            p.Days=mask; int count=0;
            for(int shift=0;shift<100;shift++)
            {
                DateTime date=first.AddDays(shift); p.Since=first;
                Expect(p.CompletedDays(date)==count,"workday count");
                if(p.WorksOn(date)) count++;
            }
        }
        p=new Plan {Since=first, Start=1320,End=420,PauseStart=120,PauseEnd=180};
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(2)))==160m,"overnight partial");
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(8)))==320m,"overnight done");
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(23)))==360m,"second overnight");
        p=new Plan {Since=first,Mode=Basis.Hour,Amount=15.5m};
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(10)))==139.5m,"hourly");
        p.Mode=Basis.Month; p.Amount=7040m;
        Expect(p.TotalAt(p.At(first.AddDays(1).AddHours(10)))==360m,"monthly");
        p.Period=TotalPeriod.Year; p.Opening=125.67m; p.ShowTotal=false; p.Transparency=35;
        Store.Write(p);
        var again=Store.Read();
        Expect(again.Period==p.Period && !again.ShowTotal && again.Since==p.Since && again.Opening==p.Opening,"restore cumulative settings");
        var old=System.Xml.Linq.XElement.Load(Store.FileName);
        Expect(again.Transparency==35 && Plan.OpacityAt(again.Transparency)==.65,"restore transparency");
        old.SetAttributeValue("transparency","oops"); old.Save(Store.FileName);
        Expect(Store.Read().Transparency==0 && Store.Read().Amount==p.Amount && !Store.LoadFailed,"invalid transparency");
        old.SetAttributeValue("transparency","115"); old.Save(Store.FileName);
        Expect(Store.Read().Transparency==90 && Plan.OpacityAt(90)==.1,"limit transparency");
        foreach (var key in new [] {"totalPeriod","showTotal","since","opening","transparency"}) old.Attribute(key).Remove();
        old.Save(Store.FileName);
        var legacy=Store.Read();
        Expect(legacy.Transparency==0 && Plan.OpacityAt(legacy.Transparency)==1.0,"fully opaque by default");
        Expect(!legacy.Example && legacy.Amount==p.Amount && legacy.ShowTotal && legacy.Opening==0,"legacy settings");
        Console.WriteLine("PASS hire day, yesterday, today, weekend, resets, all weekday patterns, overnight, rates and persistence");
    }
    public static int Main() {
        try {
            Store.FileName=Path.GetFullPath("verify-test-settings.xml");
            Cumulative();
            var p=new Plan();
            Expect(p.Validate()==null && p.PaidMinutes==480 && p.Hourly==40m,"example");
            Check(p,"16 08:59:59", Phase.Before,0,0);
            Check(p,"16 09:00:00", Phase.Working,0,0);
            Check(p,"16 09:00:01", Phase.Working,1,0.01m);
            Check(p,"16 11:59:59", Phase.Working,10799,119.99m);
            Check(p,"16 12:00:00", Phase.Break,10800,120);
            Check(p,"16 12:59:59", Phase.Break,10800,120);
            Check(p,"16 13:00:00", Phase.Working,10800,120);
            Check(p,"16 14:00:00", Phase.Working,14400,160);
            Check(p,"16 17:59:59", Phase.Working,28799,319.99m);
            Check(p,"16 18:00:00", Phase.Done,28800,320);
            Check(p,"16 23:59:59", Phase.Done,28800,320);
            Check(p,"17 00:00:00", Phase.Before,0,0);
            Check(p,"19 10:59:00", Phase.Off,0,0);
            Check(p,"20 10:59:00", Phase.Off,0,0);
            Check(p,"21 10:00:00", Phase.Working,3600,40);
            WholeDay(p);
            p.Mode=Basis.Hour; p.Amount=46.55m;
            Check(p,"16 13:00:00",Phase.Working,10800,139.65m);
            p.HasPause=false;
            Check(p,"16 18:00:00",Phase.Done,32400,418.95m);
            p.Mode=Basis.Month; p.Amount=8888; p.MonthDays=22;
            Check(p,"16 18:00:00",Phase.Done,32400,404m);
            p=new Plan {Start=1320, End=420, PauseStart=120, PauseEnd=180};
            Expect(p.Validate()==null, "night");
            Check(p,"19 02:18:30",Phase.Break,14400,160);
            Check(p,"19 06:00:00",Phase.Working,25200,280);
            Check(p,"19 07:00:00",Phase.Done,28800,320);
            Check(p,"19 22:00:00",Phase.Off,0,0);
            p.PauseStart=1319;
            Expect(p.Validate()!=null,"invalid break");
            int t;
            Expect(Plan.ParseClock("9：05",false,out t)&&t==545,"zh clock");
            Expect(Plan.ParseClock("2100",false,out t)&&t==1260,"short clock");
            Expect(Plan.ParseClock("24:00",true,out t)&&t==1440,"midnight");
            Expect(!Plan.ParseClock("24:01",true,out t)&& !Plan.ParseClock("22:65",false,out t),"invalid clock");
            Expect(new Plan {Start=600,End=600}.Validate()!=null && new Plan {Days=0}.Validate()!=null && new Plan {Amount=-1}.Validate()!=null,"validation");
            p = new Plan {Amount=123.45m,Days=33};
            Store.Write(p);
            Expect(!Store.Read().Example && Store.Read().Amount==123.45m && Store.Read().Days==33,"settings");
            p.Amount=384.56m;
            Store.Write(p); Expect(Store.Read().Amount==384.56m,"replace");
            File.WriteAllText(Store.FileName, "broken");
            Expect(Store.Read().Example && Store.LoadFailed,"corrupted");
            Console.WriteLine("PASS "+count); return 0;
        } catch (Exception ex) { Console.WriteLine(ex); return 1; }
        finally { if (File.Exists(Store.FileName)) File.Delete(Store.FileName); }
    }
}
}
