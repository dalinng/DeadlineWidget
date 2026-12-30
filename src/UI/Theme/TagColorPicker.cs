using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeadlineWidget.UI.Theme
{
    // Two draggable colour strips (hue, then light-to-deep shade) with a live tag preview and a #RRGGBB box
    public class TagColorPicker : StackPanel
    {
        private const double ThumbSize = 18;

        // Shade stops from pale to deep: position, saturation, value
        private static readonly double[,] ShadeStops = { { 0.0, 0.10, 1.0 }, { 0.6, 0.85, 1.0 }, { 1.0, 0.95, 0.35 } };

        private readonly Action<string> _onChanged;
        private readonly Action<string> _onCommitted;
        private readonly LinearGradientBrush _shadeBrush;
        private readonly Strip _hueStrip;
        private readonly Strip _shadeStrip;
        private readonly Border _preview;
        private readonly TextBlock _previewText;
        private readonly TextBox _hexBox;
        private Color _color;

        // onChanged fires continuously while dragging, onCommitted once when the drag or typing ends
        public TagColorPicker(ThemePalette p, string initialHex, string previewText, Action<string> onChanged, Action<string> onCommitted)
        {
            _onChanged = onChanged;
            _onCommitted = onCommitted;

            var hueBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            for (int i = 0; i <= 6; i++)
                hueBrush.GradientStops.Add(new GradientStop(FromHsv(i * 60.0, 0.75, 1.0), i / 6.0));
            _shadeBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };

            _hueStrip = new Strip(hueBrush, p) { ToolTip = "Kéo để đổi màu" };
            _shadeStrip = new Strip(_shadeBrush, p) { ToolTip = "Kéo để đổi sắc độ nhạt / đậm" };
            _hueStrip.Moved = _shadeStrip.Moved = OnStripMoved;
            _hueStrip.Released = _shadeStrip.Released = Commit;

            _previewText = new TextBlock
            {
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                MaxWidth = 96,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _preview = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 2.5, 9, 2.5),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = _previewText
            };
            _hexBox = new TextBox
            {
                Width = 74,
                Height = 24,
                MaxLength = 7,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11
            };
            _hexBox.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                ApplyHexBox();
                e.Handled = true;
            };
            _hexBox.LostKeyboardFocus += delegate { ApplyHexBox(); };

            var strips = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            strips.Children.Add(_hueStrip);
            strips.Children.Add(_shadeStrip);
            _shadeStrip.Margin = new Thickness(0, 6, 0, 0);

            var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 74 };
            side.Children.Add(_preview);
            side.Children.Add(UiControls.CreateRoundedTextBox(_hexBox, "", p, new Thickness(0, 5, 0, 0)));

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(strips);
            Grid.SetColumn(side, 1);
            row.Children.Add(side);
            Children.Add(row);

            SetPreviewText(previewText);
            SetColor(initialHex);
        }

        public string Hex
        {
            get { return string.Format("#FF{0:X2}{1:X2}{2:X2}", _color.R, _color.G, _color.B); }
        }

        public void SetPreviewText(string text)
        {
            _previewText.Text = string.IsNullOrWhiteSpace(text) ? "NHÃN MÔN" : text.Trim().ToUpperInvariant();
        }

        // Shows a colour without raising any event
        public void SetColor(string hex)
        {
            Color c;
            if (!TryParse(hex, out c)) return;
            _color = c;
            double hue = HueOf(c, _hueStrip.Position * 360.0);
            _hueStrip.Position = hue / 360.0;

            // Closest point on the shade strip; the exact colour itself is kept until the user drags
            double best = 0, bestDist = double.MaxValue;
            for (int i = 0; i <= 100; i++)
            {
                Color s = Shade(hue, i / 100.0);
                double d = Math.Pow(s.R - c.R, 2) + Math.Pow(s.G - c.G, 2) + Math.Pow(s.B - c.B, 2);
                if (d < bestDist) { bestDist = d; best = i / 100.0; }
            }
            _shadeStrip.Position = best;
            Render();
        }

        private void OnStripMoved()
        {
            _color = Shade(_hueStrip.Position * 360.0, _shadeStrip.Position);
            Render();
            if (_onChanged != null) _onChanged(Hex);
        }

        private void Commit()
        {
            if (_onCommitted != null) _onCommitted(Hex);
        }

        private void ApplyHexBox()
        {
            Color c;
            if (!TryParse(_hexBox.Text, out c) || c == _color)
            {
                Render(); // Puts the current value back when the text is invalid
                return;
            }
            SetColor(_hexBox.Text);
            if (_onChanged != null) _onChanged(Hex);
            Commit();
        }

        private void Render()
        {
            double hue = _hueStrip.Position * 360.0;
            _shadeBrush.GradientStops.Clear();
            for (int i = 0; i <= 10; i++)
                _shadeBrush.GradientStops.Add(new GradientStop(Shade(hue, i / 10.0), i / 10.0));
            _hueStrip.SetThumbColor(FromHsv(hue, 0.75, 1.0));
            _shadeStrip.SetThumbColor(_color);
            _preview.Background = new SolidColorBrush(_color);
            _previewText.Foreground = ThemeCatalog.Brush(ColorMePastel.TextOn(Hex));
            _hexBox.Text = "#" + Hex.Substring(3);
        }

        private static bool TryParse(string text, out Color c)
        {
            c = Colors.Transparent;
            string h = (text ?? "").Trim().TrimStart('#');
            if (h.Length == 8) h = h.Substring(2);
            int rgb;
            if (h.Length != 6 || !int.TryParse(h, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb)) return false;
            c = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
            return true;
        }

        private static Color Shade(double hue, double t)
        {
            int i = t <= ShadeStops[1, 0] ? 0 : 1;
            double f = (t - ShadeStops[i, 0]) / (ShadeStops[i + 1, 0] - ShadeStops[i, 0]);
            return FromHsv(hue,
                ShadeStops[i, 1] + (ShadeStops[i + 1, 1] - ShadeStops[i, 1]) * f,
                ShadeStops[i, 2] + (ShadeStops[i + 1, 2] - ShadeStops[i, 2]) * f);
        }

        private static double HueOf(Color c, double fallback)
        {
            double max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B)), d = max - min;
            if (d < 1) return fallback; // Grey has no hue
            double h = max == c.R ? (c.G - c.B) / d : (max == c.G ? 2 + (c.B - c.R) / d : 4 + (c.R - c.G) / d);
            return (h * 60.0 + 360.0) % 360.0;
        }

        private static Color FromHsv(double h, double s, double v)
        {
            double x = (h % 360.0) / 60.0;
            Func<double, byte> channel = delegate (double n)
            {
                double k = (n + x) % 6.0;
                return (byte)Math.Round(255.0 * (v - v * s * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k)))));
            };
            return Color.FromRgb(channel(5), channel(3), channel(1));
        }

        private sealed class Strip : Grid
        {
            private readonly Ellipse _thumb;
            private double _position;
            private bool _dragging;

            public Action Moved;
            public Action Released;

            public Strip(Brush gradient, ThemePalette p)
            {
                Height = ThumbSize;
                Background = Brushes.Transparent;
                Cursor = Cursors.Hand;
                Children.Add(new Border
                {
                    Height = 12,
                    CornerRadius = new CornerRadius(6),
                    Background = gradient,
                    BorderBrush = ThemeCatalog.Brush(p.Outline),
                    BorderThickness = new Thickness(0.5),
                    VerticalAlignment = VerticalAlignment.Center
                });
                _thumb = new Ellipse
                {
                    Width = ThumbSize,
                    Height = ThumbSize,
                    Stroke = Brushes.White,
                    StrokeThickness = 2.5,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    IsHitTestVisible = false,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 3, ShadowDepth = 0.5, Opacity = 0.45 }
                };
                Children.Add(_thumb);
                SizeChanged += delegate { PlaceThumb(); };
            }

            public double Position
            {
                get { return _position; }
                set { _position = Math.Max(0, Math.Min(1, value)); PlaceThumb(); }
            }

            public void SetThumbColor(Color c)
            {
                _thumb.Fill = new SolidColorBrush(c);
            }

            private void PlaceThumb()
            {
                _thumb.Margin = new Thickness(_position * Math.Max(0, ActualWidth - ThumbSize), 0, 0, 0);
            }

            private void MoveTo(double x)
            {
                double range = ActualWidth - ThumbSize;
                if (range <= 0) return;
                Position = (x - ThumbSize / 2) / range;
                if (Moved != null) Moved();
            }

            protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
            {
                _dragging = CaptureMouse();
                MoveTo(e.GetPosition(this).X);
                e.Handled = true;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (_dragging) MoveTo(e.GetPosition(this).X);
            }

            protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
            {
                if (_dragging) ReleaseMouseCapture();
                e.Handled = true;
            }

            protected override void OnLostMouseCapture(MouseEventArgs e)
            {
                if (!_dragging) return;
                _dragging = false;
                if (Released != null) Released();
            }
        }
    }
}
