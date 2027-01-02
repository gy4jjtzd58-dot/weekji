using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace ChineseWeeklyPlanner
{
    internal sealed partial class GlassWeekWindow
    {
        private bool lightText;
        private TextBlock entryHint,entryMark;
        private Button previewButton,contrastButton;
        private int contrastMode;
        private SolidColorBrush AccentInk { get{return lightText?Brush(255,169,255,237):Teal;} }
        private SolidColorBrush WarningInk { get{return lightText?Brush(255,255,206,142):Rust;} }

        private static void Slide(FrameworkElement element,double offset){
            var shift=new TranslateTransform();element.RenderTransform=shift;
            shift.BeginAnimation(TranslateTransform.XProperty,DesktopStyle.Tween(offset,0,175));
            element.BeginAnimation(OpacityProperty,DesktopStyle.Tween(.64,1,175));
        }
        private void RevealNotes(){
            if(!SystemParameters.ClientAreaAnimation)return;
            Slide(quickNotes,12);
            var calendar=(Grid)cellBorders[0,0].Parent;
            double w=calendar.ActualWidth;
            if(w<=0)return;
            calendar.UpdateLayout();
            if(calendar.ActualWidth<=0)return;
            var scale=new ScaleTransform();
            calendar.RenderTransform=scale;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,DesktopStyle.Tween(w/calendar.ActualWidth,1,175));
        }
        private void InitContrast(Grid calendar,Style style){
            string path=System.IO.Path.Combine(dataRoot,"contrast.txt");
            try{int.TryParse(Program.ReadText(path),out contrastMode);}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
            if(contrastMode<0||contrastMode>2)contrastMode=0;
            lightText=contrastMode==1;
            contrastButton=MakeButton("◐","壁纸与文字对比度",31,style);
            contrastButton.FontFamily=new FontFamily("Segoe UI Symbol");
            contrastButton.FontSize=17;contrastButton.BorderThickness=new Thickness(0);
            contrastButton.HorizontalAlignment=HorizontalAlignment.Left;
            contrastButton.Margin=new Thickness(0,0,0,5);
            var menu=Glass.Menu();contrastButton.ContextMenu=menu;
            contrastButton.Click+=delegate{menu.PlacementTarget=contrastButton;menu.IsOpen=true;};
            string[] labels={"浅色壁纸 · 深色字","深色壁纸 · 白色字","自动适应背景亮度"};
            for(int j=0;j<labels.Length;j++){
                int mode=j;
                var choice=new MenuItem{Header=labels[j],IsChecked=contrastMode==j};
                if(mode==2)choice.ToolTip="只在本机读取窗口内少量可见点的亮度，不保存图像。";
                choice.Click+=delegate{
                    contrastMode=mode;
                    foreach(MenuItem option in menu.Items)option.IsChecked=option==choice;
                    try{Program.WriteAtomic(path,mode.ToString());}catch(Exception){Status("对比度仅本次生效",true);}
                    if(mode==2)SampleContrast();else SetContrast(mode==1);
                };
                menu.Items.Add(choice);
            }
            calendar.Children.Add(contrastButton);
            var timer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromSeconds(12)};
            timer.Tick+=delegate{
                if(!CanMonitorContent || WindowState==WindowState.Minimized)return;
                CheckToday();
                if(contrastMode==2)SampleContrast();
                UpdateCounts(true);
            };
            Loaded+=delegate{timer.Start();Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(SampleContrast));};
            Closed+=delegate{timer.Stop();};
        }
        private int lateCount;
        private void UpdateCounts(bool periodic=false){
            // Use one timestamp for the whole scan and only format it for timed deadlines.
            var now=DateTime.Now;
            int pending=0,late=0;
            string clock=null;
            foreach(var item in book.Items){
                if(item.Done)continue;
                if(!item.Day.HasValue)pending++;
                else if(IsOverdue(item,now,ref clock))late++;
            }
            if(periodic && late==lateCount)return;
            lateCount=late;
            listButton.Content="待办 "+pending+"   ·   逾期 "+lateCount;
            listButton.Foreground=lateCount>0?WarningInk:AccentInk;
        }
        private void SetContrast(bool white){
            if(lightText==white || activeRename!=null || dragId!=null)return;
            lightText=white;ApplyAppearance(appearance);
        }
        private void PaintContrast(){
            var ink=lightText?Brushes.White:Ink;
            var muted=lightText?Brush(220,255,255,255):Muted;
            entry.Foreground=ink;entry.CaretBrush=ink;
            if(lightText)entryFrame.Background=Brush(30,10,29,43);
            entryFrame.BorderBrush=lightText?Brush(86,255,255,255):Brush(55,255,255,255);
            dateRange.Foreground=contrastButton.Foreground=previewButton.Foreground=ink;
            progress.Foreground=entryMark.Foreground=submit.Foreground=AccentInk;
            entryHint.Foreground=muted;
            ring.RingInk=AccentInk;ring.InvalidateVisual();
            var header=(Grid)((StackPanel)dateRange.Parent).Parent;
            foreach(var bar in header.Children.OfType<StackPanel>())
                foreach(var b in bar.Children.OfType<Button>())b.Foreground=ink;
            var calendar=(Grid)cellBorders[0,0].Parent;
            foreach(var row in calendar.Children.OfType<TextBlock>())row.Foreground=ink;
            for(int d=0;d<7;d++){
                dayNames[d].Foreground=dayDates[d].Foreground=ink;
            }
            quickNotes.Contrast(lightText);
            UpdatePreview();
        }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr handle);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr handle,IntPtr dc);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
        // Opt-in brightness only. Ignore covered points and use hysteresis to avoid flicker.
        private void SampleContrast(){
            if(contrastMode!=2 || !CanMonitorContent || !IsVisible || activeRename!=null || dragId!=null)return;
            var hwnd=new WindowInteropHelper(this).Handle;
            IntPtr dc=GetDC(IntPtr.Zero);if(dc==IntPtr.Zero)return;
            int sum=0,count=0;
            try{
                for(int x=1;x<=3;x++)for(int y=1;y<=3;y++){
                    Point q=PointToScreen(new Point(ActualWidth*x/4,ActualHeight*y/4));
                    var pos=new System.Drawing.Point((int)q.X,(int)q.Y);
                    if(WindowFromPoint(pos)!=hwnd)continue;
                    uint c=GetPixel(dc,pos.X,pos.Y);
                    if(c==UInt32.MaxValue)continue;
                    sum+=(int)((54*(c&255)+183*((c>>8)&255)+19*((c>>16)&255))>>8);count++;
                }
            }finally{ReleaseDC(IntPtr.Zero,dc);}
            if(count>=5)SetContrast(sum/count<(lightText?143:115));
        }
    }
}
