using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace ChineseWeeklyPlanner
{
    internal sealed partial class QuickNotesPanel
    {
        private readonly Button historyButton = new Button { Width=27, Height=27, HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,3,5) };
        private readonly TextBox historyView = new TextBox { IsReadOnly=true, IsReadOnlyCaretVisible=false,
            AcceptsReturn=true, TextWrapping=TextWrapping.Wrap, BorderThickness=new Thickness(0),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto, Background=Brushes.Transparent, Padding=new Thickness(0) };
        private readonly TextBlock historyHint = new TextBlock { Text="待办事项删除后归档于此", TextAlignment=TextAlignment.Center,
            HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center,
            Opacity=.74, FontSize=13, TextWrapping=TextWrapping.Wrap, IsHitTestVisible=false };
        private NoteDocument archivedNotes=NoteDocument.Read("");
        private Grid editorLayer;
        private Button saveNotes;
        private bool inHistory;
        private string history="", savedHistory="";
        private Dictionary<int,string> originals = new Dictionary<int,string>();

        // Share immutable history strings across native text undo units.
        private sealed class Snapshot
        {
            internal Dictionary<int,bool> Marks;
            internal Dictionary<int,string> Originals;
            internal string History;
        }

        private Snapshot Capture()
        {
            return new Snapshot { Marks=new Dictionary<int,bool>(notes.Marks),
                Originals=new Dictionary<int,string>(originals), History=history };
        }

        private void TrackRemoved(NoteDocument next,IEnumerable<TextChange> changes)
        {
            var edits=changes.OrderBy(c=>c.Offset).ToArray();
            var retained=new Dictionary<int,string>();
            var append=new StringBuilder();
            foreach(int start in notes.Boxes.Where(notes.IsDone))
            {
                int end=notes.LineEnd(start), delta=0;
                string row=notes.Text.Substring(start,end-start), full;
                if (!originals.TryGetValue(start,out full)) full=row;
                bool removed=false, touched=false;
                foreach(var edit in edits)
                {
                    int at=edit.Offset-delta, stop=at+edit.RemovedLength;
                    if(at>=end) break;
                    if(edit.RemovedLength>0 && stop>start)
                    {
                        touched=true;
                        if(at<=start && stop>=end && (edit.AddedLength==0 || stop>end || at<start))
                        { removed=true; break; }
                    }
                    if(stop<=start) delta+=edit.AddedLength-edit.RemovedLength;
                }
                int mapped=start+delta;
                if(!removed && touched && mapped>=0 && mapped<=next.Text.Length && next.IsBlankAt(mapped)
                    && edits.All(e=>e.AddedLength==0)) removed=true;
                if(removed) append.Append("☑ ").Append(full).Append("\r\n");
                else if(next.IsDone(mapped))
                {
                    string value=next.Text.Substring(mapped,next.LineEnd(mapped)-mapped);
                    if(value.Length>0 && value.Length<full.Length && (full.StartsWith(value,StringComparison.Ordinal)
                        || full.EndsWith(value,StringComparison.Ordinal))) retained[mapped]=full;
                }
            }
            originals=retained;
            if(append.Length!=0) history+=append.ToString();
        }

        // A journal keeps deletion and archival together across a failed write or power loss.
        private void RecoverPair()
        {
            string journal=file+".pending";
            if(!File.Exists(journal)) return;
            var pair=File.ReadAllLines(journal);
            if(pair.Length!=3 || pair[0]!="WeekJi-1") throw new IOException("随心记归档未完成，请保留 pending 文件。");
            var live=Encoding.UTF8.GetString(Convert.FromBase64String(pair[1]));
            var archived=Encoding.UTF8.GetString(Convert.FromBase64String(pair[2]));
            Program.WriteAtomic(file+".history",archived);
            Program.WriteAtomic(file,live);
            File.Delete(journal);
            savedHistory=archived;
        }

        private void SavePair(string live)
        {
            RecoverPair();
            if(history==savedHistory){Program.WriteAtomic(file,live);return;}
            Program.WriteAtomic(file+".pending","WeekJi-1\n"+Convert.ToBase64String(Encoding.UTF8.GetBytes(live))
                +"\n"+Convert.ToBase64String(Encoding.UTF8.GetBytes(history))+"\n");
            RecoverPair();
        }

        private void SetUpHistory()
        {
            DesktopStyle.Scroll(historyView);
            historyView.Margin=new Thickness(20,0,0,0);
            historyView.SizeChanged+=delegate{ QueueDecorations(); };
            historyView.IsVisibleChanged+=delegate{ QueueDecorations(); };
            historyView.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler(delegate{ QueueDecorations(); }));
            Panel.SetZIndex(decorations,1);
            AutomationProperties.SetName(historyView,"已归档的待办");
            historyView.Visibility=historyHint.Visibility=Visibility.Collapsed;
            editorLayer.Children.Add(historyView);
            editorLayer.Children.Add(historyHint);
        }

        private void AddHistoryButton(Grid header,Style style)
        {
            historyButton.Style=style;
            historyButton.ToolTip="历史记录";
            AutomationProperties.SetName(historyButton,"历史记录");
            historyButton.Content=new System.Windows.Shapes.Path {
                Data=Geometry.Parse("M1,7 A7,7 0 1 1 3,13 M1,3 V7 H5 M8,4.5 V8 L11,10"),
                StrokeThickness=1.5, StrokeLineJoin=PenLineJoin.Round, StrokeStartLineCap=PenLineCap.Round,
                StrokeEndLineCap=PenLineCap.Round, Width=16, Height=16, Stretch=Stretch.Uniform };
            ((System.Windows.Shapes.Path)historyButton.Content).SetBinding(System.Windows.Shapes.Path.StrokeProperty,
                new System.Windows.Data.Binding("Foreground"){Source=historyButton});
            header.Children.Add(historyButton);
            historyButton.Click+=delegate{ToggleHistory();};
        }

        private void ToggleHistory()
        {
            if(!inHistory && (readFailed || !TrySave(true))) return;
            inHistory=!inHistory;
            var heading=(TextBlock)title.Children[0];
            heading.Text=inHistory?"历史记录":"随心记";
            add.Visibility=inHistory?Visibility.Collapsed:Visibility.Visible;
            saveNotes.Visibility=inHistory?Visibility.Collapsed:Visibility.Visible;
            historyButton.ToolTip=inHistory?"返回随心记":"历史记录";
            AutomationProperties.SetName(historyButton,(string)historyButton.ToolTip);
            historyButton.Background=inHistory?Brush(95,46,190,165):Brush(18,255,255,255);
            decorations.Children.Clear();
            body.Visibility=inHistory?Visibility.Collapsed:Visibility.Visible;
            historyView.Visibility=inHistory?Visibility.Visible:Visibility.Collapsed;
            historyHint.Visibility=inHistory && history.Length==0?Visibility.Visible:Visibility.Collapsed;
            if(inHistory)
            {
                placeholder.Visibility=Visibility.Collapsed;
                archivedNotes=NoteDocument.Read(history.TrimEnd('\r','\n'));
                historyView.Text=archivedNotes.Text;
                QueueDecorations();
                historyView.ScrollToEnd();
                SetStatus("已归档 "+history.Count(c=>c=='\n')+" 项",55,145,120,null);
            }
            else
            {
                UpdatePlaceholder();
                SetStatus("自动保存到本地",110,145,159,null);
                QueueDecorations();
            }
        }
    }
}
