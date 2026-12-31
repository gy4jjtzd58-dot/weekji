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
            // Exercise the real Windows shortcut API in an isolated directory.
            var startup=Path.Combine(root,"test-startup-登录");
            var exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WeekJi.exe");
            var login=new LoginStart(startup,root,exe);
            login.FirstLaunch(false);
            Assert(!login.IsEnabled && !Directory.Exists(startup),"no auto-start from temp");
            login.FirstLaunch(true);
            Assert(login.IsEnabled && File.Exists(Path.Combine(startup,"week记.lnk")),"first launch");
            login=new LoginStart(startup,root,exe);
            login.FirstLaunch(true);
            Assert(login.IsEnabled,"read login shortcut");
            login.Set(false);
            login=new LoginStart(startup,root,exe);
            login.FirstLaunch(true);
            Assert(!login.IsEnabled && !File.Exists(Path.Combine(startup,"week记.lnk")),"remember disabled");
            login.Set(true);
            Assert(login.IsEnabled && Program.ReadText(Path.Combine(root,"startup.ini"))=="on","re-enable login");
            string link=Path.Combine(startup,"week记.lnk");
            File.Delete(link);
            login=new LoginStart(startup,root,exe);
            login.FirstLaunch(true);
            Assert(login.IsEnabled && File.Exists(link),"recover missing shortcut when opted in");
            string otherRoot=Path.Combine(root,"new-copy");
            Directory.CreateDirectory(otherRoot);
            string otherExe=Path.Combine(otherRoot,"WeekJi.exe");
            File.Copy(exe,otherExe);
            var moved=new LoginStart(startup,otherRoot,otherExe);
            moved.FirstLaunch(true);
            Assert(moved.IsEnabled && Directory.GetFiles(startup,"*.lnk").Length==1,"migrate existing shortcut");
            login.FirstLaunch(true);
            Assert(!login.IsEnabled,"do not steal shortcut back from newly selected copy");
            moved.Set(false);
            moved.FirstLaunch(true);
            Assert(!moved.IsEnabled && !File.Exists(link),"preserve explicit opt out after migration");

            VisibilityShortcut choice;
            Assert(VisibilityShortcut.TryCreate(3,0x51,out choice) && choice.Label=="Ctrl+Alt+Q","custom shortcut label");
            Assert(VisibilityShortcut.Read(4,choice.Code.ToString(),true).Code==choice.Code,"custom shortcut round trip");
            Assert(!VisibilityShortcut.Read(4,choice.Code.ToString(),false).Enabled,"disabled custom shortcut");
            Assert(VisibilityShortcut.Read(2,null,true).Label=="Ctrl+Shift+D" &&
                VisibilityShortcut.Read(1,null,true).Label=="Ctrl+Alt+D","upgrade legacy variants");
            Assert(VisibilityShortcut.Read(4,"invalid",true).Label=="Ctrl+D","invalid settings fallback");
            Assert(VisibilityShortcut.TryCreate(0,0x77,out choice) && choice.Label=="F8","function shortcut");
            Assert(VisibilityShortcut.TryCreate(6,0x32,out choice) && choice.Label=="Ctrl+Shift+2","digit shortcut");
            Assert(!VisibilityShortcut.TryCreate(0,0x41,out choice) && !VisibilityShortcut.TryCreate(4,0x41,out choice),"protect typing");
            Assert(!VisibilityShortcut.TryCreate(8,0x44,out choice) && !VisibilityShortcut.TryCreate(1,0x73,out choice) &&
                !VisibilityShortcut.TryCreate(2,0x7B,out choice),"reserved shortcuts");
            Assert(!VisibilityShortcut.TryCreate(2,0x4B,out choice) && !VisibilityShortcut.TryCreate(2,0x53,out choice),"preserve quick entry and save");
            using(var dialog=new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("WeekJi test"){WindowStyle=0})){
                Assert(DesktopEnvironmentMonitor.IsOurWindow(dialog.Handle) && !DesktopEnvironmentMonitor.IsOurWindow(IntPtr.Zero),"identify own dialog");
            }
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
            var notes=NoteDocument.Read("☑ 12.20 还书\r\n随笔\r\n☐ 购物\r\n1.3 出门\r\n☑ 购物\r\n1.3 组会\r\n2.30 无效");
            int cursor=notes.Text.IndexOf("还书",StringComparison.Ordinal)+1;
            var reference=new DateTime(2026,6,1);
            notes=notes.Sorted(ref cursor,reference);
            Assert(notes.Serialize()=="随笔\r\n☐ 购物\r\n☑ 购物\r\n2.30 无效\r\n1.3 出门\r\n1.3 组会\r\n☑ 12.20 还书","stable date sort with duplicate titles");
            Assert(notes.Text[cursor]=='书' && notes.Boxes.Count==5,"caret and boxes after sort");
            Assert(notes.Sorted(ref cursor,reference)==notes,"sort is idempotent");
            notes.Toggle(notes.Boxes[0]);
            notes.Toggle(notes.Boxes[1]);
            notes.Toggle(notes.Boxes.Last());
            Assert(notes.Serialize().StartsWith("随笔\r\n☑ 购物\r\n☐ 购物") && notes.Serialize().EndsWith("12.20 还书"),"toggle text tasks independently");
            notes=NoteDocument.Read(notes.Serialize());
            Assert(notes.IsDone(notes.Boxes[0]) && !notes.IsDone(notes.Boxes[1]) && !notes.IsDone(notes.Boxes.Last()),"reopen mixed tasks");
            var added=notes.BeginTask(out cursor);
            Assert(added.EmptyTask==cursor && added.Boxes.Contains(cursor) && added.Serialize()==notes.Serialize(),"inline text task before dates");
            Assert(added.BeginTask(out cursor)==added,"no duplicate draft");
            var blank=NoteDocument.Read("").BeginTask(out cursor);
            Assert(blank.EmptyTask==0 && blank.Boxes.Single()==0 && blank.Serialize()=="","blank first task");
            var last=NoteDocument.Read("☑ 已办").BeginTask(out cursor);
            Assert(last.EmptyTask==last.Text.Length && last.Serialize()=="☑ 已办","append placeholder and cancel");
            var leap=NoteDocument.Read("2028.2.29 乙\n\n2027-02-28 甲\n");
            cursor=leap.Text.Length;
            leap=leap.Sorted(ref cursor);
            Assert(leap.Text=="2027-02-28 甲\n2028.2.29 乙" && cursor==leap.Text.Length,"years and whitespace");
            var december=new DateTime(2026,12,26);
            var january=new DateTime(2027,1,2);
            var newYearNotes=NoteDocument.Read("\r\n1.1 会计史\r\n1.7 论文\r\n \r\n12.25 投资报告\r\n☑ 12.28 思政论文");
            const string expected="12.25 投资报告\r\n☑ 12.28 思政论文\r\n1.1 会计史\r\n1.7 论文";
            cursor=0;
            Assert(newYearNotes.Sorted(ref cursor,december).Serialize()==expected,"late December order, no gaps");
            Assert(newYearNotes.Sorted(ref cursor,january).Serialize()==expected,"retain order after New Year");
            Assert(NoteDocument.DateKey("1.1",december)==20270101 && NoteDocument.DateKey("12.25",december)==20261225,"same month stays put");
            Assert(NoteDocument.DateKey("2026-01-01",december)==20260101 && NoteDocument.DateKey("2027年12月1日",january)==20271201,"explicit year wins");
            Assert(LocalRules.Parse("1.1 交报告",december).Single().Day==new DateTime(2027,1,1),"yearless quick entry");
            Assert(LocalRules.Parse("12.25 交报告",december).Single().Day==new DateTime(2026,12,25),"do not shift overdue date");
            var prose=NoteDocument.Read("第一段\r\n\r\n第二段");
            cursor=5;
            Assert(prose.Sorted(ref cursor,december).Text==prose.Text,"intentional prose spacing");
            Assert(prose.Sorted(ref cursor,december,5).Text=="第一段\r\n第二段","cleared prose row collapses");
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
            TestArchive(root);
            TestUpdates(root);
            Console.WriteLine("Local task tests: PASS ("+checks+")");
        }

        private static void TestArchive(string root)
        {
            string file=Path.Combine(root,"history-case.txt");
            using(var empty=new QuickNotesPanel(file,GlassWeekWindow.CreateButtonStyle()))
            {
                var toggle=typeof(QuickNotesPanel).GetMethod("ToggleHistory",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                toggle.Invoke(empty,null);
                var hint=(System.Windows.Controls.TextBlock)typeof(QuickNotesPanel).GetField("historyHint",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(empty);
                Assert(hint.Text=="待办事项删除后归档于此" && hint.Visibility==Visibility.Visible,"history empty state");
            }
            const string yesterday="☑ 2027.1.1 交论文";
            const string plain="☑ 洗衣服";
            const string dated="☑ 2027.1.3 还书";
            Program.WriteAtomic(file,"普通正文\r\n☐ 未完成\r\n"+plain+"\r\n"+yesterday+"\r\n"+dated);
            using(var notes=new QuickNotesPanel(file,GlassWeekWindow.CreateButtonStyle()))
            {
                var input=(System.Windows.Controls.TextBox)typeof(QuickNotesPanel).GetField("body",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(notes);
                notes.Measure(new Size(320,500)); notes.Arrange(new Rect(0,0,320,500));input.ApplyTemplate();
                int start=input.Text.IndexOf("2027.1.1",StringComparison.Ordinal);
                input.Select(start,yesterday.Length-2+2);
                input.SelectedText="";
                Assert(notes.TrySave(false) && Program.ReadText(file+".history")==yesterday+"\r\n","first archive");
                input.SelectAll();
                input.SelectedText="";
                string expected=yesterday+"\r\n"+plain+"\r\n"+dated+"\r\n";
                Assert(notes.TrySave(false) && Program.ReadText(file+".history")==expected,"batch order, exclude prose and unfinished");
                input.Undo();
                Assert(notes.TrySave(false) && Program.ReadText(file+".history")==yesterday+"\r\n","undo archive");
                input.Redo();
                Assert(notes.TrySave(false) && Program.ReadText(file+".history")==expected,"redo archive once");
            }
            Program.WriteAtomic(file,plain+"\r\n"+dated);
            using(var notes=new QuickNotesPanel(file,GlassWeekWindow.CreateButtonStyle()))
            {
                var input=(System.Windows.Controls.TextBox)typeof(QuickNotesPanel).GetField("body",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(notes);
                input.Select(0,1);input.SelectedText="";input.Select(0,1);input.SelectedText="";
                input.Select(0,1);input.SelectedText="";
                Assert(notes.TrySave(false) && Program.ReadText(file+".history").EndsWith(dated+"\r\n"+plain+"\r\n"),
                    "character deletion keeps full title after reopen");
                Assert(Program.ReadText(file)==dated,"surviving row stays checked");
                var toggle=typeof(QuickNotesPanel).GetMethod("ToggleHistory",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                toggle.Invoke(notes,null);
                Assert(input.Visibility==Visibility.Collapsed,"history replaces editor");
                toggle.Invoke(notes,null);
                Assert(input.Visibility==Visibility.Visible && input.Text==dated.Substring(2),"editor intact after history");
                string before=Program.ReadText(file+".history");
                input.Select(input.Text.Length-2,2);input.SelectedText="复习";
                Assert(notes.TrySave(false) && Program.ReadText(file+".history")==before,"rename is not removal");
            }
            string same="☑ duplicate";
            Program.WriteAtomic(file,same+"\r\n"+same);
            using(var notes=new QuickNotesPanel(file,GlassWeekWindow.CreateButtonStyle()))
            {
                var input=(System.Windows.Controls.TextBox)typeof(QuickNotesPanel).GetField("body",
                    System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(notes);
                input.SelectAll();input.SelectedText="";
                Assert(notes.TrySave(false) && Program.ReadText(file+".history").EndsWith(same+"\r\n"+same+"\r\n"),"independent duplicate tasks");
            }
            Program.WriteAtomic(file+".pending","WeekJi-1\n"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("restored"))+
                "\n"+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(same+"\r\n"))+"\n");
            using(var notes=new QuickNotesPanel(file,GlassWeekWindow.CreateButtonStyle()))
            {
                Assert(notes.NotesText=="restored" && Program.ReadText(file+".history")==same+"\r\n" && !File.Exists(file+".pending"),"recover interrupted archive exactly once");
            }
        }

        private static void TestUpdates(string root)
        {
            var info=ReleaseInfo.Parse("2.11.0\n"+new string('a',64)+"\n测试内容");
            Assert(info.Version>new Version("2.9.0"),"numeric versions");
            bool blocked=false;
            try{ReleaseInfo.Parse("../../\n"+new string('a',64)+"\n无效");}catch(InvalidDataException){blocked=true;}
            Assert(blocked,"reject invalid version");
            string live=Path.Combine(root,"dummy-main"),incoming=live+"-next",backup=live+"-backup";
            blocked=false;
            try{Updates.Extract(new byte[]{1,2,3},info,incoming);}catch(InvalidDataException){blocked=true;}
            Assert(blocked && !File.Exists(incoming),"corrupt package blocked before write");
            File.WriteAllText(live,"old"); File.WriteAllText(incoming,"new");
            bool rolled=false;
            try{ Updates.Swap(live,incoming,backup,delegate{return false;}); }catch(IOException){rolled=true;}
            Assert(rolled && File.ReadAllText(live)=="old","failed startup rollback");
            File.WriteAllText(incoming,"new");
            Updates.Swap(live,incoming,backup,delegate{return true;});
            Assert(File.ReadAllText(live)=="new" && File.ReadAllText(backup)=="old","replace and backup");
        }
    }
}
