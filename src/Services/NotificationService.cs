using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Threading;
using DeadlineWidget.App;
using DeadlineWidget.Models;
using DeadlineWidget.UI.Windows;

namespace DeadlineWidget.Services
{
    public class NotificationService
    {
        private readonly AppController _controller;
        private int _cachedMilestonesVer = -1;
        private int[] _sortedMilestones = new int[0];

        public NotificationService(AppController controller)
        {
            _controller = controller;
        }

        private int[] GetSortedMilestones()
        {
            int ver = _controller.DataVersion;
            if (_cachedMilestonesVer == ver && _sortedMilestones != null)
                return _sortedMilestones;

            var src = _controller.Config.notifyMilestones;
            if (src == null || src.Count == 0)
            {
                _sortedMilestones = new int[0];
            }
            else
            {
                var list = new List<int>(src.Count);
                for (int i = 0; i < src.Count; i++)
                {
                    int m = src[i];
                    if (!list.Contains(m)) list.Add(m);
                }
                list.Sort();
                list.Reverse(); // descending
                _sortedMilestones = list.ToArray();
            }
            _cachedMilestonesVer = ver;
            return _sortedMilestones;
        }

        // Called right when a deadline is created or its due date is edited:
        // Pre-skips milestones that were ALREADY strictly in the past so adding a 5-min deadline
        // never falsely fires "Còn 30 phút" or "Còn 1 ngày", and fires accurately on real upcoming milestones!
        public void InitializeMilestonesForNewDeadline(DeadlineItem item, DateTime now)
        {
            if (item == null) return;
            item.notifiedMilestones = new List<int>();
            item.snoozedUntil = "";
            item.lastOverdueNotify = "";
            item.lastPeriodicNotify = "";

            var milestones = _controller.Config.notifyMilestones ?? new List<int>();
            double remMin = (item.GetDueDate() - now).TotalMinutes;

            foreach (int m in milestones)
            {
                // Skip milestones that already passed by more than 0.5 min before creation (keep 0 = due time if future!)
                if (m > 0 && m > remMin + 0.5)
                    item.notifiedMilestones.Add(m);
            }
        }

        // Always provides clear Snooze options (including 15m whenever >= 14.5m left or overdue)
        // so the user NEVER loses the "Nhắc sau..." button near a milestone boundary!
        public List<int> ComputeSnoozeOptions(DeadlineItem item, DateTime now)
        {
            int preferred = Math.Max(5, _controller.Config.snoozeMinutes);
            var opts = new List<int>(2);
            if (item == null)
            {
                opts.Add(preferred);
                if (preferred != 15) opts.Add(15);
                opts.Sort();
                return opts;
            }

            double remMin = (item.GetDueDate() - now).TotalMinutes;
            if (remMin <= 0.0 || remMin >= 14.5)
            {
                // From 1 hour down to 15m (and overdue), ALWAYS include 15m + a secondary option (5m or user preferred)
                if (preferred == 15)
                {
                    opts.Add(5);
                    opts.Add(15);
                }
                else if (remMin <= 0.0 || preferred <= remMin + 0.5)
                {
                    opts.Add(preferred);
                    opts.Add(15);
                    opts.Sort();
                }
                else
                {
                    opts.Add(5);
                    opts.Add(15);
                }
                return opts;
            }

            if (remMin >= 10.0)
            {
                opts.Add(5);
                opts.Add(10);
                return opts;
            }
            if (remMin >= 5.0)
            {
                opts.Add(5);
                return opts;
            }
            if (remMin >= 2.0)
            {
                opts.Add(2);
                return opts;
            }
            opts.Add(1);
            return opts;
        }

        public int ComputeSmartSnoozeMinutes(DeadlineItem item, DateTime now)
        {
            var opts = ComputeSnoozeOptions(item, now);
            return opts.Count > 0 ? opts[opts.Count - 1] : 15;
        }

