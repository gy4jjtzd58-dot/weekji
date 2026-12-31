using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;

namespace ChineseWeeklyPlanner
{
    internal static partial class LocalRules
    {
        // The parser returns individual, unsaved occurrences. The review window
        // and the eventual transaction therefore refer to exactly the same IDs.
        internal const int BatchLimit=366;
        const string PartOfDay=@"(?:凌晨|早上|早晨|上午|中午|下午|傍晚|晚上|晚间)";
        const string Duration=@"(?<n>"+Num+@")\s*(?<unit>天|周|星期|个月|月)";
        const string DayLetter=@"[一二三四五六日天1-7]";
        const string WeekWord=@"(?:周|星期|礼拜)";
        const string JoinRange=@"(?:到|至|[-~～—])";
        const string ShortDay=@"(?:今天|明天|后天|大后天)";
        const string CalendarItem=@"(?:(?:"+DayNumber+@"月)?"+DayNumber+@"[号日])";
        static readonly Regex CalendarList=new Regex(@"^(?<date>"+CalendarItem+@")(?:(?:和|及|、)?(?<date>"+CalendarItem+@"))+");
        static readonly Regex WeekPattern=new Regex(
            @"^(?<prefix>每个?|下下|下|本|这)?"+WeekWord+@"\s*(?<first>"+DayLetter+@")"+
            @"(?:(?:\s*"+JoinRange+@"\s*"+WeekWord+@"?\s*(?<last>"+DayLetter+@"))|"+
            @"(?:\s*(?:和|及|、)?\s*"+WeekWord+@"?(?<more>"+DayLetter+@")(?![0-9]*[:：点时])){0,6})");
        static readonly Regex RelativeClock=new Regex(
            @"^(?:(?:(?<hours>"+Num+@")个?(?<half>半)?|(?<half>半))小时(?:(?<mins>"+Num+@")分钟?)?|(?<mins>"+Num+@")分钟?)后(?:的)?");
        static readonly Regex DateSpan=new Regex(@"^(?<from>"+Dates+@")\s*"+JoinRange+@"\s*(?<to>"+Dates+@")");
        static readonly Regex RepeatTerm=new Regex(@"^(?:(?:持续|连续|共|重复)?"+Duration+@"|(?:共|连续|重复)?"+Num+@"次|(?:直到|截至|到|至)"+Dates+@"(?:为止)?)$");

        static string StripLead(string s)
        {
            return Regex.Replace(s.Trim(),@"^(?:帮我)?(?:记一下|添加|提醒我|安排一下|然后|再(?="+Dates+@"|"+PartOfDay+@"))\s*","");
        }

        static bool HeaderOnly(string text)
        {
            text=Regex.Replace(text,@"^从"+Dates+@"(?:开始|起)?\s*","").Trim();
            text=Regex.Replace(text,@"^(?:连续|未来|持续|接下来)"+Duration,"").Trim();
            if(text.Length==0)return true;
            var w=WeekPattern.Match(text);
            if(w.Success && w.Length==text.Length)return true;
            if(w.Success && RepeatTerm.IsMatch(text.Substring(w.Length).TrimStart('，',',')))return true;
            var list=CalendarList.Match(text);
            if(list.Success && list.Length==text.Length)return true;
            var span=DateSpan.Match(text);
            if(span.Success && span.Length==text.Length)return true;
            return Regex.IsMatch(text,@"^(?:"+Dates+PartOfDay+@"?|"+ShortDay+@"{2,4}|每隔"+Num+@"天的?|每天|每日|每个工作日)$");
        }

        // Commas and spaces inside a date or recurrence are not task separators.
        // Keep the task title intact when it contains ordinary spaces.
        static IEnumerable<string> Clauses(string group)
        {
            string pending="";
            var pieces=Regex.Split(group,@"[，,、]+|\s+(?=(?:然后|再)?(?:从|连续|每|今天|明天|后天|下周|周"+DayLetter+"|"+PartOfDay+@"))");
            foreach(var piece in pieces)
            {
                string next=StripLead(piece);
                if(next=="")continue;
                if(pending==""){pending=next;continue;}
                if(RepeatTerm.IsMatch(next) && Regex.IsMatch(pending,@"每|工作日")){
                    pending+="，"+next;
                }
                else if(HeaderOnly(pending)){
                    pending+=(WeekPattern.IsMatch(pending) && Regex.IsMatch(next,"^"+Duration) ? "，" : "")+next;
                }
                else{
                    yield return pending;
                    pending=next;
                }
            }
            if(pending!="")yield return pending;
        }

