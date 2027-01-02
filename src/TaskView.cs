using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Globalization;

namespace ChineseWeeklyPlanner
{
    internal sealed partial class GlassWeekWindow
    {
        private readonly WeekRing ring=new WeekRing{Width=48,Height=48};
        private string transitioning;
        private Action<bool> finishRename;
        private TextBox activeRename;

        private void RenameTask(PlanItem item,TextBlock label,StackPanel block)
        {
            if(finishRename!=null) finishRename(true);
            if(!block.IsLoaded && IsLoaded) return;
            var parent=(Panel)label.Parent;
            int index=parent.Children.IndexOf(label);
            var input=new TextBox {Text=item.Title,FontSize=label.FontSize,Foreground=Ink,
                Padding=new Thickness(1),Background=Brush(114,255,255,255),BorderBrush=Teal,
                BorderThickness=new Thickness(0,0,0,1),TextWrapping=TextWrapping.Wrap,
                MaxLength=1500,ToolTip="Enter 保存，Esc 取消"};
            AutomationProperties.SetName(input,"修改任务名称");
            parent.Children.RemoveAt(index);
            parent.Children.Insert(index,input);
            bool ended=false;
            Action<bool> finish=delegate(bool save){
                if(ended)return;
                ended=true;
                finishRename=null;
                activeRename=null;
                var value=input.Text.Trim();
                if(save && value!="" && item.Title!=value){
                    var change=item.Copy();
                    change.Title=value;
                    if(SaveItems(this,new List<PlanItem>{change},null,false)){
                        item.Title=value;
                        label.Text=(item.Clock==""?(item.Series!=""?"↻ ":"")+(item.Deadline?"截止 ":""):"")+value;
                        block.ToolTip=item.When+"  "+value+"\n单击改名，拖动改期或排序，右键查看更多";
                        AutomationProperties.SetName(((DockPanel)block.Children[0]).Children[0],value);
                    } else {
                        Status("未保存 · 已恢复原名称",true);
                    }
                } else if(save && value=="") Status("任务名不能为空，已恢复原名称",true);
                parent.Children.Remove(input);
                parent.Children.Insert(index,label);
            };
            finishRename=finish;
            activeRename=input;
            input.LostKeyboardFocus+=delegate{finish(true);};
            input.PreviewKeyDown+=delegate(object o,KeyEventArgs e){
                if(e.Key!=Key.Enter && e.Key!=Key.Escape)return;
                e.Handled=true;
                bool clear=e.Key==Key.Enter && String.IsNullOrWhiteSpace(input.Text);
                finish(!clear && e.Key==Key.Enter);
                if(clear) RemoveTask(this,item.Id);
            };
            input.Focus();input.SelectAll();
        }


        private readonly StackPanel[,] taskCells=new StackPanel[7,4];
        private TaskBook book;
        private TextBox entry;
        private Border entryFrame;
        private TextBlock feedback;
        private Button listButton,submit;
        private TextBlock progress;
        private Style actionStyle;
        private static readonly SolidColorBrush Ink=Brush(255,26,49,61);
        private static readonly SolidColorBrush Teal=Brush(255,14,101,97);
        private static readonly SolidColorBrush Muted=Brush(255,76,99,111);
        private static readonly SolidColorBrush Rust=Brush(255,151,64,28);

