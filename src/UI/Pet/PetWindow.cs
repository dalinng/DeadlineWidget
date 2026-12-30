using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DeadlineWidget.App;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Pet
{
    public class PetWindow : Window
    {
        private readonly AppController _controller;
        private readonly PetCanvas _petCanvas;
        private readonly Viewbox _petBox;
        private readonly Border _pillBorder;
        private readonly TextBlock _pillText;
        private readonly DispatcherTimer _animTimer;

        private readonly ToolTip _hoverTip;
        private readonly Border _tipBorder;
        private readonly StackPanel _tipContent;

        private IntPtr _hwnd = IntPtr.Zero;
        private Win32Service.WinPoint _dragStartCursorPx;
        private Win32Service.WinRect _dragStartWinPx;
        private bool _isMouseDown = false;
        private bool _wasDragged = false;
        private DateTime _lastTick = DateTime.UtcNow;
        private bool _sessionLocked = false;
        private int _lastIntervalMs = 50;

        // Bottom-center point the pet stands on, plus where the last resize put the window.
        // Reused while the user has not moved it, so grow/shrink cycles at a screen edge do not drift.
        private double _anchorX, _anchorBottom;
        private double _placedLeft = double.NaN, _placedTop = double.NaN;

        public PetWindow(AppController controller)
        {
            _controller = controller;

            Title = "Deadline Pet";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Topmost = controller.Config.petTopmost;

            var root = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(6),
                Background = Brushes.Transparent
            };

            _petCanvas = new PetCanvas();
            _petBox = new Viewbox
            {
                Width = 74,
                Height = 74,
                Child = _petCanvas,
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand
            };
            root.Children.Add(_petBox);

            _pillText = new TextBlock
            {
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium
            };
            _pillBorder = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand,
                Child = _pillText
            };
            root.Children.Add(_pillBorder);

            // Google-style clean hover agenda showing ALL deadlines due today (or next nearest day)
            _tipContent = new StackPanel();
            _tipBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                MinWidth = 220,
                MaxWidth = 290,
                Child = _tipContent
            };

            _hoverTip = new ToolTip
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                HasDropShadow = false,
                IsHitTestVisible = false,
                Placement = PlacementMode.Top,
                PlacementTarget = root,
                VerticalOffset = -4,
                Content = _tipBorder
            };
            ToolTipService.SetInitialShowDelay(root, 260);
            ToolTipService.SetShowDuration(root, 15000);
            ToolTipService.SetToolTip(root, _hoverTip);

            // Lazy-build hover agenda ONLY when the user actually hovers over Pet (0 background allocations!)
            root.ToolTipOpening += delegate (object s, ToolTipEventArgs te)
            {
                if (_isMouseDown)
                {
                    te.Handled = true;
                    return;
                }
                RebuildTodayHoverAgenda(ThemeCatalog.Get(_controller.Config.theme), DateTime.Now);
            };

            Content = root;

            root.MouseLeftButtonDown += OnDown;
            root.MouseMove += OnMove;
            root.MouseLeftButtonUp += OnUp;
            root.LostMouseCapture += delegate
            {
                if (_isMouseDown)
                {
                    _isMouseDown = false;
                    Win32Service.SyncWpfPositionFromWin32(this);
                }
            };

            ContextMenu = BuildMenu();

            SourceInitialized += delegate
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                Win32Service.SetToolWindowStyle(this, true);
                Topmost = _controller.Config.petTopmost;
            };

            Closing += delegate (object s, CancelEventArgs e)
            {
                if (!_controller.IsShuttingDown)
                {
                    e.Cancel = true;
                    _controller.HideAll();
                }
            };

            _animTimer = new DispatcherTimer(DispatcherPriority.Background);
            _animTimer.Interval = TimeSpan.FromMilliseconds(50);
            _animTimer.Tick += delegate
            {
                if (_sessionLocked) return;
                DateTime now = DateTime.UtcNow;
                double dt = (now - _lastTick).TotalSeconds;
                _lastTick = now;
                if (dt > 0.25) dt = 0.05;
                _petCanvas.StepAnimation(dt);

                // Sync timer interval to exact GIF frame delay (zero wasted CPU wakeups!)
                int nextMs = _petCanvas.GetRecommendedTickMs();
                if (nextMs != _lastIntervalMs)
                {
                    _lastIntervalMs = nextMs;
                    _animTimer.Interval = TimeSpan.FromMilliseconds(nextMs);
                }
            };

            IsVisibleChanged += delegate
            {
                if (IsVisible && !_sessionLocked)
                {
                    _lastTick = DateTime.UtcNow;
                    int nextMs = _petCanvas.GetRecommendedTickMs();
                    _lastIntervalMs = nextMs;
                    _animTimer.Interval = TimeSpan.FromMilliseconds(nextMs);
                    _animTimer.Start();
                }
                else
                {
                    _animTimer.Stop();
                    _hoverTip.IsOpen = false;
                }
            };
        }

        public void SetSessionLocked(bool locked)
        {
            _sessionLocked = locked;
            if (locked)
            {
                _animTimer.Stop();
            }
            else if (IsVisible)
            {
                _lastTick = DateTime.UtcNow;
                _animTimer.Start();
            }
        }

        private ContextMenu BuildMenu()
        {
            var menu = new ContextMenu();
            menu.Opened += delegate { PopulateContextMenu(menu); };
            PopulateContextMenu(menu);
            return menu;
        }

        private void PopulateContextMenu(ContextMenu menu)
        {
            menu.Items.Clear();

            var miOpen = new MenuItem { Header = "Mở bảng Deadline" };
            miOpen.Click += delegate { _controller.ShowWidgetMode(true); };
            menu.Items.Add(miOpen);

            var miAdd = new MenuItem { Header = "Thêm deadline mới" };
            miAdd.Click += delegate { _controller.ShowWidgetAndAdd(); };
            menu.Items.Add(miAdd);

            menu.Items.Add(new Separator());

            var pomo = _controller.Pomodoro;
            if (pomo != null && pomo.IsActive)
            {
                var miPause = new MenuItem
                {
                    Header = pomo.State == PomodoroState.Paused
                        ? string.Format("Tiếp tục tập trung ({0})", pomo.FormattedTime)
                        : string.Format("Tạm dừng tập trung ({0})", pomo.FormattedTime)
                };
                miPause.Click += delegate { pomo.TogglePause(); };
                menu.Items.Add(miPause);

                var miStop = new MenuItem { Header = "Dừng Pomodoro" };
                miStop.Click += delegate { pomo.Stop(); };
                menu.Items.Add(miStop);
            }
            else if (pomo != null)
            {
                var miFocus = new MenuItem { Header = string.Format("Tập trung nhanh ({0}p)", pomo.WorkMinutes) };
                miFocus.Click += delegate { pomo.StartWork("", "Phiên tập trung", pomo.WorkMinutes); };
                menu.Items.Add(miFocus);
            }

            menu.Items.Add(new Separator());

            var miSet = new MenuItem { Header = "Cài đặt" };
            miSet.Click += delegate { _controller.ShowWidgetSettings(); };
            menu.Items.Add(miSet);

            var miHide = new MenuItem { Header = "Ẩn vào khay hệ thống" };
            miHide.Click += delegate { _controller.HideAll(); };
            menu.Items.Add(miHide);

            menu.Items.Add(new Separator());

            var miExit = new MenuItem { Header = "Thoát" };
            miExit.Click += delegate { _controller.ExitApp(); };
            menu.Items.Add(miExit);
        }

        public void PositionNearWidget(Rect widgetRect)
        {
            Rect wa = SystemParameters.WorkArea;
            if (_controller.Config.petLeft >= wa.Left && _controller.Config.petLeft <= wa.Right - 60 &&
                _controller.Config.petTop >= wa.Top && _controller.Config.petTop <= wa.Bottom - 60)
            {
                Left = _controller.Config.petLeft;
                Top = _controller.Config.petTop;
                return;
            }

            if (widgetRect.Width > 0)
            {
                Left = Math.Min(wa.Right - 125, Math.Max(wa.Left + 12, widgetRect.Right - 110));
                Top = Math.Min(wa.Bottom - 135, Math.Max(wa.Top + 12, widgetRect.Top + 8));
            }
            else
            {
                Left = wa.Right - 125;
                Top = wa.Bottom - 140;
            }
        }

        // Pet grows / shrinks around its feet instead of jumping toward the bottom-right
        private void ResizePet(double size)
        {
            if (Math.Abs(_petBox.Width - size) < 0.5) return;
            bool keepAnchor = IsVisible && !_isMouseDown && ActualHeight > 0;
            if (keepAnchor && !(Math.Abs(Left - _placedLeft) < 1.5 && Math.Abs(Top - _placedTop) < 1.5))
            {
                _anchorX = Left + ActualWidth / 2;
                _anchorBottom = Top + ActualHeight;
            }

            _petBox.Width = size;
            _petBox.Height = size;
            if (!keepAnchor) return;

            UpdateLayout();
            Left = _anchorX - ActualWidth / 2;
            Top = _anchorBottom - ActualHeight;
            Win32Service.ClampAndSnapWindow(this, false, 10);
            _placedLeft = Left;
            _placedTop = Top;
        }

        public void RefreshAppearance(PetMood mood, PetUrgencyLevel urgencyLevel, DeadlineItem nearest, int activeCount)
        {
            var cfg = _controller.Config;
            var p = ThemeCatalog.Get(cfg.theme);

            Topmost = cfg.petTopmost;
            ResizePet(cfg.GetPetPixelSize(AppConfig.PetStateIndex(mood, urgencyLevel)));
            if (IsVisible)
                Win32Service.ClampAndSnapWindow(this, false, 10);

            _petCanvas.SetState(cfg.petStyle, mood, cfg.theme, cfg.FindCustomPet(cfg.petStyle), urgencyLevel);
            ToolTipService.SetIsEnabled((DependencyObject)Content, cfg.petShowHoverCard);

            // Style compact pill below Pet with Pomodoro timer (when active) or urgency colors
            var pomo = _controller.Pomodoro;
            if (pomo != null && pomo.IsActive)
            {
                ApplyPomodoroPillVisual(p, pomo);
            }
            else if (mood == PetMood.Alert)
            {
                _pillBorder.Background = ThemeCatalog.Brush(p.CircleCriticalBg);
                _pillBorder.BorderBrush = ThemeCatalog.Brush(p.CircleCriticalBg);
                _pillText.Foreground = Brushes.White;
            }
            else if (mood == PetMood.Focused)
            {
                _pillBorder.Background = ThemeCatalog.Brush(p.CircleTodayBg);
                _pillBorder.BorderBrush = ThemeCatalog.Brush(p.CircleTodayBg);
                _pillText.Foreground = Brushes.White;
            }
            else if (mood == PetMood.Celebrate)
            {
                _pillBorder.Background = ThemeCatalog.Brush(p.CircleDoneBg);
                _pillBorder.BorderBrush = ThemeCatalog.Brush(p.CircleDoneBg);
                _pillText.Foreground = Brushes.White;
            }
            else
            {
                _pillBorder.Background = ThemeCatalog.Brush(p.Surface);
                _pillBorder.BorderBrush = ThemeCatalog.Brush(p.Outline);
                _pillText.Foreground = ThemeCatalog.Brush(p.TextPrimary);
            }

            DateTime now = DateTime.Now;
            if (pomo != null && pomo.IsActive)
            {
                // Pill text already set by ApplyPomodoroPillVisual
            }
            else if (mood == PetMood.Celebrate)
            {
                _pillText.Text = "Hoàn thành";
            }
            else if (nearest == null)
            {
                _pillText.Text = "Trống";
            }
            else
            {
                string shortTime = nearest.GetShortBadgeText(now);
                _pillText.Text = activeCount > 1
                    ? string.Format("{0} · {1}", shortTime, activeCount)
                    : shortTime;
            }

            // Tooltip is built lazily on ToolTipOpening (and immediately if currently open)
            if (_hoverTip.IsOpen)
                RebuildTodayHoverAgenda(p, now);
        }

        // Ultra-lightweight 1s tick update for Pet pill while Pomodoro is active
        public void UpdatePomodoroPill()
        {
            var pomo = _controller.Pomodoro;
            if (pomo == null || !pomo.IsActive) return;
            var p = ThemeCatalog.Get(_controller.Config.theme);
            ApplyPomodoroPillVisual(p, pomo);
            if (_hoverTip.IsOpen)
                RebuildTodayHoverAgenda(p, DateTime.Now);
        }

        private void ApplyPomodoroPillVisual(ThemePalette p, PomodoroService pomo)
        {
            if (pomo.State == PomodoroState.Working)
            {
                _pillBorder.Background = ThemeCatalog.Brush(p.Primary);
                _pillBorder.BorderBrush = ThemeCatalog.Brush(p.Primary);
                _pillText.Foreground = ThemeCatalog.Brush(p.OnPrimary);
                _pillText.Text = string.Format("{0} · Tập trung", pomo.FormattedTime);
            }
            else if (pomo.State == PomodoroState.Break)
            {
                _pillBorder.Background = ThemeCatalog.Brush(p.CircleDoneBg);
                _pillBorder.BorderBrush = ThemeCatalog.Brush(p.CircleDoneBg);
                _pillText.Foreground = Brushes.White;
                _pillText.Text = string.Format("{0} · Nghỉ", pomo.FormattedTime);
            }
            else
            {
                _pillBorder.Background = ThemeCatalog.Brush(p.SurfaceVariant);
                _pillBorder.BorderBrush = ThemeCatalog.Brush(p.Primary);
                _pillText.Foreground = ThemeCatalog.Brush(p.Primary);
                _pillText.Text = string.Format("{0} · Tạm dừng", pomo.FormattedTime);
            }
        }

        public void ForceRebuildHoverAgenda()
        {
            RebuildTodayHoverAgenda(ThemeCatalog.Get(_controller.Config.theme), DateTime.Now);
        }

        // Builds a clean Google Calendar/Tasks-style list of ALL deadlines for today (or nearest upcoming day)
        private void RebuildTodayHoverAgenda(ThemePalette p, DateTime now)
        {
            _tipBorder.Background = ThemeCatalog.Brush(p.Surface);
            _tipBorder.BorderBrush = ThemeCatalog.Brush(p.Outline);
            _tipContent.Children.Clear();

            var pomo = _controller.Pomodoro;
            if (pomo != null && pomo.IsActive)
            {
                string phaseLbl = pomo.State == PomodoroState.Break ? "Đang nghỉ"
                    : (pomo.State == PomodoroState.Paused ? "Tạm dừng" : "Đang tập trung");
                var pomoBanner = new Border
                {
                    Background = ThemeCatalog.Brush(p.PrimaryContainer),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 0, 8),
                    Child = new TextBlock
                    {
                        Text = string.Format("{0} ({1}) · {2}", phaseLbl, pomo.FormattedTime, pomo.ActiveDeadlineTitle),
                        FontFamily = ThemeCatalog.AppFont,
                        FontSize = 11.2,
                        FontWeight = FontWeights.Medium,
                        Foreground = ThemeCatalog.Brush(p.OnPrimaryContainer),
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                _tipContent.Children.Add(pomoBanner);
            }

            var active = _controller.Deadlines
                .Where(x => x != null && !x.completed && !string.IsNullOrWhiteSpace(x.title))
                .OrderBy(x => x.GetDueDate())
                .ToList();

            if (active.Count == 0)
            {
                _tipContent.Children.Add(new TextBlock
                {
                    Text = "Không có deadline nào",
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeCatalog.Brush(p.TextPrimary)
                });
                _tipContent.Children.Add(new TextBlock
                {
                    Text = "Nhấp để mở và thêm việc mới",
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11,
                    Foreground = ThemeCatalog.Brush(p.TextSecondary),
                    Margin = new Thickness(0, 3, 0, 0)
                });
                return;
            }

            DateTime today = now.Date;
            var todayAndOverdue = active.Where(x => x.GetDueDate().Date <= today).ToList();
            List<DeadlineItem> displayItems;
            string headingText;

            if (todayAndOverdue.Count > 0)
            {
                displayItems = todayAndOverdue;
                bool hasOver = todayAndOverdue.Any(x => x.GetDueDate() <= now);
                headingText = hasOver
                    ? string.Format("Quá hạn & Hôm nay ({0})", displayItems.Count)
                    : string.Format("Hôm nay ({0})", displayItems.Count);
            }
            else
            {
                // No deadlines today -> show all deadlines on the next nearest day!
                DateTime nextDate = active[0].GetDueDate().Date;
                displayItems = active.Where(x => x.GetDueDate().Date == nextDate).ToList();
                string dayLabel = nextDate == today.AddDays(1)
                    ? "Ngày mai"
                    : nextDate.ToString("dd/MM", CultureInfo.InvariantCulture);
                headingText = string.Format("{0} ({1})", dayLabel, displayItems.Count);
            }

            // Clean section heading
            var headRow = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            headRow.Children.Add(new TextBlock
            {
                Text = headingText,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(todayAndOverdue.Any(x => x.GetDueDate() <= now) ? p.Danger : p.Primary)
            });

            if (active.Count > displayItems.Count)
            {
                var totalTb = new TextBlock
                {
                    Text = string.Format("Tổng {0}", active.Count),
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11,
                    Foreground = ThemeCatalog.Brush(p.TextMuted),
                    Margin = new Thickness(12, 0, 0, 0)
                };
                Grid.SetColumn(totalTb, 1);
                headRow.Children.Add(totalTb);
            }
            _tipContent.Children.Add(headRow);

            int maxShow = 6;
            for (int i = 0; i < Math.Min(displayItems.Count, maxShow); i++)
            {
                var it = displayItems[i];
                bool isOver = it.GetDueDate() <= now;

                var row = new Grid { Margin = new Thickness(0, i == 0 ? 0 : 6, 0, 0) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var dot = new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Fill = ThemeCatalog.Brush(isOver ? p.Danger : p.Primary),
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 5, 0, 0)
                };
                Grid.SetColumn(dot, 0);
                row.Children.Add(dot);

                var titleTb = new TextBlock
                {
                    Text = it.title,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 12,
                    Foreground = ThemeCatalog.Brush(p.TextPrimary),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                Grid.SetColumn(titleTb, 1);
                row.Children.Add(titleTb);

                var timeTb = new TextBlock
                {
                    Text = isOver ? "Overdue" : DeadlineItem.FormatTime(it.GetDueDate()),
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11,
                    Foreground = ThemeCatalog.Brush(isOver ? p.Danger : p.TextSecondary),
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 1, 0, 0)
                };
                Grid.SetColumn(timeTb, 2);
                row.Children.Add(timeTb);

                _tipContent.Children.Add(row);
            }

            if (displayItems.Count > maxShow)
            {
                _tipContent.Children.Add(new TextBlock
                {
                    Text = string.Format("+{0} deadline khác", displayItems.Count - maxShow),
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11,
                    Foreground = ThemeCatalog.Brush(p.TextMuted),
                    Margin = new Thickness(12, 6, 0, 0)
                });
            }
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            if (_hwnd == IntPtr.Zero)
                _hwnd = new WindowInteropHelper(this).Handle;

            _isMouseDown = true;
            _wasDragged = false;
            _hoverTip.IsOpen = false;

            Win32Service.GetCursorPos(out _dragStartCursorPx);
            Win32Service.GetWindowRect(_hwnd, out _dragStartWinPx);
            ((UIElement)sender).CaptureMouse();
            e.Handled = true;
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (!_isMouseDown) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                _isMouseDown = false;
                ((UIElement)sender).ReleaseMouseCapture();
                return;
            }

            Win32Service.WinPoint curPx;
            if (!Win32Service.GetCursorPos(out curPx)) return;

            int dx = curPx.X - _dragStartCursorPx.X;
            int dy = curPx.Y - _dragStartCursorPx.Y;

            if (!_wasDragged && (Math.Abs(dx) > 4 || Math.Abs(dy) > 4))
            {
                _wasDragged = true;
                _hoverTip.IsOpen = false;
            }

            if (_wasDragged)
            {
                // Hardware-level 1:1 physical pixel move -> ZERO delay, ZERO DPI drift!
                Win32Service.MoveWindowPixelDirect(_hwnd, _dragStartWinPx.Left + dx, _dragStartWinPx.Top + dy);
            }
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isMouseDown) return;
            _isMouseDown = false;
            ((UIElement)sender).ReleaseMouseCapture();

            if (_wasDragged)
            {
                _wasDragged = false;
                Win32Service.SyncWpfPositionFromWin32(this);
                Win32Service.ClampAndSnapWindow(this, _controller.Config.snapToEdge, 10);
                _controller.Config.petLeft = Left;
                _controller.Config.petTop = Top;
                _controller.SaveConfig();
            }
            else
            {
                _controller.ShowWidgetMode(true);
            }
            e.Handled = true;
        }
    }
}