        static List<PlanItem> Problem(string input,string message)
        {
            return new List<PlanItem>{new PlanItem{Title=input,Warning=message}};
        }

        internal static List<PlanItem> Parse(string input,DateTime now)
        {
            var result=new List<PlanItem>();
            if(String.IsNullOrWhiteSpace(input))return result;
            try
            {
                List<PlanItem> previous=null;
                foreach(string group in Regex.Split(input.Trim(),@"[；;\r\n]+")){
                    bool first=true;
                    foreach(string part in Clauses(group)){
                        // A bare title after a semicolon starts a new undated task.
                        if(first && TimePrefix.Match(part).Length==0)previous=null;
                        first=false;
                        var parsed=Clause(part,now,previous);
                        if(result.Count+parsed.Count>BatchLimit)throw new InvalidOperationException();
                        result.AddRange(parsed);
                        previous=parsed;
                    }
                }
                return result;
            }
            catch(InvalidOperationException){return Problem(input,"任务过多，请缩短期限或分批添加");}
            catch(ArgumentOutOfRangeException){return Problem(input,"日期或期限无效，请核对");}
            catch(FormatException){return Problem(input,"日期或期限无效，请核对");}
        }

        static int Positive(string value)
        {
            int n=Number(value);
            if(n<=0)throw new FormatException();
            return n;
        }

        static DateTime StartDate(string token,DateTime today)
        {
            var date=Resolve(token,today);
            if(date<today && Regex.IsMatch(token,"^"+WeekWord))return date.AddDays(7);
            return date;
        }

        static DateTime EndOfTerm(DateTime start,Match term)
        {
            int n=Positive(term.Groups["n"].Value);
            switch(term.Groups["unit"].Value){
                case "天":return start.AddDays(n);
                case "周":case "星期":return start.AddDays(n*7);
                default:return start.AddMonths(n);
            }
        }

        static int DayIndex(string token)
        {
            char c=token[0];
            return c=='天'?6:Char.IsDigit(c)?c-'1':"一二三四五六日".IndexOf(c);
        }

        static List<PlanItem> OnDates(IEnumerable<DateTime> dates,PlanItem template,DateTime today,bool repeat)
        {
            var rows=new List<PlanItem>();
            string series=repeat ? template.Id : "";
            foreach(var day in dates){
                if(rows.Count>=BatchLimit)throw new InvalidOperationException();
                var item=template.Copy();
                if(rows.Count>0)item.Id=Guid.NewGuid().ToString("N");
                item.Day=day;
                item.Series=series;
                if(day<today && item.Warning=="")item.Warning="日期已过，请确认";
                rows.Add(item);
            }
            if(rows.Count==0)throw new FormatException();
            return rows;
        }

        static List<PlanItem> Inherit(string text,List<PlanItem> previous,DateTime today)
        {
            var first=previous[0];
            var time=TimePrefix.Match(text);
            PlanItem template;
            if(time.Length>0){
                if(!time.Groups["p"].Success && time.Groups["h"].Success &&
                    Number(time.Groups["h"].Value)<12 && !time.Value.Contains(":") && !time.Value.Contains("：") && first.Slot<3)
                    text=Slots[first.Slot]+text;
                template=One("今天"+text,today);
            }else{
                template=new PlanItem{Title=text,Slot=first.Slot,Clock=first.Clock,End=first.End,Deadline=first.Deadline};
            }
            return OnDates(previous.Select(i=>i.Day.Value),template,today,first.Series!="");
        }

