using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using Microsoft.Win32;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Pet;
using DeadlineWidget.UI.Windows;
using Application = System.Windows.Application;

namespace DeadlineWidget.App
{
    public enum ActiveWindowMode
    {
        Hidden,
        Widget,
        Pet
    }

    public class AppController
    {
        private readonly DataStore _store;
        private bool _deadlinesUnsaved;
        private bool _configUnsaved;
        private bool _saveFailureShown;
        private readonly NotificationService _notifier;
        private readonly DispatcherTimer _masterTimer;
        private readonly DispatcherTimer _idleCompactTimer;
        private readonly DispatcherTimer _undoTimer;

        private string _pendingUndoMessage = null;
        private Action _pendingUndoRestore = null;
        private Action _pendingUndoDiscard = null;

        public bool HasPendingUndo { get { return _pendingUndoRestore != null; } }
        public string PendingUndoMessage { get { return _pendingUndoMessage ?? ""; } }
        public event Action UndoStateChanged;

        private WidgetWindow _widgetWindow;
        private CalendarWindow _calendarWindow;
        private PetWindow _petWindow;
        private NotifyIcon _trayIcon;
        private Icon _currentTrayIconObj;
        private PetMood _lastTrayMood = (PetMood)(-1);
        private string _lastTrayTip = null;
        private DateTime _celebrateUntil = DateTime.MinValue;
        private PetMood? _previewMood = null;
        private PetUrgencyLevel? _previewUrgency = null;
        private DateTime _previewUntil = DateTime.MinValue;
        private ActiveWindowMode _mode = ActiveWindowMode.Hidden;
        private int _lastTickMinute = -1;
        private int _lastTickVersion = -1;
        private int _masterIntervalSec = 5;

        public AppConfig Config { get; private set; }
        public List<DeadlineItem> Deadlines { get; private set; }
        public PomodoroService Pomodoro { get; private set; }
        public bool IsShuttingDown { get; private set; }
        public int DataVersion { get; private set; }

        public AppController(string appBaseDir)
        {
            _store = new DataStore(appBaseDir);
            _store.AskRetryLocked = delegate (string path)
            {
                return AskRetry("Không mở được file dữ liệu, có thể chương trình khác đang dùng:\n" + path
                    + "\n\nBấm OK để thử lại, hoặc Cancel để mở bằng bản sao lưu gần nhất.");
            };
            Config = _store.LoadConfig();
            Deadlines = _store.LoadDeadlines();
            if (_store.LoadWarning != null)
            {
                // Put the recovered data back on disk right away
                SaveDeadlines();
                SaveConfig();
            }
            SeedSavedTagsFromDeadlines();
            _notifier = new NotificationService(this);
            Pomodoro = new PomodoroService(this);
            Pomodoro.StateChanged += OnPomodoroStateChanged;
            Pomodoro.TickUpdated += OnPomodoroTickUpdated;
            DataVersion = 1;

            _masterTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _masterTimer.Tick += delegate { OnMasterTick(); };

            _undoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _undoTimer.Tick += delegate
            {
                _undoTimer.Stop();
                DismissUndo();
            };

            // Gentle one-shot idle memory compaction (fires ONLY after 10s of inactivity -> zero click lag!)
            // Releases full multi-frame GIF animation cache whenever PetWindow isn't visible!
            _idleCompactTimer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(10) };
            _idleCompactTimer.Tick += delegate
            {
                _idleCompactTimer.Stop();
                if (IsShuttingDown) return;
                bool petVisible = (_petWindow != null && _petWindow.IsVisible);
                if (!petVisible)
                {
                    GifPetService.ClearCache();
                    Win32Service.CompactIdleMemory();
                }
                else
                {
                    // While Pet is actively animating, run non-blocking GC only (keep active GIF frames warm in RAM -> zero stutter!)
                    GC.Collect(2, GCCollectionMode.Optimized, false);
                }
            };

            // Automatically pause Pet animation when Windows screen is locked (0% CPU overnight!)
            try { SystemEvents.SessionSwitch += OnSessionSwitch; } catch { }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (IsShuttingDown) return;
            bool locked = (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect);
            bool unlocked = (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect);
            if (!locked && !unlocked) return;
            RunOnUi(delegate
            {
                if (_petWindow != null)
                    _petWindow.SetSessionLocked(locked);
                if (locked)
                    Win32Service.CompactIdleMemory();
            });
        }

        private WidgetWindow EnsureWidgetWindow()
        {
            if (_widgetWindow == null)
                _widgetWindow = new WidgetWindow(this);
            return _widgetWindow;
        }

        private PetWindow EnsurePetWindow()
        {
            if (_petWindow == null)
                _petWindow = new PetWindow(this);
            return _petWindow;
        }

        private void ScheduleIdleCompact()
        {
            if (IsShuttingDown) return;
            _idleCompactTimer.Stop();
            _idleCompactTimer.Start();
        }

        public void Start()
        {
            // Show active window FIRST (lazy-creating only what's needed for instant startup!)
            if (Config.startAsPet)
                ShowPetMode();
            else
                ShowWidgetMode(false);

            // Defer Tray Icon setup right after first frame paints so window opens noticeably faster
            if (Application.Current != null)
            {
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
                {
                    if (!IsShuttingDown)
                    {
                        SetupTrayIcon();
                        UpdateTrayIcon();
                    }
                });
            }
            else
            {
                SetupTrayIcon();
                UpdateTrayIcon();
            }

            _masterTimer.Start();
            ScheduleIdleCompact();

