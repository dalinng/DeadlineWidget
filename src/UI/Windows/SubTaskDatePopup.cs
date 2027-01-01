using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DeadlineWidget.Models;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Windows
{
    // Small calendar with start and end time. Calls onSave with the end "yyyy-MM-dd HH:mm" and the start "HH:mm";
    // both are "" to clear, and the start is "" when there is only an end.
    public class SubTaskDatePopup : Popup
    {
        private const string DefaultTime = "23:59";

        private readonly ThemePalette _p;
        private readonly DateTime? _parentDue;
        private readonly UniformGrid _days;
        private readonly TextBlock _monthLabel;
        private readonly TextBlock _message;
        private readonly TextBox _time;
        private readonly TextBox _start; // null for a deadline, which has only one time
        private readonly Action<string, string> _onSave;
        private DateTime _month;
        private DateTime? _selected;

        public SubTaskDatePopup(UIElement owner, Transform scale, ThemePalette p, string title, DateTime? current, DateTime? parentDue, Action<string, string> onSave,
            string start, bool moving = false, bool canClear = true)
        {
            _p = p;
            _parentDue = parentDue;
            _onSave = onSave;
            _selected = current.HasValue ? current.Value.Date : (DateTime?)null;
            DateTime shown = current ?? DateTime.Today;
            _month = new DateTime(shown.Year, shown.Month, 1);

            AllowsTransparency = true;
            StaysOpen = false;
            PopupAnimation = PopupAnimation.Fade;
            PlacementTarget = owner;
            Placement = PlacementMode.MousePoint;

            var sp = new StackPanel();
            sp.Children.Add(MakeText(title, 12, p.TextPrimary, FontWeights.Medium, new Thickness(2, 0, 2, 7)));

            var quick = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 6) };
            AddQuick(quick, "Hôm nay", DateTime.Today);
            if (moving && current.HasValue)
            {
                AddQuick(quick, "−1 ngày", current.Value.Date.AddDays(-1));
                AddQuick(quick, "+1 ngày", current.Value.Date.AddDays(1));
                AddQuick(quick, "+1 tuần", current.Value.Date.AddDays(7));
            }
            else
            {
                AddQuick(quick, "Mai", DateTime.Today.AddDays(1));
                AddQuick(quick, "+3 ngày", DateTime.Today.AddDays(3));
                AddQuick(quick, "+7 ngày", DateTime.Today.AddDays(7));
            }
            sp.Children.Add(quick);

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
            var prev = UiControls.CreateIconButton(UiControls.IconBack, p.TextSecondary, p.SurfaceHover, 24, "Tháng trước");
            prev.Click += delegate { _month = _month.AddMonths(-1); FillDays(); };
            var next = UiControls.CreateIconButton("M 9,6 L 15,12 L 9,18", p.TextSecondary, p.SurfaceHover, 24, "Tháng sau");
            next.Click += delegate { _month = _month.AddMonths(1); FillDays(); };
            DockPanel.SetDock(prev, Dock.Left);
            DockPanel.SetDock(next, Dock.Right);
            _monthLabel = MakeText("", 12, p.TextPrimary, FontWeights.Medium, new Thickness(0));
            _monthLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _monthLabel.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(prev);
            head.Children.Add(next);
            head.Children.Add(_monthLabel);
            sp.Children.Add(head);

            _days = new UniformGrid { Columns = 7 };
            sp.Children.Add(_days);

            var timeRow = new DockPanel { Margin = new Thickness(2, 6, 0, 0) };
            if (start != null)
            {
                var fromLabel = MakeText("Từ", 12, p.TextSecondary, FontWeights.Normal, new Thickness(0, 0, 6, 0));
                fromLabel.VerticalAlignment = VerticalAlignment.Center;
                timeRow.Children.Add(fromLabel);
                _start = MakeTimeBox(start);
                _start.ToolTip = "Giờ bắt đầu, để trống nếu chỉ có giờ kết thúc";
                timeRow.Children.Add(UiControls.CreateRoundedTextBox(_start, "--:--", p, new Thickness(0, 0, 8, 0)));
            }
            var timeLabel = MakeText(start != null ? "đến" : "Giờ", 12, p.TextSecondary, FontWeights.Normal, new Thickness(0, 0, 8, 0));
            timeLabel.VerticalAlignment = VerticalAlignment.Center;
            timeRow.Children.Add(timeLabel);
            _time = MakeTimeBox(current.HasValue ? current.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : DefaultTime);
            var timeBox = UiControls.CreateRoundedTextBox(_time, "", p, new Thickness(0));
            timeBox.HorizontalAlignment = HorizontalAlignment.Left;
            timeRow.Children.Add(timeBox);
            sp.Children.Add(timeRow);

            var parts = new UniformGrid { Rows = 1, Margin = new Thickness(0, 6, 0, 0) };
            foreach (var part in new[] { new[] { "Sáng", "08:00", "12:00" }, new[] { "Chiều", "14:00", "18:00" }, new[] { "Tối", "19:00", "22:00" } })
            {
                string from = part[1], to = part[2];
                var b = UiControls.CreateButton(part[0], p.SurfaceHover, p.PrimaryContainer, p.TextPrimary, 11, new Thickness(2, 4, 2, 4), 11);
                b.Margin = new Thickness(1.5, 0, 1.5, 0);
                b.ToolTip = _start != null ? from + "–" + to : "Đặt giờ " + to;
                b.Click += delegate
                {
                    if (_start != null) _start.Text = from;
                    _time.Text = to;
                };
                parts.Children.Add(b);
            }
            sp.Children.Add(parts);

            _message = MakeText("", 11, p.Danger, FontWeights.Normal, new Thickness(2, 6, 2, 0));
            _message.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(_message);

            var buttons = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            if (current.HasValue && canClear)
            {
                var clear = UiControls.CreateButton("Bỏ ngày", "Transparent", p.DangerContainer, p.Danger, 14, new Thickness(9, 4, 9, 4), 11.5);
                clear.HorizontalAlignment = HorizontalAlignment.Left;
                clear.Click += delegate { Finish("", ""); };
                buttons.Children.Add(clear);
            }
            var save = UiControls.CreateButton("Lưu", p.Primary, p.PrimaryHover, p.OnPrimary, 14, new Thickness(16, 4, 16, 4), 11.5);
            save.HorizontalAlignment = HorizontalAlignment.Right;
            save.Click += delegate { Save(); };
            buttons.Children.Add(save);
            sp.Children.Add(buttons);

            Child = new Border
            {
                Width = 252,
                Margin = new Thickness(10, 4, 10, 14),
                Padding = new Thickness(10),
                CornerRadius = new CornerRadius(10),
                Background = ThemeCatalog.Brush(p.Surface),
                BorderBrush = ThemeCatalog.Brush(p.Outline),
                BorderThickness = new Thickness(1),
                Effect = SharedShadows.Window,
                LayoutTransform = scale,
                Child = sp
            };
            FillDays();
        }

        private static TextBlock MakeText(string text, double size, string color, FontWeight weight, Thickness margin)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = size,
                FontWeight = weight,
                Foreground = ThemeCatalog.Brush(color),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = margin
            };
        }

        private TextBox MakeTimeBox(string text)
        {
            var box = new TextBox
            {
                Width = 62,
                Height = 26,
                MaxLength = 5,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Text = text
            };
            box.TextChanged += delegate { ShowMessage(); };
            box.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { Save(); e.Handled = true; }
                else if (e.Key == Key.Escape) { IsOpen = false; e.Handled = true; }
            };
            return box;
        }

        private static bool TryParseTime(TextBox box, out TimeSpan time)
        {
            return TimeSpan.TryParseExact((box.Text ?? "").Trim(), new[] { @"h\:mm", @"hh\:mm" }, CultureInfo.InvariantCulture, out time);
        }

        // Empty is fine; anything else must be a time before the end
        private bool TryGetStart(out string start)
        {
            start = "";
            TimeSpan from, to;
            if (_start == null || string.IsNullOrWhiteSpace(_start.Text)) return true;
            if (!TryParseTime(_start, out from) || !TryParseTime(_time, out to) || from >= to) return false;
            start = from.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            return true;
        }

        private void AddQuick(UniformGrid row, string label, DateTime day)
        {
            var b = UiControls.CreateButton(label, _p.SurfaceHover, _p.PrimaryContainer, _p.TextPrimary, 11, new Thickness(2, 4, 2, 4), 11);
            b.Margin = new Thickness(1.5, 0, 1.5, 0);
            b.Click += delegate { Select(day); };
            row.Children.Add(b);
        }

        private void Select(DateTime day)
        {
            _selected = day;
            _month = new DateTime(day.Year, day.Month, 1);
            FillDays();
        }

        private void FillDays()
        {
            _monthLabel.Text = string.Format("Tháng {0}/{1}", _month.Month, _month.Year);
            _days.Children.Clear();
            foreach (string name in new[] { "T2", "T3", "T4", "T5", "T6", "T7", "CN" })
            {
                var h = MakeText(name, 10.5, _p.TextMuted, FontWeights.Normal, new Thickness(0, 3, 0, 3));
                h.HorizontalAlignment = HorizontalAlignment.Center;
                _days.Children.Add(h);
            }
            // Always six weeks, so the popup keeps its size between months
            DateTime first = _month.AddDays(-(((int)_month.DayOfWeek + 6) % 7));
            for (int i = 0; i < 42; i++)
            {
                DateTime day = first.AddDays(i);
                bool selected = _selected.HasValue && _selected.Value == day;
                bool today = day == DateTime.Today;
                string color = selected ? _p.OnPrimary : (today ? _p.Primary : (day.Month == _month.Month ? _p.TextPrimary : _p.TextMuted));
                var b = UiControls.CreateButton(day.Day.ToString(CultureInfo.InvariantCulture),
                    selected ? _p.Primary : "Transparent", selected ? _p.PrimaryHover : _p.SurfaceHover, color, 12, new Thickness(0), 11.5);
                b.Height = 25;
                b.Margin = new Thickness(1);
                if (today || selected) b.FontWeight = FontWeights.Bold;
                b.Click += delegate { Select(day); };
                _days.Children.Add(b);
            }
            ShowMessage();
        }

        private bool TryGetDue(out DateTime due)
        {
            due = DateTime.MinValue;
            TimeSpan t;
            if (!_selected.HasValue || !TryParseTime(_time, out t))
                return false;
            due = _selected.Value + t;
            return true;
        }

        private void ShowMessage()
        {
            if (_message == null) return;
            DateTime due;
            string start;
            string text = "";
            if (_selected.HasValue && !TryGetDue(out due))
                text = "Nhập giờ từ 00:00 đến 23:59.";
            else if (_selected.HasValue && !TryGetStart(out start))
                text = "Giờ bắt đầu phải trước giờ kết thúc (ví dụ 14:00).";
            else if (TryGetDue(out due) && _parentDue.HasValue && due > _parentDue.Value)
                text = "Trễ hơn hạn của việc lớn (" + DeadlineItem.FormatDateTime(_parentDue.Value) + ")";
            _message.Text = text;
            _message.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Save()
        {
            DateTime due;
            if (!_selected.HasValue)
            {
                _message.Text = "Chọn một ngày trước.";
                _message.Visibility = Visibility.Visible;
                return;
            }
            string start;
            if (TryGetDue(out due) && TryGetStart(out start))
                Finish(due.ToString(SubTaskItem.DueFormat, CultureInfo.InvariantCulture), start);
        }

        private void Finish(string due, string start)
        {
            IsOpen = false;
            _onSave(due, start);
        }
    }
}
