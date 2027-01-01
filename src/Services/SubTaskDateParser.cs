using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DeadlineWidget.Models;

namespace DeadlineWidget.Services
{
    public class SubTaskDateGuess
    {
        public DeadlineItem Parent;
        public SubTaskItem Task;
        public DateTime Due;
        public string Start; // "HH:mm" or ""
    }

    // Reads a due date out of a sub-task's name: "06/01 tối: Làm đề", "14/01 chiều (16g-17g): Ôn", "5 tháng 1: Nộp bài"
    public static class SubTaskDateParser
    {
        private static readonly Regex DateRx = new Regex(
            @"(?<![\d/.,])(\d{1,2})(?:/|\s+tháng\s+)(\d{1,2})(?:/(\d{4}|\d{2}))?(?![\d/])", RegexOptions.CultureInvariant);
        private static readonly Regex TimeRx = new Regex(
            @"(?<!\d)(\d{1,2})\s*(?::(\d{2})|(?:giờ|g|h)\s*(\d{2})?)(?![\d\p{L}])", RegexOptions.CultureInvariant);
        private static readonly Regex SessionRx = new Regex(
            @"(?<!\p{L})(sáng|trưa|chiều|tối)(?!\p{L})", RegexOptions.CultureInvariant);

        private const string TimePattern = @"\d{1,2}\s*(?::\d{2}|(?:giờ|g|h)\s*(?:\d{2})?)(?![\d\p{L}])";
        private static readonly Regex TimeRangeRx = new Regex(
            @"(?<!\d)" + TimePattern + @"(?:\s*[-–]\s*" + TimePattern + ")*", RegexOptions.CultureInvariant);
        private static readonly Regex PrefixRx = new Regex(
            @"^\s*(?:(?:sáng|trưa|chiều|tối|ngày)\s+)?\d{1,2}(?:/|\s+tháng\s+)\d{1,2}(?:/\d{2,4})?(?![\d/])"
            + @"(?:\s*(?:sáng|trưa|chiều|tối)(?!\p{L}))?(?:\s*\(\s*" + TimePattern + @"(?:\s*[-–]\s*" + TimePattern + @")*\s*\))?\s*[:\-–,]?\s*",
            RegexOptions.CultureInvariant);

        // 0 = morning, 1 = afternoon, 2 = evening. The default times 12:00 and 18:00 end their own part of the day.
        public static int SlotOf(TimeSpan time)
        {
            return time <= TimeSpan.FromHours(12) ? 0 : (time <= TimeSpan.FromHours(18) ? 1 : 2);
        }

        // "06/01 tối: Làm đề" -> "Làm đề", as long as the name agrees with the real date
        public static string StripDate(string text, DateTime parentDue, DateTime due)
        {
            string s = (text ?? "").Normalize(NormalizationForm.FormC);
            DateTime named;
            if (!TryParse(s, parentDue, out named) || named.Date != due.Date) return s;
            string rest = s.Substring(PrefixRx.Match(s.ToLowerInvariant()).Length).Trim();
            return rest.Length > 0 ? rest : s;
        }

        // Keeps the date written in a name in step when the sub-task moves; other names are returned unchanged
        public static string MoveDate(string text, DateTime parentDue, DateTime oldDue, DateTime newDue,
            string newTimes, bool timesChanged)
        {
            DateTime named, check;
            if (!TryParse(text, parentDue, out named) || named.Date != oldDue.Date) return text;
            string s = text.Normalize(NormalizationForm.FormC);
            string low = s.ToLowerInvariant();

            Match date = null;
            foreach (Match m in DateRx.Matches(low))
            {
                DateTime day;
                if (TryGetDay(m, parentDue, out day)) { date = m; break; }
            }
            var edits = new List<KeyValuePair<Capture, string>>();
            edits.Add(Edit(date.Groups[1], newDue.Day.ToString(date.Groups[1].Length == 2 ? "00" : "0", CultureInfo.InvariantCulture)));
            edits.Add(Edit(date.Groups[2], newDue.Month.ToString(date.Groups[2].Length == 2 ? "00" : "0", CultureInfo.InvariantCulture)));
            if (date.Groups[3].Success)
                edits.Add(Edit(date.Groups[3], newDue.ToString(date.Groups[3].Length == 4 ? "yyyy" : "yy", CultureInfo.InvariantCulture)));

            Match session = SessionRx.Match(low);
            if (session.Success && newDue.TimeOfDay != oldDue.TimeOfDay && SlotOf(newDue.TimeOfDay) != SlotOf(oldDue.TimeOfDay))
            {
                string word = new[] { "sáng", "chiều", "tối" }[SlotOf(newDue.TimeOfDay)];
                if (char.IsUpper(s[session.Index])) word = char.ToUpperInvariant(word[0]) + word.Substring(1);
                edits.Add(Edit(session, word));
            }

            // A written time such as "16g-17g" is replaced only when it was the old due time
            if (named == oldDue && timesChanged)
            {
                foreach (Match m in TimeRangeRx.Matches(low))
                {
                    if (m.Index < date.Index + date.Length && date.Index < m.Index + m.Length) continue;
                    if (!TryParse(low.Substring(date.Index, date.Length) + " " + (session.Success ? session.Value : "") + " " + m.Value, parentDue, out check)
                        || !TryParse(low.Remove(m.Index, m.Length), parentDue, out named)) continue;
                    if (check == oldDue && (named != oldDue || m.Value.IndexOfAny(new[] { '-', '–' }) >= 0))
                        edits.Add(Edit(m, newTimes));
                }
            }

            edits.Sort((a, b) => b.Key.Index.CompareTo(a.Key.Index));
            foreach (var e in edits) s = s.Remove(e.Key.Index, e.Key.Length).Insert(e.Key.Index, e.Value);
            return s;
        }