            if (_store.LoadWarning != null && Application.Current != null)
            {
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)delegate
                {
                    System.Windows.MessageBox.Show(_store.LoadWarning, "Deadline Widget",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                });
            }

            var initTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            initTimer.Tick += delegate
            {
                initTimer.Stop();
                if (!IsShuttingDown)
                {
                    _notifier.CheckAndNotify(Deadlines, DateTime.Now);
                    RefreshAllVisuals();
                }
            };
            initTimer.Start();
        }

        // Strict single-window activation: brings Widget to front cleanly from Tray, Pet, or 2nd launch
        public void BringToFront()
        {
            if (IsShuttingDown) return;
            ShowWidgetMode(_mode == ActiveWindowMode.Pet);
        }

        public void ShowWidgetMode(bool fromPet)
        {
            if (IsShuttingDown) return;

            Rect petRect = Rect.Empty;
            if (_petWindow != null && _petWindow.IsVisible)
            {
                Win32Service.SyncWpfPositionFromWin32(_petWindow);
                double pw = _petWindow.ActualWidth > 10 ? _petWindow.ActualWidth : 100;
                double ph = _petWindow.ActualHeight > 10 ? _petWindow.ActualHeight : 110;
                petRect = new Rect(_petWindow.Left, _petWindow.Top, pw, ph);
                _petWindow.Hide();
            }

            var w = EnsureWidgetWindow();
            w.EnsureReadyForShow();
            if (fromPet && !petRect.IsEmpty)
                w.PositionAtPet(petRect);

            _mode = ActiveWindowMode.Widget;

            bool keepTopmost = Config.widgetPinMode == "topmost";
            Win32Service.ForceBringToFront(w, keepTopmost);
            if (fromPet && !petRect.IsEmpty)
            {
                // Re-anchor once WPF finishes measuring actual rendered width/height (e.g. first show or zoomed window)
                w.UpdateLayout();
                w.PositionAtPet(petRect);
            }
            else
            {
                Win32Service.ClampAndSnapWindow(w, false, 10);
            }
            ScheduleIdleCompact();
        }

        public void ShowWidgetAndAdd()
        {
            ShowWidgetMode(_mode == ActiveWindowMode.Pet);
            if (_widgetWindow != null)
            {
                _widgetWindow.OpenAddForm();
                Win32Service.ForceBringToFront(_widgetWindow, Config.widgetPinMode == "topmost");
            }
        }

        public void ShowWidgetSettings()
        {
            ShowWidgetMode(_mode == ActiveWindowMode.Pet);
            if (_widgetWindow != null)
            {
                _widgetWindow.OpenSettingsView();
                Win32Service.ForceBringToFront(_widgetWindow, Config.widgetPinMode == "topmost");
            }
        }

        public void ShowPetMode()
        {
            if (IsShuttingDown) return;

            Rect widgetRect = Rect.Empty;
            if (_widgetWindow != null && _widgetWindow.IsVisible)
            {
                widgetRect = _widgetWindow.GetCurrentRect();
                _widgetWindow.Hide();
            }

            var p = EnsurePetWindow();
            p.PositionNearWidget(widgetRect);
            RefreshPet();
            _mode = ActiveWindowMode.Pet;

            if (!p.IsVisible)
                p.Show();
            p.Topmost = Config.petTopmost;
            ScheduleIdleCompact();
        }

        public void HideAll()
        {
            if (_calendarWindow != null)
                _calendarWindow.Close();
            if (_widgetWindow != null && _widgetWindow.IsVisible)
                _widgetWindow.Hide();
            if (_petWindow != null && _petWindow.IsVisible)
                _petWindow.Hide();
            _mode = ActiveWindowMode.Hidden;
            ScheduleIdleCompact();
        }

        public PetMood GetEffectiveMood(DateTime now, out DeadlineItem nearest)
        {
            PetMood baseMood = DeadlineAnalyzer.ComputeMood(Deadlines, now, out nearest);
            if (_previewMood.HasValue && DateTime.UtcNow < _previewUntil)
                return _previewMood.Value;
            if (_previewMood.HasValue)
            {
                _previewMood = null;
                _previewUrgency = null;
            }
            if (DateTime.UtcNow < _celebrateUntil)
                return PetMood.Celebrate;
            if (Pomodoro != null && Pomodoro.State == PomodoroState.Working && baseMood == PetMood.Chill)
                return PetMood.Focused;
            if (Pomodoro != null && Pomodoro.State == PomodoroState.Break && baseMood != PetMood.Alert)
                return PetMood.Celebrate;
            return baseMood;
        }

        public PetUrgencyLevel GetEffectiveUrgencyLevel(DateTime now)
        {
            if (_previewUrgency.HasValue && DateTime.UtcNow < _previewUntil)
                return _previewUrgency.Value;
            if (_previewUrgency.HasValue)
                _previewUrgency = null;
            if (DateTime.UtcNow < _celebrateUntil)
                return PetUrgencyLevel.Normal;
            return DeadlineAnalyzer.ComputeUrgencyLevel(Deadlines, now);
        }

        public PetMood? ActivePreviewMood
        {
            get { return (_previewMood.HasValue && DateTime.UtcNow < _previewUntil) ? _previewMood : null; }
        }

        public PetUrgencyLevel? ActivePreviewUrgency
        {
            get { return (_previewUrgency.HasValue && DateTime.UtcNow < _previewUntil) ? _previewUrgency : null; }
        }

        public void SetPreviewPetState(PetMood? mood, PetUrgencyLevel? urgencyLevel)
        {
            if (mood.HasValue)
            {
                _previewMood = mood.Value;
                _previewUrgency = urgencyLevel;
                _previewUntil = DateTime.UtcNow.AddSeconds(12);
                var clearTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12.2) };
                clearTimer.Tick += delegate
                {
                    clearTimer.Stop();
                    if (!IsShuttingDown && DateTime.UtcNow >= _previewUntil)
                    {
                        _previewMood = null;
                        _previewUrgency = null;
                        DataVersion++;
                        RefreshAllVisuals();
                    }
                };
                clearTimer.Start();
            }
            else
            {
                _previewMood = null;
                _previewUrgency = null;
                _previewUntil = DateTime.MinValue;
            }
            DataVersion++;
            RefreshAllVisuals();
        }

        public void AddDeadline(string title, string dueStr, string tag, int priority, string note, string tagColor = "", List<SubTaskItem> subTasks = null)
        {
            var item = new DeadlineItem
            {
                id = Guid.NewGuid().ToString(),
                title = title,
                due = dueStr,
                tag = tag ?? "",
                tagColor = tagColor ?? "",
                priority = priority,
                note = note ?? "",
                completed = false,
                subTasks = CloneSubTasks(subTasks, null)
            };
            _notifier.InitializeMilestonesForNewDeadline(item, DateTime.Now);
            Deadlines.Add(item);
            RememberSubjectTag(item.tag, item.tagColor);
            SaveDeadlines();
            RefreshAllVisuals();
        }

        public void UpdateDeadline(string id, string title, string dueStr, string tag, int priority, string note, string tagColor = "", List<SubTaskItem> subTasks = null)
        {
            var it = Deadlines.FirstOrDefault(x => x.id == id);
            if (it == null) return;

            bool dueChanged = it.due != dueStr;
            it.title = title;
            it.due = dueStr;
            it.tag = tag ?? "";
            it.tagColor = tagColor ?? "";
            it.priority = priority;
            it.note = note ?? "";
            if (subTasks != null)
                it.subTasks = CloneSubTasks(subTasks, it.subTasks);
            if (dueChanged)
                _notifier.InitializeMilestonesForNewDeadline(it, DateTime.Now);
            RememberSubjectTag(it.tag, it.tagColor);
            SaveDeadlines();
            RefreshAllVisuals();
        }

        public void ToggleSubTask(string deadlineId, int subTaskIndex)
        {
            var it = Deadlines.FirstOrDefault(x => x.id == deadlineId);
            if (it == null || it.subTasks == null || subTaskIndex < 0 || subTaskIndex >= it.subTasks.Count)
                return;
            it.subTasks[subTaskIndex].done = !it.subTasks[subTaskIndex].done;
            SaveDeadlines();
            RefreshAllVisuals();
        }

        public void SetSubTaskDue(string deadlineId, string subTaskId, string due, string start)
        {
            var st = FindSubTask(deadlineId, subTaskId);
            if (st == null || (st.due == (due ?? "") && st.start == (start ?? ""))) return;
            var parent = Deadlines.First(x => x != null && x.id == deadlineId);
            string oldDue = st.due, oldStart = st.start, oldTimes = st.FormatTimes(), oldText = st.text, oldSnooze = st.snoozedUntil;
            var oldNotified = new List<int>(st.notified);
            DateTime? from = st.GetDue();

            st.due = due ?? "";
            st.start = start ?? "";
            if (from.HasValue && st.GetDue().HasValue)
                st.text = SubTaskDateParser.MoveDate(st.text, parent.GetDueDate(), from.Value, st.GetDue().Value,
                    st.FormatTimes(), st.FormatTimes() != oldTimes);
            string newDue = st.due, newStart = st.start, newText = st.text;
            _notifier.InitializeSubTask(st, DateTime.Now);
            SaveDeadlines();
            RefreshAllVisuals();
            if (!from.HasValue) return;

            RegisterUndo(string.Format(newDue.Length == 0 ? "Đã bỏ ngày của \"{0}\""
                : (newDue == oldDue ? "Đã đổi giờ \"{0}\"" : "Đã dời \"{0}\""), TruncateUndoLabel(newText, 30)), delegate
            {
                var cur = FindSubTask(deadlineId, subTaskId);
                if (cur == null || cur.due != newDue || cur.start != newStart) return;
                cur.due = oldDue;
                cur.start = oldStart;
                if (cur.text == newText) cur.text = oldText;
                cur.notified = oldNotified;
                cur.snoozedUntil = oldSnooze;
                SaveDeadlines();
                RefreshAllVisuals();
            });
        }

        // Unfinished sub-tasks with an end but no start, where a start can be worked out
        public int CountMissingStarts()
        {
            return FindMissingStarts().Count;
        }

        private List<KeyValuePair<DeadlineItem, SubTaskItem>> FindMissingStarts()
        {
            var list = new List<KeyValuePair<DeadlineItem, SubTaskItem>>();
            foreach (var it in Deadlines)
            {
                if (it == null || it.completed || it.subTasks == null) continue;
                foreach (var st in it.subTasks)
                    if (st != null && !st.done && st.start.Length == 0 && SubTaskDateParser.GuessStart(st, it.GetDueDate()).Length > 0)
                        list.Add(new KeyValuePair<DeadlineItem, SubTaskItem>(it, st));
            }
            return list;
        }

        public void FillSubTaskStarts()
        {
            var filled = new List<Action>();
            foreach (var pair in FindMissingStarts())
            {
                string deadlineId = pair.Key.id, subId = pair.Value.id;
                string start = SubTaskDateParser.GuessStart(pair.Value, pair.Key.GetDueDate());
                var oldNotified = pair.Value.notified;
                string oldSnooze = pair.Value.snoozedUntil;
                pair.Value.start = start;
                _notifier.InitializeSubTask(pair.Value, DateTime.Now);
                filled.Add(delegate
                {
                    var cur = FindSubTask(deadlineId, subId);
                    if (cur == null || cur.start != start) return;
                    cur.start = "";
                    cur.notified = oldNotified;
                    cur.snoozedUntil = oldSnooze;
                });
            }
            if (filled.Count == 0) return;
            SaveDeadlines();
            RefreshAllVisuals();
            RegisterUndo(string.Format("Đã điền giờ bắt đầu cho {0} việc nhỏ", filled.Count), delegate
            {
                foreach (var undo in filled) undo();
                SaveDeadlines();
                RefreshAllVisuals();
            });
        }

        public void MoveDeadline(string id, string due)
        {
            var it = Deadlines.FirstOrDefault(x => x != null && x.id == id);
            if (it == null || string.IsNullOrEmpty(due) || it.due == due) return;
            string oldDue = it.due, oldSnooze = it.snoozedUntil, oldOverdue = it.lastOverdueNotify, oldPeriodic = it.lastPeriodicNotify;
            var oldNotified = it.notifiedMilestones;

            it.due = due;
            _notifier.InitializeMilestonesForNewDeadline(it, DateTime.Now);
            SaveDeadlines();
            RefreshAllVisuals();

            RegisterUndo(string.Format("Đã dời \"{0}\" sang {1}", TruncateUndoLabel(it.title, 26), DeadlineItem.FormatDateTime(it.GetDueDate())), delegate
            {
                var cur = Deadlines.FirstOrDefault(x => x != null && x.id == id);
                if (cur == null || cur.due != due) return;
                cur.due = oldDue;
                cur.notifiedMilestones = oldNotified;
                cur.snoozedUntil = oldSnooze;
                cur.lastOverdueNotify = oldOverdue;
                cur.lastPeriodicNotify = oldPeriodic;
                SaveDeadlines();
                RefreshAllVisuals();
            });
        }

        public void ShowCalendar()
        {
            if (IsShuttingDown) return;
            if (_calendarWindow == null)
            {
                var w = new CalendarWindow(this);
                w.Closed += delegate { if (_calendarWindow == w) _calendarWindow = null; };
                _calendarWindow = w;
                w.PlaceOn(Win32Service.GetWorkAreaForWindow(_widgetWindow));
                w.Show();
            }
            _calendarWindow.Activate();
        }

        // Stores the dates picked in the auto-fill preview, with one undo for all of them
        public void FillSubTaskDues(List<SubTaskDateGuess> guesses)
        {
            var filled = new List<SubTaskDateGuess>();
            foreach (var g in guesses)
            {
                var st = FindSubTask(g.Parent.id, g.Task.id);
                if (st == null || st.GetDue().HasValue) continue;
                st.due = g.Due.ToString(SubTaskItem.DueFormat, CultureInfo.InvariantCulture);
                st.start = g.Start ?? "";
                _notifier.InitializeSubTask(st, DateTime.Now);
                filled.Add(g);
            }
            if (filled.Count == 0) return;
            SaveDeadlines();
            RefreshAllVisuals();

            RegisterUndo(string.Format("Đã điền ngày cho {0} việc nhỏ", filled.Count), delegate
            {
                foreach (var g in filled)
                {
                    var st = FindSubTask(g.Parent.id, g.Task.id);
                    // A date changed by hand since then stays
                    if (st == null || st.due != g.Due.ToString(SubTaskItem.DueFormat, CultureInfo.InvariantCulture)) continue;
                    st.due = "";
                    st.start = "";
                    _notifier.InitializeSubTask(st, DateTime.Now);
                }
                SaveDeadlines();
                RefreshAllVisuals();
            });
        }

        public void SetSubTaskDone(string deadlineId, string subTaskId, bool done)
        {
            var st = FindSubTask(deadlineId, subTaskId);
            if (st == null) return;
            st.done = done;
            SaveDeadlines();
            RefreshAllVisuals();
        }

        public void SnoozeSubTask(string deadlineId, string subTaskId, int minutes)
        {
            var st = FindSubTask(deadlineId, subTaskId);
            if (st == null) return;
            st.snoozedUntil = DateTime.Now.AddMinutes(minutes).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            SaveDeadlines();
        }

        private SubTaskItem FindSubTask(string deadlineId, string subTaskId)
        {
            var it = Deadlines.FirstOrDefault(x => x != null && x.id == deadlineId);
            return it == null || it.subTasks == null ? null : it.subTasks.FirstOrDefault(s => s != null && s.id == subTaskId);
        }

        // previous = the list being replaced: reminders already given are kept unless the date changed
        private List<SubTaskItem> CloneSubTasks(List<SubTaskItem> src, List<SubTaskItem> previous)
        {
            var copy = new List<SubTaskItem>();
            if (src == null) return copy;
            for (int i = 0; i < src.Count; i++)
            {
                var st = src[i];
                if (st == null || string.IsNullOrWhiteSpace(st.text)) continue;
                var c = st.Copy();
                var old = previous != null ? previous.FirstOrDefault(x => x != null && x.id == c.id) : null;
                if (old != null && old.due == c.due && old.start == c.start)
                {
                    c.notified = new List<int>(old.notified);
                    c.snoozedUntil = old.snoozedUntil;
                }
                else
                {
                    _notifier.InitializeSubTask(c, DateTime.Now);
                }
                copy.Add(c);
            }
            return copy;
        }

        private void SeedSavedTagsFromDeadlines()
        {
            if (Config.savedTags == null) Config.savedTags = new List<SavedSubjectTag>();
            bool added = false;
            for (int i = 0; i < Deadlines.Count; i++)
            {
                var d = Deadlines[i];
                if (d == null || string.IsNullOrWhiteSpace(d.tag)) continue;
                string norm = d.tag.Trim();
                bool exists = Config.savedTags.Any(t => t != null && string.Equals(t.name, norm, StringComparison.OrdinalIgnoreCase));
                if (!exists)
                {
                    Config.savedTags.Add(new SavedSubjectTag { name = norm, color = d.tagColor ?? "" });
                    added = true;
                }
            }
            if (added) _store.SaveConfig(Config);
        }

        public void RememberSubjectTag(string tagName, string tagColor)
        {
            if (string.IsNullOrWhiteSpace(tagName)) return;
            string norm = tagName.Trim();
            if (Config.savedTags == null) Config.savedTags = new List<SavedSubjectTag>();
            var existing = Config.savedTags.FirstOrDefault(t => t != null && string.Equals(t.name, norm, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.name = norm;
                if (!string.IsNullOrWhiteSpace(tagColor))
                    existing.color = tagColor;
            }
            else
            {
                Config.savedTags.Add(new SavedSubjectTag { name = norm, color = tagColor ?? "" });
            }
            SaveConfig();
        }

        public void RegisterUndo(string description, Action restoreAction, Action onDiscard = null)
        {
            if (restoreAction == null) return;
            FlushPendingUndoDiscard();

            _pendingUndoMessage = description ?? "Đã xóa mục";
            _pendingUndoRestore = restoreAction;
            _pendingUndoDiscard = onDiscard;

            _undoTimer.Stop();
            _undoTimer.Start();
            RaiseUndoStateChanged();
        }

        public void PerformUndo()
        {
            Action restore = _pendingUndoRestore;
            if (restore == null) return;

            _undoTimer.Stop();
            _pendingUndoMessage = null;
            _pendingUndoRestore = null;
            _pendingUndoDiscard = null;
            RaiseUndoStateChanged();

            try { restore(); } catch { }
        }

        public void DismissUndo()
        {
            _undoTimer.Stop();
            if (_pendingUndoRestore == null && _pendingUndoDiscard == null) return;
            FlushPendingUndoDiscard();
            _pendingUndoMessage = null;
            _pendingUndoRestore = null;
            RaiseUndoStateChanged();
        }

        public void PauseUndoTimer(bool pause)
        {
            if (_pendingUndoRestore == null) return;
            if (pause) _undoTimer.Stop();
            else _undoTimer.Start();
        }

        private void FlushPendingUndoDiscard()
        {
            Action discard = _pendingUndoDiscard;
            _pendingUndoDiscard = null;
            if (discard != null)
            {
                try { discard(); } catch { }
            }
        }

        private void RaiseUndoStateChanged()
        {
            Action h = UndoStateChanged;
            if (h != null) h();
        }

        private static string TruncateUndoLabel(string text, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string t = text.Trim();
            if (t.Length <= maxLen) return t;
            return t.Substring(0, maxLen - 1) + "…";
        }

        public void RemoveSavedSubjectTag(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName) || Config.savedTags == null) return;
            string norm = tagName.Trim();
            int idx = Config.savedTags.FindIndex(t => t != null && string.Equals(t.name, norm, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return;

            SavedSubjectTag removed = Config.savedTags[idx];
            Config.savedTags.RemoveAt(idx);
            SaveConfig();

            RegisterUndo(
                string.Format("Đã xóa nhãn \"{0}\"", TruncateUndoLabel(removed.name, 22)),
                delegate
                {
                    if (Config.savedTags == null) Config.savedTags = new List<SavedSubjectTag>();
                    int pos = Math.Min(idx, Config.savedTags.Count);
                    Config.savedTags.Insert(pos, removed);
                    SaveConfig();
                    if (_widgetWindow != null && _widgetWindow.IsVisible)
                        _widgetWindow.RefreshFormSavedTagsIfOpen();
                });
        }

        // Renames and / or recolours a tag everywhere it is used. newColor null = keep each deadline's colour;
        // autoColor is then given to deadlines without one, because the automatic colour depends on the name.
        // Renaming to an existing tag merges the two.
        public void UpdateSubjectTag(string oldName, string newName, string newColor, string autoColor)
        {
            if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName)) return;
            string from = oldName.Trim(), to = newName.Trim();
            bool renamed = !string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
            Action restore = SnapshotTags();

            string savedColor = renamed ? FindSavedTagColor(to) : "";
            if (string.IsNullOrWhiteSpace(savedColor)) savedColor = FindSavedTagColor(from);
            if (newColor != null) savedColor = newColor;
            else if (renamed && string.IsNullOrWhiteSpace(savedColor)) savedColor = autoColor ?? "";

            foreach (var d in Deadlines)
            {
                if (!HasTag(d, from) && !(newColor != null && HasTag(d, to))) continue;
                d.tag = to;
                if (newColor != null) d.tagColor = newColor;
                else if (renamed && string.IsNullOrWhiteSpace(d.tagColor)) d.tagColor = savedColor;
            }

            int idx = Config.savedTags.FindIndex(t => IsTagNamed(t, from));
            Config.savedTags.RemoveAll(t => IsTagNamed(t, from) || IsTagNamed(t, to));
            Config.savedTags.Insert(idx < 0 ? Config.savedTags.Count : Math.Min(idx, Config.savedTags.Count),
                new SavedSubjectTag { name = to, color = savedColor });

            CommitTagChange(string.Format("Đã sửa nhãn \"{0}\"", TruncateUndoLabel(to, 22)), restore);
        }

        // Removes a tag everywhere; the deadlines themselves stay
        public void DeleteSubjectTag(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            string norm = name.Trim();
            Action restore = SnapshotTags();
            foreach (var d in Deadlines)
            {
                if (!HasTag(d, norm)) continue;
                d.tag = "";
                d.tagColor = "";
            }
            Config.savedTags.RemoveAll(t => IsTagNamed(t, norm));
            CommitTagChange(string.Format("Đã xóa nhãn \"{0}\"", TruncateUndoLabel(norm, 22)), restore);
        }

        private void CommitTagChange(string undoMessage, Action restore)
        {
            SaveDeadlines();
            SaveConfig();
            RefreshAllVisuals();
            RegisterUndo(undoMessage, restore);
        }

        private Action SnapshotTags()
        {
            if (Config.savedTags == null) Config.savedTags = new List<SavedSubjectTag>();
            var items = Deadlines.Where(d => d != null).Select(d => new { Item = d, d.tag, d.tagColor }).ToList();
            var saved = new List<SavedSubjectTag>(Config.savedTags);
            return delegate
            {
                foreach (var x in items)
                {
                    x.Item.tag = x.tag;
                    x.Item.tagColor = x.tagColor;
                }
                Config.savedTags = saved;
                SaveDeadlines();
                SaveConfig();
                RefreshAllVisuals();
            };
        }

        private static bool HasTag(DeadlineItem d, string name)
        {
            return d != null && d.tag != null && string.Equals(d.tag.Trim(), name, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTagNamed(SavedSubjectTag t, string name)
        {
            return t != null && t.name != null && string.Equals(t.name.Trim(), name, StringComparison.OrdinalIgnoreCase);
        }

        public string FindSavedTagColor(string tagName)
        {
            if (string.IsNullOrWhiteSpace(tagName) || Config.savedTags == null) return "";
            var found = Config.savedTags.FirstOrDefault(t => t != null && string.Equals(t.name, tagName.Trim(), StringComparison.OrdinalIgnoreCase));
            return found != null ? (found.color ?? "") : "";
        }

        public void DeleteDeadline(string id)
        {
            int idx = Deadlines.FindIndex(x => x != null && x.id == id);
            if (idx < 0) return;
            DeadlineItem removed = Deadlines[idx];
            Deadlines.RemoveAt(idx);
            if (Pomodoro != null && Pomodoro.IsActive && Pomodoro.ActiveDeadlineId == id)
                Pomodoro.Stop();
            SaveDeadlines();
            RefreshAllVisuals();

            RegisterUndo(
                string.Format("Đã xóa \"{0}\"", TruncateUndoLabel(removed.title, 26)),
                delegate
                {
                    int pos = Math.Min(idx, Deadlines.Count);
                    Deadlines.Insert(pos, removed);
                    SaveDeadlines();
                    RefreshAllVisuals();
                });
        }

        public void MarkCompleted(string id, bool done)
        {
            var it = Deadlines.FirstOrDefault(x => x.id == id);
            if (it == null) return;
            it.completed = done;
            it.completedAt = done ? DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "";
            it.snoozedUntil = "";
            SaveDeadlines();

            if (done)
            {
                _celebrateUntil = DateTime.UtcNow.AddSeconds(3.5);
                if (Config.notifySound)
                    SoundService.PlayDone(Config.soundVolume);

                var endCel = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.6) };
                endCel.Tick += delegate
                {
                    endCel.Stop();
                    if (!IsShuttingDown) RefreshAllVisuals();
                };
                endCel.Start();
            }
            RefreshAllVisuals();
        }

        public void SnoozeDeadline(string id, int minutes)
        {
            var it = Deadlines.FirstOrDefault(x => x.id == id);
            if (it == null) return;
            it.snoozedUntil = DateTime.Now.AddMinutes(minutes).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            SaveDeadlines();
        }

        public void ClearCompleted()
        {
            var removed = new List<DeadlineItem>();
            for (int i = 0; i < Deadlines.Count; i++)
            {
                if (Deadlines[i] != null && Deadlines[i].completed)
                    removed.Add(Deadlines[i]);
            }
            if (removed.Count == 0) return;

            Deadlines.RemoveAll(x => x != null && x.completed);
            SaveDeadlines();
            RefreshAllVisuals();

            RegisterUndo(
                string.Format("Đã xóa {0} mục đã xong", removed.Count),
                delegate
                {
                    for (int i = 0; i < removed.Count; i++)
                        Deadlines.Add(removed[i]);
                    SaveDeadlines();
                    RefreshAllVisuals();
                });
        }

        public void SetPetStyle(string style)
        {
            Config.petStyle = style;
            if (!style.StartsWith("custom:"))
                GifPetService.ClearCache();
            ApplyConfigChanged();
        }

        public void SaveCustomPet(CustomPetProfile profile, bool selectNow)
        {
            if (profile == null) return;
            if (Config.customPets == null)
                Config.customPets = new List<CustomPetProfile>();

            if (string.IsNullOrWhiteSpace(profile.id))
                profile.id = Guid.NewGuid().ToString("N").Substring(0, 8);

            int idx = Config.customPets.FindIndex(x => x != null && x.id == profile.id);
            if (idx >= 0)
            {
                var old = Config.customPets[idx];
                Config.customPets[idx] = profile;
                if (old.gifNormal != profile.gifNormal)
                    GifPetService.DeleteManagedGifIfUnused(old.gifNormal, Config.customPets);
                if (old.gifAlert != profile.gifAlert)
                    GifPetService.DeleteManagedGifIfUnused(old.gifAlert, Config.customPets);
                if (old.gif30m != profile.gif30m)
                    GifPetService.DeleteManagedGifIfUnused(old.gif30m, Config.customPets);
                if (old.gif15m != profile.gif15m)
                    GifPetService.DeleteManagedGifIfUnused(old.gif15m, Config.customPets);
            }
            else
            {
                Config.customPets.Add(profile);
            }

            if (selectNow)
                Config.petStyle = "custom:" + profile.id;

            ApplyConfigChanged();
        }

        public void DeleteCustomPet(string petId)
        {
            if (string.IsNullOrWhiteSpace(petId) || Config.customPets == null) return;
            int idx = Config.customPets.FindIndex(x => x != null && x.id == petId);
            if (idx < 0) return;
            var target = Config.customPets[idx];
            string prevPetStyle = Config.petStyle;

            Config.customPets.RemoveAt(idx);
            if (Config.petStyle == "custom:" + petId)
                Config.petStyle = "cat";

            ApplyConfigChanged();

            RegisterUndo(
                string.Format("Đã xóa Pet \"{0}\"", TruncateUndoLabel(target.name, 20)),
                delegate
                {
                    if (Config.customPets == null) Config.customPets = new List<CustomPetProfile>();
                    int pos = Math.Min(idx, Config.customPets.Count);
                    Config.customPets.Insert(pos, target);
                    Config.petStyle = prevPetStyle;
                    ApplyConfigChanged();
                },
                delegate
                {
                    GifPetService.DeleteManagedGifIfUnused(target.gifNormal, Config.customPets);
                    GifPetService.DeleteManagedGifIfUnused(target.gifAlert, Config.customPets);
                    GifPetService.DeleteManagedGifIfUnused(target.gif30m, Config.customPets);
                    GifPetService.DeleteManagedGifIfUnused(target.gif15m, Config.customPets);
                });
        }

        public void PreviewVolumeSound()
        {
            if (Config.soundVolume > 0.005)
                SoundService.PlayNotification(false, Config.soundVolume);
        }

        public void ApplyConfigChanged()
        {
            SaveConfig();
            if (_widgetWindow != null)
            {
                if (_widgetWindow.IsVisible)
                    _widgetWindow.RebuildView();
                else
                    Win32Service.ApplyPinMode(_widgetWindow, Config.widgetPinMode);
            }
            RefreshPet();
        }

        public void SetAutoStart(bool enable)
        {
            string exePath = Assembly.GetExecutingAssembly().Location;
            Win32Service.SetAutoStart(enable, exePath);
        }

        public void TestNotification(string stateKey)
        {
            _notifier.ShowTestNotification(stateKey);
        }

        public void SaveDeadlines()
        {
            DataVersion++;
            _deadlinesUnsaved = !_store.SaveDeadlines(Deadlines);
            ReportSaveResult();
        }

        public void SaveConfig()
        {
            DataVersion++;
            _configUnsaved = !_store.SaveConfig(Config);
            ReportSaveResult();
        }

        private static bool AskRetry(string message)
        {
            return System.Windows.MessageBox.Show(message, "Deadline Widget",
                MessageBoxButton.OKCancel, MessageBoxImage.Warning) == MessageBoxResult.OK;
        }

        // A failed save stays pending and is retried on every master tick
        private void ReportSaveResult()
        {
            if (!_deadlinesUnsaved && !_configUnsaved)
            {
                _saveFailureShown = false;
                return;
            }
            if (_saveFailureShown || _trayIcon == null) return;
            _saveFailureShown = true;
            _trayIcon.ShowBalloonTip(8000, "Chưa lưu được dữ liệu",
                "File dữ liệu đang bị khóa hoặc không ghi được. App sẽ tự thử lại, bạn đừng tắt app vội.", ToolTipIcon.Warning);
        }

        private void OnMasterTick()
        {
            if (IsShuttingDown) return;
            if (_deadlinesUnsaved) SaveDeadlines();
            if (_configUnsaved) SaveConfig();

            DateTime now = DateTime.Now;
            _notifier.CheckAndNotify(Deadlines, now);

            // Adaptive master tick: 2s precision when any deadline <= 65 min or snoozed, 10s when calm (saves 5x CPU wakeups!)
            UpdateAdaptiveMasterInterval(now);

            // Skip UI work completely if neither the minute nor data version changed!
            int minuteKey = now.Year * 1000000 + now.DayOfYear * 1440 + now.Hour * 60 + now.Minute;
            if (minuteKey == _lastTickMinute && DataVersion == _lastTickVersion)
                return;
            _lastTickMinute = minuteKey;
            _lastTickVersion = DataVersion;

            RefreshAllVisuals();
        }

        private void UpdateAdaptiveMasterInterval(DateTime now)
        {
            bool needsFastCheck = false;
            for (int i = 0; i < Deadlines.Count; i++)
            {
                var d = Deadlines[i];
                if (d == null || d.completed) continue;
                if (!string.IsNullOrEmpty(d.snoozedUntil))
                {
                    needsFastCheck = true;
                    break;
                }
                double rem = (d.GetDueDate() - now).TotalMinutes;
                if (rem <= 65.0 && rem >= -2.0)
                {
                    needsFastCheck = true;
                    break;
                }
            }
            int targetSec = needsFastCheck ? 2 : 10;
            if (targetSec != _masterIntervalSec)
            {
                _masterIntervalSec = targetSec;
                _masterTimer.Interval = TimeSpan.FromSeconds(targetSec);
            }
        }

        private void OnPomodoroStateChanged()
        {
            if (IsShuttingDown) return;
            if (_widgetWindow != null && _widgetWindow.IsVisible)
                _widgetWindow.RefreshPomodoroBar(true);
            if (_petWindow != null && _petWindow.IsVisible)
                RefreshPet();
            UpdateTrayIcon();
        }

        private void OnPomodoroTickUpdated()
        {
            if (IsShuttingDown) return;
            if (_widgetWindow != null && _widgetWindow.IsVisible)
                _widgetWindow.RefreshPomodoroBar(false);
            if (_petWindow != null && _petWindow.IsVisible)
                _petWindow.UpdatePomodoroPill();
        }

        private void RefreshAllVisuals()
        {
            if (_widgetWindow != null && _widgetWindow.IsVisible)
                _widgetWindow.RefreshListOnly();
            if (_calendarWindow != null)
                _calendarWindow.Refresh();
            if (_petWindow != null && _petWindow.IsVisible)
                RefreshPet();
            UpdateTrayIcon();
        }

        private void RefreshPet()
        {
            if (_petWindow == null) return;
            DateTime now = DateTime.Now;
            DeadlineItem nearest;
            PetMood mood = GetEffectiveMood(now, out nearest);
            PetUrgencyLevel urgLevel = GetEffectiveUrgencyLevel(now);
            int activeCount = DeadlineAnalyzer.CountActive(Deadlines);
            _petWindow.RefreshAppearance(mood, urgLevel, nearest, activeCount);
        }

        private void RunOnUi(Action action)
        {
            if (IsShuttingDown || Application.Current == null) return;
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new NotifyIcon { Visible = true, Text = "Deadline Widget" };

            var menu = new ContextMenuStrip();
            menu.Items.Add("Mở bảng Deadline", null, delegate { RunOnUi(delegate { ShowWidgetMode(false); }); });
            menu.Items.Add("Thu gọn thành Pet", null, delegate { RunOnUi(delegate { ShowPetMode(); }); });
            menu.Items.Add("+ Thêm deadline mới", null, delegate { RunOnUi(delegate { ShowWidgetAndAdd(); }); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Cài đặt", null, delegate { RunOnUi(delegate { ShowWidgetSettings(); }); });
            menu.Items.Add("Thử thông báo (tất cả trạng thái)", null, delegate { RunOnUi(delegate { TestNotification("all"); }); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Thoát", null, delegate { RunOnUi(delegate { ExitApp(); }); });

            _trayIcon.ContextMenuStrip = menu;

            // Single left-click on Tray icon ALWAYS opens & focuses the Widget smoothly
            _trayIcon.MouseClick += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    RunOnUi(delegate
                    {
                        if (_mode == ActiveWindowMode.Widget && _widgetWindow != null && _widgetWindow.IsVisible && _widgetWindow.IsActive)
                            ShowPetMode();
                        else
                            ShowWidgetMode(_mode == ActiveWindowMode.Pet);
                    });
                }
            };
        }

        private void UpdateTrayIcon()
        {
            if (_trayIcon == null) return;
            DateTime now = DateTime.Now;
            DeadlineItem nearest;
            PetMood mood = GetEffectiveMood(now, out nearest);

            if (mood != _lastTrayMood)
            {
                _lastTrayMood = mood;
                Icon newIcon = BuildMonochromeTrayIcon(mood == PetMood.Alert);
                _trayIcon.Icon = newIcon;
                if (_currentTrayIconObj != null)
                {
                    try { _currentTrayIconObj.Dispose(); } catch { }
                }
                _currentTrayIconObj = newIcon;
            }

            string tip;
            if (Pomodoro != null && Pomodoro.IsActive)
            {
                string phase = Pomodoro.State == PomodoroState.Break ? "Nghỉ"
                    : (Pomodoro.State == PomodoroState.Paused ? "Tạm dừng" : "Tập trung");
                tip = string.Format("{0} {1} · {2}", phase, Pomodoro.FormattedTime, Pomodoro.ActiveDeadlineTitle);
            }
            else if (nearest == null)
            {
                tip = "Deadline Widget · Không có deadline";
            }
            else
            {
                tip = string.Format("{0} ({1})", nearest.title, nearest.GetShortBadgeText(now));
            }
            if (tip.Length > 62) tip = tip.Substring(0, 61) + "…";
            if (_lastTrayTip != tip)
            {
                _lastTrayTip = tip;
                _trayIcon.Text = tip;
            }
        }

        private static Icon BuildMonochromeTrayIcon(bool isAlert)
        {
            // Google Blue (#1A73E8) normally, Google Red (#D93025) when alert
            Color bg = isAlert ? Color.FromArgb(217, 48, 37) : Color.FromArgb(26, 115, 232);
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(bg))
                    g.FillEllipse(b, 2, 2, 28, 28);
                using (var pen = new Pen(Color.White, 2.6f))
                {
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    g.DrawLine(pen, 16, 16, 16, 9);
                    g.DrawLine(pen, 16, 16, 22, 18);
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (var tmp = Icon.FromHandle(hIcon))
                        return (Icon)tmp.Clone();
                }
                finally
                {
                    Win32Service.DestroyIcon(hIcon);
                }
            }
        }

        public void ExitApp()
        {
            if (IsShuttingDown) return;
            IsShuttingDown = true;

            _masterTimer.Stop();
            _idleCompactTimer.Stop();
            _undoTimer.Stop();
            FlushPendingUndoDiscard();
            if (Pomodoro != null) Pomodoro.Shutdown();
            try { SystemEvents.SessionSwitch -= OnSessionSwitch; } catch { }
            SaveConfig();
            SaveDeadlines();
            while (_deadlinesUnsaved && AskRetry("Chưa lưu được danh sách deadline vì file đang bị khóa hoặc không ghi được."
                + "\n\nBấm OK để thử lại, hoặc Cancel để thoát và bỏ các thay đổi chưa lưu."))
                SaveDeadlines();

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_currentTrayIconObj != null)
            {
                try { _currentTrayIconObj.Dispose(); } catch { }
                _currentTrayIconObj = null;
            }
            if (_calendarWindow != null) try { _calendarWindow.Close(); } catch { }
            if (_petWindow != null) try { _petWindow.Close(); } catch { }
            if (_widgetWindow != null) try { _widgetWindow.Close(); } catch { }

            Program.StopWakeListener();
            if (Application.Current != null)
                Application.Current.Shutdown();
        }
    }
}
