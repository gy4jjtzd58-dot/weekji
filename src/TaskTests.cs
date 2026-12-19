using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace ChineseWeeklyPlanner
{
    internal static class TaskTests
    {
        static int checks;
        static void Assert(bool ok,string test) {
            if(!ok)throw new Exception("Task test failed: "+test);
            checks++;
        }
        internal static void Run(string root)
        {
            var today=new DateTime(2026,12,18);
            var batch=LocalRules.Parse("帮我记一下明天下午三点面试，周五晚上七点聚餐；下周一上午交作业；买洗衣液",today);
            Assert(batch.Count==4,"batch");
            var first=batch[0];
            Assert(first.Day==today.AddDays(1)&&first.Clock=="15:00"&&first.Slot==1&&first.Title=="面试","pm");
            Assert(batch[1].Day==today&&batch[1].Clock=="19:00","friday");
            Assert(batch[2].Day==today.AddDays(3)&&batch[2].Clock==""&&batch[2].Slot==0,"morning");
            Assert(batch[3].Day==null&&batch[3].Title=="买洗衣液","inbox");
            Assert(LocalRules.Parse("今晚八点半看书",today)[0].Clock=="20:30","half");
            Assert(LocalRules.Parse("三天后上午十点一刻出发",today)[0].Clock=="10:15","quarter");
            Assert(LocalRules.Parse("月底开会",today)[0].Day==new DateTime(2026,12,31),"month end");
            Assert(LocalRules.Parse("明早读书",today)[0].Slot==0,"early");
            Assert(LocalRules.Parse("2028-02-29 09:05 开会",today)[0].Clock=="09:05","leap");
            Assert(LocalRules.Parse("下周一开学",new DateTime(2026,12,31))[0].Day==new DateTime(2027,1,4),"year");
            foreach(string s in new[]{"本周一开会","明天三点面试","周八聚餐","2月30日上课","今天25:00开会","明天13:61吃饭","过几天读书","明天","取消会议","下午三点面试"})
                Assert(LocalRules.Parse(s,today)[0].Warning!="",s);
            var unclear=LocalRules.Parse("明天三点看书",today)[0];
            Assert(unclear.Title=="看书" && unclear.MorningChoice=="03:00" && unclear.AfternoonChoice=="15:00","choices");
            Assert(LocalRules.Parse("明天上午开会，下午聚餐",today)[0].Warning!="","two slots");
            Assert(LocalRules.Parse("下下周日19:20健身",today)[0].Day==new DateTime(2027,1,3),"two weeks");
            Assert(LocalRules.Parse("明天中午十二点吃饭",today)[0].Slot==1,"noon");
            Assert(LocalRules.Parse("今天18:00跑步",today)[0].Slot==2,"evening");
            foreach(var sample in new[]{"这个月25号晚上聚会","本月二十五日晚上聚会","这月25日晚上聚会","25号晚上聚会","12.25晚上聚会","12月25号 晚上聚会","12/25晚上聚会","这个月 25号晚上聚会"}) {
                var party=LocalRules.Parse(sample,today)[0];
                Assert(party.Day==new DateTime(2026,12,25)&&party.Slot==2&&party.Title=="聚会"&&party.Clock==""&&party.Warning=="",sample);
            }
            var nextMonth=LocalRules.Parse("下个月1号上午十点组会",today)[0];
            Assert(nextMonth.Day==new DateTime(2027,1,1)&&nextMonth.Clock=="10:00"&&nextMonth.Title=="组会","next month");
            Assert(LocalRules.Parse("本月17号开会",today)[0].Warning!="","passed day");
            Assert(LocalRules.Parse("下月31号开会",new DateTime(2026,1,31))[0].Warning!="","invalid day");
            Assert(LocalRules.Parse("下个月底开会",new DateTime(2028,1,31))[0].Day==new DateTime(2028,2,29),"month end leap");
            Assert(LocalRules.Parse("这个月25号晚上聚会，下个月2号交作业",today).Count==2,"relative batch");
            foreach(string s in new[]{"12.2","1.1开会","  12.25 下午","12月2日吃饭","2024-02-29","2/29","01.01","12．2"})
                Assert(QuickNotesPanel.IsDatedNote(s),s);
            foreach(string s in new[]{"在12.2开会","2.30","0.1","13.1","1.2.3","2025/02/29","12.222","明天开会","1."})
                Assert(!QuickNotesPanel.IsDatedNote(s),s);
            var dir=Path.Combine(root,"scratch");
            var book=new TaskBook(dir);
            book.Commit(batch,null);
            var changed=first.Later().Later();
            changed.Done=true;changed.Title="复试 <&> 你好";
            book.Commit(new[]{changed},batch[1].Id);
            var after=new TaskBook(dir);
            var x=after.Items.Single(i=>i.Id==first.Id);
            Assert(after.Items.Count==3 && x.Done && x.Day==today.AddDays(3) && x.Clock=="15:00" && x.Title==changed.Title,"persist");
            Assert(after.Items.Any(i=>i.Day==null),"pending");
            Assert(File.Exists(Path.Combine(dir,"tasks.xml.bak")),"backup");
            string file=Path.Combine(dir,"tasks.xml");
            File.WriteAllText(file,"invalid");
            try {after.Commit(batch,null);throw new Exception("stale write");}catch(IOException){}
            Assert(new TaskBook(dir).Error!=null && File.ReadAllText(file)=="invalid","bad file");
            var tests=new TaskBook(Path.Combine(root,"delete-check"));
            var a=new PlanItem{Title="同名",Day=today,Done=true};
            var b=new PlanItem{Title="同名",Day=today};
            var c=new PlanItem{Title="待办"};
            tests.Commit(new[]{a,b,c},null);
            tests.Commit(new PlanItem[0],a.Id);
            var read=new TaskBook(Path.Combine(root,"delete-check"));
            Assert(read.Items.Count==2 && !read.Items.Any(i=>i.Id==a.Id) && read.Items.Any(i=>i.Id==b.Id),"delete by id");
            read.Commit(new PlanItem[0],c.Id);
            Assert(new TaskBook(Path.Combine(root,"delete-check")).Items.Single().Id==b.Id,"delete undated");
            read.Commit(new PlanItem[0],b.Id);
            var empty=new TaskBook(Path.Combine(root,"delete-check"));
            Assert(empty.Items.Count==0 && empty.Error==null,"delete final item and reopen");
            Program.WriteAtomic(Path.Combine(root,"appearance.ini"),"[Week]\nGlassLight=99\nBackgroundOpacity=0.03\n");
            var prefs=AppearanceSettings.Load(root);
            Assert(Math.Abs(prefs.Week.BackgroundOpacity-.03)<.0001,"legacy transparency retained");
            prefs.Save(root);
            Assert(!Program.ReadText(Path.Combine(root,"appearance.ini")).Contains("GlassLight"),"no wallpaper options");
            foreach(var size in new[]{new Size(1120,430), new Size(802,430), new Size(1690,745), new Size(46,38)}){
                var outline=SmoothBorder.Outline(size,46,1);
                Assert(outline.IsFrozen && outline.FillContains(new Point(size.Width/2,size.Height/2)),"outline center");
                Assert(!outline.FillContains(new Point(1,1)) && !outline.FillContains(new Point(size.Width-1,1))
                    && !outline.FillContains(new Point(1,size.Height-1)) && !outline.FillContains(new Point(size.Width-1,size.Height-1)),"clear corners");
            }
            Schedule.Tests(root,today,Assert);
            Assert(ClockField.Times.Length==48 && ClockField.Times.First()=="00:00" && ClockField.Times.Last()=="23:30","clock menu");
            for(int n=0;n<48;n++)Assert(TimeSpan.Parse(ClockField.Times[n]).TotalMinutes==n*30,"clock step");
            foreach(var sample in new[]{"12.30","12：30","12:30","12．30","1230","12。30"})
                Assert(ClockField.Format(sample)=="12:30","normalize "+sample);
            Assert(ClockField.Format("9.05")=="09:05" && ClockField.Format("945")=="09:45","single hour");
            Assert(ClockField.Format("14.17")=="14:17","manual minutes");
            Assert(ClockField.Initial("14:17",1,true)==29 && ClockField.Initial("23:45",2,true)==47,"end anchor");
            Assert(LocalRules.Parse("12.30聚会",today).Single().Day==new DateTime(2026,12,30),"date unchanged");
            var dotted=LocalRules.Parse("明天12.30到14.15讨论",today).Single();
            Assert(dotted.Clock=="12:30" && dotted.End=="14:15" && dotted.Title=="讨论","dotted range");
            Assert(LocalRules.Parse("今天下午2.30开会",today).Single().Clock=="14:30","dotted pm");
            foreach(int h in Enumerable.Range(0,24)){
                var stamp=today.AddHours(h).AddMinutes(59);
                var edge=GlassWeekWindow.NextHighlightChange(stamp);
                Assert(edge==today.AddHours(h<12?12:h<18?18:24) && edge>stamp,"next highlight");
                Assert(LocalRules.Period(h)==(h<12?0:h<18?1:2),"current period");
            }
            Console.WriteLine("Local task tests: PASS ("+checks+")");
        }
    }
}
