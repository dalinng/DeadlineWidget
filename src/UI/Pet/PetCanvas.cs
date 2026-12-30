using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Pet
{
    public class PetCanvas : Canvas
    {
        private readonly bool _staticThumbnail;
        private string _petStyle = "cat";
        private PetMood _mood = PetMood.Chill;
        private PetUrgencyLevel _urgencyLevel = PetUrgencyLevel.Normal;
        private string _themeName = "light";
        private CustomPetProfile _customProfile = null;
        private string _activeGifKey = null;
        private double _phase = 0;

        // Animated GIF playback state
        private System.Windows.Controls.Image _gifImage;
        private GifAnimationData _gifData;
        private bool _gifLoading;
        private string _failedGifKey = "";
        private int _gifFrameIndex = 0;
        private double _gifElapsedMs = 0;

        private Canvas _bodyGroup;
        private ScaleTransform _breathScale;
        private TranslateTransform _floatTranslate;
        private ScaleTransform _eyesScale;
        private Border _statusBadge;

        public PetCanvas() : this(false) { }

        public PetCanvas(bool staticThumbnail)
        {
            _staticThumbnail = staticThumbnail;
            Width = 88;
            Height = 88;
            Background = Brushes.Transparent;
            ClipToBounds = false;
            RebuildVisual();
        }

        // Returns exact optimal timer interval (ms) -> zero wasted CPU wakeups between GIF frames!
        public int GetRecommendedTickMs()
        {
            if (_gifData != null && _gifData.Frames != null && _gifData.Frames.Length > 1)
            {
                double spd = (_customProfile != null && _customProfile.speed > 0.2) ? _customProfile.speed : 1.0;
                int raw = _gifData.DelaysMs[_gifFrameIndex];
                int effective = (int)Math.Round(raw / spd);
                if (effective < 25) effective = 25;
                if (effective > 250) effective = 250;
                return effective;
            }
            if (_gifLoading) return 50;
            if (_gifImage != null)
                return _mood == PetMood.Alert ? 120 : 500; // Static image pet needs almost 0 ticks!
            return 50; // Smooth 20 FPS gentle breathing for vector pets
        }

        public void SetState(string petStyle, PetMood mood, string themeName, CustomPetProfile customProfile = null, PetUrgencyLevel urgencyLevel = PetUrgencyLevel.Normal)
        {
            if (string.IsNullOrEmpty(petStyle)) petStyle = "cat";
            if (string.IsNullOrEmpty(themeName)) themeName = "light";

            string resolvedGif = customProfile != null
                ? (mood == PetMood.Celebrate ? customProfile.gifNormal : customProfile.ResolveGifForLevel(urgencyLevel))
                : null;
            string newGifKey = customProfile != null
                ? string.Format("{0}|{1}|{2}|{3}", customProfile.id, resolvedGif, customProfile.flipX, customProfile.speed)
                : null;

            if (_petStyle == petStyle && _mood == mood && _urgencyLevel == urgencyLevel && _themeName == themeName && _activeGifKey == newGifKey && _bodyGroup != null)
                return;

            _petStyle = petStyle;
            _mood = mood;
            _urgencyLevel = urgencyLevel;
            _themeName = themeName;
            _customProfile = customProfile;
            _activeGifKey = newGifKey;
            RebuildVisual();
        }

        public void StepAnimation(double dtSeconds)
        {
            if (_bodyGroup == null) return;
            _phase += dtSeconds;

            // Advance custom GIF frame if active
            if (_gifImage != null && _gifData != null && _gifData.Frames != null && _gifData.Frames.Length > 1)
            {
                double spd = (_customProfile != null && _customProfile.speed > 0.2) ? _customProfile.speed : 1.0;
                _gifElapsedMs += dtSeconds * 1000.0 * spd;
                int curDelay = _gifData.DelaysMs[_gifFrameIndex];
                if (_gifElapsedMs >= curDelay)
                {
                    _gifElapsedMs -= curDelay;
                    if (_gifElapsedMs > curDelay * 2) _gifElapsedMs = 0;
                    _gifFrameIndex = (_gifFrameIndex + 1) % _gifData.Frames.Length;
                    _gifImage.Source = _gifData.Frames[_gifFrameIndex];
                }
            }
            else if (_breathScale != null)
            {
                double speed = _mood == PetMood.Alert ? 2.6 : 1.5;
                double s = Math.Sin(_phase * speed);
                _breathScale.ScaleX = 1.0 - s * 0.016;
                _breathScale.ScaleY = 1.0 + s * 0.020;
                _floatTranslate.Y = -Math.Abs(Math.Cos(_phase * speed * 0.5)) * (_mood == PetMood.Celebrate ? 3.2 : 1.2);

                if (_eyesScale != null)
                {
                    double cycle = _phase % 4.6;
                    double targetY = (_mood == PetMood.Focused && cycle > 4.44) ? 0.15 : 1.0;
                    if (_eyesScale.ScaleY != targetY)
                        _eyesScale.ScaleY = targetY;
                }
            }

            if (_statusBadge != null && _mood == PetMood.Alert)
            {
                _statusBadge.Opacity = 0.74 + 0.26 * Math.Sin(_phase * 4.0);
            }
        }

        private void StartGif(string path)
        {
            var target = _gifImage;
            string key = _activeGifKey;
            _gifLoading = true;
            GifPetService.LoadGifAsync(path, delegate (GifAnimationData data)
            {
                if (_gifImage != target) return; // The pet changed state while this was decoding
                _gifLoading = false;
                if (data == null || data.Frames == null || data.Frames.Length == 0)
                {
                    string normal = _customProfile != null ? _customProfile.gifNormal : null;
                    if (path != normal && GifPetService.ResolvePath(normal) != null)
                    {
                        target.Source = GifPetService.LoadFirstFrameOnly(normal);
                        StartGif(normal);
                        return;
                    }
                    _failedGifKey = key; // Unreadable file: draw the vector pet instead
                    RebuildVisual();
                    return;
                }
                _gifData = data;
                target.Source = data.Frames[0];
            });
        }

        private void RebuildVisual()
        {
            Children.Clear();
            _eyesScale = null;
            _statusBadge = null;
            _gifImage = null;
            _gifData = null;
            _gifLoading = false;
            _gifFrameIndex = 0;
            _gifElapsedMs = 0;

            ThemePalette p = ThemeCatalog.Get(_themeName);

            if (_customProfile != null)
            {
                string chosenGif = _mood == PetMood.Celebrate
                    ? _customProfile.gifNormal
                    : _customProfile.ResolveGifForLevel(_urgencyLevel);

                if (_staticThumbnail)
                {
                    // Static thumbnail mode (footer / toast): decode ONLY frame 0 at 48px (~9 KB RAM!)
                    BitmapSource thumb = GifPetService.LoadFirstFrameOnly(chosenGif);
                    if (thumb == null && !string.IsNullOrWhiteSpace(_customProfile.gifNormal) && chosenGif != _customProfile.gifNormal)
                        thumb = GifPetService.LoadFirstFrameOnly(_customProfile.gifNormal);

                    if (thumb != null)
                    {
                        _bodyGroup = new Canvas { Width = 88, Height = 88 };
                        _breathScale = null;
                        _floatTranslate = null;
                        _gifImage = new System.Windows.Controls.Image
                        {
                            Width = 78,
                            Height = 78,
                            Stretch = Stretch.Uniform,
                            Source = thumb
                        };
                        RenderOptions.SetBitmapScalingMode(_gifImage, BitmapScalingMode.Linear);
                        if (_customProfile.flipX)
                        {
                            _gifImage.RenderTransformOrigin = new Point(0.5, 0.5);
                            _gifImage.RenderTransform = new ScaleTransform(-1, 1);
                        }
                        SetLeft(_gifImage, 5);
                        SetTop(_gifImage, 6);
                        _bodyGroup.Children.Add(_gifImage);
                        BuildStatusBadge(_bodyGroup, p);
                        Children.Add(_bodyGroup);
                        return;
                    }
                }
                else
                {
                    if (GifPetService.ResolvePath(chosenGif) == null) chosenGif = _customProfile.gifNormal;
                    if (GifPetService.ResolvePath(chosenGif) != null && _activeGifKey != _failedGifKey)
                    {
                        _bodyGroup = new Canvas { Width = 88, Height = 88 };
                        _breathScale = null;
                        _floatTranslate = null;

                        _gifImage = new System.Windows.Controls.Image
                        {
                            Width = 78,
                            Height = 78,
                            Stretch = Stretch.Uniform,
                            Source = GifPetService.LoadFirstFrameOnly(chosenGif) // Until the animation is decoded
                        };
                        RenderOptions.SetBitmapScalingMode(_gifImage, BitmapScalingMode.Linear);
                        if (_customProfile.flipX)
                        {
                            _gifImage.RenderTransformOrigin = new Point(0.5, 0.5);
                            _gifImage.RenderTransform = new ScaleTransform(-1, 1);
                        }
                        SetLeft(_gifImage, 5);
                        SetTop(_gifImage, 6);
                        _bodyGroup.Children.Add(_gifImage);

                        BuildStatusBadge(_bodyGroup, p);
                        Children.Add(_bodyGroup);
                        StartGif(chosenGif);
                        return;
                    }
                }
            }

            var fillBrush = new LinearGradientBrush(
                ThemeCatalog.ParseColor(p.PetFill),
                ThemeCatalog.ParseColor(p.PetFillSecondary),
                90);
            fillBrush.Freeze();
            Brush strokeBrush = ThemeCatalog.Brush(p.PetStroke);
            Brush inkBrush = ThemeCatalog.Brush(p.PetInk);

            var shadowBrush = new SolidColorBrush(Color.FromArgb(p.IsDark ? (byte)65 : (byte)26, 0, 0, 0));
            shadowBrush.Freeze();
            var shadow = new Ellipse
            {
                Width = 44,
                Height = 7,
                Fill = shadowBrush
            };
            SetLeft(shadow, 22);
            SetTop(shadow, 76);
            Children.Add(shadow);

            _bodyGroup = new Canvas { Width = 88, Height = 88 };
            _breathScale = new ScaleTransform(1, 1, 44, 74);
            _floatTranslate = new TranslateTransform(0, 0);
            var tg = new TransformGroup();
            tg.Children.Add(_breathScale);
            tg.Children.Add(_floatTranslate);
            _bodyGroup.RenderTransform = tg;

            if (_petStyle == "owl")
                BuildOwl(_bodyGroup, fillBrush, strokeBrush, inkBrush, p);
            else if (_petStyle == "minimal")
                BuildOrb(_bodyGroup, fillBrush, strokeBrush, inkBrush, p);
            else
                BuildCat(_bodyGroup, fillBrush, strokeBrush, inkBrush, p);

            BuildStatusBadge(_bodyGroup, p);
            Children.Add(_bodyGroup);
        }

        private void BuildCat(Canvas g, Brush fill, Brush stroke, Brush ink, ThemePalette p)
        {
            g.Children.Add(new Path
            {
                Data = Geometry.Parse("M 21,36 L 19,17 L 37,26 Z"),
                Fill = fill, Stroke = stroke, StrokeThickness = 1.9, StrokeLineJoin = PenLineJoin.Round
            });
            g.Children.Add(new Path
            {
                Data = Geometry.Parse("M 67,36 L 69,17 L 51,26 Z"),
                Fill = fill, Stroke = stroke, StrokeThickness = 1.9, StrokeLineJoin = PenLineJoin.Round
            });
            g.Children.Add(new Path
            {
                Data = Geometry.Parse("M 17,56 C 17,32 28,23 44,23 C 60,23 71,32 71,56 C 71,70 60,76 44,76 C 28,76 17,70 17,56 Z"),
                Fill = fill, Stroke = stroke, StrokeThickness = 1.9
            });

            Color sc = ThemeCatalog.ParseColor(p.PetStroke);
            var wBrush = new SolidColorBrush(Color.FromArgb(130, sc.R, sc.G, sc.B));
            g.Children.Add(MakeLine(12, 51, 21, 52, wBrush, 1.2));
            g.Children.Add(MakeLine(13, 56, 21, 56, wBrush, 1.2));
            g.Children.Add(MakeLine(67, 52, 76, 51, wBrush, 1.2));
            g.Children.Add(MakeLine(67, 56, 75, 56, wBrush, 1.2));

            BuildFace(g, ink, 44, 51);
        }

        private void BuildOwl(Canvas g, Brush fill, Brush stroke, Brush ink, ThemePalette p)
        {
            Brush wingFill = ThemeCatalog.Brush(p.PetFillSecondary);
            g.Children.Add(new Path { Data = Geometry.Parse("M 22,45 C 12,49 12,65 22,68 Z"), Fill = wingFill, Stroke = stroke, StrokeThickness = 1.8 });
            g.Children.Add(new Path { Data = Geometry.Parse("M 66,45 C 76,49 76,65 66,68 Z"), Fill = wingFill, Stroke = stroke, StrokeThickness = 1.8 });
            g.Children.Add(new Path { Data = Geometry.Parse("M 24,33 L 22,19 L 35,26 Z"), Fill = wingFill, Stroke = stroke, StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round });
            g.Children.Add(new Path { Data = Geometry.Parse("M 64,33 L 66,19 L 53,26 Z"), Fill = wingFill, Stroke = stroke, StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round });

            var body = new Ellipse { Width = 52, Height = 54, Fill = fill, Stroke = stroke, StrokeThickness = 1.9 };
            SetLeft(body, 18); SetTop(body, 22);
            g.Children.Add(body);

            BuildFace(g, ink, 44, 47);
            g.Children.Add(new Path { Data = Geometry.Parse("M 40,51 L 48,51 L 44,57 Z"), Fill = stroke });
        }

        private void BuildOrb(Canvas g, Brush fill, Brush stroke, Brush ink, ThemePalette p)
        {
            var orb = new Ellipse { Width = 54, Height = 54, Fill = fill, Stroke = stroke, StrokeThickness = 1.9 };
            SetLeft(orb, 17); SetTop(orb, 21);
            g.Children.Add(orb);

            BuildFace(g, ink, 44, 49);
        }

        private void BuildFace(Canvas g, Brush ink, double cx, double cy)
        {
            var eyes = new Canvas();
            _eyesScale = new ScaleTransform(1, 1, cx, cy - 3);
            eyes.RenderTransform = _eyesScale;

            if (_mood == PetMood.Chill)
            {
                eyes.Children.Add(MakeArc(cx - 14, cy - 3, cx - 10, cy - 6.5, cx - 6, cy - 3, ink, 1.9));
                eyes.Children.Add(MakeArc(cx + 6, cy - 3, cx + 10, cy - 6.5, cx + 14, cy - 3, ink, 1.9));
            }
            else if (_mood == PetMood.Celebrate)
            {
                eyes.Children.Add(MakeArc(cx - 14, cy - 1, cx - 10, cy - 8, cx - 6, cy - 1, ink, 2.1));
                eyes.Children.Add(MakeArc(cx + 6, cy - 1, cx + 10, cy - 8, cx + 14, cy - 1, ink, 2.1));
            }
            else if (_mood == PetMood.Alert)
            {
                eyes.Children.Add(MakeDot(cx - 13, cy - 6.5, 6.2, 6.2, ink));
                eyes.Children.Add(MakeDot(cx + 6.8, cy - 6.5, 6.2, 6.2, ink));
                eyes.Children.Add(MakeLine(cx - 15, cy - 10, cx - 6, cy - 7.5, ink, 1.9));
                eyes.Children.Add(MakeLine(cx + 15, cy - 10, cx + 6, cy - 7.5, ink, 1.9));
            }
            else
            {
                eyes.Children.Add(MakeDot(cx - 13, cy - 6.5, 6.0, 6.4, ink));
                eyes.Children.Add(MakeDot(cx + 7.0, cy - 6.5, 6.0, 6.4, ink));
            }
            g.Children.Add(eyes);

            if (_petStyle != "owl")
            {
                if (_mood == PetMood.Alert)
                    g.Children.Add(MakeLine(cx - 4, cy + 5, cx + 4, cy + 5, ink, 1.8));
                else
                    g.Children.Add(MakeArc(cx - 4.5, cy + 3.5, cx, cy + 7.0, cx + 4.5, cy + 3.5, ink, 1.7));
            }
        }

        private void BuildStatusBadge(Canvas g, ThemePalette p)
        {
            if (_mood == PetMood.Chill) return;

            string bgHex = _mood == PetMood.Alert ? p.Danger : p.Primary;
            string fgHex = _mood == PetMood.Alert ? "#FFFFFFFF" : p.OnPrimary;

            UIElement badgeContent;
            if (_mood == PetMood.Celebrate)
            {
                badgeContent = UiControls.MakeCheckmark(fgHex, 10);
            }
            else if (_mood == PetMood.Alert)
            {
                badgeContent = new TextBlock
                {
                    Text = "!",
                    Foreground = ThemeCatalog.Brush(fgHex),
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                badgeContent = new Ellipse
                {
                    Width = 5,
                    Height = 5,
                    Fill = ThemeCatalog.Brush(fgHex),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            _statusBadge = new Border
            {
                Width = 19,
                Height = 19,
                CornerRadius = new CornerRadius(9.5),
                Background = ThemeCatalog.Brush(bgHex),
                BorderBrush = ThemeCatalog.Brush(p.Surface),
                BorderThickness = new Thickness(1.8),
                Child = badgeContent
            };
            SetLeft(_statusBadge, 59);
            SetTop(_statusBadge, 14);
            g.Children.Add(_statusBadge);
        }

        private static Ellipse MakeDot(double x, double y, double w, double h, Brush fill)
        {
            var e = new Ellipse { Width = w, Height = h, Fill = fill };
            SetLeft(e, x); SetTop(e, y);
            return e;
        }

        private static Line MakeLine(double x1, double y1, double x2, double y2, Brush stroke, double t)
        {
            return new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                Stroke = stroke, StrokeThickness = t,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
        }

        private static Path MakeArc(double x1, double y1, double cx, double cy, double x2, double y2, Brush stroke, double t)
        {
            return new Path
            {
                Data = UiControls.GetFrozenGeometry(string.Format("M {0},{1} Q {2},{3} {4},{5}", x1, y1, cx, cy, x2, y2)),
                Stroke = stroke, StrokeThickness = t,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            };
        }
    }
}