        public void CheckAndNotify(List<DeadlineItem> items, DateTime now)
        {
            var cfg = _controller.Config;
            if (!cfg.notifyEnabled || items == null || items.Count == 0)
                return;

            bool dirty = false;
            bool anyAlertFired = false;
            bool anyUrgentSound = false;
            int[] milestones = GetSortedMilestones();

            // Zero-allocation loop checking EVERY active deadline independently (unlimited simultaneous alerts!)
            for (int idx = 0; idx < items.Count; idx++)
            {
                var item = items[idx];
                if (item == null || item.completed || string.IsNullOrWhiteSpace(item.title))
                    continue;

                if (item.notifiedMilestones == null)
                    item.notifiedMilestones = new List<int>();

                DateTime due = item.GetDueDate();
                double remMin = (due - now).TotalMinutes;

                // 1. Check active Snooze ("Nhắc sau...") FIRST so clicking "Nhắc sau 15p" is cleanly respected
                //    (only the exact 0m due-time alert can wake early so the final deadline is never missed!)
                DateTime? snoozeUntil = item.GetSnoozedUntil();
                if (snoozeUntil.HasValue)
                {
                    if (now < snoozeUntil.Value && remMin > 0.0)
                    {
                        // Quietly mark non-zero intermediate milestones passed during snooze so they don't double-fire
                        for (int mi = 0; mi < milestones.Length; mi++)
                        {
                            int m = milestones[mi];
                            if (m > 0 && remMin <= m && !item.notifiedMilestones.Contains(m))
                            {
                                item.notifiedMilestones.Add(m);
                                dirty = true;
                            }
                        }
                        continue;
                    }

                    // Snooze reached (or exact due time arrived): fire ONE unified reminder
                    item.snoozedUntil = "";
                    string stamp = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    item.lastPeriodicNotify = stamp;
                    if (remMin <= 0.0)
                        item.lastOverdueNotify = stamp;

                    // Absorb any milestone within <= 1.5 min so it won't pop up a duplicate alert seconds later
                    for (int mi = 0; mi < milestones.Length; mi++)
                    {
                        int m = milestones[mi];
                        if ((m == 0 && remMin <= 0.0) || (m > 0 && remMin <= m + 1.5))
                        {
                            if (!item.notifiedMilestones.Contains(m))
                                item.notifiedMilestones.Add(m);
                        }
                    }

                    dirty = true;
                    bool isAlert = (remMin <= 60.0);
                    string snoozeHead = remMin <= 0.0
                        ? FormatAccurateHeading(remMin, item.GetRemainingText(now))
                        : string.Format("Nhắc lại · {0}", item.GetRemainingText(now));
                    ShowAlertToastOnly(item, snoozeHead, isAlert ? PetMood.Alert : PetMood.Focused, now);
                    anyAlertFired = true;
                    if (isAlert) anyUrgentSound = true;
                    continue;
                }

                // 2. Check scheduled milestone thresholds (60m -> 45m -> 30m -> 15m -> 5m -> 0m)
                int triggered = int.MinValue;
                for (int mi = 0; mi < milestones.Length; mi++)
                {
                    int m = milestones[mi];
                    if (remMin <= m && !item.notifiedMilestones.Contains(m))
                    {
                        item.notifiedMilestones.Add(m);
                        triggered = m;
                        dirty = true;
                    }
                }

                if (triggered != int.MinValue)
                {
                    bool isAlert = (remMin <= 60.0);
                    string label = FormatAccurateHeading(remMin, item.GetRemainingText(now));
                    string stamp = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    item.lastPeriodicNotify = stamp;
                    if (remMin <= 0.0)
                        item.lastOverdueNotify = stamp;

                    ShowAlertToastOnly(item, label, isAlert ? PetMood.Alert : PetMood.Focused, now);
                    anyAlertFired = true;
                    if (isAlert) anyUrgentSound = true;
                    continue;
                }

                // 3. Optional periodic repeat reminder (e.g. every 5m / 10m / 15m when <= 60 min or overdue)
                if (cfg.repeatNotifyMinutes > 0 && remMin <= 60.0)
                {
                    DateTime? lastPer = item.GetLastPeriodicNotify();
                    if (!lastPer.HasValue)
                    {
                        item.lastPeriodicNotify = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        dirty = true;
                    }
                    else if ((now - lastPer.Value).TotalMinutes >= cfg.repeatNotifyMinutes)
                    {
                        item.lastPeriodicNotify = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        dirty = true;
                        string perHead = remMin <= 0.0
                            ? string.Format("Nhắc định kỳ · {0}", item.GetRemainingText(now))
                            : string.Format("Nhắc định kỳ ({0}m) · {1}", cfg.repeatNotifyMinutes, item.GetRemainingText(now));
                        ShowAlertToastOnly(item, perHead, PetMood.Alert, now);
                        anyAlertFired = true;
                        anyUrgentSound = true;
                        continue;
                    }
                }

                // 4. Overdue repeat reminder (when periodic repeat is off)
                if (cfg.repeatNotifyMinutes <= 0 && remMin < -1.0 && cfg.repeatOverdueMinutes > 0)
                {
                    DateTime? lastOver = item.GetLastOverdueNotify();
                    if (!lastOver.HasValue || (now - lastOver.Value).TotalMinutes >= cfg.repeatOverdueMinutes)
                    {
                        item.lastOverdueNotify = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                        dirty = true;
                        ShowAlertToastOnly(item, string.Format("Quá hạn · {0}", item.GetRemainingText(now)), PetMood.Alert, now);
                        anyAlertFired = true;
                        anyUrgentSound = true;
                    }
                }
            }

            if (CheckSubTasks(items, now, ref dirty))
                anyAlertFired = true;

            if (anyAlertFired && cfg.notifySound)
                SoundService.PlayNotification(anyUrgentSound, cfg.soundVolume);

            if (dirty)
                _controller.SaveDeadlines();
        }

