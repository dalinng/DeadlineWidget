using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DeadlineWidget.App;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Windows
{
    // Week timetable: deadlines and dated sub-tasks of every subject by day and part of day, each with a move button
    public class CalendarWindow : Window
    {
        private sealed class Entry
        {
            public DeadlineItem Item;
            public SubTaskItem Task; // null = the deadline itself
            public DateTime Due;
            public bool Done { get { return Item.completed || (Task != null && Task.done); } }
        }

        private const double DesignWidth = 980;
        private const string IconMove = "M 4,12 L 19,12 M 13,6 L 19,12 L 13,18";
        private static readonly string[] SlotNames = { "Sáng", "Chiều", "Tối" };
        private static readonly string[] DayNames = { "Thứ 2", "Thứ 3", "Thứ 4", "Thứ 5", "Thứ 6", "Thứ 7", "CN" };

        private readonly AppController _controller;
        private readonly Border _outer;
        private readonly Grid _header = new Grid { Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
        private readonly Grid _days = new Grid { Margin = new Thickness(14, 0, 20, 0) };
        private readonly Grid _grid = new Grid { Margin = new Thickness(14, 0, 20, 0) };
        private readonly ScrollViewer _scroll;
        private readonly Border _footer = new Border { Padding = new Thickness(18, 8, 16, 10) };
        private readonly Action _undoChanged;
        private DateTime _monday;

        public CalendarWindow(AppController controller)
        {
            _controller = controller;
            _monday = MondayOf(DateTime.Today);

            Title = "Lịch deadline";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Topmost = controller.Config.widgetPinMode == "topmost";
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            _scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = _grid
            };
            var root = new StackPanel();
            root.Children.Add(_header);
            root.Children.Add(_days);
            root.Children.Add(_scroll);
            root.Children.Add(_footer);
            _outer = new Border
            {
                Width = DesignWidth,
                Margin = new Thickness(14),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Effect = SharedShadows.Window,
                Child = root
            };
            Content = _outer;

            _header.MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) { Close(); e.Handled = true; }
                else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control) { _controller.PerformUndo(); e.Handled = true; }
            };
            _undoChanged = BuildFooter;
            _controller.UndoStateChanged += _undoChanged;
            Closed += delegate { _controller.UndoStateChanged -= _undoChanged; };
            Activated += delegate { Refresh(); };
            SizeChanged += delegate { Win32Service.ClampAndSnapWindow(this, false, 2); }; // Busy weeks are taller
        }

        // Centred on the monitor that shows the widget, zoomed out when that screen is small
        public void PlaceOn(Rect workArea)
        {
            double scale = Math.Min(_controller.Config.windowScale, (workArea.Width - 8) / (DesignWidth + 28));
            _outer.LayoutTransform = new ScaleTransform(scale, scale);
            _scroll.MaxHeight = Math.Max(160, (workArea.Height - 16) / scale - 28 - 150);
            Refresh();
            _outer.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Left = workArea.Left + (workArea.Width - _outer.DesiredSize.Width) / 2;
            Top = workArea.Top + Math.Max(4, (workArea.Height - _outer.DesiredSize.Height) / 2);
        }

        private static DateTime MondayOf(DateTime day)
        {
            return day.Date.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        }

        private static TextBlock MakeText(string text, double size, string color, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = size,
                FontWeight = weight,
                Foreground = ThemeCatalog.Brush(color),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private List<Entry> CollectEntries()
        {
            var list = new List<Entry>();
            foreach (var it in _controller.Deadlines)
            {
                if (it == null) continue;
                list.Add(new Entry { Item = it, Due = it.GetDueDate() });
                if (it.subTasks == null) continue;
                foreach (var st in it.subTasks)
                    if (st != null && st.GetDue().HasValue)
                        list.Add(new Entry { Item = it, Task = st, Due = st.GetDue().Value });
            }
            return list.OrderBy(e => e.Due).ThenBy(e => e.Task == null ? 0 : 1).ToList();
        }

        public void Refresh()
        {
            var p = ThemeCatalog.Get(_controller.Config.theme);
            DateTime now = DateTime.Now;
            _outer.Background = ThemeCatalog.Brush(p.Surface);
            _outer.BorderBrush = ThemeCatalog.Brush(p.Outline);
            Resources[typeof(ScrollBar)] = UiControls.CreateSlimScrollBarStyle(p);

            var all = CollectEntries();
            BuildHeader(p, all, now);
            BuildDays(p);
            BuildGrid(p, all, now);
            BuildFooter();
        }

        private void BuildHeader(ThemePalette p, List<Entry> all, DateTime now)
        {
            _header.Children.Clear();
            var left = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(18, 12, 0, 10) };
            var title = MakeText("Lịch", 14.5, p.TextPrimary, FontWeights.Bold);
            title.Margin = new Thickness(0, 0, 14, 0);
            left.Children.Add(title);

            var prev = UiControls.CreateIconButton(UiControls.IconBack, p.TextSecondary, p.SurfaceHover, 28, "Tuần trước");
            prev.Click += delegate { GoTo(_monday.AddDays(-7)); };
            left.Children.Add(prev);
            var range = MakeText(string.Format(CultureInfo.InvariantCulture, "{0:dd/MM} – {1:dd/MM/yyyy}", _monday, _monday.AddDays(6)), 13, p.TextPrimary, FontWeights.Medium);
            range.Width = 140;
            range.TextAlignment = TextAlignment.Center;
            left.Children.Add(range);
            var next = UiControls.CreateIconButton("M 9,6 L 15,12 L 9,18", p.TextSecondary, p.SurfaceHover, 28, "Tuần sau");
            next.Click += delegate { GoTo(_monday.AddDays(7)); };
            left.Children.Add(next);

            var today = UiControls.CreateButton("Tuần này", p.PrimaryContainer, p.SurfaceHover, p.OnPrimaryContainer, 14, new Thickness(12, 4, 12, 4), 12);
            today.Margin = new Thickness(8, 0, 0, 0);
            today.Click += delegate { GoTo(DateTime.Today); };
            left.Children.Add(today);

            int missing = _controller.CountMissingStarts();
            if (missing > 0)
            {
                var fill = UiControls.CreateButton(string.Format("Điền giờ bắt đầu ({0})", missing),
                    p.PrimaryContainer, p.SurfaceHover, p.OnPrimaryContainer, 14, new Thickness(12, 4, 12, 4), 12);
                fill.Margin = new Thickness(8, 0, 0, 0);
                fill.ToolTip = "Cho việc nhỏ mới chỉ có giờ kết thúc: sáng 8:00, chiều 14:00, tối 19:00, hoặc giờ ghi trong tên";
                fill.Click += delegate { _controller.FillSubTaskStarts(); };
                left.Children.Add(fill);
            }

            // Unfinished work in earlier weeks would otherwise be out of sight
            var missed = all.Where(e => !e.Done && e.Due <= now && e.Due < _monday).ToList();
            if (missed.Count > 0)
            {
                DateTime first = missed[0].Due;
                var b = UiControls.CreateButton(string.Format("{0} việc quá hạn ở tuần trước", missed.Count),
                    p.DangerContainer, p.SurfaceHover, p.Danger, 14, new Thickness(12, 4, 12, 4), 12);
                b.Margin = new Thickness(8, 0, 0, 0);
                b.ToolTip = "Mở tuần có việc quá hạn sớm nhất";
                b.Click += delegate { GoTo(first); };
                left.Children.Add(b);
            }
            _header.Children.Add(left);

            var close = UiControls.CreateIconButton(UiControls.IconClose, p.IconClose, p.DangerContainer, 32, "Đóng lịch (Esc)");
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0, 0, 12, 0);
            close.Click += delegate { Close(); };
            _header.Children.Add(close);
        }

        private void GoTo(DateTime day)
        {
            _monday = MondayOf(day);
            _scroll.ScrollToTop();
            Refresh();
        }

        private static void SetColumns(Grid g)
        {
            g.Children.Clear();
            g.ColumnDefinitions.Clear();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            for (int d = 0; d < 7; d++)
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        private void BuildDays(ThemePalette p)
        {
            SetColumns(_days);
            for (int d = 0; d < 7; d++)
            {
                DateTime day = _monday.AddDays(d);
                bool isToday = day == DateTime.Today;
                var label = MakeText(DayNames[d] + " · " + day.ToString("dd/MM", CultureInfo.InvariantCulture), 12,
                    isToday ? p.OnPrimary : p.TextSecondary, FontWeights.Medium);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                var box = new Border
                {
                    Margin = new Thickness(2, 0, 2, 4),
                    Padding = new Thickness(0, 4, 0, 4),
                    CornerRadius = new CornerRadius(8),
                    Background = isToday ? ThemeCatalog.Brush(p.Primary) : Brushes.Transparent,
                    Child = label
                };
                Grid.SetColumn(box, d + 1);
                _days.Children.Add(box);
            }
        }

        private void BuildGrid(ThemePalette p, List<Entry> all, DateTime now)
        {
            SetColumns(_grid);
            _grid.RowDefinitions.Clear();
            for (int slot = 0; slot < 3; slot++)
            {
                _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 92 });
                var name = MakeText(SlotNames[slot], 12, p.TextSecondary, FontWeights.Medium);
                name.VerticalAlignment = VerticalAlignment.Top;
                name.Margin = new Thickness(2, 8, 0, 0);
                Grid.SetRow(name, slot);
                _grid.Children.Add(name);

                for (int d = 0; d < 7; d++)
                {
                    DateTime day = _monday.AddDays(d);
                    var cell = new StackPanel();
                    foreach (var e in all)
                        if (e.Due.Date == day && SubTaskDateParser.SlotOf(e.Due.TimeOfDay) == slot)
                            cell.Children.Add(BuildEntry(p, e, now));
                    var box = new Border
                    {
                        Margin = new Thickness(2),
                        Padding = new Thickness(3),
                        CornerRadius = new CornerRadius(8),
                        Background = ThemeCatalog.Brush(day == DateTime.Today ? p.PrimaryContainer : p.SurfaceVariant),
                        Child = cell
                    };
                    Grid.SetColumn(box, d + 1);
                    Grid.SetRow(box, slot);
                    _grid.Children.Add(box);
                }
            }
        }

        private UIElement BuildEntry(ThemePalette p, Entry e, DateTime now)
        {
            bool isDeadline = e.Task == null;
            bool late = !e.Done && e.Due <= now;
            string bg = isDeadline ? p.Danger : p.Surface;
            string fg = isDeadline ? (p.IsDark ? "#FF1C1C1E" : "#FFFFFFFF") : p.TextPrimary;
            if (e.Done) { bg = p.SurfaceHover; fg = p.TextMuted; }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tick = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1.3),
                BorderBrush = ThemeCatalog.Brush(e.Done ? p.CircleDoneBg : (isDeadline ? fg : p.TextMuted)),
                Background = e.Done ? ThemeCatalog.Brush(p.CircleDoneBg) : Brushes.Transparent,
                Child = e.Done ? UiControls.MakeCheckmark("#FFFFFFFF", 8) : null
            };
            var tickBtn = UiControls.CreateButton(tick, "Transparent", "Transparent", fg, 8, new Thickness(2, 2, 4, 2), 11);
            tickBtn.VerticalAlignment = VerticalAlignment.Top;
            tickBtn.ToolTip = e.Done ? "Bỏ đánh dấu xong" : "Đánh dấu xong";
            bool toDone = !e.Done;
            tickBtn.Click += delegate
            {
                if (isDeadline) _controller.MarkCompleted(e.Item.id, toDone);
                else _controller.SetSubTaskDone(e.Item.id, e.Task.id, toDone);
            };
            // A finished deadline finishes everything under it; reopen it from its own entry
            if (!isDeadline && e.Item.completed) tickBtn.IsHitTestVisible = false;
            grid.Children.Add(tickBtn);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            string name = isDeadline ? e.Item.title : SubTaskDateParser.StripDate(e.Task.text, e.Item.GetDueDate(), e.Due);
            if (!isDeadline)
            {
                string tag = string.IsNullOrWhiteSpace(e.Item.tag) ? "" : e.Item.tag.Trim();
                string tagBg = ColorMePastel.ResolveTagColor(e.Item.tagColor, _controller.Config.defaultTagColor, e.Item.tag);
                var tagText = MakeText(tag.Length > 0 ? tag : e.Item.title, 10, ColorMePastel.TextOn(tagBg), FontWeights.Bold);
                tagText.TextTrimming = TextTrimming.CharacterEllipsis;
                text.Children.Add(new Border
                {
                    Background = ThemeCatalog.Brush(tagBg),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Opacity = e.Done ? 0.6 : 1,
                    Child = tagText
                });
            }
            var nameText = MakeText(name, 11.5, fg, isDeadline ? FontWeights.Bold : FontWeights.Normal);
            nameText.TextWrapping = TextWrapping.Wrap;
            nameText.TextTrimming = TextTrimming.CharacterEllipsis;
            nameText.MaxHeight = 48;
            if (e.Done) nameText.TextDecorations = TextDecorations.Strikethrough;
            text.Children.Add(nameText);
            text.Children.Add(MakeText((late ? "Quá hạn · " : "") + (isDeadline ? DeadlineItem.FormatTime(e.Due) : e.Task.FormatTimes()), 10,
                late && !isDeadline ? p.Danger : (isDeadline ? fg : p.TextSecondary), FontWeights.Normal));
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            if (!e.Done)
            {
                var move = UiControls.CreateIconButton(IconMove, isDeadline ? fg : p.Primary, isDeadline ? p.Danger : p.SurfaceHover, 20, "Dời sang ngày giờ khác");
                move.VerticalAlignment = VerticalAlignment.Top;
                move.Click += delegate { OpenMove(e); };
                Grid.SetColumn(move, 2);
                grid.Children.Add(move);
            }

            return new Border
            {
                Margin = new Thickness(0, 0, 0, 3),
                Padding = new Thickness(2, 4, 2, 4),
                CornerRadius = new CornerRadius(6),
                Background = ThemeCatalog.Brush(bg),
                BorderBrush = ThemeCatalog.Brush(late ? p.Danger : (e.Done || isDeadline ? bg : p.Outline)),
                BorderThickness = new Thickness(1),
                ToolTip = (isDeadline ? e.Item.title : e.Task.text + "\nThuộc: " + e.Item.title) + (isDeadline ? "\nHạn: " + DeadlineItem.FormatDateTime(e.Due)
                    : "\nGiờ: " + e.Due.ToString("dd/MM/yyyy · ", CultureInfo.InvariantCulture) + e.Task.FormatTimes()),
                Child = grid
            };
        }

        private void OpenMove(Entry e)
        {
            Action<string, string> save = delegate (string due, string start)
            {
                if (e.Task == null) _controller.MoveDeadline(e.Item.id, due);
                else _controller.SetSubTaskDue(e.Item.id, e.Task.id, due, start);
            };
            var popup = new SubTaskDatePopup(this, _outer.LayoutTransform, ThemeCatalog.Get(_controller.Config.theme),
                "Dời: " + (e.Task == null ? e.Item.title : e.Task.text), e.Due,
                e.Task == null ? (DateTime?)null : e.Item.GetDueDate(), save,
                e.Task == null ? null : e.Task.start, true, e.Task != null);
            popup.IsOpen = true;
        }

        private void BuildFooter()
        {
            var p = ThemeCatalog.Get(_controller.Config.theme);
            var row = new DockPanel { LastChildFill = true };
            if (_controller.PendingUndoMessage.Length > 0)
            {
                var undo = UiControls.CreateButton("Hoàn tác", p.PrimaryContainer, p.SurfaceHover, p.OnPrimaryContainer, 14, new Thickness(12, 3, 12, 3), 12);
                undo.Click += delegate { _controller.PerformUndo(); };
                DockPanel.SetDock(undo, Dock.Right);
                row.Children.Add(undo);
                row.Children.Add(MakeText(_controller.PendingUndoMessage, 12, p.TextPrimary, FontWeights.Normal));
            }
            else
            {
                int undated = _controller.Deadlines.Where(d => d != null && !d.completed && d.subTasks != null)
                    .Sum(d => d.subTasks.Count(s => s != null && !s.done && !s.GetDue().HasValue));
                string hint = "Ô đỏ là hạn của deadline. Bấm mũi tên trên mỗi ô để dời.";
                if (undated > 0) hint += string.Format(" Còn {0} việc nhỏ chưa có ngày nên không hiện ở đây.", undated);
                row.Children.Add(MakeText(hint, 12, p.TextMuted, FontWeights.Normal));
            }
            row.MinHeight = 24;
            _footer.Child = row;
        }
    }
}
