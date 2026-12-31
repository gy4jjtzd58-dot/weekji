using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace ChineseWeeklyPlanner
{
    internal static class Schedule
    {
        internal static readonly string[] Labels={"不重复","每天","工作日","每周","每月"};
        internal static bool Weekday(DateTime day) {return day.DayOfWeek!=DayOfWeek.Saturday && day.DayOfWeek!=DayOfWeek.Sunday;}

        // Each occurrence owns an ID. Deleting one can never cause it to be regenerated.
        internal static List<PlanItem> Expand(PlanItem seed)
        {
            if(seed.Repeat==0)return new List<PlanItem>{seed};
            if(!seed.Day.HasValue || seed.Repeat<1 || seed.Repeat>4 || seed.Count<2 || seed.Count>99)
                throw new InvalidDataException("重复任务需要开始日期和 2 至 99 次的总次数。");
            var items=new List<PlanItem>();
            DateTime first=seed.Day.Value, day=first;
            if(seed.Repeat==2 && !Weekday(first))throw new InvalidDataException("请将工作日任务的首日设在周一至周五。");
            int months=0;
            while(items.Count<seed.Count){
                if(items.Count>0){
                    if(seed.Repeat==4){
                        do { day=first.AddMonths(++months); } while(day.Day!=first.Day);
                    }else{
                        day=day.AddDays(seed.Repeat==3?7:1);
                        if(seed.Repeat==2)while(!Weekday(day))day=day.AddDays(1);
                    }
                }
                var i=seed.Copy();
                if(items.Count>0){i.Id=Guid.NewGuid().ToString("N");i.Done=false;i.Rank=-1;}
                i.Series=seed.Id;i.Day=day;i.Repeat=0;
                i.Check();items.Add(i);
            }
            return items;
        }

        internal static IEnumerable<PlanItem> Ordered(IEnumerable<PlanItem> items)
        {
            return items.OrderBy(i=>i.Rank<0?Int32.MaxValue:i.Rank)
                .ThenBy(i=>i.Clock=="").ThenBy(i=>i.Clock,StringComparer.Ordinal);
        }
        internal static List<PlanItem> Arrange(IEnumerable<PlanItem> all,PlanItem moved,int index)
        {
            var peers=Ordered(all.Where(i=>i.Day==moved.Day && i.Slot==moved.Slot && i.Id!=moved.Id)).Select(i=>i.Copy()).ToList();
            if(index<0 && peers.All(i=>i.Rank<0)){
                var automatic=moved.Copy();automatic.Rank=-1;
                return new List<PlanItem>{automatic};
            }
            peers.Insert(index<0?peers.Count:Math.Min(index,peers.Count),moved.Copy());
            for(int j=0;j<peers.Count;j++)peers[j].Rank=j;
            return peers;
        }
        internal static bool Overlap(PlanItem a,PlanItem b)
        {
            if(!a.Day.HasValue || a.Day!=b.Day || a.Clock=="" || b.Clock=="" || a.Done || b.Done)return false;
            int cmp=String.CompareOrdinal(a.Clock,b.Clock);
            return cmp==0 || (cmp<0 ? String.CompareOrdinal(a.End,b.Clock)>0 : String.CompareOrdinal(b.End,a.Clock)>0);
        }

        internal static void Tests(string root,DateTime today,Action<bool,string> check)
        {
            Func<string,PlanItem> parse=s=>LocalRules.Parse(s,today).Single();
            check(LocalRules.Parse("每周二下午三点组会，共六次",today).Count==6,"count");
            check(parse("周一交作业").Day==today.AddDays(3),"next bare weekday");
            check(parse("明天上午9点到11点上课").End=="11:00","morning range");
            check(parse("明天下午2:30至4:30上课").End=="16:30","colon range");
            check(parse("明天下午三点前交论文").Deadline,"timed deadline");
            check(parse("明天前往车站").Title=="前往车站","not deadline");
            var weekly=LocalRules.Parse("每周二下午三点组会",today);
            check(weekly.Count==4 && weekly.All(x=>x.Clock=="15:00" && x.Title=="组会") && weekly[0].Day==today.AddDays(4),"weekly");
            var t=new PlanItem{Day=today.AddDays(4),Clock="15:00",Title="组会",Slot=1,Repeat=3,Count=8};
            var series=Expand(t);
            check(series.Count==8 && series[7].Day==t.Day.Value.AddDays(49) && series.Select(i=>i.Id).Distinct().Count()==8,"weekly instances");
            var daily=LocalRules.Parse("每天晚上十点背单词",today);
            check(daily.Count==31 && daily[2].Day==today.AddDays(2),"daily");
            var weekday=LocalRules.Parse("每个工作日上午九点上班",today);
            check(weekday[1].Day==today.AddDays(3),"weekday");
            var month=LocalRules.Parse("每月31号交账单，共三次",today);
            check(month[2].Day==new DateTime(2027,3,31),"skip short months");
            var due=parse("周五之前完成作业");
            check(due.Deadline && due.Day==today && due.Title=="完成作业","deadline");
            var alt=parse("后天或者周五去医院");
            check(alt.Day==today.AddDays(2)&&alt.Alternative==today && alt.Warning!=""&&alt.Title=="去医院","choice");
            var range=parse("明天下午2点到4点上课");
            check(range.Clock=="14:00" && range.End=="16:00" && range.Title=="上课" && range.Warning=="","range");
            check(Overlap(range,parse("明天15:30面试"))&&!Overlap(range,parse("明天16:00面试")),"overlap boundaries");
            check(parse("明天15:00-14:00开会").Warning!="","reversed");
            var dir=Path.Combine(root,"schedule-tests");
            var book=new TaskBook(dir);
            book.Commit(series.Concat(new[]{range,due}),null);
            var a=series[0].Copy();a.Done=true;book.Commit(new[]{a},series[1].Id);
            book=new TaskBook(dir);
            check(book.Items.Count==9 && book.Items.Count(i=>i.Done)==1 && book.Items.Count(i=>i.Series==t.Id)==7,"independent occurrences");
            check(book.Items.Any(i=>i.End=="16:00") && book.Items.Any(i=>i.Deadline),"metadata");
            var late=parse("明天18:00买菜");var early=parse("明天14:15买菜");
            check(Ordered(new[]{late,range,early}).First().Id==range.Id,"time order");
            book.Commit(Arrange(book.Items,early,0),null);
            check(Ordered(new TaskBook(dir).Items.Where(i=>i.Day==range.Day)).First().Id==early.Id,"manual order");
            check(Arrange(book.Items,early.Later(),-1).Single().Rank==-1,"reset on move");
        }
    }
}