        private sealed class SubTaskAlert
        {
            public DeadlineItem Parent;
            public SubTaskItem Task;
        }

        private const int MorningHour = 8;
        private const int StartLeadMinutes = 15;

        // Reminders already in the past when the date is set are skipped
        public void InitializeSubTask(SubTaskItem st, DateTime now)
        {
            st.notified = new List<int>();
            st.snoozedUntil = "";
            DateTime? due = st.GetDue();
            if (!due.HasValue) return;
            double remMin = (due.Value - now).TotalMinutes;
            if (now >= due.Value.Date.AddHours(MorningHour)) st.notified.Add(SubTaskItem.MorningMark);
            if (remMin <= 0) st.notified.Add(SubTaskItem.DueMark);
            // With a start time, reminders count down to the start instead of the end
            double leadMin = ((st.GetStart() ?? due.Value) - now).TotalMinutes;
            if (leadMin <= StartLeadMinutes) st.notified.Add(SubTaskItem.StartMark);
            if (60 > leadMin + 0.5) st.notified.Add(60);
            foreach (int m in GetSortedMilestones())
                if (m > 0 && m > leadMin + 0.5 && !st.notified.Contains(m)) st.notified.Add(m);
        }

        // Sub-tasks are reminded more quietly than deadlines: each kind of reminder fires once,
        // and several at the same moment share one toast.
        private bool CheckSubTasks(List<DeadlineItem> items, DateTime now, ref bool dirty)
        {
            string mode = _controller.Config.subTaskReminders;
            if (mode == "off") return false;
            bool full = mode == "full";

            var morning = new List<SubTaskAlert>();
            var soon = new List<SubTaskAlert>();
            var starting = new List<SubTaskAlert>();
            var overdue = new List<SubTaskAlert>();
            var again = new List<SubTaskAlert>();

            foreach (var item in items)
            {
                if (item == null || item.completed || item.subTasks == null) continue;
                foreach (var st in item.subTasks)
                {
                    DateTime? due = st != null && !st.done ? st.GetDue() : null;
                    if (!due.HasValue) continue;
                    double remMin = (due.Value - now).TotalMinutes;
                    DateTime? start = st.GetStart();
                    double leadMin = ((start ?? due.Value) - now).TotalMinutes;
                    var alert = new SubTaskAlert { Parent = item, Task = st };

                    if (remMin <= 0 && !st.notified.Contains(SubTaskItem.DueMark))
                    {
                        st.notified.Add(SubTaskItem.DueMark);
                        st.snoozedUntil = "";
                        overdue.Add(alert);
                        dirty = true;
                        continue;
                    }

                    bool passed = false;
                    if (remMin > 0)
                    {
                        if (!full && start.HasValue)
                        {
                            passed = leadMin <= StartLeadMinutes && !st.notified.Contains(SubTaskItem.StartMark);
                            if (passed) st.notified.Add(SubTaskItem.StartMark);
                        }
                        else if (!full)
                            passed = MarkPassed(st, 60, remMin);
                        else
                            foreach (int m in GetSortedMilestones())
                                if (m > 0 && MarkPassed(st, m, leadMin)) passed = true;
                    }
                    bool isMorning = !full && remMin > 0 && now >= due.Value.Date.AddHours(MorningHour)
                        && !st.notified.Contains(SubTaskItem.MorningMark);
                    if (isMorning) st.notified.Add(SubTaskItem.MorningMark);
                    if (passed || isMorning) dirty = true;

                    DateTime until;
                    if (DateTime.TryParseExact(st.snoozedUntil, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out until))
                    {
                        if (now < until) continue; // Reminders passed while snoozed stay quiet
                        st.snoozedUntil = "";
                        dirty = true;
                        again.Add(alert);
                    }
                    else if (passed) (start.HasValue ? starting : soon).Add(alert);
                    else if (isMorning) morning.Add(alert);
                }
            }

            ShowSubTaskToast(morning, "Việc nhỏ hôm nay", "Hôm nay có {0} việc nhỏ", PetMood.Focused, now);
            ShowSubTaskToast(starting, "Sắp bắt đầu", "{0} việc nhỏ sắp bắt đầu", PetMood.Focused, now);
            ShowSubTaskToast(soon, "Sắp đến hạn", "{0} việc nhỏ sắp đến hạn", PetMood.Focused, now);
            ShowSubTaskToast(again, "Nhắc lại", "Nhắc lại {0} việc nhỏ", PetMood.Focused, now);
            ShowSubTaskToast(overdue, "Đã đến hạn", "{0} việc nhỏ đã đến hạn", PetMood.Alert, now);
            return morning.Count + starting.Count + soon.Count + again.Count + overdue.Count > 0;
        }

