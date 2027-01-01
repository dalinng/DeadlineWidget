using System;
using System.Collections.Generic;
using System.Globalization;

namespace DeadlineWidget.Models
{
    public class SubTaskItem
    {
        public string text { get; set; }
        public bool done { get; set; }
        public string id { get; set; }
        public string due { get; set; }          // "yyyy-MM-dd HH:mm", empty = no date of its own
        public string start { get; set; }        // "HH:mm" on the due day, empty = only an end time
        public List<int> notified { get; set; }  // minutes before due already reminded, plus the two marks below
        public string snoozedUntil { get; set; }

        public const string DueFormat = "yyyy-MM-dd HH:mm";
        public const int MorningMark = -1;
        public const int DueMark = -2;
        public const int StartMark = -3;

        public SubTaskItem() : this("", false) { }

        public SubTaskItem(string text, bool done)
        {
            this.text = text ?? "";
            this.done = done;
            id = Guid.NewGuid().ToString("N").Substring(0, 12);
            due = "";
            start = "";
            notified = new List<int>();
            snoozedUntil = "";
        }

        public SubTaskItem Copy()
        {
            return new SubTaskItem((text ?? "").Trim(), done)
            {
                id = id,
                due = due,
                start = start,
                notified = new List<int>(notified),
                snoozedUntil = snoozedUntil
            };
        }

        // Null without a start time, or when it is not before the end
        public DateTime? GetStart()
        {
            DateTime? end = GetDue();
            TimeSpan t;
            if (!end.HasValue || string.IsNullOrEmpty(start) || !TimeSpan.TryParseExact(start, @"hh\:mm", CultureInfo.InvariantCulture, out t)) return null;
            return t < end.Value.TimeOfDay ? end.Value.Date + t : (DateTime?)null;
        }

        // "14:00–18:00", or "18:00" without a start
        public string FormatTimes()
        {
            if (!GetDue().HasValue) return "";
            string end = GetDue().Value.ToString("HH:mm", CultureInfo.InvariantCulture);
            return GetStart().HasValue ? start + "–" + end : end;
        }

        public DateTime? GetDue()
        {
            DateTime dt;
            return !string.IsNullOrEmpty(due) && DateTime.TryParseExact(due, DueFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt)
                ? dt : (DateTime?)null;
        }
    }

    public class DeadlineItem
    {
        public string id { get; set; }
        public string title { get; set; }
        public string due { get; set; }
        public string tag { get; set; }
        public string tagColor { get; set; } // optional hex from ColorME pastel palette, empty = auto/default
        public int priority { get; set; } // 0 = Thuong, 1 = Quan trong, 2 = Khan cap
        public string note { get; set; }
        public bool completed { get; set; }
        public string completedAt { get; set; }
        public List<int> notifiedMilestones { get; set; }
        public string snoozedUntil { get; set; }
        public string lastOverdueNotify { get; set; }
        public string lastPeriodicNotify { get; set; }
        public List<SubTaskItem> subTasks { get; set; }

        public DeadlineItem()
        {
            id = Guid.NewGuid().ToString();
            title = "";
            due = "";
            tag = "";
            tagColor = "";
            priority = 0;
            note = "";
            completed = false;
            completedAt = "";
            notifiedMilestones = new List<int>();
            snoozedUntil = "";
            lastOverdueNotify = "";
            lastPeriodicNotify = "";
            subTasks = new List<SubTaskItem>();
        }

        private string _cachedDueRaw;
        private DateTime _cachedDueVal;

