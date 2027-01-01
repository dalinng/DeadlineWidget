using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DeadlineWidget.App;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Pet;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Windows
{
    public class ToastWindow : Window
    {
        private static readonly List<ToastWindow> ActiveToasts = new List<ToastWindow>();
        private readonly DispatcherTimer _closeTimer;
        private bool _closing = false;

        public ToastWindow(
            AppController controller,
            DeadlineItem item,
            string heading,
            string detailText,
            PetMood mood,
            bool isTest,
            int smartSnoozeMinutes)
            : this(controller, item, heading, item != null ? item.title : "Thông báo thử nghiệm", detailText, mood, isTest,
                smartSnoozeMinutes > 0 ? new List<int> { smartSnoozeMinutes } : new List<int>(), null, null, null, null)
        {
        }

        private ToastWindow(
            AppController controller,
            DeadlineItem item,
            string heading,
            string titleText,
            string detailText,
            PetMood mood,
            bool isTest,
            List<int> snoozeOptions,
            string customPrimaryLabel,
            Action onCustomPrimary,
            string customSecondaryLabel,
            Action onCustomSecondary,
            List<string> checkLabels = null,
            List<Action<bool>> checkActions = null)
        {
            var cfg = controller.Config;
            var p = ThemeCatalog.Get(cfg.theme);
            bool isAlert = mood == PetMood.Alert;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 340;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Opacity = 0;

            var outer = new Border
            {
                Margin = new Thickness(6),
                CornerRadius = new CornerRadius(10),
                Background = ThemeCatalog.Brush(p.Surface),
                BorderBrush = ThemeCatalog.Brush(p.Outline),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 12, 10, 10)
            };

            var body = new StackPanel();

            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var miniPet = new PetCanvas(true);
            PetUrgencyLevel toastLevel = PetUrgencyLevel.Normal;
            if (item != null)
            {
                double rem = (item.GetDueDate() - DateTime.Now).TotalMinutes;
                if (rem <= 15.0) toastLevel = PetUrgencyLevel.Under15Min;
                else if (rem <= 30.0) toastLevel = PetUrgencyLevel.Under30Min;
                else if (rem <= 60.0) toastLevel = PetUrgencyLevel.Under1Hour;
            }
            else if (mood == PetMood.Alert)
            {
                toastLevel = PetUrgencyLevel.Under15Min;
            }
            miniPet.SetState(cfg.petStyle, mood, cfg.theme, cfg.FindCustomPet(cfg.petStyle), toastLevel);
            var petBox = new Viewbox
            {
                Width = 34,
                Height = 34,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = miniPet
            };
            Grid.SetColumn(petBox, 0);
            topGrid.Children.Add(petBox);

            var textCol = new StackPanel();
            textCol.Children.Add(new TextBlock
            {
                Text = heading,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(isAlert ? p.Danger : (mood == PetMood.Celebrate ? p.CircleDoneBg : p.Primary)),
                Margin = new Thickness(0, 0, 0, 2)
            });
            textCol.Children.Add(new TextBlock
            {
                Text = titleText ?? "",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(p.TextPrimary),
                TextWrapping = TextWrapping.Wrap,
                MaxHeight = 42
            });
            if (checkLabels != null)
                for (int i = 0; i < checkLabels.Count; i++)
                    textCol.Children.Add(BuildCheckRow(p, checkLabels[i], checkActions[i]));
            if (checkLabels == null || !string.IsNullOrEmpty(detailText)) textCol.Children.Add(new TextBlock
            {
                Text = detailText,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.5,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(textCol, 1);
            topGrid.Children.Add(textCol);

            var btnX = UiControls.CreateIconButton(UiControls.IconClose, p.TextSecondary, p.SurfaceHover, 26, "Đóng");
            btnX.VerticalAlignment = VerticalAlignment.Top;
            btnX.Click += delegate { CloseAnimated(); };
            Grid.SetColumn(btnX, 2);
            topGrid.Children.Add(btnX);

            body.Children.Add(topGrid);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 8, 2, 0)
            };

            if (!string.IsNullOrEmpty(customPrimaryLabel) || !string.IsNullOrEmpty(customSecondaryLabel))
            {
                if (!string.IsNullOrEmpty(customSecondaryLabel))
                {
                    var btnSec = UiControls.CreateButton(
                        customSecondaryLabel, "Transparent", p.SurfaceHover, p.TextSecondary, 16, new Thickness(10, 5, 10, 5), 12);
                    btnSec.FontWeight = FontWeights.Medium;
                    btnSec.Margin = new Thickness(0, 0, 4, 0);
                    btnSec.Click += delegate
                    {
                        if (onCustomSecondary != null) onCustomSecondary();
                        CloseAnimated();
                    };
                    actions.Children.Add(btnSec);
                }
                if (!string.IsNullOrEmpty(customPrimaryLabel))
                {
                    var btnPri = UiControls.CreateButton(
                        customPrimaryLabel, "Transparent", p.PrimaryContainer, p.Primary, 16, new Thickness(12, 5, 12, 5), 12);
                    btnPri.FontWeight = FontWeights.Medium;
                    btnPri.Click += delegate
                    {
                        if (onCustomPrimary != null) onCustomPrimary();
                        CloseAnimated();
                    };
                    actions.Children.Add(btnPri);
                }
            }
            else if (!isTest && item != null)
            {
                if (snoozeOptions != null && snoozeOptions.Count > 0)
                {
                    for (int si = 0; si < snoozeOptions.Count; si++)
                    {
                        int snoozeVal = snoozeOptions[si];
                        if (snoozeVal <= 0) continue;
                        string snoozeLabel = snoozeVal >= 60
                            ? string.Format("Nhắc sau {0}g", snoozeVal / 60)
                            : string.Format("Nhắc sau {0}p", snoozeVal);
                        var btnSnooze = UiControls.CreateButton(
                            snoozeLabel, "Transparent", p.SurfaceHover, p.TextSecondary, 16, new Thickness(9, 5, 9, 5), 11.8);
                        btnSnooze.FontWeight = FontWeights.Medium;
                        btnSnooze.Margin = new Thickness(0, 0, 3, 0);
                        btnSnooze.Click += delegate
                        {
                            controller.SnoozeDeadline(item.id, snoozeVal);
                            CloseAnimated();
                        };
                        actions.Children.Add(btnSnooze);
                    }
                }

                var btnDone = UiControls.CreateButton(
                    "Hoàn thành", "Transparent", p.PrimaryContainer, p.Primary, 16, new Thickness(11, 5, 11, 5), 12);
                btnDone.FontWeight = FontWeights.Medium;
                btnDone.Click += delegate
                {
                    controller.MarkCompleted(item.id, true);
                    CloseAnimated();
                };
                actions.Children.Add(btnDone);
            }
            else
            {
                var btnOk = UiControls.CreateButton("Đã hiểu", "Transparent", p.PrimaryContainer, p.Primary, 16, new Thickness(12, 5, 12, 5), 12);
                btnOk.FontWeight = FontWeights.Medium;
                btnOk.Click += delegate { CloseAnimated(); };
                actions.Children.Add(btnOk);
            }

            body.Children.Add(actions);
            outer.Child = body;
            Content = outer;

            SourceInitialized += delegate { Win32Service.MakeNoActivatePopup(this); };

            _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(4, cfg.notifyDurationSec)) };
            _closeTimer.Tick += delegate { if (!IsMouseOver) CloseAnimated(); };

            MouseEnter += delegate { _closeTimer.Stop(); };
            MouseLeave += delegate { _closeTimer.Start(); };

            Loaded += delegate
            {
                RepositionAll();
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
                _closeTimer.Start();
            };

            Closed += delegate
            {
                ActiveToasts.Remove(this);
                RepositionAll();
            };
        }

        public static void ShowToast(
            AppController controller,
            DeadlineItem item,
            string heading,
            string detailText,
            PetMood mood,
            bool isTest,
            int smartSnoozeMinutes)
        {
            var opts = smartSnoozeMinutes > 0 ? new List<int> { smartSnoozeMinutes } : new List<int>();
            ShowToast(controller, item, heading, detailText, mood, isTest, opts);
        }

        public static void ShowToast(
            AppController controller,
            DeadlineItem item,
            string heading,
            string detailText,
            PetMood mood,
            bool isTest,
            List<int> snoozeOptions)
        {
            // Unlimited simultaneous deadline notifications: stack cleanly upward and wrap into columns if needed
            var toast = new ToastWindow(controller, item, heading, item != null ? item.title : "Thông báo thử nghiệm",
                detailText, mood, isTest, snoozeOptions, null, null, null, null);
            ActiveToasts.Add(toast);
            toast.Show();
        }

        public static void ShowPomodoroToast(
            AppController controller,
            string heading,
            string titleText,
            string detailText,
            PetMood mood,
            string primaryLabel,
            Action onPrimary,
            string secondaryLabel,
            Action onSecondary)
        {
            var toast = new ToastWindow(controller, null, heading, titleText, detailText, mood, false, null, primaryLabel, onPrimary, secondaryLabel, onSecondary);
            ActiveToasts.Add(toast);
            toast.Show();
        }

        // Several reminders in one toast, each with its own tick
        public static void ShowChecklistToast(
            AppController controller, string heading, string titleText, string detailText,
            List<string> labels, List<Action<bool>> actions, PetMood mood, string snoozeLabel, Action onSnooze)
        {
            var toast = new ToastWindow(controller, null, heading, titleText, detailText, mood, false, null,
                "Đã hiểu", null, snoozeLabel, onSnooze, labels, actions);
            ActiveToasts.Add(toast);
            toast.Show();
        }

        private static Button BuildCheckRow(ThemePalette p, string label, Action<bool> onTick)
        {
            var box = new Border
            {
                Width = 15,
                Height = 15,
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1.2),
                BorderBrush = ThemeCatalog.Brush(p.TextMuted),
                Margin = new Thickness(0, 1, 8, 0),
                VerticalAlignment = VerticalAlignment.Top
            };
            var text = new TextBlock
            {
                Text = label,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextPrimary),
                TextWrapping = TextWrapping.Wrap
            };
            var row = new DockPanel();
            row.Children.Add(box);
            row.Children.Add(text);
            var btn = UiControls.CreateButton(row, "Transparent", p.SurfaceHover, p.TextPrimary, 6, new Thickness(3, 3, 3, 3), 12);
            btn.HorizontalAlignment = HorizontalAlignment.Left;
            btn.ToolTip = "Đánh dấu xong";
            bool done = false;
            btn.Click += delegate
            {
                done = !done;
                box.Background = done ? ThemeCatalog.Brush(p.Primary) : Brushes.Transparent;
                box.BorderBrush = ThemeCatalog.Brush(done ? p.Primary : p.TextMuted);
                box.Child = done ? UiControls.MakeCheckmark(p.OnPrimary, 8) : null;
                text.TextDecorations = done ? TextDecorations.Strikethrough : null;
                text.Foreground = ThemeCatalog.Brush(done ? p.TextMuted : p.TextPrimary);
                onTick(done);
            };
            return btn;
        }

        private static void RepositionAll()
        {
            Rect wa = SystemParameters.WorkArea;
            double colRight = wa.Right - 10;
            double bottomY = wa.Bottom - 10;
            for (int i = ActiveToasts.Count - 1; i >= 0; i--)
            {
                var t = ActiveToasts[i];
                double h = t.ActualHeight > 20 ? t.ActualHeight : 120;
                if (bottomY - h < wa.Top + 10 && bottomY < wa.Bottom - 10)
                {
                    // Start a new neat column to the left so unlimited toasts never clip off-screen
                    colRight -= (t.Width + 8);
                    bottomY = wa.Bottom - 10;
                    if (colRight - t.Width < wa.Left + 10)
                        colRight = wa.Right - 10;
                }
                t.Top = bottomY - h;
                t.Left = colRight - t.Width;
                bottomY = t.Top - 6;
            }
        }

        private void CloseAnimated()
        {
            if (_closing) return;
            _closing = true;
            _closeTimer.Stop();
            var anim = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(160));
            anim.Completed += delegate { try { Close(); } catch { } };
            BeginAnimation(OpacityProperty, anim);
        }
    }
}