        private static bool MarkPassed(SubTaskItem st, int minutes, double remMin)
        {
            if (remMin > minutes || st.notified.Contains(minutes)) return false;
            st.notified.Add(minutes);
            return true;
        }

        private void ShowSubTaskToast(List<SubTaskAlert> alerts, string singleHeading, string groupTitle, PetMood mood, DateTime now)
        {
            if (alerts.Count == 0) return;
            if (alerts.Count == 1)
            {
                var a = alerts[0];
                string deadlineId = a.Parent.id, taskId = a.Task.id;
                int snooze = _controller.Config.snoozeMinutes;
                DateTime due = a.Task.GetDue().Value;
                DateTime? start = a.Task.GetStart();
                string heading = singleHeading + " · " + DeadlineItem.FormatSpan((start.HasValue && start.Value > now ? start.Value : due) - now);
                if (start.HasValue && start.Value <= now && due > now)
                    heading = "Đang trong giờ · còn " + DeadlineItem.FormatSpan(due - now);
                ToastWindow.ShowPomodoroToast(_controller,
                    heading,
                    a.Task.text,
                    string.Format(CultureInfo.InvariantCulture, "Thuộc: {0}\nGiờ: {1:dd/MM/yyyy} · {2}", a.Parent.title, due, a.Task.FormatTimes()),
                    mood,
                    "Xong", delegate { _controller.SetSubTaskDone(deadlineId, taskId, true); },
                    string.Format("Nhắc sau {0}p", snooze), delegate { _controller.SnoozeSubTask(deadlineId, taskId, snooze); });
                return;
            }

            const int maxLines = 6;
            var lines = new List<string>();
            var ticks = new List<Action<bool>>();
            for (int i = 0; i < alerts.Count && i < maxLines; i++)
            {
                var parent = alerts[i].Parent;
                string parentId = parent.id, subId = alerts[i].Task.id;
                ticks.Add(delegate (bool done) { _controller.SetSubTaskDone(parentId, subId, done); });
                lines.Add(alerts[i].Task.FormatTimes() + " · " + alerts[i].Task.text + " · " + (string.IsNullOrWhiteSpace(parent.tag) ? parent.title : parent.tag));
            }
            int minutes = _controller.Config.snoozeMinutes;
            ToastWindow.ShowChecklistToast(_controller, singleHeading, string.Format(groupTitle, alerts.Count),
                alerts.Count > maxLines ? string.Format("và {0} việc khác", alerts.Count - maxLines) : "",
                lines, ticks, mood, string.Format("Nhắc sau {0}p", minutes),
                delegate
                {
                    // Ticked ones are done by now and stay quiet
                    foreach (var a in alerts) _controller.SnoozeSubTask(a.Parent.id, a.Task.id, minutes);
                });
        }

