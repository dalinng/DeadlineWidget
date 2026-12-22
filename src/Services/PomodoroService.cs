using System;
using System.Windows.Threading;
using DeadlineWidget.App;
using DeadlineWidget.Models;
using DeadlineWidget.UI.Windows;

namespace DeadlineWidget.Services
{
    public enum PomodoroState
    {
        Idle,
        Working,
        Break,
        Paused
    }

    // Zero-idle-CPU mini Pomodoro focus timer bound to AppController & Desktop Pet
    public class PomodoroService
    {
        private readonly AppController _controller;
        private readonly DispatcherTimer _timer;
        private DateTime _phaseEndUtc;
        private string _lastCompletedTitle;

        public PomodoroState State { get; private set; }
        public PomodoroState PausedFromState { get; private set; }
        public string ActiveDeadlineId { get; private set; }
        public string ActiveDeadlineTitle { get; private set; }
        public int WorkMinutes { get; private set; }
        public int BreakMinutes { get; private set; }
        public int RemainingSeconds { get; private set; }
        public int TotalSeconds { get; private set; }

        public bool IsActive { get { return State != PomodoroState.Idle; } }

        public string FormattedTime
        {
            get
            {
                int sec = Math.Max(0, RemainingSeconds);
                return string.Format("{0:D2}:{1:D2}", sec / 60, sec % 60);
            }
        }

        public event Action StateChanged;
        public event Action TickUpdated;

        public PomodoroService(AppController controller)
        {
            _controller = controller;
            State = PomodoroState.Idle;
            PausedFromState = PomodoroState.Working;
            WorkMinutes = 25;
            BreakMinutes = 5;
            RemainingSeconds = WorkMinutes * 60;
            TotalSeconds = RemainingSeconds;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += OnTick;
        }

        public void SetWorkDuration(int minutes)
        {
            if (minutes != 25 && minutes != 50) minutes = 25;
            WorkMinutes = minutes;

            if (State == PomodoroState.Working)
            {
                TotalSeconds = WorkMinutes * 60;
                RemainingSeconds = TotalSeconds;
                _phaseEndUtc = DateTime.UtcNow.AddSeconds(RemainingSeconds);
                RaiseStateChanged();
            }
            else if (State == PomodoroState.Paused && PausedFromState == PomodoroState.Working)
            {
                TotalSeconds = WorkMinutes * 60;
                RemainingSeconds = TotalSeconds;
                RaiseStateChanged();
            }
            else if (State == PomodoroState.Idle)
            {
                TotalSeconds = WorkMinutes * 60;
                RemainingSeconds = TotalSeconds;
                RaiseStateChanged();
            }
        }

        public void StartWork(string deadlineId, string deadlineTitle, int? minutes = null)
        {
            if (minutes.HasValue && (minutes.Value == 25 || minutes.Value == 50))
                WorkMinutes = minutes.Value;

            ActiveDeadlineId = deadlineId ?? "";
            ActiveDeadlineTitle = string.IsNullOrWhiteSpace(deadlineTitle) ? "Phiên tập trung" : deadlineTitle.Trim();
            _lastCompletedTitle = ActiveDeadlineTitle;

            State = PomodoroState.Working;
            PausedFromState = PomodoroState.Working;
            TotalSeconds = WorkMinutes * 60;
            RemainingSeconds = TotalSeconds;
            _phaseEndUtc = DateTime.UtcNow.AddSeconds(RemainingSeconds);

            _timer.Start();
            RaiseStateChanged();
        }

        public void StartBreak(int? minutes = null)
        {
            int breakMin = (minutes.HasValue && minutes.Value > 0) ? minutes.Value : BreakMinutes;
            BreakMinutes = breakMin;
            if (string.IsNullOrWhiteSpace(ActiveDeadlineTitle))
                ActiveDeadlineTitle = string.IsNullOrWhiteSpace(_lastCompletedTitle) ? "Nghỉ giải lao" : _lastCompletedTitle;

            State = PomodoroState.Break;
            PausedFromState = PomodoroState.Break;
            TotalSeconds = breakMin * 60;
            RemainingSeconds = TotalSeconds;
            _phaseEndUtc = DateTime.UtcNow.AddSeconds(RemainingSeconds);

            _timer.Start();
            RaiseStateChanged();
        }

