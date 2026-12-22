using System;
using System.Collections.Generic;
using System.Globalization;

namespace DeadlineWidget.Models
{
    public class SubTaskItem
    {
        public string text { get; set; }
        public bool done { get; set; }

        public SubTaskItem()
        {
            text = "";
            done = false;
        }

        public SubTaskItem(string text, bool done)
        {
            this.text = text ?? "";
            this.done = done;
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

        // Clean English countdown strings (e.g. "2d left", "9h 41m left", "39m left", "Overdue 15m")
        public string GetRemainingText(DateTime now)
        {
            if (completed) return "Done";
            TimeSpan span = GetDueDate() - now;
            if (span.TotalSeconds <= 0)
            {
                TimeSpan over = span.Negate();
                if (over.TotalMinutes < 60)
                    return string.Format("Overdue {0}m", Math.Max(1, (int)Math.Floor(over.TotalMinutes)));
                if (over.TotalHours < 24)
                    return string.Format("Overdue {0}h {1}m", (int)Math.Floor(over.TotalHours), over.Minutes);
                return string.Format("Overdue {0}d", (int)Math.Floor(over.TotalDays));
            }
            if (span.TotalMinutes < 60)
                return string.Format("{0}m left", Math.Max(1, (int)Math.Ceiling(span.TotalMinutes)));
            if (span.TotalHours < 24)
                return string.Format("{0}h {1}m left", (int)Math.Floor(span.TotalHours), span.Minutes);
            int days = (int)Math.Ceiling(span.TotalDays);
            return string.Format("{0}d left", days);
        }

        public string GetShortBadgeText(DateTime now)
        {
            if (completed) return "Done";
            TimeSpan span = GetDueDate() - now;
            if (span.TotalSeconds <= 0) return "Overdue";
            if (span.TotalMinutes < 60) return string.Format("{0}m", Math.Max(1, (int)Math.Ceiling(span.TotalMinutes)));
            if (span.TotalHours < 24) return string.Format("{0}h {1}m", (int)Math.Floor(span.TotalHours), span.Minutes);
            int days = (int)Math.Ceiling(span.TotalDays);
            return string.Format("{0}d", days);
        }

        public string GetCompactCircleText(DateTime now)
        {
            if (completed) return "";
            TimeSpan span = GetDueDate() - now;
            if (span.TotalSeconds <= 0)
            {
                TimeSpan over = span.Negate();
                if (over.TotalMinutes < 60) return string.Format("-{0}m", Math.Max(1, (int)Math.Floor(over.TotalMinutes)));
                if (over.TotalHours < 24) return string.Format("-{0}h", Math.Max(1, (int)Math.Floor(over.TotalHours)));
                return string.Format("-{0}d", Math.Max(1, (int)Math.Floor(over.TotalDays)));
            }
            if (span.TotalMinutes < 60)
                return string.Format("{0}m", Math.Max(1, (int)Math.Ceiling(span.TotalMinutes)));
            if (span.TotalHours < 24)
                return string.Format("{0}h{1:D2}", (int)Math.Floor(span.TotalHours), span.Minutes);
            int days = (int)Math.Ceiling(span.TotalDays);
            return string.Format("{0}d", days);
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
