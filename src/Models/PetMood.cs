using System;
using System.Collections.Generic;

namespace DeadlineWidget.Models
{
    public enum PetMood
    {
        Chill,      // > 24h or no active deadlines
        Focused,    // < 24h left (attentive, calm)
        Alert,      // <= 60 min or overdue (clear alert status)
        Celebrate   // brief calm celebration when completing a deadline
    }

    public enum PetUrgencyLevel
    {
        Normal,     // > 60 min or no active deadlines
        Under1Hour, // 30 < rem <= 60 min
        Under30Min, // 15 < rem <= 30 min
        Under15Min  // <= 15 min or overdue
    }

    public enum DeadlineUrgency
    {
        Completed,
        Normal,     // > 3 days
        Soon,       // 1 - 3 days
        Today,      // < 24 hours
        Overdue     // <= 0
    }

    public static class DeadlineAnalyzer
    {
        // Zero-allocation single-pass scan (replaces LINQ Where/OrderBy/ToList on hot paths)
        public static PetMood ComputeMood(IList<DeadlineItem> items, DateTime now, out DeadlineItem nearest)
        {
            nearest = null;
            if (items == null || items.Count == 0) return PetMood.Chill;

            DateTime bestDue = DateTime.MaxValue;
            for (int i = 0; i < items.Count; i++)
            {
                var x = items[i];
                if (x == null || x.completed || string.IsNullOrWhiteSpace(x.title))
                    continue;
                DateTime d = x.GetDueDate();
                if (d < bestDue)
                {
                    bestDue = d;
                    nearest = x;
                }
            }

            if (nearest == null) return PetMood.Chill;

            TimeSpan span = bestDue - now;
            if (span.TotalMinutes <= 60.0) return PetMood.Alert;
            if (span.TotalHours < 24.0) return PetMood.Focused;
            return PetMood.Chill;
        }

        // Zero-allocation 4-tier urgency level for multi-level GIF pets (>1h / <=1h / <=30m / <=15m)
        public static PetUrgencyLevel ComputeUrgencyLevel(IList<DeadlineItem> items, DateTime now)
        {
            if (items == null || items.Count == 0) return PetUrgencyLevel.Normal;
            DateTime bestDue = DateTime.MaxValue;
            bool found = false;
            for (int i = 0; i < items.Count; i++)
            {
                var x = items[i];
                if (x == null || x.completed || string.IsNullOrWhiteSpace(x.title))
                    continue;
                DateTime d = x.GetDueDate();
                if (d < bestDue)
                {
                    bestDue = d;
                    found = true;
                }
            }
            if (!found) return PetUrgencyLevel.Normal;

            double remMin = (bestDue - now).TotalMinutes;
            if (remMin <= 15.0) return PetUrgencyLevel.Under15Min;
            if (remMin <= 30.0) return PetUrgencyLevel.Under30Min;
            if (remMin <= 60.0) return PetUrgencyLevel.Under1Hour;
            return PetUrgencyLevel.Normal;
        }

        public static int CountActive(IList<DeadlineItem> items)
        {
            if (items == null) return 0;
            int count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var x = items[i];
                if (x != null && !x.completed && !string.IsNullOrWhiteSpace(x.title))
                    count++;
            }
            return count;
        }

        public static string GetMoodLabel(PetMood mood)
        {
            switch (mood)
            {
                case PetMood.Chill: return "Ổn định";
                case PetMood.Focused: return "Sắp đến hạn (< 24g)";
                case PetMood.Alert: return "Đến hạn / Quá hạn";
                case PetMood.Celebrate: return "Đã hoàn thành";
                default: return "Ổn định";
            }
        }
    }
}