        public DateTime GetDueDate()
        {
            if (_cachedDueRaw == due && _cachedDueVal != DateTime.MinValue)
                return _cachedDueVal;

            DateTime dt;
            if (DateTime.TryParseExact(due, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt)
                || DateTime.TryParse(due, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                _cachedDueRaw = due;
                _cachedDueVal = dt;
                return dt;
            }
            return DateTime.Now.AddDays(1);
        }

        public DateTime? GetSnoozedUntil()
        {
            if (string.IsNullOrWhiteSpace(snoozedUntil)) return null;
            DateTime dt;
            if (DateTime.TryParseExact(snoozedUntil, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt;
            if (DateTime.TryParse(snoozedUntil, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt;
            return null;
        }

        public DateTime? GetLastOverdueNotify()
        {
            if (string.IsNullOrWhiteSpace(lastOverdueNotify)) return null;
            DateTime dt;
            if (DateTime.TryParseExact(lastOverdueNotify, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt;
            return null;
        }

        public DateTime? GetLastPeriodicNotify()
        {
            if (string.IsNullOrWhiteSpace(lastPeriodicNotify)) return null;
            DateTime dt;
            if (DateTime.TryParseExact(lastPeriodicNotify, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                return dt;
            return null;
        }

        public DeadlineUrgency GetUrgency(DateTime now)
        {
            if (completed) return DeadlineUrgency.Completed;
            TimeSpan span = GetDueDate() - now;
            if (span.TotalSeconds <= 0) return DeadlineUrgency.Overdue;
            if (span.TotalHours < 24) return DeadlineUrgency.Today;
            if (span.TotalDays <= 3) return DeadlineUrgency.Soon;
            return DeadlineUrgency.Normal;
        }

        // "1 day" / "2 days", "1 hour" / "3 hours", "1 min" / "5 mins"
        private static string Unit(int value, string unit)
        {
            return string.Format("{0} {1}{2}", value, unit, value == 1 ? "" : "s");
        }

        // Positive duration in words; whole days round up for time left, down for time overdue
        private static string FormatDuration(TimeSpan span, bool roundUp)
        {
            if (span.TotalMinutes < 60)
                return Unit(Math.Max(1, (int)(roundUp ? Math.Ceiling(span.TotalMinutes) : Math.Floor(span.TotalMinutes))), "min");
            if (span.TotalHours < 24)
            {
                string hours = Unit((int)Math.Floor(span.TotalHours), "hour");
                return span.Minutes == 0 ? hours : hours + " " + Unit(span.Minutes, "min");
            }
            return Unit((int)(roundUp ? Math.Ceiling(span.TotalDays) : Math.Floor(span.TotalDays)), "day");
        }

        // Countdown strings (e.g. "2 days left", "9 hours 41 mins left", "Overdue 15 mins")
        public string GetRemainingText(DateTime now)
        {
            if (completed) return "Done";
            return GetDueDate() > now ? FormatSpan(GetDueDate() - now) + " left" : FormatSpan(GetDueDate() - now);
        }

        // "2 days" ahead of time, "Overdue 2 days" after it
        public static string FormatSpan(TimeSpan span)
        {
            return span.TotalSeconds <= 0 ? "Overdue " + FormatDuration(span.Negate(), false) : FormatDuration(span, true);
        }

        // Unfinished sub-task with the earliest date of its own, or null
        public SubTaskItem GetNextSubTask()
        {
            SubTaskItem best = null;
            if (subTasks == null) return null;
            foreach (var st in subTasks)
            {
                if (st == null || st.done || !st.GetDue().HasValue) continue;
                if (best == null || st.GetDue().Value < best.GetDue().Value) best = st;
            }
            return best;
        }

        public int CountSubTasksDueBy(DateTime day)
        {
            int n = 0;
            if (completed || subTasks == null) return 0;
            foreach (var st in subTasks)
                if (st != null && !st.done && st.GetDue().HasValue && st.GetDue().Value.Date <= day.Date) n++;
            return n;
        }

        // Today tab: due (or overdue) itself, or has a sub-task that is
        public bool IsForToday(DateTime now)
        {
            return !completed && (GetDueDate().Date <= now.Date || CountSubTasksDueBy(now) > 0);
        }

        public string GetShortBadgeText(DateTime now)
        {
            if (completed) return "Done";
            TimeSpan span = GetDueDate() - now;
            if (span.TotalSeconds <= 0) return "Overdue";
            return FormatDuration(span, true);
        }

        // Two lines for the 46px circle: number on top, unit below. Only the largest unit fits;
        // the circle's tooltip carries the full text.
        public string GetCompactCircleText(DateTime now)
        {
            if (completed) return "";
            TimeSpan span = GetDueDate() - now;
            bool overdue = span.TotalSeconds <= 0;
            if (overdue) span = span.Negate();
            string text = span.TotalHours >= 1 && span.TotalHours < 24
                ? Unit((int)Math.Floor(span.TotalHours), "hour")
                : FormatDuration(span, !overdue);
            return (overdue ? "-" : "") + text.Replace(' ', '\n');
        }

        public static string FormatTime(DateTime dt)
        {
            return dt.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        public static string FormatPillTime(DateTime dt)
        {
            return dt.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        public static string FormatDateTime(DateTime dt)
        {
            return dt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
        }
    }
}
