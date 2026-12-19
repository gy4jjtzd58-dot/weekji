using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ChineseWeeklyPlanner
{
    // A child control of the planner, with no window, tray icon or background
    // polling of its own. The existing notes.txt remains the source of truth.
    internal sealed class QuickNotesPanel : Grid, IDisposable
    {
        private readonly string file;
        private readonly TextBox body;
        private readonly TextBlock status;
        private readonly TextBlock placeholder;
        private readonly Ellipse statusDot;
        private readonly Border writingSurface;
        private readonly DispatcherTimer saveTimer;
        private bool dirty;
        private bool suspended;
        private bool ownerVisible;
        private bool disposed;
        private bool readFailed;
        private bool loading;

        internal string NotesText { get { return body.Text; } }
        internal bool HasUnsavedChanges { get { return dirty; } }

        internal QuickNotesPanel(string notesFile, Style buttonStyle)
        {
            file = notesFile;
            MinWidth = 168;
            SizeChanged+=delegate{
                bool compact=ActualWidth<218;
                writingSurface.Padding=compact?new Thickness(7,9,6,9):new Thickness(14,12,12,12);
                status.FontSize=compact?10:10.5;
            };
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(36) });

            TextBlock heading = new TextBlock
            {
                Text = "随心记",
                FontSize = 16,
                Foreground = Brush(255, 25, 34, 47),
                FontWeight = FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 5)
            };
            Children.Add(heading);

            writingSurface = new SmoothBorder
            {
                CornerRadius = new CornerRadius(25),
                BorderBrush = Brush(80, 255, 255, 255),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 12, 12, 12)
            };
            Grid.SetRow(writingSurface, 1);
            Children.Add(writingSurface);
            Grid writingLayout = new Grid();
            writingSurface.Child = writingLayout;
            body = new TextBox
            {
                AcceptsReturn = true,
                AcceptsTab = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                CaretBrush = Brush(255, 20, 112, 187),
                SelectionBrush = Brush(115, 118, 188, 244),
                SelectionOpacity = 0.65,
                FontWeight = FontWeights.Normal,
                Padding = new Thickness(0),
                FocusVisualStyle = null
            };
            AutomationProperties.SetName(body, "随心记内容");
            DesktopStyle.Scroll(body);
            writingLayout.Children.Add(body);
            writingLayout.Children.Add(decorations);
            body.SizeChanged += delegate { QueueDecorations(); };
            body.IsVisibleChanged += delegate { QueueDecorations(); };
            body.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate { QueueDecorations(); }));
            placeholder = new TextBlock
            {
                Text = "写下此刻想到的事…\n行首输入 12.2 可创建待办",
                Foreground = Brush(255, 115, 130, 146),
                FontSize = 14,
                Margin = new Thickness(1, 3, 0, 0),
                IsHitTestVisible = false
            };
            writingLayout.Children.Add(placeholder);

            Grid footer = new Grid { Margin = new Thickness(3, 4, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(footer, 2);
            Children.Add(footer);
            statusDot = new Ellipse
            {
                Width = 5,
                Height = 5,
                Fill = Brush(255, 110, 145, 159),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            };
            footer.Children.Add(statusDot);
            status = new TextBlock
            {
                Text = "自动保存到本地",
                Foreground = Brush(255, 86, 101, 119),
                FontSize = 10.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            Grid.SetColumn(status, 1);
            footer.Children.Add(status);
            Button save = new Button
            {
                Content = "保存",
                Width = 52,
                Height = 28,
                Style = buttonStyle,
                ToolTip = "立即保存（Ctrl+S）",
                Margin = new Thickness(5, 0, 0, 0)
            };
            AutomationProperties.SetName(save, "保存随心记");
            save.Click += delegate { if (readFailed && !dirty) LoadNotes(); else TrySave(true); };
            Grid.SetColumn(save, 2);
            footer.Children.Add(save);

            LoadNotes();
            saveTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
                { Interval = TimeSpan.FromMilliseconds(700) };
            saveTimer.Tick += delegate
            {
                saveTimer.Stop();
                if (CanAutosave) TrySave(false);
            };
            body.TextChanged += delegate(object sender, TextChangedEventArgs e)
            {
                UpdatePlaceholder();
                if (loading) return;
                TrackChanges(e);
                MarkDirty();
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || (e.Key != Key.S && e.Key != Key.Enter)) return;
                e.Handled = true;
                if (readFailed && !dirty) LoadNotes(); else TrySave(true);
            };
            ApplyAppearance(AppearanceSettings.CreateDefault().Notes);
        }

        // Keep a plain editor for IME, undo and paste. The date gutter follows
        // logical lines, while a long completed item can span several visual rows.
        private readonly Canvas decorations = new Canvas { ClipToBounds = true };
        private readonly HashSet<int> completed = new HashSet<int>();
        private readonly List<int> dated = new List<int>();
        private bool redrawPending;
        private int toggled=-1;
        private const string CheckedPrefix = "☑ ";
        private static readonly Regex DateAtStart = new Regex(@"^[ \t]*(?<date>" + LocalRules.CalendarDate + ")");
        internal static bool IsDatedNote(string line)
        {
            Match match = DateAtStart.Match(line);
            if (!match.Success) return false;
            var parts = Regex.Matches(match.Groups["date"].Value, "[0-9]+");
            int year = parts.Count == 3 ? Int32.Parse(parts[0].Value) : 2000;
            int month = Int32.Parse(parts[parts.Count-2].Value);
            int day = Int32.Parse(parts[parts.Count-1].Value);
            return year > 0 && month >= 1 && month <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);
        }

        private static readonly Regex NoteLines = new Regex(@"[^\r\n]+");
        private void ReadChecklist(string stored)
        {
            completed.Clear();
            int removed = 0;
            string plain = NoteLines.Replace(stored, delegate(Match m) {
                if (!m.Value.StartsWith(CheckedPrefix, StringComparison.Ordinal) ||
                    !IsDatedNote(m.Value.Substring(CheckedPrefix.Length))) return m.Value;
                completed.Add(m.Index - removed);
                removed += CheckedPrefix.Length;
                return m.Value.Substring(CheckedPrefix.Length);
            });
            body.Text = plain;
            IndexLines();
        }

        private string ChecklistText()
        {
            return NoteLines.Replace(body.Text, m => completed.Contains(m.Index) ? CheckedPrefix + m.Value : m.Value);
        }

        private void IndexLines()
        {
            dated.Clear();
            foreach (Match line in NoteLines.Matches(body.Text))
                if (IsDatedNote(line.Value)) dated.Add(line.Index);
            completed.IntersectWith(dated);
            double gutter = dated.Count == 0 ? 0 : 20;
            body.Margin = new Thickness(gutter,0,0,0);
            QueueDecorations();
        }

        private void TrackChanges(TextChangedEventArgs e)
        {
            // Follow the original date when text or a new row is inserted above it.
            var ordered = e.Changes.OrderBy(c => c.Offset).ToArray();
            var updated = new HashSet<int>();
            foreach (int start in completed)
            {
                int pos = start;
                bool keep = true;
                int delta = 0;
                foreach (var change in ordered)
                {
                    int oldOffset = change.Offset - delta;
                    if (oldOffset > start) break;
                    if (oldOffset + change.RemovedLength > start) { keep = false; break; }
                    delta += change.AddedLength - change.RemovedLength;
                    pos = start + delta;
                }
                if (keep) updated.Add(pos);
            }
            completed.Clear();
            completed.UnionWith(updated);
            IndexLines();
        }

        private void MarkDirty()
        {
            dirty = true;
            SetStatus("正在保存…", 110, 130, 148, null);
            saveTimer.Stop();
            if (CanAutosave) saveTimer.Start();
        }

        private void QueueDecorations()
        {
            if (disposed || redrawPending) return;
            redrawPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate {
                try { if (!disposed) RenderChecklist(); }
                finally { redrawPending = false; }
            }));
        }

        private void RenderChecklist()
        {
            int animate=toggled;
            toggled=-1;
            decorations.Children.Clear();
            body.OpacityMask = null;
            if (dated.Count == 0 || body.ActualHeight <= 0 || body.ActualWidth <= 0) return;
            string text = body.Text;
            var fade = new LinearGradientBrush { StartPoint=new Point(0,0), EndPoint=new Point(0,1) };
            var dim = Color.FromArgb(110,0,0,0);
            double h = body.ActualHeight;
            // Use text positions rather than line indices: WPF can round line
            // indices differently at non-integer display scaling.
            int low=0, high=dated.Count;
            while (low < high)
            {
                int mid=(low+high)/2;
                Rect a=body.GetRectFromCharacterIndex(dated[mid],false);
                if (!a.IsEmpty && a.Bottom<0) low=mid+1;
                else high=mid;
            }
            for (int index=Math.Max(0,low-1); index<dated.Count; index++)
            {
                int key=dated[index];
                Rect left=body.GetRectFromCharacterIndex(key,false);
                if (left.IsEmpty) continue;
                if (left.Top>=h) break;
                bool done=completed.Contains(key);
                double middle=left.Top+left.Height/2;
                int end=text.IndexOfAny(new[]{'\r','\n'},key);
                if (end<0) end=text.Length;
                if (left.Bottom>0)
                {
                    var check = new CheckBox { IsChecked=done, Width=16, Height=16, Cursor=Cursors.Hand,
                        VerticalContentAlignment=VerticalAlignment.Center, ToolTip=done?"恢复待办":"标记完成" };
                    DesktopStyle.Box(check,key==animate);if(lightText)check.BorderBrush=Brushes.White;
                    AutomationProperties.SetName(check, (done?"恢复待办 ":"标记完成 ")+text.Substring(key,end-key).Trim());
                    Canvas.SetLeft(check,1);
                    Canvas.SetTop(check,Math.Round(middle-8));
                    check.Click += delegate {
                        if (readFailed || !dated.Contains(key)) return;
                        if (!completed.Remove(key)) completed.Add(key);
                        toggled=key;
                        MarkDirty();
                        TrySave(false);
                        QueueDecorations();
                    };
                    decorations.Children.Add(check);
                }
                if (!done) continue;
                int start=key;
                while (start<end && !left.IsEmpty && left.Top<h)
                {
                    // Find the first character of the next wrapped row.
                    int next=start+1, limit=end;
                    while (next<limit)
                    {
                        int mid=(next+limit)/2;
                        Rect pos=body.GetRectFromCharacterIndex(mid,false);
                        if (!pos.IsEmpty && pos.Top<left.Top+left.Height/2) next=mid+1;
                        else limit=mid;
                    }
                    Rect right=body.GetRectFromCharacterIndex(next-1,true);
                    if (left.Bottom>0 && !right.IsEmpty)
                    {
                        middle=left.Top+left.Height/2;
                        var strike=new Line {
                            X1=body.Margin.Left+left.Left, X2=body.Margin.Left+right.Right,
                            Y1=middle, Y2=middle, IsHitTestVisible=false,
                            Stroke=body.Foreground, StrokeThickness=1.1, Opacity=0.52 };
                        decorations.Children.Add(strike);
                        if(key==animate)strike.BeginAnimation(Line.X2Property,DesktopStyle.Tween(strike.X1,strike.X2,220));
                        double top=Math.Max(0,left.Top/h), bottom=Math.Min(1,left.Bottom/h);
                        fade.GradientStops.Add(new GradientStop(Colors.Black,top));
                        fade.GradientStops.Add(new GradientStop(dim,top));
                        fade.GradientStops.Add(new GradientStop(dim,bottom));
                        fade.GradientStops.Add(new GradientStop(Colors.Black,bottom));
                    }
                    start=next;
                    if (start<end) left=body.GetRectFromCharacterIndex(start,false);
                }
            }
            if (fade.GradientStops.Count != 0) { fade.Freeze(); body.OpacityMask = fade; }
        }


        private bool CanAutosave { get { return !disposed && !suspended && ownerVisible; } }

        internal void FocusNotes()
        {
            if (disposed || !ownerVisible) return;
            body.Focus();
            Keyboard.Focus(body);
            body.CaretIndex = body.Text.Length;
        }

        internal void SetOwnerVisible(bool visible)
        {
            ownerVisible = visible;
            saveTimer.Stop();
            if (dirty && CanAutosave) saveTimer.Start();
        }

        internal void SetBackgroundSuspended(bool value)
        {
            if (disposed || suspended == value) return;
            saveTimer.Stop();
            suspended = value;
            if (dirty && CanAutosave) saveTimer.Start();
        }

        private bool lightText;
        private AppearanceProfile currentStyle;
        internal void Contrast(bool white){
            lightText=white;
            ((TextBlock)Children[0]).Foreground=white?Brushes.White:Brush(255,25,34,47);
            status.Foreground=white?Brushes.White:Brush(255,86,101,119);
            placeholder.Foreground=white?Brush(190,255,255,255):Brush(255,94,111,127);
            ((Button)((Grid)Children[2]).Children[2]).Foreground=white?Brushes.White:Brushes.Black;
            ApplyAppearance(currentStyle);
        }
        internal void ApplyAppearance(AppearanceProfile profile)
        {
            AppearanceProfile appearance = profile == null ? AppearanceSettings.CreateDefault().Notes : profile.Clone();
            appearance.Normalize();currentStyle=appearance;
            body.FontSize = appearance.FontSize;
            SolidColorBrush textBrush = new SolidColorBrush(lightText?Colors.White:AppearanceSettings.TextColor(appearance, true));
            textBrush.Freeze();
            body.Foreground = textBrush;
            body.SetValue(Block.LineHeightProperty, appearance.LineHeight);
            body.SetValue(Block.LineStackingStrategyProperty, LineStackingStrategy.BlockLineHeight);
            LinearGradientBrush background = new LinearGradientBrush(
                Color.FromArgb(AppearanceSettings.BackgroundAlpha(appearance, 2.0 / 3.0), 255, 255, 255),
                Color.FromArgb(AppearanceSettings.BackgroundAlpha(appearance, 1.0 / 3.0), 255, 255, 255),
                new Point(0, 0), new Point(0.8, 1));
            background.Freeze();
            writingSurface.Background = background;
            QueueDecorations();
        }

        internal bool TrySave(bool showError)
        {
            if (disposed) return !dirty;
            saveTimer.Stop();
            // A read error must never turn an untouched empty editor into an
            // overwrite of the user's existing file. The save button retries it.
            if (readFailed)
            {
                if (dirty)
                {
                    SetStatus("原内容未读出 · 暂不能覆盖", 190, 90, 90,
                        "请先检查 notes.txt 的读取权限，原文件尚未修改。\n" + file);
                    return false;
                }
                // No edit is at risk, so a read-only failure need not trap the
                // user in the app. An explicit Save button retries the read.
                return true;
            }
            if (!dirty) return true;
            try
            {
                Program.WriteAtomic(file, ChecklistText());
                dirty = false;
                SetStatus("已保存 · " + DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture),
                    55, 145, 120, null);
                return true;
            }
            catch (Exception ex)
            {
                SetStatus(showError ? "保存失败 · 请检查权限或空间后重试" : "保存失败 · 请重试",
                    190, 90, 90, ex.Message);
                return false;
            }
        }

        private bool LoadNotes()
        {
            loading = true;
            try
            {
                // ReadText treats an absent file as empty and creates no files.
                ReadChecklist(Program.ReadText(file));
                readFailed = false;
                body.IsReadOnly = false;
                UpdatePlaceholder();
                SetStatus("自动保存到本地", 110, 145, 159, null);
                return true;
            }
            catch (Exception ex)
            {
                readFailed = true;
                body.IsReadOnly = true;
                UpdatePlaceholder();
                placeholder.Visibility = Visibility.Collapsed;
                SetStatus("读取失败 · 点保存重试", 190, 90, 90, ex.Message);
                return false;
            }
            finally { loading = false; }
        }

        private void UpdatePlaceholder()
        {
            placeholder.Visibility = body.Text.Length == 0 && !readFailed ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SetStatus(string text, byte red, byte green, byte blue, string detail)
        {
            status.Text = text;
            status.ToolTip = detail;
            statusDot.Fill = Brush(255, red, green, blue);
        }

        private static SolidColorBrush Brush(byte alpha, byte red, byte green, byte blue)
        {
            SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
            brush.Freeze();
            return brush;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            saveTimer.Stop();
        }
    }
}
