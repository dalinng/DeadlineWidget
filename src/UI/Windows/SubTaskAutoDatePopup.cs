using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Windows
{
    // Preview of the dates read from sub-task names. Nothing is stored until the user presses save.
    public class SubTaskAutoDatePopup : Popup
    {
        private readonly ThemePalette _p;
        private readonly List<SubTaskDateGuess> _all;
        private readonly string _deadlineId;
        private readonly HashSet<SubTaskDateGuess> _ticked = new HashSet<SubTaskDateGuess>();
        private readonly StackPanel _rows = new StackPanel();
        private readonly StackPanel _scope = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        private readonly ContentControl _saveHost = new ContentControl { HorizontalAlignment = HorizontalAlignment.Right, Focusable = false };
        private readonly Action<List<SubTaskDateGuess>> _onSave;
        private bool _showAll;

        public SubTaskAutoDatePopup(UIElement owner, Transform scale, ThemePalette p, List<SubTaskDateGuess> all, string deadlineId, Action<List<SubTaskDateGuess>> onSave)
        {
            _p = p;
            _all = all;
            _deadlineId = deadlineId;
            _onSave = onSave;
            foreach (var g in all)
                if (Problem(g) == null) _ticked.Add(g);

            AllowsTransparency = true;
            StaysOpen = false;
            PopupAnimation = PopupAnimation.Fade;
            PlacementTarget = owner;
            Placement = PlacementMode.MousePoint;

            var sp = new StackPanel();
            sp.Children.Add(MakeText("Điền ngày từ tên việc nhỏ", 12.5, p.TextPrimary, FontWeights.Medium, new Thickness(2, 0, 2, 7)));
            sp.Children.Add(_scope);

            var scroll = new ScrollViewer
            {
                MaxHeight = 270,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = _rows
            };
            scroll.Resources[typeof(ScrollBar)] = UiControls.CreateSlimScrollBarStyle(p);
            sp.Children.Add(scroll);

            var hint = MakeText("Không ghi giờ thì lấy: sáng 8:00–12:00, trưa 11:30–13:00, chiều 14:00–18:00, tối 19:00–22:00.", 10.5, p.TextMuted, FontWeights.Normal, new Thickness(2, 7, 2, 0));
            hint.TextWrapping = TextWrapping.Wrap;
            sp.Children.Add(hint);

            var buttons = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            var cancel = UiControls.CreateButton("Hủy", "Transparent", p.SurfaceHover, p.TextSecondary, 14, new Thickness(12, 4, 12, 4), 11.5);
            cancel.HorizontalAlignment = HorizontalAlignment.Left;
            cancel.Click += delegate { IsOpen = false; };
            buttons.Children.Add(cancel);
            buttons.Children.Add(_saveHost);
            sp.Children.Add(buttons);

            Child = new Border
            {
                Width = 330,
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
            Fill();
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
                VerticalAlignment = VerticalAlignment.Center,
                Margin = margin
            };
        }

        // Why a date is probably not wanted; such rows start unticked
        private static string Problem(SubTaskDateGuess g)
        {
            if (g.Due <= DateTime.Now) return "Đã qua";
            return g.Due > g.Parent.GetDueDate() ? "Trễ hơn hạn việc lớn" : null;
        }

        private List<SubTaskDateGuess> Shown()
        {
            return _showAll ? _all : _all.Where(g => g.Parent.id == _deadlineId).ToList();
        }

        private void AddScope(string label, bool all)
        {
            bool on = _showAll == all;
            var b = UiControls.CreateButton(label, on ? _p.PrimaryContainer : "Transparent", on ? _p.PrimaryContainer : _p.SurfaceHover,
                on ? _p.Primary : _p.TextSecondary, 11, new Thickness(9, 4, 9, 4), 11);
            b.Click += delegate { _showAll = all; Fill(); };
            _scope.Children.Add(b);
        }

        private void Fill()
        {
            var shown = Shown();
            int own = _all.Count(g => g.Parent.id == _deadlineId);
            _scope.Children.Clear();
            _scope.Visibility = own == _all.Count ? Visibility.Collapsed : Visibility.Visible;
            AddScope(string.Format("Deadline này ({0})", own), false);
            AddScope(string.Format("Tất cả deadline ({0})", _all.Count), true);

            _rows.Children.Clear();
            DeadlineItem last = null;
            foreach (var g in shown)
            {
                if (_showAll && g.Parent != last)
                    _rows.Children.Add(MakeText(g.Parent.title, 11, _p.TextSecondary, FontWeights.Medium, new Thickness(4, 6, 4, 2)));
                last = g.Parent;
                _rows.Children.Add(BuildRow(g));
            }

            int n = shown.Count(g => _ticked.Contains(g));
            var save = UiControls.CreateButton(n > 0 ? string.Format("Lưu {0} ngày", n) : "Chưa chọn việc nào",
                n > 0 ? _p.Primary : _p.SurfaceHover, n > 0 ? _p.PrimaryHover : _p.SurfaceHover, n > 0 ? _p.OnPrimary : _p.TextMuted,
                14, new Thickness(16, 4, 16, 4), 11.5);
            save.Click += delegate { Save(); };
            _saveHost.Content = save;
        }

        private UIElement BuildRow(SubTaskDateGuess g)
        {
            bool on = _ticked.Contains(g);
            string problem = Problem(g);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new Border
            {
                Width = 15,
                Height = 15,
                CornerRadius = new CornerRadius(4),
                Background = ThemeCatalog.Brush(on ? _p.Primary : _p.Surface),
                BorderBrush = ThemeCatalog.Brush(on ? _p.Primary : _p.TextMuted),
                BorderThickness = new Thickness(1.2),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = on ? UiControls.MakeCheckmark(_p.OnPrimary, 8) : null
            });

            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = MakeText(g.Task.text, 11.5, _p.TextPrimary, FontWeights.Normal, new Thickness(0));
            title.ToolTip = g.Task.text;
            name.Children.Add(title);
            if (problem != null) name.Children.Add(MakeText(problem, 10, _p.Danger, FontWeights.Normal, new Thickness(0)));
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var date = MakeText(g.Due.ToString("dd/MM/yy · ", CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(g.Start) ? "" : g.Start + "–") + g.Due.ToString("HH:mm", CultureInfo.InvariantCulture), 11,
                on ? _p.Primary : _p.TextMuted, FontWeights.Medium, new Thickness(8, 0, 0, 0));
            Grid.SetColumn(date, 2);
            grid.Children.Add(date);

            var row = new Border
            {
                Padding = new Thickness(4, 4, 8, 4),
                CornerRadius = new CornerRadius(6),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = grid
            };
            row.MouseEnter += delegate { row.Background = ThemeCatalog.Brush(_p.SurfaceHover); };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (!_ticked.Remove(g)) _ticked.Add(g);
                Fill();
            };
            return row;
        }

        private void Save()
        {
            var chosen = Shown().Where(g => _ticked.Contains(g)).ToList();
            if (chosen.Count == 0) return;
            IsOpen = false;
            _onSave(chosen);
        }
    }
}