        static List<PlanItem> Clause(string raw,DateTime now,List<PlanItem> previous)
        {
            var today=now.Date;
            string s=Regex.Replace(raw,@"^明天后台(?="+PartOfDay+@")","明天后天");
            s=Regex.Replace(s,@"(^|从|到|至|直到|截至)(?<month>"+DayNumber+@")月(?<date>"+DayNumber+@")[号日]",
                m=>m.Groups[1].Value+Positive(m.Groups["month"].Value)+"月"+Positive(m.Groups["date"].Value)+"号");
            var clock=RelativeClock.Match(s);
            if(clock.Success){
                int hours=clock.Groups["hours"].Success?Number(clock.Groups["hours"].Value):0;
                int minutes=clock.Groups["mins"].Success?Number(clock.Groups["mins"].Value):0;
                if(hours<0 || minutes<0)throw new FormatException();
                var when=now.AddMinutes(60*hours+minutes+(clock.Groups["half"].Success?30:0));
                var name=s.Substring(clock.Length).Trim();
                return new List<PlanItem>{new PlanItem{Day=when.Date,Clock=when.ToString("HH:mm",CultureInfo.InvariantCulture),
                    Slot=Period(when.Hour),Title=name,Warning=name==""?"请填写任务名称":""}};
            }
            if(previous!=null && previous.All(x=>x.Day.HasValue && x.Warning=="") &&
               !DatePrefix.IsMatch(s) && !Regex.IsMatch(s,@"^(?:从|连续|每|未来|工作日|取消|删除|改到|推迟|查询)"))
                return Inherit(s,previous,today);

            DateTime start=today;
            DateTime? end=null;
            int occurrences=0,step=1;
            bool explicitStart=false,workdays=false;
            var anchor=Regex.Match(s,@"^从(?<date>"+Dates+@")\s*(?:开始|起)?\s*");
            if(anchor.Success){
                explicitStart=true;
                start=StartDate(anchor.Groups["date"].Value,today);
                s=s.Substring(anchor.Length).TrimStart();
            }
            var leading=Regex.Match(s,@"^(?:连续|未来|持续|接下来)"+Duration);
            if(leading.Success){
                end=EndOfTerm(start,leading);
                s=s.Substring(leading.Length).TrimStart();
            }

            var span=DateSpan.Match(s);
            if(span.Success && !Regex.IsMatch(span.Groups["from"].Value,WeekWord)){
                string a=span.Groups["from"].Value,b=span.Groups["to"].Value;
                bool bare=Regex.IsMatch(a,@"^"+DayNumber+"[号日]$");
                if(bare){
                    int d=Positive(a.TrimEnd('号','日'));
                    var month=new DateTime(today.Year,today.Month,1);
                    if(d<today.Day)month=month.AddMonths(1);
                    start=new DateTime(month.Year,month.Month,d);
                }else start=StartDate(a,today);
                DateTime last;
                if(Regex.IsMatch(b,@"^"+DayNumber+"[号日]$")){
                    int d=Positive(b.TrimEnd('号','日'));
                    var month=start.AddMonths(d<start.Day?1:0);
                    last=new DateTime(month.Year,month.Month,d);
                }else{
                    last=Resolve(b,today);
                    if(last<start && Regex.IsMatch(b,@"^\d{1,2}月") && last.Month<start.Month)last=last.AddYears(1);
                }
                end=last.AddDays(1);
                s=s.Substring(span.Length).TrimStart();
            }

            var calendar=CalendarList.Match(s);
            if(calendar.Success){
                var selections=new List<DateTime>();
                DateTime month=today;
                foreach(Capture item in calendar.Groups["date"].Captures){
                    string token=item.Value;
                    if(token.Contains("月")){
                        string[] pair=token.TrimEnd('日','号').Split('月');
                        int m=Positive(pair[0]);
                        month=new DateTime(YearForMonth(m,today,false),m,Positive(pair[1]));
                    }else month=new DateTime(month.Year,month.Month,Positive(token.TrimEnd('日','号')));
                    selections.Add(month);
                }
                return OnDates(selections.Distinct(),One("今天"+s.Substring(calendar.Length).Trim(),today),today,false);
            }
            var multi=Regex.Match(s,@"^(?<day>"+ShortDay+@")(?:(?:和|及)?(?<day>"+ShortDay+@")){1,3}");
            if(multi.Success){
                var dates=multi.Groups["day"].Captures.Cast<Capture>().Select(c=>Resolve(c.Value,today)).Distinct();
                string body=Regex.Replace(s.Substring(multi.Length).Trim(),@"^(每天|每日)\s*","");
                return OnDates(dates,One("今天"+body,today),today,false);
            }

            var weekly=WeekPattern.Match(s);
            var gap=Regex.Match(s,@"^每隔(?<gap>"+Num+@")天(?:的)?");
            var cycle=Regex.Match(s,@"^(?:每天|每日|每个工作日|每工作日|工作日|每月(?<dom>"+DayNumber+@")[号日])");
            var days=new HashSet<int>();
            int monthly=0;
            if(weekly.Success){
                string prefix=weekly.Groups["prefix"].Value;
                int first=DayIndex(weekly.Groups["first"].Value);
                days.Add(first);
                foreach(Capture c in weekly.Groups["more"].Captures)days.Add(DayIndex(c.Value));
                if(weekly.Groups["last"].Success){
                    int last=DayIndex(weekly.Groups["last"].Value);
                    if(last<first)last+=7;
                    for(int k=first;k<=last;k++)days.Add(k%7);
                }
                if(!prefix.StartsWith("每") && !end.HasValue && !explicitStart){
                    if(days.Count==1)return new List<PlanItem>{One(raw,today)};
                    int offset=prefix=="下下"?2:prefix=="下"?1:0;
                    DateTime monday=GlassWeekWindow.GetMonday(today,offset);
                    var list=days.Select(k=>monday.AddDays(k)).Select(d=>prefix=="" && d<today?d.AddDays(7):d).OrderBy(d=>d);
                    string title=Regex.Replace(s.Substring(weekly.Length).Trim(),@"^(每天|每日)\s*","");
                    return OnDates(list,One("今天"+title,today),today,false);
                }
                s=s.Substring(weekly.Length).TrimStart(' ','，',',');
            }else if(gap.Success){
                step=Positive(gap.Groups["gap"].Value)+1;
                s=s.Substring(gap.Length).TrimStart();
            }else if(cycle.Success){
                workdays=cycle.Value.Contains("工作日");
                if(cycle.Groups["dom"].Success){
                    monthly=Positive(cycle.Groups["dom"].Value);
                    if(monthly>31)throw new FormatException();
                }
                s=s.Substring(cycle.Length).TrimStart();
            }else if(!end.HasValue && !explicitStart){
                if(Regex.IsMatch(raw,@"^(连续|未来|每隔)"))return Problem(raw,"日期或期限不明确，请核对");
                return new List<PlanItem>{One(s,today)};
            }else if(explicitStart && !end.HasValue){
                return OnDates(new[]{start},One("今天"+s,today),today,false);
            }

            // Accept durations before the time, after the title or as a final clause.
            var inline=Regex.Match(s,@"^(?:连续|持续|共)?"+Duration+@"(?!后)");
            if(inline.Success){
                end=EndOfTerm(start,inline);
                s=s.Substring(inline.Length).TrimStart(' ','，',',');
            }
            var tail=Regex.Match(s,@"(?:[，, ]*(?:共|连续|重复)?(?<times>"+Num+@")次|[，, ]*(?:共|连续|持续|重复)?"+Duration+
                @"|[，, ]*(?:直到|截至|到|至)(?<until>"+Dates+@")(?:为止)?)$");
            if(tail.Success){
                if(tail.Groups["times"].Success)occurrences=Positive(tail.Groups["times"].Value);
                else if(tail.Groups["until"].Success){
                    var token=tail.Groups["until"].Value;
                    var stop=StartDate(token,today);
                    if(stop<start && Regex.IsMatch(token,@"^\d{1,2}月"))stop=stop.AddYears(1);
                    end=stop.AddDays(1);
                }else end=EndOfTerm(start,tail);
                s=s.Substring(0,tail.Index).TrimEnd();
            }
            if(occurrences>BatchLimit)throw new InvalidOperationException();
            if(!end.HasValue && occurrences==0){
                if(monthly>0)occurrences=1;
                else end=start.AddMonths(1);
            }
            if(end.HasValue && end.Value<=start)throw new FormatException();
            var datesOut=new List<DateTime>();
            // Iterate from the requested start, not from the first matching weekday.
            // An explicit end is inclusive, a duration is half-open.
            for(var day=start;!end.HasValue || day<end.Value;day=day.AddDays(step)){
                if(days.Count>0 && !days.Contains(((int)day.DayOfWeek+6)%7))continue;
                if(workdays && !Schedule.Weekday(day))continue;
                if(monthly!=0 && day.Day!=monthly)continue;
                datesOut.Add(day);
                if(datesOut.Count>BatchLimit)throw new InvalidOperationException();
                if(occurrences>0 && datesOut.Count==occurrences)break;
            }
            return OnDates(datesOut,One("今天"+s,today),today,true);
        }
    }
}
