using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ChineseWeeklyPlanner
{
    internal sealed class PlanItem
    {
        internal string Id = Guid.NewGuid().ToString("N");
        internal string Title = "";
        internal DateTime? Day;
        internal int Slot = 3; // no time specified
        internal string Clock = "";
        internal bool Done, Deadline;
        internal string End="", Series="";
        internal int Rank=-1, Repeat, Count=8;
        internal DateTime? Alternative;
        internal string Warning = "";
        internal string MorningChoice, AfternoonChoice;
        internal PlanItem Copy() { return (PlanItem)MemberwiseClone(); }
        internal string When
        {
            get { return !Day.HasValue ? "待办" : Day.Value.ToString("M月d日 ddd", CultureInfo.GetCultureInfo("zh-CN")) +
                " " + (Clock.Length > 0 ? Clock+(End==""?"":"–"+End) : LocalRules.Slots[Slot])+
                (Deadline?" 截止":"")+(Repeat>0?" · "+Schedule.Labels[Repeat]:Series!=""?" · 重复":""); }
        }
        internal PlanItem Later()
        {
            PlanItem copy = Copy();
            copy.Rank=-1;
            copy.Day = (Day ?? DateTime.Today).AddDays(1);
            return copy;
        }
        internal void Check()
        {
            if (Rank < -1 || (!Day.HasValue && Deadline) ||
                (End!="" && (Clock=="" || !Regex.IsMatch(End,@"^(?:[01][0-9]|2[0-3]):[0-5][0-9]$") || String.CompareOrdinal(Clock,End)>=0)) ||
                String.IsNullOrWhiteSpace(Title) || Slot < 0 || Slot > 3 || Warning.Length > 0 ||
                (!Day.HasValue && (Clock.Length > 0 || Slot != 3)) ||
                (Day.HasValue && (Day.Value.Year < 1900 || Day.Value.Year > 9998)) ||
                (Clock.Length > 0 && (!Regex.IsMatch(Clock, @"^(?:[01][0-9]|2[0-3]):[0-5][0-9]$") ||
                    Slot != LocalRules.Period(Int32.Parse(Clock.Substring(0,2))))))
                throw new InvalidDataException("请检查任务名称、日期和时间。");
        }
    }

    internal sealed class TaskBook
    {
        readonly string path;
        string original;
        internal List<PlanItem> Items = new List<PlanItem>();
        internal string Error;
        internal TaskBook(string root)
        {
            path = Path.Combine(root, "tasks.xml");
            try
            {
                original = Program.ReadText(path);
                if (!File.Exists(path)) return;
                XElement doc = XElement.Parse(original);
                if (doc.Name != "tasks" || (string)doc.Attribute("version") != "1") throw new InvalidDataException();
                var loaded = new List<PlanItem>();
                var ids = new HashSet<string>();
                foreach (var x in doc.Elements())
                {
                    string date = x.Attribute("date").Value;
                    var item = new PlanItem { Id=x.Attribute("id").Value, Title=x.Value, Done=(bool)x.Attribute("done"),
                        Day=date=="" ? (DateTime?)null : DateTime.ParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture),
                        End=(string)x.Attribute("end")??"", Deadline=(bool?)x.Attribute("deadline")??false,
                        Series=(string)x.Attribute("series")??"", Rank=(int?)x.Attribute("rank")??-1,
                        Slot=(int)x.Attribute("slot"), Clock=x.Attribute("time").Value };
                    if (x.Name!="task" || !ids.Add(item.Id) || x.HasElements) throw new InvalidDataException();
                    item.Check();
                    loaded.Add(item);
                }
                Items = loaded;
            }
            catch (Exception ex) { Error="任务文件读取失败，已停止写入。请检查 Data/tasks.xml 和备份。\n"+ex.Message; }
        }
        internal void Commit(IEnumerable<PlanItem> edits, string remove, HashSet<string> removed=null)
        {
            if (Error != null) throw new IOException(Error);
            var next = Items.Where(i=>i.Id != remove && (removed==null || !removed.Contains(i.Id))).ToList();
            foreach (var item in edits)
            {
                item.Check();
                int index=next.FindIndex(i=>i.Id==item.Id);
                if(index<0) next.Add(item.Copy()); else next[index]=item.Copy();
            }
            var doc = new XElement("tasks", new XAttribute("version",1), next.Select(i=>new XElement("task",
                new XAttribute("id",i.Id),new XAttribute("date",i.Day.HasValue ? i.Day.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture) : ""),
                new XAttribute("slot",i.Slot),new XAttribute("time",i.Clock),new XAttribute("done",i.Done),
                i.End==""?null:new XAttribute("end",i.End),i.Deadline?new XAttribute("deadline",true):null,
                i.Series==""?null:new XAttribute("series",i.Series),i.Rank<0?null:new XAttribute("rank",i.Rank),i.Title)));
            if (Program.ReadText(path)!=original) throw new IOException("任务文件已在外部更改，请重新启动后再试。");
            string data=doc.ToString();
            if (original.Length>0) Program.WriteAtomic(path+".bak",original);
            Program.WriteAtomic(path,data);
            original=data;
            Items=next;
        }
    }

    internal static class LocalRules
    {
        internal static readonly string[] Slots={"上午","下午","晚上","不指定时段"};
        internal static int Period(int h) { return h<12 ? 0 : h<18 ? 1 : 2; }
        // A short date may include the year. Avoid partial matches on versions such as 1.2.3.
        internal const string CalendarDate=@"(?:(?:[0-9]{4}年)?[0-9]{1,2}月[0-9]{1,2}[日号]?|(?:[0-9]{4}[-/.．])[0-9]{1,2}[-/.．][0-9]{1,2}[日号]?|[0-9]{1,2}[-/.．][0-9]{1,2}[日号]?)(?![0-9]|[.．/-][0-9])";
        const string DayNumber=@"(?:[0-9]{1,2}|[一二两三四五六七八九十]{1,3})";
        const string RelativeMonth=@"(?:这个月|这月|本月|下下个月|下下月|下个月|下月|上个月|上月)";
        const string MonthDay=@"(?:"+RelativeMonth+@"[ \t]*(?:底|末|"+DayNumber+@"[日号]?)|"+DayNumber+@"[日号])";
        const string Dates=@"(?:大后天|后天|今天|今日|明天|明日|明早|明晚|今晚|今早|月底|[零一二两三四五六七八九十\d]{1,3}天后|(?:下下|下|本|这)?(?:周|星期|礼拜)[一二三四五六日天1-7]|"+CalendarDate+"|"+MonthDay+")";
        const string Num=@"[零〇一二两三四五六七八九十\d]{1,3}";
        static readonly Regex DatePrefix=new Regex("^"+Dates);
        static readonly Regex TimePrefix=new Regex(@"^(?<p>凌晨|早上|早晨|上午|中午|下午|傍晚|晚上|晚间|晚(?=[0-9一二三四五六七八九十]))?\s*(?:(?<h>"+Num+@")(?:(?:点|时)(?<m>半|一刻|三刻|"+Num+@"分?)?|[:：](?<m>\d{1,3})))?");
        // Normalize dotted clocks only after a date has already been resolved.
        static string DottedTime(string value)
        {
            return Regex.Replace(value,@"^((?:凌晨|早上|早晨|上午|中午|下午|傍晚|晚上|晚间|晚)?\s*[0-9]{1,2})[.．](?=[0-9]{2}(?![0-9.．]))","$1:");
        }
        static int Number(string s)
        {
            int n;
            if (Int32.TryParse(s,out n)) return n;
            s=s.Replace("两","二").Replace("〇","零");
            const string digits="零一二三四五六七八九";
            int ten=s.IndexOf('十');
            if (ten<0) return s.Length==1 ? digits.IndexOf(s) : -1;
            if (ten>1 || s.Length-ten>2) return -1;
            int a=ten==0 ? 1 : digits.IndexOf(s[0]);
            int b=ten==s.Length-1 ? 0 : digits.IndexOf(s[ten+1]);
            return a<1 || b<0 ? -1 : a*10+b;
        }
        internal static int YearForMonth(int month, DateTime today, bool includeRecent)
        {
            // Near New Year, plan ahead into Q1. Notes can also contain last December's history.
            if (today.Month >= 10 && month <= 3) return today.Year + 1;
            if (includeRecent && today.Month <= 3 && month >= 10) return today.Year - 1;
            return today.Year;
        }

        static DateTime Resolve(string s,DateTime today)
        {
            var md=Regex.Match(s,"^(?<month>"+RelativeMonth+@")?[ \t]*(?<day>"+DayNumber+@"|底|末)[日号]?$");
            if (md.Success) {
                string month=md.Groups["month"].Value, day=md.Groups["day"].Value;
                int delta=month.StartsWith("下下") ? 2 : month.StartsWith("下") ? 1 : month.StartsWith("上") ? -1 : 0;
                DateTime start=new DateTime(today.Year,today.Month,1).AddMonths(delta);
                int n=day=="底" || day=="末" ? DateTime.DaysInMonth(start.Year,start.Month) : Number(day);
                return new DateTime(start.Year,start.Month,n);
            }
            if (s=="月底") return new DateTime(today.Year,today.Month,DateTime.DaysInMonth(today.Year,today.Month));
            if (s.EndsWith("天后")) {
                int n=Number(s.Substring(0,s.Length-2));
                if (n<0) throw new FormatException();
                return today.AddDays(n);
            }
            if (s.StartsWith("今")) return today;
            if (s=="明天" || s=="明日" || s=="明早" || s=="明晚") return today.AddDays(1);
            if (s=="后天" || s=="大后天") return today.AddDays(s.Length);
            if (Regex.IsMatch(s,"周|星期|礼拜"))
            {
                char last=s[s.Length-1];
                int day="一二三四五六日".IndexOf(last);
                if (day<0) day=last=='天' ? 6 : last-'1';
                return GlassWeekWindow.GetMonday(today,s.StartsWith("下下") ? 2 : s.StartsWith("下") ? 1 : 0).AddDays(day);
            }
            var d=Regex.Matches(s,@"\d+").Cast<Match>().Select(m=>Int32.Parse(m.Value)).ToArray();
            int calendarMonth=d[d.Length-2];
            return new DateTime(d.Length==3?d[0]:YearForMonth(calendarMonth,today,false),calendarMonth,d[d.Length-1]);
        }
        internal static List<PlanItem> Parse(string input,DateTime today)
        {
            var parts=Regex.Split(input.Trim(),@"[；;\r\n]+|[，,、]\s*(?=(?:然后|再)?(?:每天|每日|每周|每月|每个工作日|工作日|"+Dates+"))");
            return parts.Where(p=>!String.IsNullOrWhiteSpace(p)).Select(p=>One(p.Trim(),today.Date)).ToList();
        }
        static PlanItem One(string raw,DateTime today)
        {
            var i=new PlanItem { Title=raw };
            string s=Regex.Replace(raw,@"^(?:帮我)?(?:记一下|添加|提醒我|安排一下|然后|再(?="+Dates+@"))\s*","");
            var repeat=Regex.Match(s,@"^(每天|每日|每个工作日|每工作日|工作日|每(?:个)?(?:周|星期|礼拜)(?<dow>[一二三四五六日天1-7])|每月(?<n>"+DayNumber+@")[日号])");
            if(repeat.Success){
                i.Day=today;
                if(repeat.Groups["dow"].Success){
                    i.Repeat=3;
                    i.Day=Resolve("周"+repeat.Groups["dow"].Value,today);
                    if(i.Day<today)i.Day=i.Day.Value.AddDays(7);
                }else if(repeat.Groups["n"].Success){
                    int n=Number(repeat.Groups["n"].Value);
                    if(n<1||n>31){i.Warning="日期无效，请重新选择";return i;}
                    i.Repeat=4;
                    var start=new DateTime(today.Year,today.Month,1);
                    while(DateTime.DaysInMonth(start.Year,start.Month)<n || start.AddDays(n-1)<today)start=start.AddMonths(1);
                    i.Day=start.AddDays(n-1);
                }else if(repeat.Value.Contains("工作")){
                    i.Repeat=2;
                    while(!Schedule.Weekday(i.Day.Value))i.Day=i.Day.Value.AddDays(1);
                }else i.Repeat=1;
                s=s.Substring(repeat.Length).TrimStart();
                var count=Regex.Match(s,@"(?:[，, ]*(?:共|连续|重复)(?<n>"+Num+@")次)$");
                if(count.Success){
                    i.Count=Number(count.Groups["n"].Value);
                    s=s.Substring(0,count.Index).TrimEnd();
                }
            }
            if (Regex.IsMatch(s,@"^(删除|取消|改到|推迟|每|查询|把.+改到)")) {
                i.Warning="仅支持新增，请确认内容"; return i;
            }
            // A bare weekday in an upcoming plan means its next occurrence. Explicit 本周 remains literal.
            Match date=DatePrefix.Match(s);
            if (date.Success && i.Repeat==0) {
                try { i.Day=Resolve(date.Value,today);
                    if(i.Day<today && Regex.IsMatch(date.Value,@"^(周|星期|礼拜)"))i.Day=i.Day.Value.AddDays(7);
                }
                catch (ArgumentOutOfRangeException) { i.Warning="日期无效，请重新选择"; return i; }
                catch (FormatException) { i.Warning="日期无效，请重新选择"; return i; }
                s=s.Substring(date.Length).TrimStart(' ','\t','，',',','：',':');
                if (date.Value.EndsWith("早")) s="早上"+s;
                if (date.Value.EndsWith("晚")) s="晚上"+s;
                var choice=Regex.Match(s,@"^(?:或者|或是|或|还是)\s*(?<other>"+Dates+@")");
                if(choice.Success){
                    try{
                        string other=choice.Groups["other"].Value;
                        i.Alternative=Resolve(other,today);
                        if(i.Alternative<today && Regex.IsMatch(other,@"^(周|星期|礼拜)"))i.Alternative=i.Alternative.Value.AddDays(7);
                    }
                    catch(ArgumentException){i.Warning="备选日期无效，请核对";return i;}
                    catch(FormatException){i.Warning="备选日期无效，请核对";return i;}
                    s=s.Substring(choice.Length).TrimStart();
                    i.Warning="请选择其中一个日期";
                }
                if (i.Day<today && !choice.Success) i.Warning="日期已过，请确认";
            }
            else if (i.Repeat==0 && Regex.IsMatch(s,@"^(周|星期|下周|过几天|下个月|下星期|下礼拜|本周|本月|这个月|下月|这月)|"+Dates)) {
                i.Warning="日期不明确，请手动选择"; return i;
            }
            if(i.Day.HasValue && Regex.IsMatch(s,@"^(之前|以前|前(?!往|台|端|期|进)|截止)")){
                i.Deadline=true;s=Regex.Replace(s,@"^(之前|以前|前(?!往|台|端|期|进)|截止)\s*","");
            }
            if(i.Day.HasValue)s=DottedTime(s);
            var t=TimePrefix.Match(s);
            string p=t.Groups["p"].Value, h=t.Groups["h"].Value, m=t.Groups["m"].Value.TrimEnd('分');
            if (t.Length>0) {
                if (!i.Day.HasValue) { i.Warning="请补充日期"; return i; }
                if (h=="") i.Slot=Regex.IsMatch(p,"晚") ? 2 : p=="中午"||p=="下午" ? 1 : 0;
                else {
                    int hour=Number(h), minute=m==""?0:m=="半"?30:m=="一刻"?15:m=="三刻"?45:Number(m);
                    bool pm=Regex.IsMatch(p,"下午|晚");
                    if (hour<0 || hour>23 || minute<0 || minute>59 ||
                        (Regex.IsMatch(p,"早|上午|凌晨") && hour>12) || (pm && hour==0)) {
                        i.Warning="时间无效，请修改"; return i;
                    }
                    if ((hour==12 && (pm || p=="上午" || p=="早上")) || (p=="中午" && (hour>14 || (hour>5 && hour<11)))) {
                        i.Warning="时段与时间可能不符，请确认";return i;
                    }
                    if (p=="" && hour>0 && hour<12 && !t.Value.Contains(":") && !t.Value.Contains("：")) {
                        i.Warning="请选择时间，也可保留为不指定时段的任务";
                        i.MorningChoice=String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}",hour,minute);
                        i.AfternoonChoice=String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}",hour+12,minute);
                        i.Title=s.Substring(t.Length).Trim();
                        return i;
                    }
                    if ((pm || p=="中午" && hour<=5) && hour<12) hour+=12;
                    if (hour==12 && p=="凌晨") hour=0;
                    i.Clock=String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}",hour,minute);
                    i.Slot=Period(hour);
                }
                s=s.Substring(t.Length).TrimStart();
                if(i.Clock!="" && Regex.IsMatch(s,@"^(到|至|[-~～—])")){
                    string rest=DottedTime(s.Substring(1).TrimStart());
                    var end=TimePrefix.Match(rest);
                    if(end.Groups["h"].Success){
                        string prefix=end.Groups["p"].Value=="" 
                            && Number(end.Groups["h"].Value)<12 && (p=="下午"||p=="晚上"||p=="晚间"||p=="傍晚"||p=="上午"||p=="早上"||p=="早晨") ? p : "";
                        var last=One("今天"+prefix+end.Value+"结束",today);
                        if(last.Warning!="" || last.Clock=="" || String.CompareOrdinal(last.Clock,i.Clock)<=0){
                            i.Warning="请确认结束时间，需晚于开始时间且在同一天";return i;
                        }
                        i.End=last.Clock;s=rest.Substring(end.Length).TrimStart();
                    }
                }
                if(Regex.IsMatch(s,@"^(之前|以前|前(?!往|台|端|期|进)|截止)")){
                    i.Deadline=true;s=Regex.Replace(s,@"^(之前|以前|前(?!往|台|端|期|进)|截止)\s*","");
                }
            }
            if (Regex.IsMatch(s,@"[，,、](?:早上|上午|中午|下午|晚上)|^(?:至|到|[-~～])\s*[0-9一二三四五六七八九十]|"+Dates)) {
                i.Warning="请分开输入多段安排"; return i;
            }
            i.Title=s.TrimStart(' ','，',',','：',':');
            if(i.Repeat>0 && i.Warning=="")i.Warning=Schedule.Labels[i.Repeat]+" · 共 "+i.Count+" 次，请核对";
            if (i.Title=="") i.Warning="请填写任务名称";
            return i;
        }
    }
}
