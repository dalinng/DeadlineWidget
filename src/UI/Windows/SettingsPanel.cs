using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using DeadlineWidget.App;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Windows
{
    // Clean Google Chrome / Google Tasks flat Settings list with Volume Slider & Custom GIF Pet Manager
    public class SettingsPanel : StackPanel
    {
        private readonly AppController _controller;
        private readonly Action<double> _onLiveOpacity;
        private readonly Action<double> _onLiveScale;

        // Inline Custom GIF Pet editor state
        private bool _petEditorOpen = false;
        private string _editPetId = null;
        private string _editPetName = "";
        private string _editGifNormal = "";
        private string _editGifAlert = "";
        private string _editGif30m = "";
        private string _editGif15m = "";
        private double _editSpeed = 1.0;
        private bool _editFlipX = false;
        private string _editErr = "";

        public SettingsPanel(AppController controller, Action<double> onLiveOpacity, Action<double> onLiveScale = null)
        {
            _controller = controller;
            _onLiveOpacity = onLiveOpacity;
            _onLiveScale = onLiveScale;
            Margin = new Thickness(0, 4, 0, 8);
        }

        public void Rebuild(ThemePalette p)
        {
            Children.Clear();
            var cfg = _controller.Config;

            // 1. GIAO DIEN
            AddSectionHeader(p, "Giao diện", false);
            AddRow(p, "Chủ đề", MakeChoiceChips(p,
                new string[] { "Sáng", "Tối" },
                new string[] { "light", "dark" },
                cfg.theme,
                delegate (string v) { cfg.theme = v; _controller.ApplyConfigChanged(); }));

            AddRow(p, "Bảng màu nhãn", MakeChoiceChips(p,
                new string[] { "Pastel", "Chuẩn Google" },
                new string[] { "pastel", "google" },
                cfg.labelColorMode,
                delegate (string v) { cfg.labelColorMode = v; _controller.ApplyConfigChanged(); }));

            if (cfg.labelColorMode == "pastel")
            {
                var swBox = new StackPanel { Margin = new Thickness(18, 2, 18, 6) };
                swBox.Children.Add(new TextBlock
                {
                    Text = "Màu nhãn môn học mặc định (ColorME Pastel)",
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.5,
                    Foreground = ThemeCatalog.Brush(p.TextSecondary),
                    Margin = new Thickness(0, 0, 0, 6)
                });
                var swWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                bool isAuto = string.IsNullOrWhiteSpace(cfg.defaultTagColor) || cfg.defaultTagColor == "auto";
                AddActionChip(swWrap, p, "Tự động theo môn", isAuto, delegate
                {
                    cfg.defaultTagColor = "auto";
                    _controller.ApplyConfigChanged();
                });

                for (int i = 0; i < ColorMePastel.SwatchHexes.Length; i++)
                {
                    string hex = ColorMePastel.SwatchHexes[i];
                    string name = ColorMePastel.SwatchNames[i];
                    bool sel = !isAuto && string.Equals(ColorMePastel.NormalizeHex(cfg.defaultTagColor), hex, StringComparison.OrdinalIgnoreCase);

                    var dot = new Border
                    {
                        Width = 22,
                        Height = 22,
                        CornerRadius = new CornerRadius(11),
                        Background = ThemeCatalog.Brush(hex),
                        BorderBrush = ThemeCatalog.Brush(sel ? p.TextPrimary : p.Outline),
                        BorderThickness = new Thickness(sel ? 2.2 : 1),
                        Margin = new Thickness(0, 0, 6, 6),
                        Cursor = System.Windows.Input.Cursors.Hand,
                        ToolTip = name,
                        Child = sel ? UiControls.MakeCheckmark(ColorMePastel.Ink, 10) : null
                    };
                    dot.MouseLeftButtonUp += delegate
                    {
                        cfg.defaultTagColor = hex;
                        _controller.ApplyConfigChanged();
                    };
                    swWrap.Children.Add(dot);
                }
                swBox.Children.Add(swWrap);
                Children.Add(swBox);
            }

            var opPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var opLbl = new TextBlock
            {
                Text = string.Format("{0}%", (int)Math.Round(cfg.opacity * 100)),
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Width = 36,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            var opSlider = new Slider
            {
                Minimum = 0.78,
                Maximum = 1.0,
                Value = cfg.opacity,
                Width = 96,
                VerticalAlignment = VerticalAlignment.Center
            };
            opSlider.ValueChanged += delegate
            {
                cfg.opacity = Math.Round(opSlider.Value, 2);
                opLbl.Text = string.Format("{0}%", (int)Math.Round(cfg.opacity * 100));
                if (_onLiveOpacity != null) _onLiveOpacity(cfg.opacity);
            };
            opSlider.LostMouseCapture += delegate { _controller.SaveConfig(); };
            opPanel.Children.Add(opSlider);
            opPanel.Children.Add(opLbl);
            AddRow(p, "Độ trong suốt", opPanel);

            // Window Zoom / Scale slider (80% - 130%)
            var zoomPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var zoomSlider = new Slider
            {
                Minimum = 0.80,
                Maximum = 1.30,
                TickFrequency = 0.05,
                IsSnapToTickEnabled = true,
                Value = cfg.windowScale,
                Width = 92,
                VerticalAlignment = VerticalAlignment.Center
            };
            var zoomLbl = new TextBlock
            {
                Text = string.Format("{0}%", (int)Math.Round(cfg.windowScale * 100)),
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Width = 38,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 3, 0)
            };
            zoomSlider.ValueChanged += delegate
            {
                double val = Math.Round(zoomSlider.Value, 2);
                cfg.windowScale = val;
                zoomLbl.Text = string.Format("{0}%", (int)Math.Round(val * 100));
                if (_onLiveScale != null) _onLiveScale(val);
            };
            zoomSlider.LostMouseCapture += delegate { _controller.SaveConfig(); };
            var btnZoomReset = UiControls.CreateButton("100%", "Transparent", p.SurfaceHover, p.Primary, 12, new Thickness(6, 3, 6, 3), 11);
            btnZoomReset.FontWeight = FontWeights.Medium;
            btnZoomReset.ToolTip = "Đặt lại kích thước mặc định 100%";
            btnZoomReset.Click += delegate
            {
                zoomSlider.Value = 1.0;
                cfg.windowScale = 1.0;
                if (_onLiveScale != null) _onLiveScale(1.0);
                _controller.SaveConfig();
            };
            zoomPanel.Children.Add(zoomSlider);
            zoomPanel.Children.Add(zoomLbl);
            zoomPanel.Children.Add(btnZoomReset);
            AddRow(p, "Thu phóng cửa sổ", zoomPanel);

            AddRow(p, "Hiển thị gọn",
                UiControls.CreateMaterialSwitch(cfg.compactCards, p, delegate (bool v)
                {
                    cfg.compactCards = v;
                    _controller.ApplyConfigChanged();
                }));

            // 2. CHE DO PET + QUAN LY PET GIF TUY CHON
            AddSectionHeader(p, "Chế độ thu gọn (Pet)", true);
            BuildPetSelectorAndManager(p, cfg);

            string curScale = cfg.petScale < 0.92 ? "small" : (cfg.petScale > 1.08 ? "large" : "med");
            AddRow(p, "Kích thước", MakeChoiceChips(p,
                new string[] { "Nhỏ", "Vừa", "Lớn" },
                new string[] { "small", "med", "large" },
                curScale,
                delegate (string v)
                {
                    cfg.petScale = v == "small" ? 0.85 : (v == "large" ? 1.15 : 1.0);
                    _controller.ApplyConfigChanged();
                }));

            AddRow(p, "Pet luôn nổi trên cùng",
                UiControls.CreateMaterialSwitch(cfg.petTopmost, p, delegate (bool v)
                {
                    cfg.petTopmost = v;
                    _controller.ApplyConfigChanged();
                }));

            AddRow(p, "Hiện danh sách hôm nay khi di chuột",
                UiControls.CreateMaterialSwitch(cfg.petShowHoverCard, p, delegate (bool v)
                {
                    cfg.petShowHoverCard = v;
                    _controller.SaveConfig();
                }));

            AddRow(p, "Mở dạng Pet khi khởi động",
                UiControls.CreateMaterialSwitch(cfg.startAsPet, p, delegate (bool v)
                {
                    cfg.startAsPet = v;
                    _controller.SaveConfig();
                }));

            // 3. THONG BAO + THANH DIEU CHINH AM LUONG
            AddSectionHeader(p, "Thông báo & Âm thanh", true);
            AddRow(p, "Bật thông báo nhắc hạn",
                UiControls.CreateMaterialSwitch(cfg.notifyEnabled, p, delegate (bool v)
                {
                    cfg.notifyEnabled = v;
                    _controller.SaveConfig();
                }));

            AddRow(p, "Âm thanh thông báo",
                UiControls.CreateMaterialSwitch(cfg.notifySound, p, delegate (bool v)
                {
                    cfg.notifySound = v;
                    _controller.SaveConfig();
                }));

            // Volume slider row (0% - 100%) with instant sound preview
            var volPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var volSlider = new Slider
            {
                Minimum = 0.0,
                Maximum = 1.0,
                Value = cfg.soundVolume,
                Width = 98,
                VerticalAlignment = VerticalAlignment.Center
            };
            var volLbl = new TextBlock
            {
                Text = string.Format("{0}%", (int)Math.Round(cfg.soundVolume * 100)),
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Width = 36,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };
            volSlider.ValueChanged += delegate
            {
                cfg.soundVolume = Math.Round(volSlider.Value, 2);
                volLbl.Text = string.Format("{0}%", (int)Math.Round(cfg.soundVolume * 100));
            };
            volSlider.LostMouseCapture += delegate
            {
                _controller.SaveConfig();
                if (cfg.notifySound && cfg.soundVolume > 0.01)
                    _controller.PreviewVolumeSound();
            };
            var btnVolTest = UiControls.CreateButton("Thử", "Transparent", p.SurfaceHover, p.Primary, 12, new Thickness(7, 3, 7, 3), 11.5);
            btnVolTest.FontWeight = FontWeights.Medium;
            btnVolTest.ToolTip = "Nghe thử mức âm lượng hiện tại";
            btnVolTest.Click += delegate { _controller.PreviewVolumeSound(); };

            volPanel.Children.Add(volSlider);
            volPanel.Children.Add(volLbl);
            volPanel.Children.Add(btnVolTest);
            AddRow(p, "Âm lượng", volPanel);

            // Periodic repeat notification (5m / 10m / 15m / Off) when <= 1h or overdue
            AddRow(p, "Nhắc lại định kỳ", MakeChoiceChips(p,
                new string[] { "Tắt", "5p", "10p", "15p" },
                new string[] { "0", "5", "10", "15" },
                cfg.repeatNotifyMinutes.ToString(),
                delegate (string v)
                {
                    cfg.repeatNotifyMinutes = int.Parse(v);
                    _controller.SaveConfig();
                    Rebuild(ThemeCatalog.Get(cfg.theme));
                }));

            var mContainer = new StackPanel { Margin = new Thickness(18, 4, 18, 6) };
            mContainer.Children.Add(new TextBlock
            {
                Text = "Mốc nhắc trước hạn",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Margin = new Thickness(0, 0, 0, 6)
            });
            var mWrap = new WrapPanel();
            int[] mVals = { 1440, 180, 60, 45, 30, 15, 5, 0 };
            string[] mLabels = { "1 ngày", "3 giờ", "1 tiếng", "45 phút", "30 phút", "15 phút", "5 phút", "Đúng giờ" };
            for (int i = 0; i < mVals.Length; i++)
            {
                int mv = mVals[i];
                bool active = cfg.notifyMilestones.Contains(mv);
                var chip = UiControls.CreateButton(
                    mLabels[i],
                    active ? p.PrimaryContainer : "Transparent",
                    p.SurfaceHover,
                    active ? p.OnPrimaryContainer : p.TextSecondary,
                    14, new Thickness(10, 4, 10, 4), 11.5);
                chip.BorderBrush = ThemeCatalog.Brush(active ? p.PrimaryContainer : p.Outline);
                chip.BorderThickness = new Thickness(1);
                chip.FontWeight = active ? FontWeights.Medium : FontWeights.Normal;
                chip.Margin = new Thickness(0, 0, 6, 6);
                chip.Click += delegate
                {
                    if (cfg.notifyMilestones.Contains(mv)) cfg.notifyMilestones.Remove(mv);
                    else cfg.notifyMilestones.Add(mv);
                    _controller.SaveConfig();
                    Rebuild(ThemeCatalog.Get(cfg.theme));
                };
                mWrap.Children.Add(chip);
            }
            mContainer.Children.Add(mWrap);
            Children.Add(mContainer);

            // 4. KIEM TRA & XEM TRUOC TAT CA TRANG THAI
            AddSectionHeader(p, "Xem trước & Thử trạng thái", true);

            var testBox = new StackPanel { Margin = new Thickness(18, 2, 18, 6) };
            testBox.Children.Add(new TextBlock
            {
                Text = "Thử trạng thái Pet (hiển thị thử trong 12 giây):",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Margin = new Thickness(0, 0, 0, 6)
            });

            var petPreviewWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            PetMood? curPrev = _controller.ActivePreviewMood;
            PetUrgencyLevel? curUrg = _controller.ActivePreviewUrgency;
            AddActionChip(petPreviewWrap, p, "> 1 tiếng", curPrev == PetMood.Chill && curUrg == PetUrgencyLevel.Normal, delegate { _controller.SetPreviewPetState(PetMood.Chill, PetUrgencyLevel.Normal); Rebuild(ThemeCatalog.Get(cfg.theme)); });
            AddActionChip(petPreviewWrap, p, "≤ 1 tiếng", curPrev == PetMood.Alert && curUrg == PetUrgencyLevel.Under1Hour, delegate { _controller.SetPreviewPetState(PetMood.Alert, PetUrgencyLevel.Under1Hour); Rebuild(ThemeCatalog.Get(cfg.theme)); });
            AddActionChip(petPreviewWrap, p, "≤ 30 phút", curPrev == PetMood.Alert && curUrg == PetUrgencyLevel.Under30Min, delegate { _controller.SetPreviewPetState(PetMood.Alert, PetUrgencyLevel.Under30Min); Rebuild(ThemeCatalog.Get(cfg.theme)); });
            AddActionChip(petPreviewWrap, p, "≤ 15 phút", curPrev == PetMood.Alert && curUrg == PetUrgencyLevel.Under15Min, delegate { _controller.SetPreviewPetState(PetMood.Alert, PetUrgencyLevel.Under15Min); Rebuild(ThemeCatalog.Get(cfg.theme)); });
            AddActionChip(petPreviewWrap, p, "Hoàn thành", curPrev == PetMood.Celebrate, delegate { _controller.SetPreviewPetState(PetMood.Celebrate, PetUrgencyLevel.Normal); Rebuild(ThemeCatalog.Get(cfg.theme)); });
            AddActionChip(petPreviewWrap, p, "Tự động", !curPrev.HasValue, delegate { _controller.SetPreviewPetState(null, null); Rebuild(ThemeCatalog.Get(cfg.theme)); });
            testBox.Children.Add(petPreviewWrap);

            testBox.Children.Add(new TextBlock
            {
                Text = "Thử thông báo các trạng thái:",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Margin = new Thickness(0, 2, 0, 6)
            });

            var notiWrap = new WrapPanel();
            AddActionChip(notiWrap, p, "Nhắc trước", false, delegate { _controller.TestNotification("upcoming"); });
            AddActionChip(notiWrap, p, "Sắp hết (15p)", false, delegate { _controller.TestNotification("soon"); });
            AddActionChip(notiWrap, p, "Đúng giờ", false, delegate { _controller.TestNotification("due"); });
            AddActionChip(notiWrap, p, "Quá hạn", false, delegate { _controller.TestNotification("overdue"); });
            AddActionChip(notiWrap, p, "Thử tất cả (4)", true, delegate { _controller.TestNotification("all"); });
            testBox.Children.Add(notiWrap);
            Children.Add(testBox);

            // 5. HE THONG
            AddSectionHeader(p, "Hệ thống", true);
            AddRow(p, "Ghim bảng", MakeChoiceChips(p,
                new string[] { "Thường", "Nổi", "Desktop" },
                new string[] { "normal", "topmost", "desktop" },
                cfg.widgetPinMode,
                delegate (string v) { cfg.widgetPinMode = v; _controller.ApplyConfigChanged(); }));

            AddRow(p, "Tự dính cạnh màn hình",
                UiControls.CreateMaterialSwitch(cfg.snapToEdge, p, delegate (bool v)
                {
                    cfg.snapToEdge = v;
                    _controller.SaveConfig();
                }));

            AddRow(p, "Khởi động cùng Windows",
                UiControls.CreateMaterialSwitch(Win32Service.IsAutoStartEnabled(), p, delegate (bool v)
                {
                    _controller.SetAutoStart(v);
                }));
        }

        private void BuildPetSelectorAndManager(ThemePalette p, AppConfig cfg)
        {
            var box = new StackPanel { Margin = new Thickness(18, 2, 18, 6) };
            box.Children.Add(new TextBlock
            {
                Text = "Chọn Pet (mặc định hoặc GIF tùy chỉnh)",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Margin = new Thickness(0, 0, 0, 6)
            });

            var wrap = new WrapPanel();
            AddActionChip(wrap, p, "Mèo", cfg.petStyle == "cat", delegate { _controller.SetPetStyle("cat"); });
            AddActionChip(wrap, p, "Cú", cfg.petStyle == "owl", delegate { _controller.SetPetStyle("owl"); });
            AddActionChip(wrap, p, "Tối giản", cfg.petStyle == "minimal", delegate { _controller.SetPetStyle("minimal"); });

            if (cfg.customPets != null)
            {
                for (int i = 0; i < cfg.customPets.Count; i++)
                {
                    var cp = cfg.customPets[i];
                    if (cp == null) continue;
                    string key = "custom:" + cp.id;
                    AddActionChip(wrap, p, cp.name + " (GIF)", cfg.petStyle == key, delegate { _controller.SetPetStyle(key); });
                }
            }

            // "+ Thêm Pet GIF" button
            var btnAddGif = UiControls.CreateButton("+ Thêm Pet GIF", "Transparent", p.SurfaceHover, p.Primary, 14, new Thickness(10, 4, 10, 4), 11.5);
            btnAddGif.BorderBrush = ThemeCatalog.Brush(p.Primary);
            btnAddGif.BorderThickness = new Thickness(1);
            btnAddGif.FontWeight = FontWeights.Medium;
            btnAddGif.Margin = new Thickness(0, 0, 6, 6);
            btnAddGif.Click += delegate
            {
                OpenPetEditor(null);
                Rebuild(ThemeCatalog.Get(cfg.theme));
            };
            wrap.Children.Add(btnAddGif);
            box.Children.Add(wrap);

            // Quick Edit / Delete bar when a Custom GIF Pet is currently selected
            var activeCustom = cfg.FindCustomPet(cfg.petStyle);
            if (activeCustom != null && !_petEditorOpen)
            {
                var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4), VerticalAlignment = VerticalAlignment.Center };
                bar.Children.Add(new TextBlock
                {
                    Text = "Pet GIF đang chọn: " + activeCustom.name,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.5,
                    Foreground = ThemeCatalog.Brush(p.TextSecondary),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                });

                var btnEdit = UiControls.CreateButton("Chỉnh sửa", "Transparent", p.SurfaceHover, p.Primary, 12, new Thickness(8, 3, 8, 3), 11.5);
                btnEdit.FontWeight = FontWeights.Medium;
                btnEdit.Click += delegate
                {
                    OpenPetEditor(activeCustom);
                    Rebuild(ThemeCatalog.Get(cfg.theme));
                };
                bar.Children.Add(btnEdit);

                var btnDel = UiControls.CreateButton("Xóa", "Transparent", p.DangerContainer, p.Danger, 12, new Thickness(8, 3, 8, 3), 11.5);
                btnDel.FontWeight = FontWeights.Medium;
                btnDel.Margin = new Thickness(2, 0, 0, 0);
                btnDel.Click += delegate
                {
                    _controller.DeleteCustomPet(activeCustom.id);
                    Rebuild(ThemeCatalog.Get(cfg.theme));
                };
                bar.Children.Add(btnDel);
                box.Children.Add(bar);
            }

            // Inline Add / Edit Custom GIF Pet form
            if (_petEditorOpen)
                box.Children.Add(BuildCustomPetEditorCard(p, cfg));

            Children.Add(box);
        }

        private void OpenPetEditor(CustomPetProfile existing)
        {
            _petEditorOpen = true;
            _editErr = "";
            if (existing == null)
            {
                _editPetId = null;
                _editPetName = "";
                _editGifNormal = "";
                _editGifAlert = "";
                _editGif30m = "";
                _editGif15m = "";
                _editSpeed = 1.0;
                _editFlipX = false;
            }
            else
            {
                _editPetId = existing.id;
                _editPetName = existing.name ?? "";
                _editGifNormal = existing.gifNormal ?? "";
                _editGifAlert = existing.gifAlert ?? "";
                _editGif30m = existing.gif30m ?? "";
                _editGif15m = existing.gif15m ?? "";
                _editSpeed = existing.speed > 0 ? existing.speed : 1.0;
                _editFlipX = existing.flipX;
            }
        }

        private Border BuildCustomPetEditorCard(ThemePalette p, AppConfig cfg)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = _editPetId == null ? "Thêm Pet GIF mới" : "Chỉnh sửa Pet GIF",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(p.TextPrimary),
                Margin = new Thickness(0, 0, 0, 8)
            });

            // Name input
            var txtName = new TextBox
            {
                Height = 32,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12.5,
                Text = _editPetName
            };
            txtName.TextChanged += delegate { _editPetName = txtName.Text; };
            sp.Children.Add(UiControls.CreateRoundedTextBox(txtName, "Tên Pet (VD: Mèo nhảy, Capybara)...", p, new Thickness(0, 0, 0, 8)));

            // 4-level GIF pickers: >1h (required), <=1h, <=30m, <=15m (all optional with smart fallback)
            sp.Children.Add(BuildGifPickerRow(p, "Còn > 1 tiếng (chính):", _editGifNormal, false,
                delegate
                {
                    string picked = PickGifFileDialog();
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _editGifNormal = picked;
                        if (string.IsNullOrWhiteSpace(_editPetName))
                            _editPetName = Path.GetFileNameWithoutExtension(picked);
                        _editErr = "";
                        Rebuild(ThemeCatalog.Get(cfg.theme));
                    }
                },
                null));

            sp.Children.Add(BuildGifPickerRow(p, "Còn ≤ 1 tiếng (tùy chọn):", _editGifAlert, true,
                delegate
                {
                    string picked = PickGifFileDialog();
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _editGifAlert = picked;
                        Rebuild(ThemeCatalog.Get(cfg.theme));
                    }
                },
                delegate { _editGifAlert = ""; Rebuild(ThemeCatalog.Get(cfg.theme)); }));

            sp.Children.Add(BuildGifPickerRow(p, "Còn ≤ 30 phút (tùy chọn):", _editGif30m, true,
                delegate
                {
                    string picked = PickGifFileDialog();
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _editGif30m = picked;
                        Rebuild(ThemeCatalog.Get(cfg.theme));
                    }
                },
                delegate { _editGif30m = ""; Rebuild(ThemeCatalog.Get(cfg.theme)); }));

            sp.Children.Add(BuildGifPickerRow(p, "Còn ≤ 15 phút / Quá hạn (tùy chọn):", _editGif15m, true,
                delegate
                {
                    string picked = PickGifFileDialog();
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _editGif15m = picked;
                        Rebuild(ThemeCatalog.Get(cfg.theme));
                    }
                },
                delegate { _editGif15m = ""; Rebuild(ThemeCatalog.Get(cfg.theme)); }));

            // Playback speed selector
            string spdKey = _editSpeed < 0.85 ? "slow" : (_editSpeed > 1.2 ? "fast" : "norm");
            var spdRow = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            spdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            spdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            spdRow.Children.Add(new TextBlock
            {
                Text = "Tốc độ chạy GIF",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });
            var spdChips = MakeChoiceChips(p,
                new string[] { "Chậm", "Chuẩn", "Nhanh" },
                new string[] { "slow", "norm", "fast" },
                spdKey,
                delegate (string v)
                {
                    _editSpeed = v == "slow" ? 0.7 : (v == "fast" ? 1.4 : 1.0);
                    Rebuild(ThemeCatalog.Get(cfg.theme));
                });
            Grid.SetColumn(spdChips, 1);
            spdRow.Children.Add(spdChips);
            sp.Children.Add(spdRow);

            // Flip horizontal switch
            var flipRow = new Grid { Margin = new Thickness(0, 2, 0, 8) };
            flipRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            flipRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            flipRow.Children.Add(new TextBlock
            {
                Text = "Lật ngang (trái / phải)",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });
            var flipSw = UiControls.CreateMaterialSwitch(_editFlipX, p, delegate (bool v) { _editFlipX = v; });
            Grid.SetColumn(flipSw, 1);
            flipRow.Children.Add(flipSw);
            sp.Children.Add(flipRow);

            if (!string.IsNullOrEmpty(_editErr))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = _editErr,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.5,
                    Foreground = ThemeCatalog.Brush(p.Danger),
                    Margin = new Thickness(0, 0, 0, 6)
                });
            }

            // Action buttons
            var btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (_editPetId != null)
            {
                var btnDel = UiControls.CreateButton("Xóa Pet", "Transparent", p.DangerContainer, p.Danger, 14, new Thickness(10, 5, 10, 5), 11.5);
                btnDel.FontWeight = FontWeights.Medium;
                btnDel.HorizontalAlignment = HorizontalAlignment.Left;
                btnDel.Click += delegate
                {
                    string delId = _editPetId;
                    _petEditorOpen = false;
                    _controller.DeleteCustomPet(delId);
                    Rebuild(ThemeCatalog.Get(cfg.theme));
                };
                Grid.SetColumn(btnDel, 0);
                btnRow.Children.Add(btnDel);
            }

            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var btnCancel = UiControls.CreateButton("Hủy", "Transparent", p.SurfaceHover, p.TextSecondary, 14, new Thickness(12, 5, 12, 5), 12);
            btnCancel.FontWeight = FontWeights.Medium;
            btnCancel.Margin = new Thickness(0, 0, 4, 0);
            btnCancel.Click += delegate { _petEditorOpen = false; Rebuild(ThemeCatalog.Get(cfg.theme)); };
            rightBtns.Children.Add(btnCancel);

            var btnSave = UiControls.CreateButton("Lưu & Dùng", p.Primary, p.PrimaryHover, p.OnPrimary, 14, new Thickness(14, 5, 14, 5), 12);
            btnSave.FontWeight = FontWeights.Medium;
            btnSave.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(_editGifNormal))
                {
                    _editErr = "Vui lòng chọn ít nhất 1 file GIF chính.";
                    Rebuild(ThemeCatalog.Get(cfg.theme));
                    return;
                }

                string storedNormal = _editGifNormal;
                if (Path.IsPathRooted(storedNormal) && File.Exists(storedNormal))
                    storedNormal = GifPetService.ImportGifFile(storedNormal);

                string storedAlert = _editGifAlert;
                if (!string.IsNullOrWhiteSpace(storedAlert) && Path.IsPathRooted(storedAlert) && File.Exists(storedAlert))
                    storedAlert = GifPetService.ImportGifFile(storedAlert);

                string stored30m = _editGif30m;
                if (!string.IsNullOrWhiteSpace(stored30m) && Path.IsPathRooted(stored30m) && File.Exists(stored30m))
                    stored30m = GifPetService.ImportGifFile(stored30m);

                string stored15m = _editGif15m;
                if (!string.IsNullOrWhiteSpace(stored15m) && Path.IsPathRooted(stored15m) && File.Exists(stored15m))
                    stored15m = GifPetService.ImportGifFile(stored15m);

                var profile = new CustomPetProfile
                {
                    id = _editPetId ?? Guid.NewGuid().ToString("N").Substring(0, 8),
                    name = string.IsNullOrWhiteSpace(_editPetName) ? "Pet GIF" : _editPetName.Trim(),
                    gifNormal = storedNormal,
                    gifAlert = storedAlert ?? "",
                    gif30m = stored30m ?? "",
                    gif15m = stored15m ?? "",
                    speed = _editSpeed,
                    flipX = _editFlipX
                };

                _petEditorOpen = false;
                _controller.SaveCustomPet(profile, true);
                Rebuild(ThemeCatalog.Get(cfg.theme));
            };
            rightBtns.Children.Add(btnSave);
            Grid.SetColumn(rightBtns, 1);
            btnRow.Children.Add(rightBtns);
            sp.Children.Add(btnRow);

            return new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = ThemeCatalog.Brush(p.SurfaceVariant),
                BorderBrush = ThemeCatalog.Brush(p.Outline),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 4, 0, 6),
                Child = sp
            };
        }

        private Grid BuildGifPickerRow(ThemePalette p, string label, string currentFile, bool allowClear, Action onPick, Action onClear)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            left.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.5,
                Foreground = ThemeCatalog.Brush(p.TextPrimary)
            });
            string displayFile = string.IsNullOrWhiteSpace(currentFile) ? "Chưa chọn file" : Path.GetFileName(currentFile);
            left.Children.Add(new TextBlock
            {
                Text = displayFile,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 10.8,
                Foreground = ThemeCatalog.Brush(string.IsNullOrWhiteSpace(currentFile) ? p.TextMuted : p.Primary),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var btnBrowse = UiControls.CreateButton("Chọn GIF...", p.Surface, p.SurfaceHover, p.TextPrimary, 14, new Thickness(9, 4, 9, 4), 11);
            btnBrowse.BorderBrush = ThemeCatalog.Brush(p.Outline);
            btnBrowse.BorderThickness = new Thickness(1);
            btnBrowse.Click += delegate { if (onPick != null) onPick(); };
            right.Children.Add(btnBrowse);

            if (allowClear && !string.IsNullOrWhiteSpace(currentFile) && onClear != null)
            {
                var btnClr = UiControls.CreateButton("Bỏ", "Transparent", p.SurfaceHover, p.TextSecondary, 12, new Thickness(6, 4, 6, 4), 11);
                btnClr.Margin = new Thickness(2, 0, 0, 0);
                btnClr.Click += delegate { onClear(); };
                right.Children.Add(btnClr);
            }
            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            return g;
        }

        private static string PickGifFileDialog()
        {
            var dlg = new OpenFileDialog
            {
                Title = "Chọn ảnh động GIF làm Pet",
                Filter = "Ảnh động GIF (*.gif)|*.gif|Ảnh tĩnh (*.png;*.jpg;*.webp)|*.png;*.jpg;*.webp|Tất cả (*.*)|*.*",
                CheckFileExists = true
            };
            bool? ok = dlg.ShowDialog();
            return ok == true ? dlg.FileName : null;
        }

        private void AddSectionHeader(ThemePalette p, string title, bool topDivider)
        {
            if (topDivider)
            {
                Children.Add(new Border
                {
                    Height = 1,
                    Background = ThemeCatalog.Brush(p.OutlineSubtle),
                    Margin = new Thickness(0, 8, 0, 8)
                });
            }
            Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(p.Primary),
                Margin = new Thickness(18, 4, 18, 6)
            });
        }

        private void AddRow(ThemePalette p, string label, UIElement rightControl)
        {
            var g = new Grid { Margin = new Thickness(18, 6, 18, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tb = new TextBlock
            {
                Text = label,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 13,
                Foreground = ThemeCatalog.Brush(p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(tb, 0);
            g.Children.Add(tb);

            Grid.SetColumn(rightControl, 1);
            g.Children.Add(rightControl);
            Children.Add(g);
        }

        private StackPanel MakeChoiceChips(ThemePalette p, string[] labels, string[] values, string selected, Action<string> onSelect)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Length; i++)
            {
                string val = values[i];
                bool sel = val == selected;
                var b = UiControls.CreateButton(
                    labels[i],
                    sel ? p.PrimaryContainer : "Transparent",
                    p.SurfaceHover,
                    sel ? p.OnPrimaryContainer : p.TextSecondary,
                    14, new Thickness(10, 4, 10, 4), 11.5);
                b.BorderBrush = ThemeCatalog.Brush(sel ? p.PrimaryContainer : p.Outline);
                b.BorderThickness = new Thickness(1);
                b.FontWeight = sel ? FontWeights.Medium : FontWeights.Normal;
                b.Margin = new Thickness(i == 0 ? 0 : 4, 0, 0, 0);
                b.Click += delegate { onSelect(val); };
                sp.Children.Add(b);
            }
            return sp;
        }

        private void AddActionChip(WrapPanel wrap, ThemePalette p, string label, bool highlighted, Action onClick)
        {
            var b = UiControls.CreateButton(
                label,
                highlighted ? p.PrimaryContainer : "Transparent",
                p.SurfaceHover,
                highlighted ? p.OnPrimaryContainer : p.TextSecondary,
                14, new Thickness(10, 4, 10, 4), 11.5);
            b.BorderBrush = ThemeCatalog.Brush(highlighted ? p.PrimaryContainer : p.Outline);
            b.BorderThickness = new Thickness(1);
            b.FontWeight = highlighted ? FontWeights.Medium : FontWeights.Normal;
            b.Margin = new Thickness(0, 0, 6, 6);
            b.Click += delegate { if (onClick != null) onClick(); };
            wrap.Children.Add(b);
        }
    }
}