        public void TogglePause()
        {
            if (State == PomodoroState.Working || State == PomodoroState.Break)
            {
                int rem = (int)Math.Ceiling((_phaseEndUtc - DateTime.UtcNow).TotalSeconds);
                RemainingSeconds = Math.Max(1, rem);
                PausedFromState = State;
                State = PomodoroState.Paused;
                _timer.Stop();
                RaiseStateChanged();
            }
            else if (State == PomodoroState.Paused)
            {
                State = (PausedFromState == PomodoroState.Break) ? PomodoroState.Break : PomodoroState.Working;
                _phaseEndUtc = DateTime.UtcNow.AddSeconds(Math.Max(1, RemainingSeconds));
                _timer.Start();
                RaiseStateChanged();
            }
        }

        public void Stop()
        {
            _timer.Stop();
            State = PomodoroState.Idle;
            PausedFromState = PomodoroState.Working;
            ActiveDeadlineId = "";
            ActiveDeadlineTitle = "";
            TotalSeconds = WorkMinutes * 60;
            RemainingSeconds = TotalSeconds;
            RaiseStateChanged();
        }

        public void Shutdown()
        {
            _timer.Stop();
        }

        // Exposed for automated unit verification of phase transitions
        public void CompleteCurrentPhaseNow()
        {
            if (State == PomodoroState.Working || State == PomodoroState.Break)
            {
                RemainingSeconds = 0;
                HandlePhaseCompleted();
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (State != PomodoroState.Working && State != PomodoroState.Break)
            {
                _timer.Stop();
                return;
            }

            int rem = (int)Math.Ceiling((_phaseEndUtc - DateTime.UtcNow).TotalSeconds);
            if (rem <= 0)
            {
                RemainingSeconds = 0;
                HandlePhaseCompleted();
                return;
            }

            if (rem != RemainingSeconds)
            {
                RemainingSeconds = rem;
                RaiseTickUpdated();
            }
        }

        private void HandlePhaseCompleted()
        {
            PomodoroState finishedPhase = State;
            string finishedId = ActiveDeadlineId;
            string finishedTitle = string.IsNullOrWhiteSpace(ActiveDeadlineTitle) ? "Phiên tập trung" : ActiveDeadlineTitle;
            int doneWorkMin = WorkMinutes;
            int breakMin = BreakMinutes;

            _timer.Stop();
            State = PomodoroState.Idle;
            RemainingSeconds = 0;
            RaiseStateChanged();

            if (_controller.Config.notifySound)
                SoundService.PlayDone(_controller.Config.soundVolume);

            if (finishedPhase == PomodoroState.Working)
            {
                _lastCompletedTitle = finishedTitle;
                string heading = string.Format("Hoàn thành phiên tập trung {0}p!", doneWorkMin);
                string detail = string.Format("Nghỉ {0} phút nhé để giữ nhịp tập trung tốt nhất.", breakMin);
                ToastWindow.ShowPomodoroToast(
                    _controller,
                    heading,
                    finishedTitle,
                    detail,
                    PetMood.Celebrate,
                    "Bắt đầu nghỉ",
                    delegate { StartBreak(breakMin); },
                    "Bỏ qua",
                    delegate { Stop(); });
            }
            else if (finishedPhase == PomodoroState.Break)
            {
                ActiveDeadlineId = "";
                ActiveDeadlineTitle = "";
                string heading = string.Format("Hết giờ nghỉ {0}p!", breakMin);
                string detail = "Sẵn sàng bắt đầu phiên tập trung tiếp theo nhé.";
                ToastWindow.ShowPomodoroToast(
                    _controller,
                    heading,
                    finishedTitle,
                    detail,
                    PetMood.Focused,
                    string.Format("Tập trung {0}p", WorkMinutes),
                    delegate { StartWork(finishedId, finishedTitle, WorkMinutes); },
                    "Đóng",
                    null);
            }
        }

        private void RaiseStateChanged()
        {
            Action h = StateChanged;
            if (h != null) h();
        }

        private void RaiseTickUpdated()
        {
            Action h = TickUpdated;
            if (h != null) h();
        }
    }
}