        private void ShowAlertToastOnly(DeadlineItem item, string heading, PetMood mood, DateTime now)
        {
            DateTime due = item.GetDueDate();
            string detail = string.Format("Hạn: {0}  ·  {1}",
                DeadlineItem.FormatDateTime(due),
                item.GetRemainingText(now));

            List<int> snoozeOpts = ComputeSnoozeOptions(item, now);
            ToastWindow.ShowToast(_controller, item, heading, detail, mood, false, snoozeOpts);
        }

        // Heading ALWAYS reflects actual remaining time -> 100% consistent with detail line
        private static string FormatAccurateHeading(double actualRemMin, string actualRemText)
        {
            if (actualRemMin <= -1.0) return string.Format("Đã quá hạn · {0}", actualRemText);
            if (actualRemMin <= 0.0) return "Đã đến hạn deadline";
            if (actualRemMin <= 60.0) return string.Format("Sắp hết hạn · {0}", actualRemText);
            return string.Format("Nhắc trước · {0}", actualRemText);
        }

        public void ShowTestNotification(string stateKey)
        {
            DateTime now = DateTime.Now;

            if (stateKey == "all")
            {
                string[] states = { "upcoming", "soon", "due", "overdue" };
                for (int i = 0; i < states.Length; i++)
                {
                    string st = states[i];
                    var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(i * 950) };
                    t.Tick += delegate
                    {
                        t.Stop();
                        ShowSingleStateTest(st, DateTime.Now);
                    };
                    t.Start();
                }
                return;
            }

            ShowSingleStateTest(string.IsNullOrEmpty(stateKey) ? "soon" : stateKey, now);
        }

        private void ShowSingleStateTest(string stateKey, DateTime now)
        {
            DeadlineItem sample;
            string heading;
            string detail;
            PetMood mood;
            bool urgentSound = false;
            int snoozeMin = _controller.Config.snoozeMinutes;

            if (stateKey == "upcoming")
            {
                DateTime due = now.AddDays(1);
                sample = new DeadlineItem { title = "[Thử] Ôn tập giữa kỳ", due = due.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) };
                heading = "Nhắc trước · Còn 1 ngày";
                detail = string.Format("Hạn: {0}  ·  Còn 1 ngày", DeadlineItem.FormatDateTime(due));
                mood = PetMood.Focused;
            }
            else if (stateKey == "due")
            {
                DateTime due = now;
                sample = new DeadlineItem { title = "[Thử] Nộp bài đúng hạn", due = due.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) };
                heading = "Đã đến hạn deadline";
                detail = string.Format("Hạn: {0}  ·  Đúng giờ", DeadlineItem.FormatDateTime(due));
                mood = PetMood.Alert;
                urgentSound = true;
            }
            else if (stateKey == "overdue")
            {
                DateTime due = now.AddMinutes(-15);
                sample = new DeadlineItem { title = "[Thử] Báo cáo bị quá hạn", due = due.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) };
                heading = "Đã quá hạn · Quá hạn 15p";
                detail = string.Format("Hạn: {0}  ·  Quá hạn 15p", DeadlineItem.FormatDateTime(due));
                mood = PetMood.Alert;
                urgentSound = true;
            }
            else
            {
                DateTime due = now.AddMinutes(15);
                sample = new DeadlineItem { title = "[Thử] Nộp báo cáo thực hành", due = due.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) };
                heading = "Sắp hết hạn · Còn 15 phút";
                detail = string.Format("Hạn: {0}  ·  Còn 15 phút", DeadlineItem.FormatDateTime(due));
                mood = PetMood.Alert;
                urgentSound = true;
                snoozeMin = 5;
            }

            ToastWindow.ShowToast(_controller, sample, heading, detail, mood, true, snoozeMin);
            if (_controller.Config.notifySound)
                SoundService.PlayNotification(urgentSound, _controller.Config.soundVolume);
        }
    }
}