        private static KeyValuePair<Capture, string> Edit(Capture where, string value)
        {
            return new KeyValuePair<Capture, string>(where, value);
        }

        // Undated, unfinished sub-tasks whose name holds a date
        public static List<SubTaskDateGuess> Find(IEnumerable<DeadlineItem> items)
        {
            var found = new List<SubTaskDateGuess>();
            foreach (var item in items)
            {
                if (item == null || item.completed || item.subTasks == null) continue;
                foreach (var st in item.subTasks)
                {
                    if (st == null || st.done || st.GetDue().HasValue) continue;
                    DateTime due;
                    string start;
                    if (TryParse(st.text, item.GetDueDate(), out due, out start))
                        found.Add(new SubTaskDateGuess { Parent = item, Task = st, Due = due, Start = start });
                }
            }
            return found;
        }

        // A date without a year takes the one that lands nearest to the parent deadline
        public static bool TryParse(string text, DateTime parentDue, out DateTime due)
        {
            string start;
            return TryParse(text, parentDue, out due, out start);
        }

        // Start for a sub-task that only has an end: from its name, else the usual start of that part of the day
        public static string GuessStart(SubTaskItem st, DateTime parentDue)
        {
            DateTime? end = st.GetDue();
            DateTime named;
            string start;
            if (!end.HasValue) return "";
            if (TryParse(st.text, parentDue, out named, out start) && named == end.Value && start.Length > 0) return start;
            string time = end.Value.ToString("HH:mm", CultureInfo.InvariantCulture);
            return time == "12:00" ? "08:00" : (time == "18:00" ? "14:00" : (time == "22:00" ? "19:00" : ""));
        }

        public static bool TryParse(string text, DateTime parentDue, out DateTime due, out string start)
        {
            start = "";
            due = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();

            foreach (Match m in DateRx.Matches(s))
            {
                DateTime day;
                if (!TryGetDay(m, parentDue, out day)) continue;
                due = day + GetTime(s.Remove(m.Index, m.Length).Insert(m.Index, " "), out start);
                return true;
            }
            return false;
        }

        private static bool TryGetDay(Match m, DateTime parentDue, out DateTime day)
        {
            day = DateTime.MinValue;
            int d = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            int mo = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (m.Groups[3].Success)
            {
                int y = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                return TryMakeDay(y < 100 ? 2000 + y : y, mo, d, out day);
            }
            bool ok = false;
            for (int y = parentDue.Year - 1; y <= parentDue.Year + 1; y++)
            {
                DateTime c;
                if (!TryMakeDay(y, mo, d, out c)) continue;
                if (!ok || (c - parentDue.Date).Duration() < (day - parentDue.Date).Duration()) day = c;
                ok = true;
            }
            return ok;
        }

        private static bool TryMakeDay(int y, int mo, int d, out DateTime day)
        {
            day = DateTime.MinValue;
            if (y < 2000 || y > 2100 || mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo)) return false;
            day = new DateTime(y, mo, d);
            return true;
        }

        // The last written time wins, so "16g-17g" ends at 17:00. Otherwise the end of the part of day.
        private static TimeSpan GetTime(string s, out string start)
        {
            string usualStart = "";
            int from = 0, to = 24;
            var fallback = new TimeSpan(23, 59, 0);
            Match session = SessionRx.Match(s);
            if (session.Success)
            {
                switch (session.Value)
                {
                    case "sáng": from = 4; to = 12; fallback = new TimeSpan(12, 0, 0); usualStart = "08:00"; break;
                    case "trưa": from = 11; to = 14; fallback = new TimeSpan(13, 0, 0); usualStart = "11:30"; break;
                    case "chiều": from = 12; to = 19; fallback = new TimeSpan(18, 0, 0); usualStart = "14:00"; break;
                    case "tối": from = 17; to = 24; fallback = new TimeSpan(22, 0, 0); usualStart = "19:00"; break;
                }
            }

            TimeSpan? best = null, before = null;
            foreach (Match m in TimeRx.Matches(s))
            {
                string minText = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                int h = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int min = minText.Length > 0 ? int.Parse(minText, CultureInfo.InvariantCulture) : 0;
                if (min > 59) continue;
                if (session.Success && session.Value != "sáng" && h < 12 && h < from) h += 12;
                if (!session.Success && h < 6 && minText.Length == 0) continue; // "ôn 2h" is a duration
                var t = new TimeSpan(h, min, 0);
                if (h > 23 || t < TimeSpan.FromHours(from) || t > TimeSpan.FromHours(to)) continue;
                before = best;
                best = t;
            }
            start = !best.HasValue ? usualStart
                : (before.HasValue && before.Value < best.Value ? before.Value.ToString(@"hh\:mm", CultureInfo.InvariantCulture) : "");
            return best ?? fallback;
        }
    }
}
