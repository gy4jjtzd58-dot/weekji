using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ChineseWeeklyPlanner
{
    // Editing offsets always refer to plain text, never to the serialized check marks.
    internal sealed class NoteDocument
    {
        private const string Checked = "☑ ", Unchecked = "☐ ";
        private static readonly Regex Lines = new Regex(@"[^\r\n]+");
        private static readonly Regex DateAtStart = new Regex(@"^[ \t]*(?<date>" + LocalRules.CalendarDate + ")");
        internal readonly string Text;
        // A present key means a manual task or a completed date. Ordinary dates need no metadata.
        internal readonly Dictionary<int, bool> Marks;
        internal readonly List<int> Boxes = new List<int>();
        internal readonly int EmptyTask = -1;

        internal NoteDocument(string text, Dictionary<int, bool> marks)
        {
            Text = text;
            Marks = new Dictionary<int, bool>();
            foreach (Match line in Lines.Matches(text))
            {
                bool done;
                if (marks.TryGetValue(line.Index, out done) && !String.IsNullOrWhiteSpace(line.Value))
                    Marks.Add(line.Index, done);
                if (Marks.ContainsKey(line.Index) || DateKey(line.Value) > 0) Boxes.Add(line.Index);
            }
            // A newly inserted checkbox may be on an empty line, including the end of the document.
            foreach (int start in marks.Keys)
            {
                if (start < 0 || start > text.Length || Marks.ContainsKey(start)) continue;
                if (start > 0 && text[start-1] != '\n' && text[start-1] != '\r') continue;
                if (LineEnd(start) != start) continue;
                EmptyTask = start;
                Marks.Add(start,false);
                Boxes.Add(start);
                Boxes.Sort();
                break;
            }
        }

        // Invalid dates stay in the free-text group. Keep yearless leap days valid.
        internal static int DateKey(string line)
        {
            return DateKey(line,DateTime.Today);
        }

        internal static int DateKey(string line, DateTime today)
        {
            Match match = DateAtStart.Match(line);
            if (!match.Success) return 0;
            var parts = Regex.Matches(match.Groups["date"].Value, "[0-9]+");
            int year = parts.Count == 3 ? Int32.Parse(parts[0].Value) : 2000;
            int month = Int32.Parse(parts[parts.Count-2].Value);
            int day = Int32.Parse(parts[parts.Count-1].Value);
            if (year <= 0 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year,month)) return 0;
            if (parts.Count != 3) year = LocalRules.YearForMonth(month,today,true);
            return year * 10000 + month * 100 + day;
        }

        internal static NoteDocument Read(string stored)
        {
            var marks = new Dictionary<int, bool>();
            int removed = 0;
            string text = Lines.Replace(stored, delegate(Match line) {
                string value = line.Value;
                bool done = value.StartsWith(Checked, StringComparison.Ordinal);
                if (!done && !value.StartsWith(Unchecked, StringComparison.Ordinal)) return value;
                string rest = value.Substring(Checked.Length);
                if (String.IsNullOrWhiteSpace(rest)) return value;
                marks.Add(line.Index - removed, done);
                removed += Checked.Length;
                return rest;
            });
            return new NoteDocument(text, marks);
        }

        internal string Serialize()
        {
            string stored = Lines.Replace(Text, delegate(Match line) {
                bool done;
                if (!Marks.TryGetValue(line.Index, out done)) return line.Value;
                return (done ? Checked : Unchecked) + line.Value;
            });
            // Never persist a placeholder if the user leaves before typing.
            if (EmptyTask < 0) return stored;
            int offset = EmptyTask + Marks.Keys.Count(i => i < EmptyTask) * Checked.Length;
            if (offset < stored.Length) return stored.Remove(offset,stored[offset]=='\r' && offset+1<stored.Length && stored[offset+1]=='\n' ? 2 : 1);
            return stored.TrimEnd('\r','\n');
        }

        internal bool IsDone(int key)
        {
            bool done;
            return Marks.TryGetValue(key, out done) && done;
        }

        internal void Toggle(int key)
        {
            if (IsDone(key) && DateKey(Text.Substring(key, LineEnd(key)-key)) > 0) Marks.Remove(key);
            else Marks[key] = !IsDone(key);
        }

        private static readonly char[] Breaks={'\r','\n'};
        internal int LineEnd(int start)
        {
            int end = Text.IndexOfAny(Breaks, start);
            return end < 0 ? Text.Length : end;
        }

        internal NoteDocument BeginTask(out int caret)
        {
            if (EmptyTask >= 0) { caret = EmptyTask; return this; }
            Match firstDate = Lines.Matches(Text).Cast<Match>().FirstOrDefault(m => DateKey(m.Value)>0);
            string separator = Newline();
            bool append = firstDate == null;
            int at = append ? Text.Length : firstDate.Index;
            string insert = append && (at == 0 || Text[at-1]=='\n' || Text[at-1]=='\r') ? "" : separator;
            caret = append ? at + insert.Length : at;
            var marks = new Dictionary<int, bool>();
            foreach (var entry in Marks)
                marks.Add(entry.Key < at ? entry.Key : entry.Key + insert.Length, entry.Value);
            marks.Add(caret,false);
            return new NoteDocument(Text.Insert(at,insert),marks);
        }

        private string Newline()
        {
            return Text.Contains("\n") && !Text.Contains("\r") ? "\n" : "\r\n";
        }

        internal bool IsBlankAt(int caret)
        {
            int start=caret;
            while (start>0 && Text[start-1]!='\r' && Text[start-1]!='\n') start--;
            return String.IsNullOrWhiteSpace(Text.Substring(start,LineEnd(start)-start));
        }

        internal NoteDocument Sorted(ref int caret)
        {
            return Sorted(ref caret,DateTime.Today);
        }

        // Compact empty slots and move marks by row identity, even with duplicate titles.
        internal NoteDocument Sorted(ref int caret, DateTime today, int clearedRow = -1)
        {
            var rows = Lines.Matches(Text).Cast<Match>().Where(m => !String.IsNullOrWhiteSpace(m.Value)).ToArray();
            var sorted = rows.OrderBy(m => DateKey(m.Value,today)).ToArray();
            var marks = new Dictionary<int, bool>();
            var result = new StringBuilder(Text.Length);
            int mapped = -1;
            string separator = Newline();
            for (int i = 0; i < sorted.Length; i++)
            {
                Match row = sorted[i];
                if (i > 0)
                {
                    Match previous = sorted[i-1];
                    int start = previous.Index + previous.Length;
                    // Preserve deliberate paragraph breaks inside free-form notes.
                    bool prose = row.Index > start && Boxes.BinarySearch(previous.Index)<0 && Boxes.BinarySearch(row.Index)<0
                        && !(clearedRow >= start && clearedRow < row.Index)
                        && !(EmptyTask >= start && EmptyTask < row.Index);
                    string gap = prose ? Text.Substring(start,row.Index-start) : separator;
                    if (prose && caret > start && caret < row.Index && String.IsNullOrWhiteSpace(gap))
                        mapped = result.Length + caret - start;
                    result.Append(String.IsNullOrWhiteSpace(gap) ? gap : separator);
                }
                bool done;
                if (Marks.TryGetValue(row.Index, out done)) marks.Add(result.Length, done);
                if (caret >= row.Index && caret <= row.Index + row.Length)
                    mapped = result.Length + caret - row.Index;
                result.Append(row.Value);
            }
            string text = result.ToString();
            if (text == Text && EmptyTask < 0) return this;
            // When a row disappears, leave the caret at the next row (or the end).
            if (mapped < 0)
            {
                int original = caret;
                int next = rows.Count(m => m.Index < original);
                mapped = next < sorted.Length ? sorted.Take(next).Sum(m => m.Length + separator.Length) : text.Length;
            }
            caret = mapped;
            return new NoteDocument(text, marks);
        }

        internal NoteDocument Edited(string text, IEnumerable<System.Windows.Controls.TextChange> changes)
        {
            var ordered = changes.OrderBy(c => c.Offset).ToArray();
            var marks = new Dictionary<int, bool>();
            foreach (var mark in Marks)
            {
                int start = mark.Key, delta = 0;
                bool keep = true;
                foreach (var change in ordered)
                {
                    int offset = change.Offset - delta;
                    if (offset > start) break;
                    if (offset == start)
                    {
                        // A replacement within a row keeps its box. Removing the row must
                        // never pass that box to whatever follows it.
                        int end = LineEnd(start);
                        if (offset + change.RemovedLength > end ||
                            (offset + change.RemovedLength == end && change.AddedLength == 0)) keep = false;
                        else if (change.AddedLength > 0)
                        {
                            string inserted = text.Substring(change.Offset, change.AddedLength);
                            int split = inserted.LastIndexOfAny(new[]{'\r','\n'});
                            if (split >= 0) delta += split + 1;
                        }
                        break;
                    }
                    if (offset + change.RemovedLength > start) { keep = false; break; }
                    delta += change.AddedLength - change.RemovedLength;
                }
                if (keep) marks[start + delta] = mark.Value;
            }
            return new NoteDocument(text, marks);
        }
    }
}