        private Button ActionButton(string label,double width,Action click,bool primary=false)
        {
            var b=MakeButton(label,label,width,actionStyle);
            b.Foreground=primary?Brushes.White:Ink;
            b.Background=primary?Teal:Brush(195,239,246,248);
            b.BorderThickness=new Thickness(0);
            b.Click+=delegate {click();};
            return b;
        }
        private static TextBlock LabelText(string value,double size,Brush color)
        {
            return new TextBlock { Text=value,FontSize=size,Foreground=color,VerticalAlignment=VerticalAlignment.Center,
                TextTrimming=TextTrimming.CharacterEllipsis };
        }
        private void PrepareEntry(Grid layout,StackPanel nav,Style style)
        {
            book=new TaskBook(dataRoot);
            PreviewMouseDown+=delegate{
                if(activeRename!=null && !activeRename.IsMouseOver)finishRename(true);
            };
            var titles=(StackPanel)dateRange.Parent;
            titles.Margin=new Thickness(56,0,4,0);
            var stats=new Button { Content=ring,Style=style,Width=50,Height=50,Margin=new Thickness(0,-4,0,-2),HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Top,BorderThickness=new Thickness(0),Background=Brushes.Transparent,
                ToolTip="点击查看这一周的任务和完成进度" };
            stats.Click+=delegate{OpenTaskList(this,true);};
            ((Grid)titles.Parent).Children.Add(stats);
            progress=LabelText("",12,Teal);
            progress.Margin=new Thickness(0,4,0,0);
            ((StackPanel)dateRange.Parent).Children.Add(progress);
            dateRange.Margin=new Thickness(0,2,0,0);
            actionStyle=style;
            listButton=ActionButton("任务清单",132,ShowList);
            listButton.Margin=new Thickness(14,0,0,0);
            nav.Children.Add(listButton);
            var bar=new DockPanel { Margin=new Thickness(3,46,3,10) };
            layout.Children.Add(bar);
            submit=ActionButton("添加  ↵",82,delegate { SubmitEntry(false); },true);
            submit.Background=Brush(40,128,230,209);
            submit.Foreground=Teal;
            submit.FontWeight=FontWeights.SemiBold;
            submit.BorderThickness=new Thickness(1);
            DockPanel.SetDock(submit,Dock.Right);
            bar.Children.Add(submit);
            var preview=previewButton=ActionButton("预览",60,delegate { SubmitEntry(true); });
            DockPanel.SetDock(preview,Dock.Right);
            bar.Children.Add(preview);
            preview.Background=Brushes.Transparent;
            preview.BorderThickness=new Thickness(0);
            listButton.Background=Brushes.Transparent;
            listButton.BorderThickness=new Thickness(1);
            var frame=entryFrame=new SmoothBorder { Background=CellBackground(false), BorderBrush=Brush(85,255,255,255),
                BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(20),
                Padding=new Thickness(14,0,12,0) };
            bar.Children.Add(frame);
            var line=new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
            line.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(3,GridUnitType.Star)});
            line.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(2,GridUnitType.Star)});
            frame.Child=line;
            var mark=entryMark=LabelText("＋ 速记",13,Teal);
            mark.FontWeight=FontWeights.SemiBold;
            mark.Margin=new Thickness(0,0,12,0);
            line.Children.Add(mark);
            entry=new TextBox { BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=Ink,
                VerticalContentAlignment=VerticalAlignment.Center,FontSize=14,MaxLength=1500,
                ToolTip="按今天计算日期，逗号或顿号可沿用前一项时间，分号另起一组。未写日期的事项进入待办。Ctrl + K 聚焦，Enter 添加。" };
            Grid.SetColumn(entry,1);
            AutomationProperties.SetName(entry,"离线速记");
            line.Children.Add(entry);
            var hint=entryHint=LabelText("明天下午两点到四点上课；每周二组会",13,Muted);
            entryUsed=System.IO.File.Exists(EntryUsagePath);
            if(entryUsed)hint.Visibility=Visibility.Collapsed;
            hint.IsHitTestVisible=false;
            hint.Margin=new Thickness(3,0,0,0);
            Grid.SetColumn(hint,1);
            line.Children.Add(hint);
            feedback=LabelText("",12,Muted);
            feedback.TextAlignment=TextAlignment.Right;
            Grid.SetColumn(feedback,2);
            line.Children.Add(feedback);
            feedback.Cursor=Cursors.Hand;
            feedback.MouseLeftButtonUp+=delegate{if(entry.Text.Trim()!="")SubmitEntry(true);};
            entry.TextChanged+=delegate {
                hint.Visibility=!entryUsed && entry.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                UpdatePreview();
            };
            entry.KeyDown+=delegate(object o,KeyEventArgs e) {
                if(e.Key==Key.Enter){ e.Handled=true; SubmitEntry(false); }
            };
            PreviewKeyDown+=delegate(object o,KeyEventArgs e){
                if(e.Key==Key.K && Keyboard.Modifiers==ModifierKeys.Control){
                    e.Handled=true; entry.Focus(); entry.SelectAll();
                }
            };
            UpdatePreview();
        }
        private void Status(string message,bool warn=false)
        {
            feedback.Text=message;
            feedback.ToolTip=message;
            feedback.Foreground=warn?WarningInk:AccentInk;
        }
        private void UpdatePreview()
        {
            var items=LocalRules.Parse(entry.Text,DateTime.Now);
            bool check=items.Count>1 || items.Any(i=>i.Warning!="");
            submit.Content=check?"核对  ↵":"添加  ↵";
            if(book.Error!=null) Status("任务只读 · 点击清单查看原因",true);
            else if(items.Count==0) Status("本地识别  ·  Ctrl + K");
            else if(items.Count>1) Status("识别到 "+items.Count+" 项，按回车预览");
            else Status(check?items[0].Warning:items[0].When,check);
        }
        private bool entryUsed;
        private string EntryUsagePath { get { return System.IO.Path.Combine(dataRoot,"quick-entry.used"); } }

        private void SubmitEntry(bool review)
        {
            var items=LocalRules.Parse(entry.Text,DateTime.Now);
            if(items.Count==0) {entry.Focus();return;}
            if(items.Count>1){
                if(!ReviewBatch(items))return;
            }else if(review || items[0].Warning!=""){
                if(!EditForm(this,items[0],"确认任务","确认添加"))return;
            }
            if(!SaveItems(this,items,null)) return;
            if(!entryUsed)
            {
                // Record only a successful quick entry, never the user’s input.
                entryUsed=true;
                try { Program.WriteAtomic(EntryUsagePath,"1"); }
                catch(System.IO.IOException) { }
                catch(UnauthorizedAccessException) { }
            }
            entry.Clear();
            var first=items.FirstOrDefault(i=>i.Day.HasValue);
            if(first!=null) Jump(first.Day.Value);
            Status(items.Count==1?"已添加"+(items[0].Repeat>0?" "+items[0].Count+" 次":"")+"  ·  "+items[0].When:"已添加 "+items.Count+" 项  ·  清单中查看");
            entry.Focus();
        }
        private bool ReviewBatch(List<PlanItem> items)
        {
            var dlg=Sheet(this,"确认速记",Math.Min(550,SystemParameters.WorkArea.Width-24));
            var body=TaskSurface(dlg,"确认速记");
            var summary=LabelText("",13,Glass.Soft);
            summary.Margin=new Thickness(1,0,0,12);
            body.Children.Add(summary);
            var sharedName=new TextBox{Template=EditorTemplate,Foreground=Glass.Text,Height=40,CaretBrush=Glass.Mint,
                Tag="输入这组任务的名称",Margin=new Thickness(0,0,0,10),MaxLength=1500,Visibility=Visibility.Collapsed};
            AutomationProperties.SetName(sharedName,"这组任务的名称");
            body.Children.Add(sharedName);
            var rows=new StackPanel();
            var scroll=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                MaxHeight=Math.Max(100,Math.Min(414,SystemParameters.WorkArea.Height-286))};
            DesktopStyle.Scroll(scroll);
            body.Children.Add(scroll);
            var footer=new DockPanel{LastChildFill=false,Margin=new Thickness(0,17,0,0)};
            body.Children.Add(footer);
            var accept=Glass.Button("确认添加",true);
            accept.MinWidth=110;
            accept.IsDefault=true;
            Func<PlanItem,bool> missing=x=>x.Title=="" && x.Warning=="请填写任务名称";
            Action enable=delegate{
                accept.IsEnabled=items.Count>0 && items.All(x=>x.Warning=="" || (missing(x) && !String.IsNullOrWhiteSpace(sharedName.Text)));
            };
            sharedName.TextChanged+=delegate{enable();};
            accept.Click+=delegate{
                foreach(var item in items.Where(missing)){
                    item.Title=sharedName.Text.Trim();
                    item.Warning="";
                }
                dlg.DialogResult=true;
            };
            DockPanel.SetDock(accept,Dock.Right);
            footer.Children.Add(accept);
            var cancel=Glass.Button("取消",false);
            cancel.Background=Brushes.Transparent;
            cancel.Margin=new Thickness(0,0,10,0);
            cancel.Click+=delegate{dlg.Close();};
            DockPanel.SetDock(cancel,Dock.Right);
            footer.Children.Add(cancel);
            Action render=null;
            render=delegate{
                rows.Children.Clear();
                int blanks=items.Count(missing);
                int warnings=items.Count(i=>i.Warning!="")-blanks;
                sharedName.Visibility=blanks>0 ? Visibility.Visible : Visibility.Collapsed;
                enable();
                accept.Content="添加 "+items.Count+" 项";
                summary.Text=warnings>0 ? warnings+" 项需要核对，点击「修改」后再添加" :
                    blanks>0 ? "填写一次名称，应用到 "+blanks+" 项未命名任务" :
                    items.Count==0 ? "未选择任务，请取消后重新输入" : "共 "+items.Count+" 项，添加后可以分别勾选、改期或删除";
                summary.Foreground=warnings>0?Glass.Error:Glass.Soft;
                foreach(var task in items){
                    var row=new DockPanel();
                    var omit=Glass.Button("×",false);
                    omit.Width=omit.Height=28;omit.MinWidth=0;omit.FontSize=16;
                    omit.Padding=new Thickness(0);omit.Margin=new Thickness(7,0,0,0);
                    omit.ToolTip="从本次添加中移除";
                    AutomationProperties.SetName(omit,"移除 "+task.Title);
                    omit.Click+=delegate{items.Remove(task);render();};
                    DockPanel.SetDock(omit,Dock.Right);
                    row.Children.Add(omit);
                    var edit=Glass.Button("修改",false);
                    edit.MinWidth=52;edit.Height=28;edit.Padding=new Thickness(8,0,8,0);
                    edit.Foreground=Glass.Mint;edit.FontSize=12;
                    edit.Click+=delegate{
                        var copy=task.Copy();
                        if(!EditForm(dlg,copy,"修改速记任务","确定"))return;
                        List<PlanItem> changes;
                        try { changes=Schedule.Expand(copy); }
                        catch(Exception ex){MessageBox.Show(dlg,ex.Message,"无法生成任务");return;}
                        if(items.Count+changes.Count-1>LocalRules.BatchLimit){
                            MessageBox.Show(dlg,"任务过多，请缩短期限或分批添加。","确认速记");return;
                        }
                        int at=items.IndexOf(task);
                        items.RemoveAt(at);items.InsertRange(at,changes);
                        render();
                    };
                    DockPanel.SetDock(edit,Dock.Right);
                    row.Children.Add(edit);
                    var labels=new StackPanel{Margin=new Thickness(0,0,10,0)};
                    var title=LabelText(task.Title==""?"待填写任务名称":task.Title,14,Glass.Text);
                    title.ToolTip=task.Title;
                    labels.Children.Add(title);
                    var when=LabelText(task.When,12,Glass.Soft);
                    when.Margin=new Thickness(0,4,0,0);
                    labels.Children.Add(when);
                    if(task.Warning!="" && !missing(task))labels.Children.Add(LabelText(task.Warning,12,Glass.Error));
                    row.Children.Add(labels);
                    rows.Children.Add(new Border{Child=row,CornerRadius=new CornerRadius(12),Background=Glass.Tint,
                        Padding=new Thickness(14,9,12,9),Margin=new Thickness(0,0,5,6)});
                }
            };
            render();
            return dlg.ShowDialog()==true;
        }

        private void Jump(DateTime day)
        {
            weekOffset=(GlassWeekWindow.GetMonday(day,0)-GlassWeekWindow.GetMonday(DateTime.Today,0)).Days/7;
            RefreshPlans(true);
        }
        private bool SaveItems(Window owner,List<PlanItem> changes,string remove,bool repaint=true)
        {
            try {changes=changes.SelectMany(Schedule.Expand).ToList();}
            catch(Exception ex){MessageBox.Show(owner,ex.Message,"无法生成重复任务");return false;}
            var ids=new HashSet<string>(changes.Select(c=>c.Id));
            var others=book.Items.Where(i=>!ids.Contains(i.Id)).ToLookup(i=>i.Day);
            var seen=new List<PlanItem>();int conflicts=0;string firstConflict="";
            foreach(var item in changes){
                var same=others[item.Day].Concat(seen.Where(i=>i.Day==item.Day)).FirstOrDefault(i=>
                    (i.Slot==item.Slot && i.Clock==item.Clock && i.Title==item.Title) || Schedule.Overlap(i,item));
                var old=book.Items.Find(i=>i.Id==item.Id);
                if(same!=null && (old==null || old.Day!=item.Day || old.Clock!=item.Clock || old.End!=item.End || old.Title!=item.Title || old.Slot!=item.Slot)){
                    if(conflicts++==0)firstConflict=item.When+" 已有「"+same.Title+"」，与「"+item.Title+"」可能冲突。";
                }
                seen.Add(item);
            }
            if(conflicts>0 && MessageBox.Show(owner,firstConflict+"\n共 "+conflicts+" 项可能重复或重叠，仍要保存吗？",
                "核对安排",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
            try { book.Commit(changes,remove); }
            catch(Exception ex){MessageBox.Show(owner,ex.Message,"未保存");return false;}
            if(repaint) DrawTasks();
            return true;
        }
        private bool SaveOne(Window owner,PlanItem i) { return SaveItems(owner,new List<PlanItem>{i},null); }
        private bool InDisplayedWeek(PlanItem item)
        {
            if(!item.Day.HasValue)return false;
            int offset=(item.Day.Value-displayedMonday).Days;
            return offset>=0 && offset<7;
        }
        // Commits replace edited records. Retain only the displayed week's cells.
        private readonly List<PlanItem>[,] renderedCells=new List<PlanItem>[7,4];
        private void DrawTasks()
        {
            if(book==null || taskCells[6,3]==null) return;
            if(finishRename!=null)finishRename(true);
            var week=book.Items.Where(InDisplayedWeek).ToList();
            int completed=week.Count(i=>i.Done);
            ring.Set(completed,week.Count);
            AutomationProperties.SetName((Button)ring.Parent,"本周完成 "+completed+" 项，共 "+week.Count+" 项，打开任务清单");
            progress.Text=week.Count==0?"双击空白格新建任务":(weekOffset==0?"本周":"该周")+"已完成  "+completed+" / "+week.Count;
            UpdateCounts();
            listButton.ToolTip="查看全部任务、待办和逾期事项";
            var cells=new List<PlanItem>[7,4];
            foreach(var i in Schedule.Ordered(week)){
                int d=(i.Day.Value-displayedMonday).Days;
                if(d<0||d>6) continue;
                if(cells[d,i.Slot]==null) cells[d,i.Slot]=new List<PlanItem>();
                cells[d,i.Slot].Add(i);
            }
            for(int d=0;d<7;d++) for(int p=0;p<4;p++){
                var panel=taskCells[d,p];
                var previous=renderedCells[d,p];
                var rows=cells[d,p];
                if(rows!=null && previous!=null && panel.Children.Count==rows.Count &&
                    previous.SequenceEqual(rows)) continue;
                renderedCells[d,p]=null;
                if(panel.Children.Count!=0) panel.Children.Clear();
                if(rows!=null) foreach(var item in rows) AddTaskBlock(d,item);
                renderedCells[d,p]=rows;
                SyncCellScroll(d,p);
            }
        }
        private void AddTaskBlock(int d,PlanItem item)
        {
            var block=new StackPanel {Tag=item.Id,Background=Brushes.Transparent,Margin=new Thickness(0,1,0,1),Cursor=Cursors.Hand,
                ToolTip=item.When+"  "+item.Title+"\n单击改名，拖动改期或排序，右键查看更多"};
            var row=new DockPanel();
            var check=CheckControl(this,item,null);
            row.Children.Add(check);
            var title=LabelText((item.Series!=""?"↻ ":"")+(item.Deadline?"截止 ":"")+(item.Clock==""?item.Title:item.Clock+(item.End==""?"":"–"+item.End)), item.Clock==""?appearance.FontSize:12,
                item.Clock==""?cellText[d,item.Slot].Foreground:AccentInk);
            title.TextWrapping=TextWrapping.Wrap;
            DesktopStyle.Strike(title,item.Done,item.Id==transitioning);
            var editable=title;
            row.Children.Add(title);
            block.Children.Add(row);
            if(item.Clock!=""){
                var detail=LabelText(item.Title,appearance.FontSize,cellText[d,item.Slot].Foreground);
                detail.TextWrapping=TextWrapping.Wrap;
                DesktopStyle.Strike(detail,item.Done,item.Id==transitioning);
                editable=detail;
                block.Children.Add(detail);
            }
            editable.MouseLeftButtonUp+=delegate(object o,MouseButtonEventArgs e){
                e.Handled=true; RenameTask(item,editable,block);
            };
            if(item.Clock!="")title.MouseLeftButtonUp+=delegate(object o,MouseButtonEventArgs e){
                e.Handled=true;EditItem(this,item);
            };
            string fullClock=title.Text;
            // Keep time on a single line. The tooltip retains the full range.
            if(item.Clock!="")title.TextWrapping=TextWrapping.NoWrap;
            block.SizeChanged+=delegate{
                bool small=block.ActualWidth<72;
                check.Margin=small?new Thickness(0,1,2,0):new Thickness(0,3,5,0);
                if(item.Clock!=""){
                    title.FontSize=small?11:12;
                    title.Text=block.ActualWidth<105?item.Clock:fullClock;
                }
                editable.FontSize=small?Math.Min(13,appearance.FontSize):appearance.FontSize;
            };
            BindMove(block,item);
            Glass.DeferredMenu(block,delegate(ContextMenu menu){PopulateTaskMenu(menu,item);});
            taskCells[d,item.Slot].Children.Add(block);
        }
        private void PopulateTaskMenu(ContextMenu menu,PlanItem item)
        {
            var edit=new MenuItem{Header="编辑任务"};
            edit.Click+=delegate{EditItem(this,item);};
            menu.Items.Add(edit);
            if(!item.Done){
                var later=new MenuItem {Header="顺延一天",IsEnabled=item.Day.Value.Year<9998};
                later.Click+=delegate{MoveLater(this,item);};
                menu.Items.Add(later);
                var inbox=new MenuItem{Header="移到待办"};
                inbox.Click+=delegate{
                    var changed=item.Copy();changed.Day=null;changed.Slot=3;changed.Clock=changed.End="";changed.Rank=-1;changed.Deadline=false;SaveOne(this,changed);
                };
                menu.Items.Add(inbox);
            }
            menu.Items.Add(new Separator());
            var remove=new MenuItem { Header="删除任务", Foreground=Rust, InputGestureText="Delete" };
            remove.Click+=delegate{ DeleteTask(this,item); };
            menu.Items.Add(remove);
            AddOrderingCommands(item,menu);
        }
        private CheckBox CheckControl(Window owner,PlanItem item,Action refresh)
        {
            var check=new CheckBox {IsChecked=item.Done,Margin=new Thickness(0,3,5,0),VerticalAlignment=VerticalAlignment.Top,
                Cursor=Cursors.Hand,ToolTip=item.Done?"恢复未完成":"标记完成"};
            DesktopStyle.Box(check,item.Id==transitioning);
            if(owner==this && lightText)check.BorderBrush=Brushes.White;
            check.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key!=Key.Delete || Keyboard.Modifiers!=ModifierKeys.None)return;
                e.Handled=true;
                if(DeleteTask(owner,item) && refresh!=null) refresh();
            };
            AutomationProperties.SetName(check,item.Title);
            check.Click+=delegate{
                var changed=item.Copy();changed.Done=!item.Done;
                transitioning=item.Id;
                try {
                    if(!SaveOne(owner,changed)) check.IsChecked=item.Done;
                    else if(refresh!=null) refresh();
                } finally { transitioning=null; }
            };
            return check;
        }
        private bool DeleteTask(Window owner,PlanItem item)
        {
            // Resolve the current record by ID. Identical titles and dates are allowed.
            var current=book.Items.FirstOrDefault(t=>t.Id==item.Id);
            if(current==null)return false;
            var dialog=Sheet(owner,"删除任务",420);
            var body=new StackPanel {Margin=new Thickness(24,20,24,22)};
            dialog.Content=body;
            var header=LabelText("删除这项任务？",19,Ink);
            header.FontWeight=FontWeights.SemiBold;
            body.Children.Add(header);
            var text=LabelText(current.Title,15,Ink);
            text.Margin=new Thickness(0,14,0,5);
            text.TextWrapping=TextWrapping.Wrap;
            text.MaxHeight=96;
            text.ToolTip=current.Title;
            body.Children.Add(text);
            body.Children.Add(LabelText(current.When+(current.Done?"  ·  已完成":""),13,Muted));
            var actions=new StackPanel{Orientation=Orientation.Horizontal,
                HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,24,0,0)};
            var cancel=ActionButton("取消",76,delegate {dialog.Close();});
            cancel.IsDefault=true;
            actions.Children.Add(cancel);
            var remove=ActionButton("确认删除",96,delegate {dialog.DialogResult=true;},true);
            remove.Background=Rust;
            actions.Children.Add(remove);
            body.Children.Add(actions);
            dialog.ContentRendered+=delegate{cancel.Focus();};
            if(dialog.ShowDialog()!=true)return false;
            return RemoveTask(owner,current.Id);
        }

        // Only an explicit empty-title Enter bypasses the confirmation dialog.
        private bool RemoveTask(Window owner,string id)
        {
            var current=book.Items.FirstOrDefault(i=>i.Id==id);
            if(current==null)return false;
            var old=FindBlock(id);
            if(!SaveItems(owner,new List<PlanItem>(),id,false))return false;
            CollapseRemoved(old);
            if(entry.Text.Length==0)Status("已删除  ·  "+current.Title);
            return true;
        }

        private void MoveLater(Window owner,PlanItem item)
        {
            var changed=item.Later();
            if(SaveOne(owner,changed)){
                if(owner==this) Jump(changed.Day.Value);
                Status("已顺延至 "+changed.When);
            }
        }
        private void EditItem(Window owner,PlanItem item)
        {
            var changed=item.Copy();
            if(!EditForm(owner,changed,"编辑任务","保存"))return;
            if(SaveOne(owner,changed) && owner==this && changed.Day.HasValue) Jump(changed.Day.Value);
        }
        private void NewAt(int day,int period)
        {
            var item=new PlanItem{Day=displayedMonday.AddDays(day),Slot=period};
            if(EditForm(this,item,"新建任务","添加")) SaveOne(this,item);
        }

        private Window Sheet(Window owner,string caption,double width)
        {
            var window=new Window {Owner=owner,Title=caption,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Width=width,SizeToContent=SizeToContent.Height,
                FontFamily=FontFamily,FontSize=14,Foreground=Ink,Background=Gradient(Color.FromRgb(250,253,255),Color.FromRgb(233,243,247))};
            window.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape && !e.Handled) window.Close();};
            window.Activated+=delegate{desktopHost.DialogChanged();};
            window.Closed+=delegate{desktopHost.DialogChanged();};
            window.Loaded+=delegate{ window.Activate(); };
            return window;
        }
        private bool EditForm(Window owner,PlanItem item,string caption,string accept)
        {
            var dlg=Sheet(owner,caption,542);
            var body=TaskSurface(dlg,caption);
            var info=LabelText(item.Warning==""?"时间可直接输入 12.30 或 1230，也可从列表选择。":item.Warning,13,item.Warning==""?Glass.Soft:Glass.Error);
            info.Margin=new Thickness(1,0,0,9);info.FontSize=12;

            var name=new TextBox {Text=item.Title,Template=EditorTemplate,Foreground=Glass.Text,Height=46,CaretBrush=Glass.Mint,FontSize=16,Tag="准备做什么？",MaxLength=1500};
            AutomationProperties.SetName(name,"任务名称");
            body.Children.Add(name);
            info.Margin=new Thickness(2,9,0,0);body.Children.Add(info);
            var labels=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,16,0,5)};
            body.Children.Add(labels);
            var dateLabel=LabelText("日期",12,Glass.Soft); dateLabel.Width=147;labels.Children.Add(dateLabel);
            var slotLabel=LabelText("时段",12,Glass.Soft);slotLabel.Width=107;labels.Children.Add(slotLabel);
            var startLabel=LabelText("开始时间",12,Glass.Soft);startLabel.Width=118;labels.Children.Add(startLabel);
            labels.Children.Add(LabelText("结束（可选）",12,Glass.Soft));
            var fields=new StackPanel {Orientation=Orientation.Horizontal};
            body.Children.Add(fields);
            var date=new DatePicker {SelectedDate=item.Day,Width=150,Height=32,Margin=new Thickness(0,0,10,0),
                Language=System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN"),
                DisplayDateStart=new DateTime(1900,1,1),DisplayDateEnd=new DateTime(9998,12,31)};
            var slot=new ComboBox {ItemsSource=LocalRules.Slots,SelectedIndex=item.Slot,Width=110,Height=32,
                VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
            date.Template=DateTemplate;date.Height=37;date.FontSize=13;date.Width=137;
            StyleChoice(slot);slot.Width=97;
            var time=TimeField(item.Clock,delegate{return ClockField.Initial("",slot.SelectedIndex,false);});
            var end=TimeField(item.End,delegate{return ClockField.Initial(time.Text,slot.SelectedIndex,true);});
            fields.Children.Add(date);fields.Children.Add(slot);fields.Children.Add(time);
            var dash=LabelText("–",13,Glass.Soft);dash.Width=18;dash.TextAlignment=TextAlignment.Center;
            fields.Children.Add(dash);fields.Children.Add(end);
            AutomationProperties.SetName(time,"开始时间");AutomationProperties.SetName(end,"结束时间");
            var options=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};
            var repeat=new ComboBox{ItemsSource=Schedule.Labels,SelectedIndex=item.Repeat,Width=100,Height=30,VerticalContentAlignment=VerticalAlignment.Center};
            var count=new TextBox{Text=item.Count.ToString(),Width=42,Height=30,MaxLength=2,VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center};
            var deadline=new CheckBox{Content="截止任务",IsChecked=item.Deadline,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,0,0)};
            StyleChoice(repeat);repeat.Width=137;
            count.Template=EditorTemplate;count.Foreground=Glass.Text;count.CaretBrush=Glass.Mint;count.Width=50;count.Height=34;
            deadline.Template=DeadlineTemplate;deadline.FontSize=13;deadline.Foreground=Glass.Text;
            AutomationProperties.SetName(repeat,"重复频率");AutomationProperties.SetName(count,"总次数（含首次）");
            if(item.Series==""){
                options.Children.Add(repeat);
                var times=new StackPanel{Orientation=Orientation.Horizontal};
                times.Children.Add(LabelText("   共 ",13,Glass.Soft));times.Children.Add(count);times.Children.Add(LabelText(" 次（含首次）",13,Glass.Soft));
                options.Children.Add(times);
                Action update=delegate{
                    times.Visibility=repeat.SelectedIndex>0?Visibility.Visible:Visibility.Collapsed;
                    if(repeat.SelectedIndex==4)info.Text="每月同一天，遇到没有该日期的月份自动跳过。";
                    else if(repeat.SelectedIndex==2)info.Text="工作日按周一至周五计算，未扣除节假日。";
                    else if(repeat.SelectedIndex>0)info.Text="可设 2 至 99 次，各次独立勾选、改期或删除。";
                    else info.Text=item.Warning==""?"时间可直接输入 12.30 或 1230，也可从列表选择。":item.Warning;
                };
                repeat.SelectionChanged+=delegate{update();};update();
            }else options.Children.Add(LabelText("重复任务 · 仅修改本次",13,Glass.Soft));
            options.Children.Add(deadline);
            body.Children.Add(options);
            Action sync=delegate{
                slot.IsEnabled=String.IsNullOrWhiteSpace(time.Text);
                DateTime dt;
                if(DateTime.TryParseExact(ClockField.Format(time.Text),"H:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out dt))
                    slot.SelectedIndex=LocalRules.Period(dt.Hour);
            };
            time.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler(delegate{sync();}),true);
            string guidance=info.Text;
            Action clearError=delegate{
                if(info.Foreground==Glass.Error){
                    info.Text=guidance;
                    info.Foreground=Glass.Soft;
                }
            };
            foreach(var field in new[]{time,end})field.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler(delegate{clearError();}),true);
            name.TextChanged+=delegate{clearError();};
            count.TextChanged+=delegate{clearError();};
            date.SelectedDateChanged+=delegate{clearError();};
            time.SelectionChanged+=delegate{time.Dispatcher.BeginInvoke(new Action(sync));};
            sync();
            var quick=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-5,9,0,0)};
            body.Children.Add(quick);
            quick.Children.Add(ActionButton("今天",58,delegate {date.SelectedDate=DateTime.Today;}));
            quick.Children.Add(ActionButton("明天",58,delegate {date.SelectedDate=DateTime.Today.AddDays(1);}));
            quick.Children.Add(ActionButton("＋1 天",64,delegate {
                var day=date.SelectedDate??DateTime.Today;if(day.Year<9998)date.SelectedDate=day.AddDays(1);
            }));
            quick.Children.Add(ActionButton("移到待办",86,delegate{date.SelectedDate=null;time.SelectedIndex=end.SelectedIndex=-1;time.Text=end.Text="";slot.IsEnabled=true;slot.SelectedIndex=3;repeat.SelectedIndex=0;deadline.IsChecked=false;}));
            if(item.Alternative.HasValue){
                date.SelectedDate=null;
                var dates=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-5,6,0,0)};
                foreach(var d in new[]{item.Day.Value,item.Alternative.Value}){
                    var candidate=d;
                    dates.Children.Add(ActionButton("选 "+candidate.ToString("M月d日 ddd",CultureInfo.GetCultureInfo("zh-CN")),142,delegate{date.SelectedDate=candidate;}));
                }
                body.Children.Add(dates);
            }
            if(item.MorningChoice!=null){
                var choices=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-5,6,0,0)};
                choices.Children.Add(ActionButton("选 "+item.MorningChoice,110,delegate{time.Text=item.MorningChoice;}));
                choices.Children.Add(ActionButton("选 "+item.AfternoonChoice,110,delegate{time.Text=item.AfternoonChoice;}));
                body.Children.Add(choices);
            }
            foreach(Button chip in quick.Children){
                chip.Background=Glass.Tint;chip.Foreground=Glass.Mint;chip.FontSize=12;
            }
            var actions=new DockPanel {Margin=new Thickness(0,21,0,0),LastChildFill=false};
            body.Children.Add(new Border{Height=1,Background=Glass.Stroke,Margin=new Thickness(0,18,0,0)});
            actions.Margin=new Thickness(0,14,0,0);body.Children.Add(actions);
            var ok=ActionButton(accept,92,delegate{
                info.Foreground=Glass.Error;
                if(item.Alternative.HasValue && !date.SelectedDate.HasValue){info.Text="请先选择一个日期";return;}
                if(String.IsNullOrWhiteSpace(name.Text)){info.Text="请填写任务名称";name.Focus();return;}
                string clock=ClockField.Format(time.Text),until=ClockField.Format(end.Text);
                DateTime value;
                if(clock!=""){
                    if(!DateTime.TryParseExact(clock,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out value)){
                        info.Text="开始时间无效，请输入 00:00 至 23:59";time.Focus();return;
                    }
                    slot.SelectedIndex=LocalRules.Period(value.Hour);
                }
                if(until!="" && (clock=="" || !DateTime.TryParseExact(until,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out value) ||
                    String.CompareOrdinal(clock,until)>=0)){
                    info.Text="请填写开始时间，结束时间须晚于开始时间且在同一天";end.Focus();return;
                }
                if(!date.SelectedDate.HasValue && (clock!="" || slot.SelectedIndex!=3 || repeat.SelectedIndex>0 || deadline.IsChecked==true)){
                    info.Text="请选择日期，或点击「移到待办」清除时间";return;
                }
                int total=8;
                if(repeat.SelectedIndex>0 && (!Int32.TryParse(count.Text,out total) || total<2 || total>99)){
                    info.Text="请填写 2 至 99 次，包含第一次。";return;
                }
                if(repeat.SelectedIndex==2 && !Schedule.Weekday(date.SelectedDate.Value)){info.Text="请将首日选在周一至周五。";return;}
                if(item.Day!=date.SelectedDate || item.Slot!=slot.SelectedIndex)item.Rank=-1;
                item.End=until;item.Deadline=deadline.IsChecked==true;item.Repeat=repeat.SelectedIndex;item.Count=total;
                item.Day=date.SelectedDate;item.Slot=slot.SelectedIndex;item.Clock=clock;item.Title=name.Text.Trim();
                item.Warning="";dlg.DialogResult=true;
            },true);
            ok.Background=Glass.Mint;ok.Foreground=Glass.Night;ok.Height=36;ok.FontSize=14;ok.IsDefault=true; DockPanel.SetDock(ok,Dock.Right);actions.Children.Add(ok);
            var cancel=ActionButton("取消",74,delegate{dlg.Close();});
            cancel.Foreground=Glass.Text;cancel.Background=Brushes.Transparent;cancel.Height=36;cancel.FontSize=13;DockPanel.SetDock(cancel,Dock.Right);actions.Children.Add(cancel);
            if(book.Items.Any(i=>i.Id==item.Id)){
                var delete=ActionButton("删除任务",82,delegate{
                    if(DeleteTask(dlg,item)) dlg.Close();
                });
                delete.Background=Glass.Tint;delete.Foreground=Glass.Error;actions.Children.Add(delete);
            }
            dlg.ContentRendered+=delegate{name.Focus();name.CaretIndex=name.Text.Length;};
            return dlg.ShowDialog()==true;
        }
        private void ShowList() { OpenTaskList(this); }
        private void OpenTaskList(Window host,bool weekly=false)
        {
            if(book.Error!=null){MessageBox.Show(this,book.Error,"任务只读");return;}
            var dlg=Sheet(host,"任务清单",660);
            var body=new StackPanel{Margin=new Thickness(20)};
            dlg.Content=body;
            var bar=new DockPanel();
            body.Children.Add(bar);
            var add=ActionButton("＋ 新建",85,delegate{
                var item=new PlanItem();
                if(EditForm(dlg,item,"新建任务","添加")) SaveOne(dlg,item);
            },true);
            DockPanel.SetDock(add,Dock.Right);bar.Children.Add(add);
            var summary=LabelText("",18,Ink);summary.FontWeight=FontWeights.SemiBold;bar.Children.Add(summary);
            var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-5,16,0,12)};
            body.Children.Add(tabs);
            var rows=new StackPanel();
            var view=new ScrollViewer {Content=rows,Height=Math.Min(360,SystemParameters.WorkArea.Height*0.52),
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            DesktopStyle.Scroll(view);
            body.Children.Add(view);
            string[] names={"未完成","待办","逾期","已完成","全部",weekOffset==0?"本周":"所选周"};
            int tab=weekly?5:0;
            Action draw=null;
            draw=delegate{
                tabs.Children.Clear();rows.Children.Clear();
                var week=book.Items.Where(InDisplayedWeek).ToList();
                summary.Text=tab==5?displayedMonday.ToString("M/d")+" – "+displayedMonday.AddDays(6).ToString("M/d")+
                    "    已完成 "+week.Count(i=>i.Done)+" / "+week.Count:"任务清单    "+book.Items.Count(i=>!i.Done)+" 项未完成";
                for(int j=0;j<names.Length;j++){
                    int index=j;
                    tabs.Children.Add(ActionButton(names[j],76,delegate{tab=index;draw();view.ScrollToTop();},j==tab));
                }
                foreach(var task in book.Items.Where(i=>tab==5?InDisplayedWeek(i):tab==4 || (tab==3 ? i.Done : !i.Done &&
                    (tab==0 || (tab==1 ? !i.Day.HasValue : IsOverdue(i)))))
                    .OrderBy(i=>i.Done).ThenBy(i=>i.Day).ThenBy(i=>i.Clock)) {
                    var item=task;
                    var row=new DockPanel{Margin=new Thickness(3,9,5,9)};
                    rows.Children.Add(row);
                    var remove=ActionButton("删除",55,delegate{if(DeleteTask(dlg,item))draw();});
                    remove.Foreground=Rust;
                    remove.ToolTip="删除「"+item.Title+"」";
                    DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
                    var edit=ActionButton("编辑",59,delegate{EditItem(dlg,item);draw();});
                    DockPanel.SetDock(edit,Dock.Right);row.Children.Add(edit);
                    if(!item.Done && (!item.Day.HasValue || item.Day.Value.Year<9998)){
                        var later=ActionButton(item.Day.HasValue?"顺延一天":"明天做",84,delegate{MoveLater(dlg,item);draw();});
                        DockPanel.SetDock(later,Dock.Right);row.Children.Add(later);
                    }
                    row.Children.Add(CheckControl(dlg,item,draw));
                    var stack=new StackPanel();
                    row.Children.Add(stack);
                    var title=LabelText(item.Title,14,Ink);title.ToolTip=item.Title;stack.Children.Add(title);
                    DesktopStyle.Strike(title,item.Done,item.Id==transitioning);
                    bool late=!item.Done && IsOverdue(item);
                    stack.Children.Add(LabelText((late?"已逾期   ":"")+(item.Day.HasValue && item.Day.Value.Year!=DateTime.Today.Year?
                        item.Day.Value.Year+"年":"")+item.When,12,late?Rust:Muted));
                }
                if(rows.Children.Count==0) rows.Children.Add(LabelText(tab==1?"没有待办。在速记框输入不带日期的事项，即可放到这里。":"这里暂时没有任务。",14,Muted));
            };
            add.Click+=delegate{tab=4;draw();};
            draw();dlg.ShowDialog();
        }
    }
}
