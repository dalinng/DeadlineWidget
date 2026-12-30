using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeadlineWidget.UI.Theme
{
    public static class UiControls
    {
        private static readonly Dictionary<string, Geometry> GeometryCache = new Dictionary<string, Geometry>(32);
        private static readonly Dictionary<string, ControlTemplate> ButtonTemplateCache = new Dictionary<string, ControlTemplate>(32);
        private static readonly Dictionary<string, Style> ScrollBarStyleCache = new Dictionary<string, Style>(4);
        private static readonly Dictionary<string, Style> SliderStyleCache = new Dictionary<string, Style>(4);

        public static Geometry GetFrozenGeometry(string pathData)
        {
            Geometry g;
            if (GeometryCache.TryGetValue(pathData, out g))
                return g;
            g = Geometry.Parse(pathData);
            if (g.CanFreeze) g.Freeze();
            GeometryCache[pathData] = g;
            return g;
        }

        private static ControlTemplate GetButtonTemplate(double cornerRadius, string hoverBgHex)
        {
            string key = cornerRadius.ToString("0.##", CultureInfo.InvariantCulture) + "|" + hoverBgHex;
            ControlTemplate cached;
            if (ButtonTemplateCache.TryGetValue(key, out cached))
                return cached;

            var hoverBrush = ThemeCatalog.Brush(hoverBgHex);
            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "bd";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            borderFactory.SetValue(Border.SnapsToDevicePixelsProperty, true);

            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(cpFactory);
            template.VisualTree = borderFactory;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBrush, "bd"));
            template.Triggers.Add(hoverTrigger);

            var pressTrigger = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.78, "bd"));
            template.Triggers.Add(pressTrigger);

            template.Seal();
            ButtonTemplateCache[key] = template;
            return template;
        }

        // Google Material 3 flat/filled/text button (reuses sealed ControlTemplate)
        public static Button CreateButton(
            object content,
            string bgHex,
            string hoverBgHex,
            string fgHex,
            double cornerRadius,
            Thickness padding,
            double fontSize)
        {
            return new Button
            {
                Content = content,
                Foreground = ThemeCatalog.Brush(fgHex),
                Background = ThemeCatalog.Brush(bgHex),
                BorderThickness = new Thickness(0),
                Padding = padding,
                FontSize = fontSize,
                FontFamily = ThemeCatalog.AppFont,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                Template = GetButtonTemplate(cornerRadius, hoverBgHex)
            };
        }

        // Authentic Google Material circular IconButton (transparent until hovered)
        public static Button CreateIconButton(string pathData, string strokeHex, string hoverBgHex, double size, string tooltip)
        {
            var icon = MakeVectorIcon(pathData, strokeHex, 16, 1.6);
            var btn = CreateButton(icon, "Transparent", hoverBgHex, strokeHex, size / 2.0, new Thickness(0), 12);
            btn.Width = size;
            btn.Height = size;
            if (!string.IsNullOrEmpty(tooltip))
                btn.ToolTip = tooltip;
            return btn;
        }

        public static UIElement MakeVectorIcon(string pathData, string strokeHex, double boxSize, double strokeThickness)
        {
            var path = new Path
            {
                Data = GetFrozenGeometry(pathData),
                Stroke = ThemeCatalog.Brush(strokeHex),
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform
            };
            var host = new Grid
            {
                Width = boxSize,
                Height = boxSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            host.Children.Add(path);
            return host;
        }

        // Crisp flat right-pointing pentagon/arrow subject tag (never distorts tip regardless of text length)
        public static Grid CreateArrowTag(string text, string bgHex, string fgHex)
        {
            var bg = ThemeCatalog.Brush(bgHex);
            var grid = new Grid
            {
                Height = 22,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) });

            var rect = new Border
            {
                Background = bg,
                CornerRadius = new CornerRadius(3, 0, 0, 3),
                Padding = new Thickness(8, 0, 5, 0),
                Child = new TextBlock
                {
                    Text = (text ?? "").Trim().ToUpperInvariant(),
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = ThemeCatalog.Brush(fgHex),
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetColumn(rect, 0);
            grid.Children.Add(rect);

            var tip = new Path
            {
                Data = GetFrozenGeometry("M 0,0 L 9,11 L 0,22 Z"),
                Fill = bg,
                Width = 9,
                Height = 22,
                Margin = new Thickness(-0.5, 0, 0, 0),
                SnapsToDevicePixels = true
            };
            Grid.SetColumn(tip, 1);
            grid.Children.Add(tip);

            return grid;
        }

        // Crisp Material vector checkmark inside task circle
        public static UIElement MakeCheckmark(string colorHex, double size)
        {
            return MakeVectorIcon("M 2,6.5 L 5.2,9.8 L 11.5,3", colorHex, size, 1.8);
        }

        // Material Design classic switch (slim track + raised thumb)
        public static Grid CreateMaterialSwitch(bool isOn, ThemePalette p, Action<bool> onChanged)
        {
            var root = new Grid
            {
                Width = 36,
                Height = 20,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent
            };

            var track = new Border
            {
                Width = 36,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Background = ThemeCatalog.Brush(isOn ? p.ToggleTrackOn : p.ToggleTrackOff),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var thumb = new Border
            {
                Width = 16,
                Height = 16,
                Margin = new Thickness(2, 0, 2, 0),
                CornerRadius = new CornerRadius(8),
                Background = ThemeCatalog.Brush(isOn ? p.ToggleThumbOn : p.ToggleThumbOff),
                HorizontalAlignment = isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };

            root.Children.Add(track);
            root.Children.Add(thumb);

            bool state = isOn;
            root.MouseLeftButtonUp += delegate
            {
                state = !state;
                track.Background = ThemeCatalog.Brush(state ? p.ToggleTrackOn : p.ToggleTrackOff);
                thumb.Background = ThemeCatalog.Brush(state ? p.ToggleThumbOn : p.ToggleThumbOff);
                thumb.HorizontalAlignment = state ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                if (onChanged != null) onChanged(state);
            };
            return root;
        }

        public static Style CreateSlimScrollBarStyle(ThemePalette p)
        {
            Style cached;
            if (ScrollBarStyleCache.TryGetValue(p.Name, out cached))
                return cached;

            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                "<Setter Property='Width' Value='5'/>" +
                "<Setter Property='MinWidth' Value='5'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Template'><Setter.Value>" +
                "<ControlTemplate TargetType='ScrollBar'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "<Border CornerRadius='2.5' Background='" + p.ScrollThumb + "' Margin='0,2,0,2'/>" +
                "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "</Track>" +
                "</ControlTemplate>" +
                "</Setter.Value></Setter></Style>";
            var style = (Style)XamlReader.Parse(xaml);
            style.Seal();
            ScrollBarStyleCache[p.Name] = style;
            return style;
        }

        // Clean Google Material 3 slim slider (4px rounded track + 14px circular thumb, zero stutter)
        public static Style CreateMaterialSliderStyle(ThemePalette p)
        {
            Style cached;
            if (SliderStyleCache.TryGetValue(p.Name, out cached))
                return cached;

            string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>" +
                "<Setter Property='FocusVisualStyle' Value='{x:Null}'/>" +
                "<Setter Property='Cursor' Value='Hand'/>" +
                "<Setter Property='Height' Value='22'/>" +
                "<Setter Property='Template'><Setter.Value>" +
                "<ControlTemplate TargetType='Slider'>" +
                "<Grid VerticalAlignment='Center' Background='Transparent'>" +
                "<Track x:Name='PART_Track'>" +
                "<Track.DecreaseRepeatButton>" +
                "<RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>" +
                "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>" +
                "<Border Height='4' CornerRadius='2,0,0,2' Background='" + p.Primary + "' VerticalAlignment='Center'/>" +
                "</ControlTemplate></RepeatButton.Template></RepeatButton>" +
                "</Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton>" +
                "<RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>" +
                "<RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>" +
                "<Border Height='4' CornerRadius='0,2,2,0' Background='" + p.Outline + "' VerticalAlignment='Center'/>" +
                "</ControlTemplate></RepeatButton.Template></RepeatButton>" +
                "</Track.IncreaseRepeatButton>" +
                "<Track.Thumb>" +
                "<Thumb Width='14' Height='14'>" +
                "<Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "<Ellipse Width='14' Height='14' Fill='" + p.Primary + "' Stroke='" + p.Surface + "' StrokeThickness='1.5'/>" +
                "</ControlTemplate></Thumb.Template></Thumb>" +
                "</Track.Thumb>" +
                "</Track>" +
                "</Grid>" +
                "</ControlTemplate></Setter.Value></Setter></Style>";
            var style = (Style)XamlReader.Parse(xaml);
            style.Seal();
            SliderStyleCache[p.Name] = style;
            return style;
        }

        // Google-style clean input wrapper with subtle bottom/outlined border + placeholder
        public static Grid WrapWithPlaceholder(TextBox tb, string placeholder, ThemePalette p, Thickness margin)
        {
            var g = new Grid { Margin = margin };
            tb.Margin = new Thickness(0);
            var ph = new TextBlock
            {
                Text = placeholder,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = tb.FontSize,
                Foreground = ThemeCatalog.Brush(p.TextMuted),
                Margin = new Thickness(9, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed
            };
            tb.TextChanged += delegate
            {
                ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            g.Children.Add(tb);
            g.Children.Add(ph);
            return g;
        }

        // Google Material Outlined rounded TextBox (CornerRadius=8 + focus blue border)
        public static Border CreateRoundedTextBox(TextBox tb, string placeholder, ThemePalette p, Thickness margin)
        {
            tb.Background = Brushes.Transparent;
            tb.BorderThickness = new Thickness(0);
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.Padding = new Thickness(10, 0, 10, 0);
            tb.Margin = new Thickness(0);
            tb.Foreground = ThemeCatalog.Brush(p.TextPrimary);
            tb.CaretBrush = ThemeCatalog.Brush(p.Primary);

            var innerGrid = new Grid();
            innerGrid.Children.Add(tb);

            if (!string.IsNullOrEmpty(placeholder))
            {
                var ph = new TextBlock
                {
                    Text = placeholder,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = tb.FontSize,
                    Foreground = ThemeCatalog.Brush(p.TextMuted),
                    Margin = new Thickness(11, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false,
                    Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed
                };
                tb.TextChanged += delegate
                {
                    ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
                };
                innerGrid.Children.Add(ph);
            }

            var border = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = ThemeCatalog.Brush(p.Surface),
                BorderBrush = ThemeCatalog.Brush(p.Outline),
                BorderThickness = new Thickness(1),
                Margin = margin,
                Child = innerGrid
            };

            tb.GotKeyboardFocus += delegate { border.BorderBrush = ThemeCatalog.Brush(p.Primary); border.BorderThickness = new Thickness(1.4); };
            tb.LostKeyboardFocus += delegate { border.BorderBrush = ThemeCatalog.Brush(p.Outline); border.BorderThickness = new Thickness(1); };

            return border;
        }

        public static Border WrapRoundedDatePicker(DatePicker dp, ThemePalette p, Thickness margin)
        {
            dp.Background = Brushes.Transparent;
            dp.BorderThickness = new Thickness(0);
            dp.VerticalContentAlignment = VerticalAlignment.Center;
            dp.Padding = new Thickness(6, 0, 4, 0);
            dp.Margin = new Thickness(0);
            dp.Foreground = ThemeCatalog.Brush(p.TextPrimary);

            // The inner text box is white by default, which hides the light text of the dark theme
            var textStyle = new Style(typeof(DatePickerTextBox));
            textStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            textStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            textStyle.Setters.Add(new Setter(TextBoxBase.CaretBrushProperty, ThemeCatalog.Brush(p.Primary)));
            dp.Resources[typeof(DatePickerTextBox)] = textStyle;

            var border = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = ThemeCatalog.Brush(p.Surface),
                BorderBrush = ThemeCatalog.Brush(p.Outline),
                BorderThickness = new Thickness(1),
                Margin = margin,
                Child = dp
            };

            dp.GotKeyboardFocus += delegate { border.BorderBrush = ThemeCatalog.Brush(p.Primary); };
            dp.LostKeyboardFocus += delegate { border.BorderBrush = ThemeCatalog.Brush(p.Outline); };
            return border;
        }

        // Clean Google Material Symbols SVG path data (24x24 viewbox proportions)
        public const string IconSettings = "M 4,6 L 7,6 M 11,6 L 20,6 M 9,4 A 2,2 0 1 0 9,8 A 2,2 0 1 0 9,4 M 4,12 L 13,12 M 17,12 L 20,12 M 15,10 A 2,2 0 1 0 15,14 A 2,2 0 1 0 15,10 M 4,18 L 8,18 M 12,18 L 20,18 M 10,16 A 2,2 0 1 0 10,20 A 2,2 0 1 0 10,16";
        public const string IconMinimizePet = "M 3,21 L 10,14 M 5,14 L 10,14 L 10,19 M 21,3 L 14,10 M 19,10 L 14,10 L 14,5";
        public const string IconClose = "M 6,6 L 18,18 M 18,6 L 6,18";
        public const string IconBack = "M 15,6 L 9,12 L 15,18";
        public const string IconHelp = "M 9.5,9 A 2.6,2.6 0 1 1 13.5,11.2 C 12.6,11.8 12,12.4 12,13.6 M 12,17 L 12,17.2";
        public const string IconPlus = "M 12,5 L 12,19 M 5,12 L 19,12";
        public const string IconEdit = "M 14.5,5.5 L 18.5,9.5 L 8.5,19.5 L 4.5,19.5 L 4.5,15.5 Z";
        public const string IconTrash = "M 5,7 L 19,7 M 9,7 L 9,5 L 15,5 L 15,7 M 7,7 L 8,19 L 16,19 L 17,7";
        public const string IconSort = "M 4,7 L 16,7 M 4,12 L 12,12 M 4,17 L 8,17";
        public const string IconSearch = "M 11,4 A 7,7 0 1 0 11,18 A 7,7 0 1 0 11,4 M 16.5,16.5 L 20.5,20.5";
        public const string IconCalendar = "M 5,6 L 19,6 L 19,20 L 5,20 Z M 5,10.5 L 19,10.5 M 9,3.5 L 9,7.5 M 15,3.5 L 15,7.5";
        public const string IconTimer = "M 12,7 A 6.5,6.5 0 1 0 12,20 A 6.5,6.5 0 1 0 12,7 M 12,10 L 12,13.5 L 14.5,15 M 9.5,3.5 L 14.5,3.5 M 12,3.5 L 12,7";
        public const string IconPlay = "M 8,6 L 18,12 L 8,18 Z";
        public const string IconPause = "M 8,6 L 8,18 M 16,6 L 16,18";
        public const string IconStop = "M 7,7 L 17,7 L 17,17 L 7,17 Z";
        public const string IconChevronDown = "M 6,9 L 12,15 L 18,9";
        public const string IconChevronUp = "M 6,15 L 12,9 L 18,15";
    }
}
