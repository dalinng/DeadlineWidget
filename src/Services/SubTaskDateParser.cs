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
                    if (TryParse(st.text, item.GetDueDate(), out due))
                        found.Add(new SubTaskDateGuess { Parent = item, Task = st, Due = due });
                }
            }
            return found;
        }

        // A date without a year takes the one that lands nearest to the parent deadline
        public static bool TryParse(string text, DateTime parentDue, out DateTime due)
        {
            due = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();

            foreach (Match m in DateRx.Matches(s))
            {
                DateTime day;
                if (!TryGetDay(m, parentDue, out day)) continue;
                due = day + GetTime(s.Remove(m.Index, m.Length).Insert(m.Index, " "));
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
        private static TimeSpan GetTime(string s)
        {
            int from = 0, to = 24;
            var fallback = new TimeSpan(23, 59, 0);
            Match session = SessionRx.Match(s);
            if (session.Success)
            {
                switch (session.Value)
                {
                    case "sáng": from = 4; to = 12; fallback = new TimeSpan(12, 0, 0); break;
                    case "trưa": from = 11; to = 14; fallback = new TimeSpan(13, 0, 0); break;
                    case "chiều": from = 12; to = 19; fallback = new TimeSpan(18, 0, 0); break;
                    case "tối": from = 17; to = 24; fallback = new TimeSpan(22, 0, 0); break;
                }
            }

            TimeSpan? best = null;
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
                best = t;
            }
            return best ?? fallback;
        }
    }
}
