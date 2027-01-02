using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ChineseWeeklyPlanner
{
    internal sealed partial class GlassWeekWindow
    {
        private static bool IsOverdue(PlanItem i){
            var now=DateTime.Now;
            string clock=null;
            return IsOverdue(i,now,ref clock);
        }
        private static bool IsOverdue(PlanItem i,DateTime now,ref string clock){
            if(i.Day!=now.Date)return i.Day<now.Date;
            if(!i.Deadline || i.Clock=="")return false;
            if(clock==null)clock=now.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture);
            return String.CompareOrdinal(i.End==""?i.Clock:i.End,clock)<0;
        }
        private StackPanel FindBlock(string id){
            foreach(var panel in taskCells)if(panel!=null)
                foreach(StackPanel row in panel.Children)if((string)row.Tag==id)return row;
            return null;
        }
        private void CollapseRemoved(StackPanel old){
            if(old==null || !old.IsVisible || !SystemParameters.ClientAreaAnimation){DrawTasks();return;}
            old.IsHitTestVisible=false;
            var fade=DesktopStyle.Tween(1,0,145);
            fade.Completed+=delegate{if(old.Parent!=null)DrawTasks();};
            old.BeginAnimation(OpacityProperty,fade);
            old.BeginAnimation(HeightProperty,DesktopStyle.Tween(old.ActualHeight,0,145));
        }
        private void ResetOrder(int d,int p){
            var edits=book.Items.Where(i=>i.Day==displayedMonday.AddDays(d)&&i.Slot==p&&i.Rank>=0).Select(i=>i.Copy()).ToList();
            foreach(var item in edits)item.Rank=-1;
            if(edits.Count>0)SaveItems(this,edits,null);
        }
        private void MoveBlock(string id,int d,int p,int index){
            var original=book.Items.Find(i=>i.Id==id);
            if(original==null)return;
            var moved=original.Copy();
            moved.Day=displayedMonday.AddDays(d);
            if(moved.Slot!=p && moved.Clock!=""){
                moved.Warning="原时间 "+moved.Clock+(moved.End==""?"":"–"+moved.End)+"，请填写新时间，留空仅保留时段。";
                moved.Clock=moved.End="";moved.Slot=p;
                if(!EditForm(this,moved,"调整时段","移动"))return;
                if(moved.Day!=displayedMonday.AddDays(d)||moved.Slot!=p||moved.Repeat!=0){SaveOne(this,moved);return;}
            }
            moved.Slot=p;
            if(SaveItems(this,Schedule.Arrange(book.Items,moved,index),null) && entry.Text=="")
                Status(original.Day==moved.Day && original.Slot==p?"已排序 · 右键可恢复时间顺序":"已移至 "+moved.When);
        }
        private void StopSeries(PlanItem seed){
            var ids=new HashSet<string>(book.Items.Where(i=>i.Series==seed.Series && !i.Done && i.Day>seed.Day && i.Day>=DateTime.Today).Select(i=>i.Id));
            if(ids.Count==0){Status("没有后续未完成的重复任务");return;}
            if(MessageBox.Show(this,"删除此后尚未完成的 "+ids.Count+" 次安排？本次、过去日期和已完成记录将保留。","停止重复",
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            try{book.Commit(new PlanItem[0],null,ids);DrawTasks();}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"未保存");}
        }
        private void AddOrderingCommands(PlanItem item,ContextMenu menu){
            var sort=new MenuItem{Header="此格按时间排序"};
            sort.Click+=delegate{ResetOrder((item.Day.Value-displayedMonday).Days,item.Slot);};
            menu.Items.Insert(1,sort);
            if(item.Series!=""){
                var stop=new MenuItem{Header="停止后续重复…"};
                stop.Click+=delegate{StopSeries(item);};menu.Items.Insert(2,stop);
            }
        }
        private void BindMove(StackPanel block,PlanItem item){
            Point? origin=null;
            block.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                origin=null;
                var label=e.OriginalSource as TextBlock;
                if(label!=null && activeRename==null && label.CaptureMouse())origin=e.GetPosition(this);
            };
            block.PreviewMouseLeftButtonUp+=delegate{
                if(origin.HasValue && block.IsMouseCaptureWithin)Mouse.Capture(null);
                origin=null;
            };
            block.LostMouseCapture+=delegate{origin=null;};
            block.PreviewMouseMove+=delegate(object sender,MouseEventArgs e){
                if(!origin.HasValue || e.LeftButton!=MouseButtonState.Pressed)return;
                var delta=e.GetPosition(this)-origin.Value;
                if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                origin=null;Mouse.Capture(null);dragId=item.Id;block.Opacity=.45;
                try{DragDrop.DoDragDrop(block,new DataObject("WeekJi.Move",item.Id),DragDropEffects.Move);}
                catch(System.Runtime.InteropServices.COMException){Status("拖动未完成，请重试",true);}
                finally{dragId=null;block.Opacity=1;ClearTarget();}
                e.Handled=true;
            };
        }
        private string dragId;
        private Border targetCell;
        private StackPanel marker;
        private void ClearTarget(){
            if(targetCell!=null)targetCell.BorderBrush=CellEdge(targetCell,targetCell.IsMouseOver);
            if(marker!=null)marker.Background=Brushes.Transparent;
            marker=null;targetCell=null;
        }
        private SolidColorBrush TodayEdge(bool active,bool hover){
            byte alpha=(byte)(hover?255:active?220:153);
            return lightText?Brush(alpha,132,249,218):Brush(alpha,5,106,98);
        }
        private Brush CellEdge(Border cell,bool hover){
            if(todayColumn>=0 && Grid.GetColumn(cell)==todayColumn+1)
                return TodayEdge(Grid.GetRow(cell)==activePeriod+1,hover);
            return hover ? (lightText?Brush(185,217,255,252):Brush(150,31,128,126)) :
                (lightText?Brush(52,255,255,255):Brush(42,255,255,255));
        }
        private int InsertAt(StackPanel tasks,DragEventArgs e,bool preview){
            int index=0;StackPanel last=null;
            foreach(StackPanel b in tasks.Children){
                if((string)b.Tag==dragId)continue;
                if(e.GetPosition(b).Y<b.ActualHeight/2){
                    if(preview)Mark(b,true);
                    return index;
                }
                last=b;index++;
            }
            var source=FindBlock(dragId);
            if(last!=null && (e.GetPosition(last).Y<=last.ActualHeight+4 || (source!=null && source.Parent==tasks))){
                if(preview)Mark(last,false);
                return index;
            }
            return -1;
        }
        private void Mark(StackPanel row,bool before){
            marker=row;
            var paint=new LinearGradientBrush();
            paint.StartPoint=new Point(0,before?0:1);paint.EndPoint=new Point(0,before?1:0);
            paint.GradientStops.Add(new GradientStop(AccentInk.Color,0));
            paint.GradientStops.Add(new GradientStop(Colors.Transparent,Math.Min(1,3/Math.Max(1,row.ActualHeight))));
            row.Background=paint;
        }
        private void BindCell(Border cell,StackPanel tasks,int d,int p){
            cell.MouseEnter+=delegate{cell.BorderBrush=CellEdge(cell,true);};
            cell.MouseLeave+=delegate{if(targetCell!=cell)cell.BorderBrush=CellEdge(cell,false);};
            cell.AllowDrop=true;
            cell.PreviewDragOver+=delegate(object o,DragEventArgs e){
                if(dragId==null)return;
                e.Handled=true;e.Effects=DragDropEffects.Move;
                ClearTarget();targetCell=cell;cell.BorderBrush=AccentInk;
                var scroll=cell.Child as ScrollViewer;
                if(scroll!=null){
                    double y=e.GetPosition(scroll).Y;
                    if(y<10)scroll.LineUp();else if(y>scroll.ActualHeight-10)scroll.LineDown();
                }
                InsertAt(tasks,e,true);
            };
            cell.PreviewDragLeave+=delegate{if(targetCell==cell)ClearTarget();};
            cell.PreviewDrop+=delegate(object o,DragEventArgs e){
                if(dragId==null)return;
                int at=InsertAt(tasks,e,false);string id=dragId;
                ClearTarget();e.Handled=true;e.Effects=DragDropEffects.Move;
                Dispatcher.BeginInvoke(new Action(delegate{MoveBlock(id,d,p,at);}));
            };
        }
    }
}
