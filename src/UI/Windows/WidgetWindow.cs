using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeadlineWidget.App;
using DeadlineWidget.Models;
using DeadlineWidget.Services;
using DeadlineWidget.UI.Pet;
using DeadlineWidget.UI.Theme;

namespace DeadlineWidget.UI.Windows
{
    public class WidgetWindow : Window
    {
        private readonly AppController _controller;

        private Border _outerBorder;
        private Grid _headerGrid;
        private TextBlock _titleText;
        private StackPanel _headerIcons;

        private Border _helpBanner;
        private Grid _listContainer;
        private ScrollViewer _settingsScroll;
        private SettingsPanel _settingsPanel;

        private Border _tabDivider;
        private StackPanel _tabsRow;
        private Button _sortBtn;
        private Border _filterBarBorder;
        private StackPanel _filterBarStack;
        private Border _searchBoxWrap;
        private TextBox _txtSearch;
        private Button _btnClearSearch;
        private WrapPanel _tagFilterRow;
        private Border _activeFilterBanner;
        private Border _addTriggerRow;
        private Border _formBorder;
        private TextBlock _formHeading;
        private TextBox _txtTitle;
        private DatePicker _dpDate;
        private TextBox _txtTime;
        private TextBox _txtTag;
        private WrapPanel _savedTagsRow;
        private WrapPanel _tagColorRow;
        private TextBox _txtNote;
        private TextBlock _subTaskSectionLbl;
        private TextBox _txtNewSubTask;
        private StackPanel _formSubTasksPanel;
        private StackPanel _priorityRow;
        private TextBlock _txtErr;
        private Button _btnSaveForm;
        private string _formTagColor = "";
        private List<SubTaskItem> _formSubTasks = new List<SubTaskItem>();

        private StackPanel _listPanel;
        private Border _undoBar;
        private Border _focusBar;
        private TextBlock _focusTimeText;
        private Border _footerDivider;
        private Grid _footerRow;
        private PetCanvas _footerPet;
        private TextBlock _footerText;
        private TextBlock _footerAction;

        private string _activeFilter = "active"; // "active", "today", "done"
        private bool _searchVisible = false;
        private string _searchQuery = "";
        private string _selectedTagFilter = null;
        private readonly HashSet<string> _expandedSubTasks = new HashSet<string>();
        private bool _inSettings = false;
        private bool _showHelp = false;
        private string _editingId = null;
        private int _formPriority = 0;
        private string _appliedScrollTheme = null;
        private bool _builtOnce = false;
        private string _lastListRenderKey = null;

        public WidgetWindow(AppController controller)
        {
            _controller = controller;

            Title = "Deadlines";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = controller.Config.widgetPinMode != "desktop";
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.Manual;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            TryLoadWindowIcon();
            BuildSkeleton();
            ApplySavedPosition();

            SourceInitialized += delegate
            {
                Win32Service.ApplyPinMode(this, _controller.Config.widgetPinMode);
                Win32Service.ClampAndSnapWindow(this, false, 10);
            };

            // Auto-clamp whenever window grows taller (e.g. opening Add Form / Settings) so it never overflows off-screen
            SizeChanged += delegate
            {
                if (IsVisible)
                    Win32Service.ClampAndSnapWindow(this, false, 10);
            };

            Closing += delegate (object s, CancelEventArgs e)
            {
                if (!_controller.IsShuttingDown)
                {
                    e.Cancel = true;
                    _controller.HideAll();
                }
            };

            Deactivated += delegate
            {
                if (IsVisible && _controller.Config.widgetPinMode == "desktop")
                    Win32Service.SendToBottom(this);
            };

            PreviewKeyDown += delegate (object s, KeyEventArgs ke)
            {
                if (ke.Key == Key.Z && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    if (!(Keyboard.FocusedElement is TextBox) && _controller.HasPendingUndo)
                    {
                        _controller.PerformUndo();
                        ke.Handled = true;
                    }
                }
            };

            _controller.UndoStateChanged += delegate { RefreshUndoBar(); };
        }

        private void BuildSkeleton()
        {
            _outerBorder = new Border
            {
                Width = 400,
                Margin = new Thickness(6),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1)
            };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Optional Help
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Body
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Optional Undo Snackbar
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Optional Pomodoro Focus Bar
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer divider
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Footer

            // --- HEADER (Clean Google Tasks App Bar, full-width easy drag zone) ---
            _headerGrid = new Grid
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(0),
                Cursor = Cursors.SizeAll
            };
            _headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleWrap = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(18, 13, 8, 7),
                Background = Brushes.Transparent
            };
            _titleText = new TextBlock
            {
                Text = "Deadlines",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 17,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleWrap.Children.Add(_titleText);
            Grid.SetColumn(titleWrap, 0);
            _headerGrid.Children.Add(titleWrap);

            _headerIcons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 8, 10, 4),
                Cursor = Cursors.Arrow
            };
            Grid.SetColumn(_headerIcons, 1);
            _headerGrid.Children.Add(_headerIcons);

            _headerGrid.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Left && !IsInsideButton(e.OriginalSource as DependencyObject))
                {
                    try
                    {
                        DragMove();
                        Win32Service.ClampAndSnapWindow(this, _controller.Config.snapToEdge, 10);
                        _controller.Config.left = Left;
                        _controller.Config.top = Top;
                        _controller.SaveConfig();
                    }
                    catch { }
                }
            };

            Grid.SetRow(_headerGrid, 0);
            root.Children.Add(_headerGrid);

            // --- INLINE QUICK HELP ---
            _helpBanner = new Border
            {
                Padding = new Thickness(18, 10, 18, 10),
                BorderThickness = new Thickness(0, 1, 0, 1),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_helpBanner, 1);
            root.Children.Add(_helpBanner);

            // --- LIST BODY ---
            _listContainer = new Grid();
            _listContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Material underline tabs
            _listContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search & Tag filter bar
            _listContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Inline "+ Thêm deadline" row
            _listContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Collapsible Form
            _listContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Flat Task List

            // Tabs bar
            var tabBarHost = new Grid { Margin = new Thickness(14, 0, 10, 0) };
            tabBarHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tabBarHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _tabsRow = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(_tabsRow, 0);
            tabBarHost.Children.Add(_tabsRow);

            _sortBtn = new Button();
            Grid.SetColumn(_sortBtn, 1);
            tabBarHost.Children.Add(_sortBtn);

            _tabDivider = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = tabBarHost
            };
            Grid.SetRow(_tabDivider, 0);
            _listContainer.Children.Add(_tabDivider);

            // Search & Tag filter container (compact, auto-collapses when nothing to show)
            _filterBarStack = new StackPanel();
            _filterBarBorder = new Border
            {
                Padding = new Thickness(14, 8, 14, 6),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Visibility = Visibility.Collapsed,
                Child = _filterBarStack
            };
            BuildSearchControls(ThemeCatalog.Get(_controller.Config.theme));
            Grid.SetRow(_filterBarBorder, 1);
            _listContainer.Children.Add(_filterBarBorder);

            // Google Tasks-style inline "Add a task" row
            _addTriggerRow = new Border
            {
                Padding = new Thickness(18, 11, 18, 11),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            _addTriggerRow.MouseLeftButtonUp += delegate
            {
                if (_formBorder.Visibility == Visibility.Visible && _editingId == null)
                    _formBorder.Visibility = Visibility.Collapsed;
                else
                    ShowFormWithItem(null);
            };
            Grid.SetRow(_addTriggerRow, 2);
            _listContainer.Children.Add(_addTriggerRow);

            // Clean flat inline Add/Edit form
            _formBorder = new Border
            {
                Padding = new Thickness(18, 12, 18, 12),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_formBorder, 3);
            _listContainer.Children.Add(_formBorder);

            // Flat scrollable list
            _listPanel = new StackPanel { Margin = new Thickness(12, 10, 12, 8) };
            var listScroll = new ScrollViewer
            {
                MaxHeight = 420,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _listPanel
            };
            Grid.SetRow(listScroll, 4);
            _listContainer.Children.Add(listScroll);

            Grid.SetRow(_listContainer, 2);
            root.Children.Add(_listContainer);

            // --- SETTINGS BODY (Lazy-created only when Settings is opened) ---
            _settingsScroll = new ScrollViewer
            {
                MaxHeight = 440,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_settingsScroll, 2);
            root.Children.Add(_settingsScroll);

            // --- UNDO SNACKBAR (Google Material 3 inverse bar) ---
            _undoBar = new Border
            {
                Margin = new Thickness(12, 4, 12, 6),
                Padding = new Thickness(12, 7, 8, 7),
                CornerRadius = new CornerRadius(8),
                Visibility = Visibility.Collapsed
            };
            _undoBar.MouseEnter += delegate { _controller.PauseUndoTimer(true); };
            _undoBar.MouseLeave += delegate { _controller.PauseUndoTimer(false); };
            Grid.SetRow(_undoBar, 3);
            root.Children.Add(_undoBar);

            // --- POMODORO MINI FOCUS BAR (Directly above Footer) ---
            _focusBar = new Border
            {
                Padding = new Thickness(14, 8, 12, 8),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_focusBar, 4);
            root.Children.Add(_focusBar);

            // --- MINIMAL FOOTER ---
            _footerDivider = new Border { Height = 1 };
            Grid.SetRow(_footerDivider, 5);
            root.Children.Add(_footerDivider);

            _footerRow = new Grid
            {
                Background = Brushes.Transparent,
                Margin = new Thickness(14, 7, 16, 8),
                Cursor = Cursors.Hand
            };
            _footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _footerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _footerPet = new PetCanvas(true);
            var petMini = new Viewbox { Width = 26, Height = 26, Child = _footerPet, Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetColumn(petMini, 0);
            _footerRow.Children.Add(petMini);

            _footerText = new TextBlock
            {
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_footerText, 1);
            _footerRow.Children.Add(_footerText);

            _footerAction = new TextBlock
            {
                Text = "Thu gọn Pet",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_footerAction, 2);
            _footerRow.Children.Add(_footerAction);

            _footerRow.MouseLeftButtonUp += delegate { _controller.ShowPetMode(); };

            Grid.SetRow(_footerRow, 6);
            root.Children.Add(_footerRow);

            _outerBorder.Child = root;
            Content = _outerBorder;
        }

        private void TryLoadWindowIcon()
        {
            try
            {
                string asmDir = Path.GetDirectoryName(typeof(WidgetWindow).Assembly.Location);
                string icoPath = Path.Combine(asmDir ?? AppDomain.CurrentDomain.BaseDirectory, "assets", "app.ico");
                if (File.Exists(icoPath))
                {
                    var dec = new IconBitmapDecoder(new Uri(icoPath, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    BitmapFrame best = null;
                    for (int i = 0; i < dec.Frames.Count; i++)
                    {
                        var f = dec.Frames[i];
                        if (f.PixelWidth == 32) { best = f; break; }
                        if (best == null || f.PixelWidth < best.PixelWidth) best = f;
                    }
                    if (best != null)
                    {
                        if (best.CanFreeze) best.Freeze();
                        Icon = best;
                    }
                }
            }
            catch { }
        }

        private static bool IsInsideButton(DependencyObject obj)
        {
            while (obj != null)
            {
                if (obj is ButtonBase) return true;
                obj = VisualTreeHelper.GetParent(obj);
            }
            return false;
        }

        private double EstimateWindowWidth()
        {
            if (ActualWidth > 10 && !double.IsNaN(ActualWidth)) return ActualWidth;
            double sc = _controller.Config.windowScale;
            if (sc < 0.80 || sc > 1.30) sc = 1.0;
            return Math.Round(412.0 * sc);
        }

        private double EstimateWindowHeight()
        {
            if (ActualHeight > 10 && !double.IsNaN(ActualHeight)) return ActualHeight;
            if (_outerBorder != null)
            {
                _outerBorder.Measure(new Size(1000, 1200));
                if (_outerBorder.DesiredSize.Height > 40)
                    return Math.Ceiling(_outerBorder.DesiredSize.Height);
            }
            double sc = _controller.Config.windowScale;
            if (sc < 0.80 || sc > 1.30) sc = 1.0;
            return Math.Round(440.0 * sc);
        }

        public void ApplySavedPosition()
        {
            Rect wa = SystemParameters.WorkArea;
            double estW = EstimateWindowWidth();
            if (_controller.Config.left > wa.Left && _controller.Config.left < wa.Right - 80 &&
                _controller.Config.top > wa.Top && _controller.Config.top < wa.Bottom - 80)
            {
                Left = _controller.Config.left;
                Top = _controller.Config.top;
            }
            else
            {
                Left = Math.Max(wa.Left + 10, wa.Right - estW - 16);
                Top = wa.Top + 28;
            }
        }

        // Opens Widget right at the Pet's position and strictly clamps inside the monitor's usable work area
        public void PositionAtPet(Rect petRect)
        {
            double winW = EstimateWindowWidth();
            double winH = EstimateWindowHeight();
            double petCx = petRect.Left + petRect.Width / 2.0;
            double petCy = petRect.Top + petRect.Height / 2.0;

            Rect wa = Win32Service.GetWorkAreaForPoint(petCx, petCy, this);
            const double margin = 10.0;

            // Anchor directly centered on the Pet's exact position (so Widget opens right where you clicked!)
            double targetLeft = petCx - winW / 2.0;
            double targetTop = petCy - winH / 2.0;

            // Strictly clamp all 4 edges inside the usable monitor work area (never overflows off-screen!)
            double minLeft = wa.Left + margin;
            double maxLeft = Math.Max(minLeft, wa.Right - winW - margin);
            double minTop = wa.Top + margin;
            double maxTop = Math.Max(minTop, wa.Bottom - winH - margin);

            if (targetLeft < minLeft) targetLeft = minLeft;
            if (targetLeft > maxLeft) targetLeft = maxLeft;
            if (targetTop < minTop) targetTop = minTop;
            if (targetTop > maxTop) targetTop = maxTop;

            Left = Math.Round(targetLeft);
            Top = Math.Round(targetTop);
            _controller.Config.left = Left;
            _controller.Config.top = Top;
        }

        public Rect GetCurrentRect()
        {
            return new Rect(Left, Top, EstimateWindowWidth(), EstimateWindowHeight());
        }

        public void OpenAddForm()
        {
            _inSettings = false;
            _editingId = null;
            _formPriority = 0;
            RebuildView();
            ShowFormWithItem(null);
        }

        public void OpenSettingsView()
        {
            _inSettings = true;
            _formBorder.Visibility = Visibility.Collapsed;
            RebuildView();
        }

        public void EnsureReadyForShow()
        {
            if (!_builtOnce)
            {
                RebuildView();
                return;
            }
            RefreshListOnly();
        }

        public void ApplyWindowScale(double scale)
        {
            if (scale < 0.80) scale = 0.80;
            if (scale > 1.30) scale = 1.30;
            if (Math.Abs(scale - 1.0) < 0.005)
                _outerBorder.LayoutTransform = Transform.Identity;
            else
                _outerBorder.LayoutTransform = new ScaleTransform(scale, scale);

            if (IsVisible)
                Win32Service.ClampAndSnapWindow(this, false, 10);
        }

        public void RebuildView()
        {
            _builtOnce = true;
            var cfg = _controller.Config;
            var p = ThemeCatalog.Get(cfg.theme);

            Opacity = cfg.opacity;
            ApplyWindowScale(cfg.windowScale);
            _outerBorder.Background = ThemeCatalog.Brush(p.Surface);
            _outerBorder.BorderBrush = ThemeCatalog.Brush(p.Outline);
            _titleText.Foreground = ThemeCatalog.Brush(p.TextPrimary);
            _titleText.Text = _inSettings ? "Cài đặt" : "Deadlines";

            if (_appliedScrollTheme != cfg.theme)
            {
                _appliedScrollTheme = cfg.theme;
                Resources[typeof(ScrollBar)] = UiControls.CreateSlimScrollBarStyle(p);
            }

            Win32Service.ApplyPinMode(this, cfg.widgetPinMode);

            // Clean transparent Google Material icon buttons
            _headerIcons.Children.Clear();
            if (_inSettings)
            {
                var btnBack = UiControls.CreateIconButton(UiControls.IconBack, p.TextSecondary, p.SurfaceHover, 32, "Quay lại danh sách");
                btnBack.Click += delegate { _inSettings = false; RebuildView(); };
                _headerIcons.Children.Add(btnBack);
            }
            else
            {
                bool searchActive = _searchVisible || !string.IsNullOrEmpty(_searchQuery);
                var btnSearch = UiControls.CreateIconButton(
                    UiControls.IconSearch,
                    searchActive ? p.Primary : p.TextSecondary,
                    p.SurfaceHover,
                    32,
                    "Tìm kiếm & lọc theo môn học");
                btnSearch.Click += delegate
                {
                    _searchVisible = !_searchVisible;
                    if (!_searchVisible && !string.IsNullOrEmpty(_searchQuery))
                    {
                        _searchQuery = "";
                        if (_txtSearch != null) _txtSearch.Text = "";
                    }
                    RebuildView();
                    if (_searchVisible && _txtSearch != null)
                    {
                        _txtSearch.Focus();
                        _txtSearch.SelectAll();
                    }
                };
                _headerIcons.Children.Add(btnSearch);

                var btnPet = UiControls.CreateIconButton(UiControls.IconMinimizePet, p.TextSecondary, p.SurfaceHover, 32, "Thu gọn thành Pet");
                btnPet.Click += delegate { _controller.ShowPetMode(); };
                _headerIcons.Children.Add(btnPet);

                var btnSet = UiControls.CreateIconButton(UiControls.IconSettings, p.TextSecondary, p.SurfaceHover, 32, "Cài đặt");
                btnSet.Click += delegate { _inSettings = true; _formBorder.Visibility = Visibility.Collapsed; RebuildView(); };
                _headerIcons.Children.Add(btnSet);
            }

            var btnHelp = UiControls.CreateIconButton(UiControls.IconHelp, _showHelp ? p.Primary : p.TextSecondary, p.SurfaceHover, 32, "Hướng dẫn nhanh");
            btnHelp.Click += delegate { _showHelp = !_showHelp; RebuildView(); };
            _headerIcons.Children.Add(btnHelp);

            var btnClose = UiControls.CreateIconButton(UiControls.IconClose, p.TextSecondary, p.SurfaceHover, 32, "Ẩn vào khay hệ thống");
            btnClose.Click += delegate { _controller.HideAll(); };
            _headerIcons.Children.Add(btnClose);

            RebuildHelpBanner(p);
            StyleAddTriggerRow(p);

            _listContainer.Visibility = _inSettings ? Visibility.Collapsed : Visibility.Visible;
            _settingsScroll.Visibility = _inSettings ? Visibility.Visible : Visibility.Collapsed;

            RefreshUndoBar();
            RefreshPomodoroBar(true);
            RefreshFooter(p);

            if (_inSettings)
            {
                if (_settingsPanel == null)
                {
                    _settingsPanel = new SettingsPanel(_controller,
                        delegate (double op) { Opacity = op; },
                        delegate (double sc) { ApplyWindowScale(sc); });
                    _settingsScroll.Content = _settingsPanel;
                }
                _settingsPanel.Rebuild(p);
            }
            else
            {
                _lastListRenderKey = null;
                BuildTabsBar(p);
                StyleSearchBar(p);
                // Lazy-load Add/Edit form (avoids loading heavy WPF DatePicker theme until user clicks "+ Thêm")
                if (_formBorder.Child != null && _formBorder.Visibility == Visibility.Visible)
                    StyleForm(p);
                RenderList(p);
            }
        }

        public void RefreshListOnly()
        {
            var cfg = _controller.Config;
            DateTime now = DateTime.Now;
            var pomo = _controller.Pomodoro;
            string key = string.Format("{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}|{10}|{11}|{12}|{13}|{14}",
                _controller.DataVersion,
                now.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture),
                _activeFilter,
                cfg.sortBy,
                cfg.theme,
                cfg.compactCards,
                _controller.ActivePreviewMood,
                _controller.ActivePreviewUrgency,
                cfg.labelColorMode,
                cfg.defaultTagColor,
                _searchVisible,
                _searchQuery ?? "",
                _selectedTagFilter ?? "",
                _expandedSubTasks.Count,
                pomo != null ? (pomo.State.ToString() + ":" + (pomo.ActiveDeadlineId ?? "")) : "");

            if (_lastListRenderKey == key)
                return;
            _lastListRenderKey = key;

            var p = ThemeCatalog.Get(cfg.theme);
            RefreshUndoBar();
            RefreshPomodoroBar(true);
            RefreshFooter(p);
            if (!_inSettings)
            {
                BuildTabsBar(p);
                StyleSearchBar(p);
                RenderList(p);
            }
        }

        private void StyleAddTriggerRow(ThemePalette p)
        {
            _addTriggerRow.Background = Brushes.Transparent;
            _addTriggerRow.BorderBrush = ThemeCatalog.Brush(p.OutlineSubtle);

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var plusIcon = UiControls.MakeVectorIcon(UiControls.IconPlus, p.Primary, 16, 1.9);
            row.Children.Add(plusIcon);
            row.Children.Add(new TextBlock
            {
                Text = "Thêm deadline",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(p.Primary),
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            _addTriggerRow.Child = row;

            var hoverBrush = ThemeCatalog.Brush(p.SurfaceHover);
            _addTriggerRow.MouseEnter += delegate { _addTriggerRow.Background = hoverBrush; };
            _addTriggerRow.MouseLeave += delegate { _addTriggerRow.Background = Brushes.Transparent; };
        }

        private void RebuildHelpBanner(ThemePalette p)
        {
            _helpBanner.Visibility = _showHelp ? Visibility.Visible : Visibility.Collapsed;
            if (!_showHelp) return;

            _helpBanner.Background = ThemeCatalog.Brush(p.SurfaceVariant);
            _helpBanner.BorderBrush = ThemeCatalog.Brush(p.OutlineSubtle);

            var sp = new StackPanel();
            string[] lines =
            {
                "• Kéo thanh tiêu đề trên cùng để di chuyển vị trí.",
                "• Bấm \"Thu gọn Pet\" bên dưới để thu nhỏ thành linh vật trên màn hình.",
                "• Khi ở dạng Pet: di chuột xem toàn bộ deadline hôm nay, nhấp để mở lại, kéo để di chuyển.",
                "• Bấm × để ẩn gọn xuống khay hệ thống (góc dưới phải màn hình)."
            };
            foreach (string l in lines)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = l,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.5,
                    Foreground = ThemeCatalog.Brush(p.TextSecondary),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 1.5, 0, 1.5)
                });
            }
            _helpBanner.Child = sp;
        }

        private void RefreshFooter(ThemePalette p)
        {
            DateTime now = DateTime.Now;
            DeadlineItem nearest;
            PetMood mood = _controller.GetEffectiveMood(now, out nearest);
            PetUrgencyLevel urgLevel = _controller.GetEffectiveUrgencyLevel(now);

            _footerDivider.Background = ThemeCatalog.Brush(p.OutlineSubtle);
            _footerPet.SetState(_controller.Config.petStyle, mood, _controller.Config.theme, _controller.Config.FindCustomPet(_controller.Config.petStyle), urgLevel);

            int todayCount = _controller.Deadlines.Count(x => !x.completed && x.GetDueDate().Date <= now.Date);
            if (mood == PetMood.Alert)
            {
                _footerText.Text = "Có deadline cần chú ý ngay";
                _footerText.Foreground = ThemeCatalog.Brush(p.Danger);
            }
            else if (todayCount > 0)
            {
                _footerText.Text = string.Format("Hôm nay có {0} deadline", todayCount);
                _footerText.Foreground = ThemeCatalog.Brush(p.TextSecondary);
            }
            else
            {
                _footerText.Text = "Không có hạn trong hôm nay";
                _footerText.Foreground = ThemeCatalog.Brush(p.TextMuted);
            }
            _footerAction.Foreground = ThemeCatalog.Brush(p.Primary);
        }

        private void BuildTabsBar(ThemePalette p)
        {
            DateTime now = DateTime.Now;
            var all = _controller.Deadlines;
            int cActive = all.Count(x => !x.completed);
            int cToday = all.Count(x => !x.completed && x.GetDueDate().Date <= now.Date);
            int cDone = all.Count(x => x.completed);

            _tabDivider.BorderBrush = ThemeCatalog.Brush(p.OutlineSubtle);
            _tabsRow.Children.Clear();

            AddUnderlineTab(p, "active", string.Format("Đang làm ({0})", cActive));
            AddUnderlineTab(p, "today", string.Format("Hôm nay ({0})", cToday));
            AddUnderlineTab(p, "done", string.Format("Đã xong ({0})", cDone));

            var tabHost = _tabsRow.Parent as Grid;
            if (tabHost != null)
            {
                tabHost.Children.Remove(_sortBtn);
                bool byPri = _controller.Config.sortBy == "priority";
                _sortBtn = UiControls.CreateIconButton(
                    UiControls.IconSort,
                    byPri ? p.Primary : p.TextSecondary,
                    p.SurfaceHover,
                    30,
                    byPri ? "Đang xếp theo ưu tiên (nhấp để đổi)" : "Đang xếp theo ngày hạn (nhấp để đổi)");
                _sortBtn.VerticalAlignment = VerticalAlignment.Center;
                _sortBtn.Click += delegate
                {
                    _controller.Config.sortBy = _controller.Config.sortBy == "due" ? "priority" : "due";
                    _controller.SaveConfig();
                    _lastListRenderKey = null;
                    RefreshListOnly();
                };
                Grid.SetColumn(_sortBtn, 1);
                tabHost.Children.Add(_sortBtn);
            }
        }

        private void AddUnderlineTab(ThemePalette p, string key, string label)
        {
            bool active = _activeFilter == key;
            var host = new Grid { Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 6, 0), Background = Brushes.Transparent };
            host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            host.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2.5) });

            var tb = new TextBlock
            {
                Text = label,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12.5,
                FontWeight = active ? FontWeights.Medium : FontWeights.Normal,
                Foreground = ThemeCatalog.Brush(active ? p.Primary : p.TextSecondary),
                Margin = new Thickness(6, 7, 6, 8)
            };
            Grid.SetRow(tb, 0);
            host.Children.Add(tb);

            var underline = new Border
            {
                Background = active ? ThemeCatalog.Brush(p.Primary) : Brushes.Transparent,
                CornerRadius = new CornerRadius(2, 2, 0, 0),
                Margin = new Thickness(4, 0, 4, 0)
            };
            Grid.SetRow(underline, 1);
            host.Children.Add(underline);

            host.MouseLeftButtonUp += delegate
            {
                _activeFilter = key;
                ValidateSelectedTagForCurrentTab();
                _lastListRenderKey = null;
                RefreshListOnly();
            };
            _tabsRow.Children.Add(host);
        }

        // --- SEARCH & TAG FILTER BAR ---
        private void BuildSearchControls(ThemePalette p)
        {
            _filterBarStack.Children.Clear();

            var searchGrid = new Grid();
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            searchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var searchIcon = UiControls.MakeVectorIcon(UiControls.IconSearch, p.TextMuted, 14, 1.6);
            var iconHost = new Border { Padding = new Thickness(9, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, Child = searchIcon };
            Grid.SetColumn(iconHost, 0);
            searchGrid.Children.Add(iconHost);

            _txtSearch = new TextBox
            {
                Height = 30,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(6, 0, 4, 0)
            };

            var searchInner = new Grid();
            searchInner.Children.Add(_txtSearch);
            var ph = new TextBlock
            {
                Text = "Tìm việc hoặc môn học...",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(p.TextMuted),
                Margin = new Thickness(7, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            searchInner.Children.Add(ph);
            Grid.SetColumn(searchInner, 1);
            searchGrid.Children.Add(searchInner);

            _btnClearSearch = UiControls.CreateIconButton(UiControls.IconClose, p.TextSecondary, p.SurfaceHover, 24, "Xóa từ khóa");
            _btnClearSearch.Margin = new Thickness(0, 0, 4, 0);
            _btnClearSearch.Visibility = Visibility.Collapsed;
            _btnClearSearch.Click += delegate
            {
                _txtSearch.Text = "";
                _txtSearch.Focus();
            };
            Grid.SetColumn(_btnClearSearch, 2);
            searchGrid.Children.Add(_btnClearSearch);

            _searchBoxWrap = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 6),
                Visibility = Visibility.Collapsed,
                Child = searchGrid
            };

            _txtSearch.GotKeyboardFocus += delegate
            {
                var tp = ThemeCatalog.Get(_controller.Config.theme);
                _searchBoxWrap.BorderBrush = ThemeCatalog.Brush(tp.Primary);
                _searchBoxWrap.BorderThickness = new Thickness(1.3);
            };
            _txtSearch.LostKeyboardFocus += delegate
            {
                var tp = ThemeCatalog.Get(_controller.Config.theme);
                _searchBoxWrap.BorderBrush = ThemeCatalog.Brush(tp.Outline);
                _searchBoxWrap.BorderThickness = new Thickness(1);
            };
            _txtSearch.KeyDown += delegate (object s, KeyEventArgs ke)
            {
                if (ke.Key == Key.Escape)
                {
                    if (!string.IsNullOrEmpty(_txtSearch.Text))
                        _txtSearch.Text = "";
                    else
                    {
                        _searchVisible = false;
                        RebuildView();
                    }
                    ke.Handled = true;
                }
            };
            _txtSearch.TextChanged += delegate
            {
                string q = (_txtSearch.Text ?? "").Trim();
                ph.Visibility = string.IsNullOrEmpty(_txtSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
                _btnClearSearch.Visibility = string.IsNullOrEmpty(_txtSearch.Text) ? Visibility.Collapsed : Visibility.Visible;
                if (_searchQuery != q)
                {
                    _searchQuery = q;
                    _lastListRenderKey = null;
                    RefreshListOnly();
                }
            };

            _filterBarStack.Children.Add(_searchBoxWrap);

            _tagFilterRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 2), VerticalAlignment = VerticalAlignment.Center };
            _filterBarStack.Children.Add(_tagFilterRow);

            _activeFilterBanner = new Border { Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed };
            _filterBarStack.Children.Add(_activeFilterBanner);
        }

        private void StyleSearchBar(ThemePalette p)
        {
            if (_filterBarBorder == null) return;
            _filterBarBorder.Background = ThemeCatalog.Brush(p.SurfaceVariant);
            _filterBarBorder.BorderBrush = ThemeCatalog.Brush(p.OutlineSubtle);

            _searchBoxWrap.Background = ThemeCatalog.Brush(p.Surface);
            if (!_txtSearch.IsKeyboardFocused)
                _searchBoxWrap.BorderBrush = ThemeCatalog.Brush(p.Outline);
            _txtSearch.Foreground = ThemeCatalog.Brush(p.TextPrimary);
            _txtSearch.CaretBrush = ThemeCatalog.Brush(p.Primary);
        }

        private List<DeadlineItem> GetItemsForCurrentTab(DateTime now)
        {
            IEnumerable<DeadlineItem> query = _controller.Deadlines;
            if (_activeFilter == "done")
                query = query.Where(x => x.completed);
            else if (_activeFilter == "today")
                query = query.Where(x => !x.completed && x.GetDueDate().Date <= now.Date);
            else
                query = query.Where(x => !x.completed);
            return query.ToList();
        }

        private void ValidateSelectedTagForCurrentTab()
        {
            if (string.IsNullOrEmpty(_selectedTagFilter)) return;
            var tabItems = GetItemsForCurrentTab(DateTime.Now);
            bool found = false;
            for (int i = 0; i < tabItems.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(tabItems[i].tag) &&
                    string.Equals(tabItems[i].tag.Trim(), _selectedTagFilter, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            if (!found)
                _selectedTagFilter = null;
        }

        private void RebuildFilterBar(ThemePalette p, List<DeadlineItem> tabItems)
        {
            if (_filterBarBorder == null) return;

            bool showSearchBox = _searchVisible || !string.IsNullOrEmpty(_searchQuery);
            _searchBoxWrap.Visibility = showSearchBox ? Visibility.Visible : Visibility.Collapsed;

            // Collect unique tags (preserving order & representative pastel color) in current tab
            var uniqueTags = new List<string>();
            var tagColors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < tabItems.Count; i++)
            {
                var d = tabItems[i];
                if (d == null || string.IsNullOrWhiteSpace(d.tag)) continue;
                string norm = d.tag.Trim();
                if (!tagColors.ContainsKey(norm))
                {
                    uniqueTags.Add(norm);
                    string col = !string.IsNullOrWhiteSpace(d.tagColor) ? d.tagColor : _controller.FindSavedTagColor(norm);
                    tagColors[norm] = col ?? "";
                }
            }

            // Show tag chips whenever >= 2 tags exist, OR a tag filter is active, OR search bar is open with >= 1 tag
            bool showTagChips = uniqueTags.Count >= 2
                || !string.IsNullOrEmpty(_selectedTagFilter)
                || (showSearchBox && uniqueTags.Count >= 1);

            _tagFilterRow.Children.Clear();
            _tagFilterRow.Visibility = showTagChips ? Visibility.Visible : Visibility.Collapsed;

            if (showTagChips)
            {
                bool allSel = string.IsNullOrEmpty(_selectedTagFilter);
                var allChip = new Border
                {
                    Background = ThemeCatalog.Brush(allSel ? p.Primary : p.Surface),
                    BorderBrush = ThemeCatalog.Brush(allSel ? p.Primary : p.Outline),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(9, 2.5, 9, 2.5),
                    Margin = new Thickness(0, 0, 5, 4),
                    Cursor = Cursors.Hand,
                    Child = new TextBlock
                    {
                        Text = "Tất cả",
                        FontFamily = ThemeCatalog.AppFont,
                        FontSize = 11,
                        FontWeight = allSel ? FontWeights.Bold : FontWeights.Medium,
                        Foreground = ThemeCatalog.Brush(allSel ? p.OnPrimary : p.TextSecondary)
                    }
                };
                allChip.MouseLeftButtonUp += delegate
                {
                    _selectedTagFilter = null;
                    _lastListRenderKey = null;
                    RefreshListOnly();
                };
                _tagFilterRow.Children.Add(allChip);

                bool usePastel = _controller.Config.labelColorMode == "pastel";
                for (int i = 0; i < uniqueTags.Count; i++)
                {
                    string tName = uniqueTags[i];
                    bool sel = !string.IsNullOrEmpty(_selectedTagFilter) &&
                        string.Equals(_selectedTagFilter, tName, StringComparison.OrdinalIgnoreCase);

                    string bgHex, fgHex, borderHex;
                    if (usePastel)
                    {
                        bgHex = ColorMePastel.ResolveTagColor(tagColors[tName], _controller.Config.defaultTagColor, tName);
                        fgHex = ColorMePastel.Ink;
                        borderHex = sel ? p.TextPrimary : bgHex;
                    }
                    else
                    {
                        bgHex = sel ? p.Primary : p.Surface;
                        fgHex = sel ? p.OnPrimary : p.TextPrimary;
                        borderHex = sel ? p.Primary : p.Outline;
                    }

                    var chip = new Border
                    {
                        Background = ThemeCatalog.Brush(bgHex),
                        BorderBrush = ThemeCatalog.Brush(borderHex),
                        BorderThickness = new Thickness(sel ? 1.8 : 1.0),
                        CornerRadius = new CornerRadius(11),
                        Padding = new Thickness(9, 2.5, 9, 2.5),
                        Margin = new Thickness(0, 0, 5, 4),
                        Cursor = Cursors.Hand,
                        Opacity = (sel || string.IsNullOrEmpty(_selectedTagFilter)) ? 1.0 : 0.72,
                        Child = new TextBlock
                        {
                            Text = tName.ToUpperInvariant(),
                            FontFamily = ThemeCatalog.AppFont,
                            FontSize = 10.5,
                            FontWeight = FontWeights.Bold,
                            Foreground = ThemeCatalog.Brush(fgHex)
                        }
                    };
                    chip.MouseLeftButtonUp += delegate
                    {
                        _selectedTagFilter = sel ? null : tName;
                        _lastListRenderKey = null;
                        RefreshListOnly();
                    };
                    _tagFilterRow.Children.Add(chip);
                }
            }

            // Active filter status strip ("Đang lọc: GIẢI TÍCH 3A · Xóa lọc")
            bool hasFilter = !string.IsNullOrEmpty(_selectedTagFilter) || !string.IsNullOrEmpty(_searchQuery);
            _activeFilterBanner.Visibility = hasFilter ? Visibility.Visible : Visibility.Collapsed;
            if (hasFilter)
            {
                var statusRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                string desc;
                if (!string.IsNullOrEmpty(_selectedTagFilter) && !string.IsNullOrEmpty(_searchQuery))
                    desc = string.Format("Đang lọc: {0} · \"{1}\"", _selectedTagFilter.ToUpperInvariant(), _searchQuery);
                else if (!string.IsNullOrEmpty(_selectedTagFilter))
                    desc = string.Format("Đang lọc: {0}", _selectedTagFilter.ToUpperInvariant());
                else
                    desc = string.Format("Tìm kiếm: \"{0}\"", _searchQuery);

                statusRow.Children.Add(new TextBlock
                {
                    Text = desc + "  ·  ",
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11,
                    Foreground = ThemeCatalog.Brush(p.TextSecondary),
                    VerticalAlignment = VerticalAlignment.Center
                });

                var clearLink = new TextBlock
                {
                    Text = "Xóa lọc",
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeCatalog.Brush(p.Primary),
                    Cursor = Cursors.Hand,
                    VerticalAlignment = VerticalAlignment.Center
                };
                clearLink.MouseLeftButtonUp += delegate
                {
                    _selectedTagFilter = null;
                    _searchQuery = "";
                    if (_txtSearch != null) _txtSearch.Text = "";
                    _lastListRenderKey = null;
                    RefreshListOnly();
                };
                statusRow.Children.Add(clearLink);
                _activeFilterBanner.Child = statusRow;
            }

            _filterBarBorder.Visibility = (showSearchBox || showTagChips || hasFilter) ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string FoldSearchText(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            string norm = input.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(norm.Length);
            for (int i = 0; i < norm.Length; i++)
            {
                char ch = norm[i];
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (ch == 'đ' || ch == 'Đ') sb.Append('d');
                else sb.Append(char.ToLowerInvariant(ch));
            }
            return sb.ToString();
        }

        private static bool MatchesSearch(DeadlineItem item, string queryRaw, string queryFolded)
        {
            if (string.IsNullOrEmpty(queryRaw)) return true;
            if (MatchesField(item.title, queryRaw, queryFolded)) return true;
            if (MatchesField(item.tag, queryRaw, queryFolded)) return true;
            if (MatchesField(item.note, queryRaw, queryFolded)) return true;
            return false;
        }

        private static bool MatchesField(string field, string queryRaw, string queryFolded)
        {
            if (string.IsNullOrEmpty(field)) return false;
            if (field.IndexOf(queryRaw, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return FoldSearchText(field).IndexOf(queryFolded, StringComparison.Ordinal) >= 0;
        }

        // --- UNDO SNACKBAR ---
        public void RefreshUndoBar()
        {
            if (_undoBar == null) return;
            if (!_controller.HasPendingUndo)
            {
                _undoBar.Visibility = Visibility.Collapsed;
                _undoBar.Child = null;
                return;
            }

            var p = ThemeCatalog.Get(_controller.Config.theme);
            // Authentic Material 3 inverse snackbar surface for unmistakable visibility
            string bgHex = p.IsDark ? "#FFE8EAED" : "#FF202124";
            string fgHex = p.IsDark ? "#FF202124" : "#FFFFFFFF";
            string mutedHex = p.IsDark ? "#FF5F6368" : "#FFBDC1C6";
            string actHex = p.IsDark ? "#FF1A73E8" : "#FF8AB4F8";
            string actHover = p.IsDark ? "#221A73E8" : "#228AB4F8";
            string mutedHover = p.IsDark ? "#18202124" : "#1FFFFFFF";

            _undoBar.Background = ThemeCatalog.Brush(bgHex);
            _undoBar.Visibility = Visibility.Visible;
            _undoBar.ToolTip = "Tự ẩn sau 30 giây · Nhấn Ctrl+Z để hoàn tác nhanh";

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = _controller.PendingUndoMessage,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                Foreground = ThemeCatalog.Brush(fgHex),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var btnDismiss = UiControls.CreateButton(
                "Không hoàn tác",
                "Transparent",
                mutedHover,
                mutedHex,
                12,
                new Thickness(9, 3.5, 9, 3.5),
                11.5);
            btnDismiss.FontWeight = FontWeights.Medium;
            btnDismiss.Margin = new Thickness(0, 0, 4, 0);
            btnDismiss.Click += delegate { _controller.DismissUndo(); };
            actions.Children.Add(btnDismiss);

            var btnUndo = UiControls.CreateButton(
                "Hoàn tác",
                "Transparent",
                actHover,
                actHex,
                12,
                new Thickness(10, 3.5, 10, 3.5),
                12);
            btnUndo.FontWeight = FontWeights.Bold;
            btnUndo.ToolTip = "Khôi phục lại mục vừa xóa (Ctrl+Z)";
            btnUndo.Click += delegate { _controller.PerformUndo(); };
            actions.Children.Add(btnUndo);

            stack.Children.Add(actions);
            _undoBar.Child = stack;
        }

        public void RefreshFormSavedTagsIfOpen()
        {
            if (_formBorder != null && _formBorder.Visibility == Visibility.Visible)
                RebuildSavedTagsRow(ThemeCatalog.Get(_controller.Config.theme));
        }

        // --- POMODORO MINI FOCUS BAR ---
        public void RefreshPomodoroBar(bool fullRebuild)
        {
            if (_focusBar == null) return;
            var pomo = _controller.Pomodoro;
            if (pomo == null || !pomo.IsActive)
            {
                _focusBar.Visibility = Visibility.Collapsed;
                _focusTimeText = null;
                return;
            }

            if (!fullRebuild && _focusTimeText != null && _focusBar.Visibility == Visibility.Visible)
            {
                _focusTimeText.Text = pomo.FormattedTime;
                return;
            }

            var p = ThemeCatalog.Get(_controller.Config.theme);
            bool isBreak = pomo.State == PomodoroState.Break;
            bool isPaused = pomo.State == PomodoroState.Paused;

            _focusBar.Background = ThemeCatalog.Brush(isBreak ? p.PillOver1w.Bg : p.PrimaryContainer);
            _focusBar.BorderBrush = ThemeCatalog.Brush(p.OutlineSubtle);
            _focusBar.Visibility = Visibility.Visible;

            string accentHex = isBreak ? p.PillOver1w.Fg : p.OnPrimaryContainer;

            var wrap = new StackPanel();

            // Top row: Phase dot + Phase & Task Title | MM:SS
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dot = new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Background = ThemeCatalog.Brush(isPaused ? p.TextMuted : accentHex),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            };
            Grid.SetColumn(dot, 0);
            top.Children.Add(dot);

            string phaseTag = isBreak ? "Nghỉ ngơi" : (isPaused ? "Tạm dừng" : "Tập trung");
            var infoTb = new TextBlock
            {
                Text = string.Format("{0} · {1}", phaseTag, pomo.ActiveDeadlineTitle),
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.8,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(accentHex),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                ToolTip = pomo.ActiveDeadlineTitle
            };
            Grid.SetColumn(infoTb, 1);
            top.Children.Add(infoTb);

            _focusTimeText = new TextBlock
            {
                Text = pomo.FormattedTime,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = ThemeCatalog.Brush(accentHex),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_focusTimeText, 2);
            top.Children.Add(_focusTimeText);
            wrap.Children.Add(top);

            // Bottom row: Quick 25p / 50p switchers (left) + Pause/Resume & Stop buttons (right)
            var ctrl = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            ctrl.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ctrl.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var durRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            int[] durations = { 25, 50 };
            for (int i = 0; i < durations.Length; i++)
            {
                int mins = durations[i];
                bool sel = pomo.WorkMinutes == mins && !isBreak;
                var bDur = UiControls.CreateButton(
                    string.Format("{0}p", mins),
                    sel ? p.Primary : p.Surface,
                    p.SurfaceHover,
                    sel ? p.OnPrimary : p.TextSecondary,
                    10,
                    new Thickness(8, 2.5, 8, 2.5),
                    10.5);
                bDur.FontWeight = sel ? FontWeights.Bold : FontWeights.Medium;
                bDur.Margin = new Thickness(0, 0, 4, 0);
                bDur.ToolTip = string.Format("Đổi phiên tập trung sang {0} phút", mins);
                bDur.Click += delegate { pomo.SetWorkDuration(mins); };
                durRow.Children.Add(bDur);
            }
            Grid.SetColumn(durRow, 0);
            ctrl.Children.Add(durRow);

            var actRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var btnToggle = UiControls.CreateButton(
                isPaused ? "Tiếp tục" : "Tạm dừng",
                p.Surface,
                p.SurfaceHover,
                p.TextPrimary,
                12,
                new Thickness(10, 3, 10, 3),
                11);
            btnToggle.FontWeight = FontWeights.Medium;
            btnToggle.Margin = new Thickness(0, 0, 5, 0);
            btnToggle.Click += delegate { pomo.TogglePause(); };
            actRow.Children.Add(btnToggle);

            var btnStop = UiControls.CreateButton(
                "Dừng",
                "Transparent",
                p.DangerContainer,
                p.Danger,
                12,
                new Thickness(9, 3, 9, 3),
                11);
            btnStop.FontWeight = FontWeights.Medium;
            btnStop.Click += delegate { pomo.Stop(); };
            actRow.Children.Add(btnStop);

            Grid.SetColumn(actRow, 1);
            ctrl.Children.Add(actRow);
            wrap.Children.Add(ctrl);

            _focusBar.Child = wrap;
        }

        private void BuildForm(ThemePalette p)
        {
            var sp = new StackPanel();
            _formHeading = new TextBlock
            {
                Text = "Thêm deadline mới",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Margin = new Thickness(0, 0, 0, 8)
            };
            sp.Children.Add(_formHeading);

            _txtTitle = new TextBox
            {
                Height = 34,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 13
            };
            _txtTitle.KeyDown += delegate (object s, KeyEventArgs ke)
            {
                if (ke.Key == Key.Enter) { OnSaveForm(s, null); ke.Handled = true; }
                else if (ke.Key == Key.Escape) { _formBorder.Visibility = Visibility.Collapsed; _editingId = null; ke.Handled = true; }
            };
            sp.Children.Add(UiControls.CreateRoundedTextBox(_txtTitle, "Tên công việc...", p, new Thickness(0, 0, 0, 8)));

            var qRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            AddQuickDate(qRow, p, "Hôm nay", 0);
            AddQuickDate(qRow, p, "Ngày mai", 1);
            AddQuickDate(qRow, p, "+3 ngày", 3);
            AddQuickDate(qRow, p, "+7 ngày", 7);
            sp.Children.Add(qRow);

            // Date + 24h Time row (00:00-23:59)
            var dtGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            dtGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dtGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });

            _dpDate = new DatePicker { Height = 32, FontSize = 12, FontFamily = ThemeCatalog.AppFont };
            var dpWrap = UiControls.WrapRoundedDatePicker(_dpDate, p, new Thickness(0, 0, 6, 0));
            Grid.SetColumn(dpWrap, 0);
            dtGrid.Children.Add(dpWrap);

            _txtTime = new TextBox
            {
                Height = 32,
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 12.5,
                Text = "23:59"
            };
            var timeWrap = UiControls.CreateRoundedTextBox(_txtTime, "HH:mm", p, new Thickness(0, 0, 0, 0));
            Grid.SetColumn(timeWrap, 1);
            dtGrid.Children.Add(timeWrap);
            sp.Children.Add(dtGrid);

            var metaGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtTag = new TextBox { Height = 32, FontFamily = ThemeCatalog.AppFont, FontSize = 12 };
            _txtTag.LostFocus += delegate
            {
                if (string.IsNullOrWhiteSpace(_formTagColor) && !string.IsNullOrWhiteSpace(_txtTag.Text))
                {
                    string remembered = _controller.FindSavedTagColor(_txtTag.Text);
                    if (!string.IsNullOrWhiteSpace(remembered))
                    {
                        _formTagColor = remembered;
                        RebuildTagColorSwatches(ThemeCatalog.Get(_controller.Config.theme));
                    }
                }
            };
            var tagWrap = UiControls.CreateRoundedTextBox(_txtTag, "Nhãn / Môn học", p, new Thickness(0, 0, 8, 0));
            Grid.SetColumn(tagWrap, 0);
            metaGrid.Children.Add(tagWrap);

            _priorityRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_priorityRow, 1);
            metaGrid.Children.Add(_priorityRow);
            sp.Children.Add(metaGrid);

            // Auto-saved subject tag quick-pick chips
            _savedTagsRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(_savedTagsRow);

            // Per-deadline ColorME Pastel swatch picker row
            _tagColorRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(_tagColorRow);

            _txtNote = new TextBox { Height = 32, FontFamily = ThemeCatalog.AppFont, FontSize = 12 };
            sp.Children.Add(UiControls.CreateRoundedTextBox(_txtNote, "Thêm chi tiết (tùy chọn)", p, new Thickness(0, 0, 0, 8)));

            // Sub-tasks (Checklist việc nhỏ)
            _subTaskSectionLbl = new TextBlock
            {
                Text = "Việc nhỏ (tùy chọn)",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.2,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                Margin = new Thickness(0, 0, 0, 4)
            };
            sp.Children.Add(_subTaskSectionLbl);

            var subAddGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            subAddGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            subAddGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtNewSubTask = new TextBox { Height = 30, FontFamily = ThemeCatalog.AppFont, FontSize = 12 };
            _txtNewSubTask.KeyDown += delegate (object s, KeyEventArgs ke)
            {
                if (ke.Key == Key.Enter)
                {
                    AddStagedSubTaskFromInput();
                    ke.Handled = true;
                }
            };
            var subInputWrap = UiControls.CreateRoundedTextBox(_txtNewSubTask, "Thêm việc nhỏ...", p, new Thickness(0, 0, 6, 0));
            Grid.SetColumn(subInputWrap, 0);
            subAddGrid.Children.Add(subInputWrap);

            var btnAddSub = UiControls.CreateButton("+", p.PrimaryContainer, p.SurfaceHover, p.OnPrimaryContainer, 8, new Thickness(10, 4, 10, 4), 14);
            btnAddSub.FontWeight = FontWeights.Bold;
            btnAddSub.Height = 30;
            btnAddSub.ToolTip = "Thêm việc nhỏ";
            btnAddSub.Click += delegate { AddStagedSubTaskFromInput(); };
            Grid.SetColumn(btnAddSub, 1);
            subAddGrid.Children.Add(btnAddSub);
            sp.Children.Add(subAddGrid);

            _formSubTasksPanel = new StackPanel();
            var subScroll = new ScrollViewer
            {
                MaxHeight = 104,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 0, 8),
                Content = _formSubTasksPanel
            };
            sp.Children.Add(subScroll);

            // Google-style right-aligned Text + Filled action buttons
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnCancel = UiControls.CreateButton("Hủy", "Transparent", p.SurfaceHover, p.TextSecondary, 16, new Thickness(14, 6, 14, 6), 12.5);
            btnCancel.FontWeight = FontWeights.Medium;
            btnCancel.Margin = new Thickness(0, 0, 6, 0);
            btnCancel.Click += delegate { _formBorder.Visibility = Visibility.Collapsed; _editingId = null; };
            btnRow.Children.Add(btnCancel);

            _btnSaveForm = UiControls.CreateButton("Lưu", p.Primary, p.PrimaryHover, p.OnPrimary, 16, new Thickness(18, 6, 18, 6), 12.5);
            _btnSaveForm.FontWeight = FontWeights.Medium;
            _btnSaveForm.Click += OnSaveForm;
            btnRow.Children.Add(_btnSaveForm);
            sp.Children.Add(btnRow);

            _txtErr = new TextBlock { FontFamily = ThemeCatalog.AppFont, FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            sp.Children.Add(_txtErr);

            _formBorder.Child = sp;
            StyleForm(p);
        }

        private void AddQuickDate(StackPanel row, ThemePalette p, string label, int addDays)
        {
            var b = UiControls.CreateButton(label, p.Surface, p.SurfaceHover, p.TextSecondary, 14, new Thickness(9, 3, 9, 3), 11);
            b.BorderBrush = ThemeCatalog.Brush(p.Outline);
            b.BorderThickness = new Thickness(1);
            b.Margin = new Thickness(0, 0, 6, 0);
            b.Click += delegate { _dpDate.SelectedDate = DateTime.Today.AddDays(addDays); };
            row.Children.Add(b);
        }

        private void StyleForm(ThemePalette p)
        {
            _formBorder.Background = ThemeCatalog.Brush(p.SurfaceVariant);
            _formBorder.BorderBrush = ThemeCatalog.Brush(p.OutlineSubtle);
            _formHeading.Foreground = ThemeCatalog.Brush(p.TextSecondary);
            _txtErr.Foreground = ThemeCatalog.Brush(p.Danger);

            StyleInput(_txtTitle, p);
            StyleInput(_txtTime, p);
            StyleInput(_txtTag, p);
            StyleInput(_txtNote, p);
            StyleInput(_txtNewSubTask, p);
            if (_subTaskSectionLbl != null)
                _subTaskSectionLbl.Foreground = ThemeCatalog.Brush(p.TextSecondary);
            RebuildPriorityChips(p);
            RebuildSavedTagsRow(p);
            RebuildTagColorSwatches(p);
            RebuildFormSubTasksList(p);
        }

        private void AddStagedSubTaskFromInput()
        {
            if (_txtNewSubTask == null) return;
            string txt = (_txtNewSubTask.Text ?? "").Trim();
            if (string.IsNullOrEmpty(txt)) return;
            _formSubTasks.Add(new SubTaskItem(txt, false));
            _txtNewSubTask.Text = "";
            RebuildFormSubTasksList(ThemeCatalog.Get(_controller.Config.theme));
            _txtNewSubTask.Focus();
        }

        private void RebuildFormSubTasksList(ThemePalette p)
        {
            if (_formSubTasksPanel == null) return;
            _formSubTasksPanel.Children.Clear();
            if (_formSubTasks == null || _formSubTasks.Count == 0)
            {
                _formSubTasksPanel.Visibility = Visibility.Collapsed;
                return;
            }
            _formSubTasksPanel.Visibility = Visibility.Visible;

            for (int i = 0; i < _formSubTasks.Count; i++)
            {
                int idx = i;
                var st = _formSubTasks[i];
                var row = new Grid { Margin = new Thickness(2, 2, 2, 2) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var bullet = new Border
                {
                    Width = 6,
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = ThemeCatalog.Brush(st.done ? p.CircleDoneBg : p.Primary),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 7, 0)
                };
                Grid.SetColumn(bullet, 0);
                row.Children.Add(bullet);

                var tb = new TextBlock
                {
                    Text = st.text,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.8,
                    Foreground = ThemeCatalog.Brush(st.done ? p.TextMuted : p.TextPrimary),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                if (st.done) tb.TextDecorations = TextDecorations.Strikethrough;
                Grid.SetColumn(tb, 1);
                row.Children.Add(tb);

                var btnRm = UiControls.CreateIconButton(UiControls.IconClose, p.TextMuted, p.SurfaceHover, 20, "Xóa việc nhỏ");
                btnRm.Click += delegate
                {
                    if (idx >= 0 && idx < _formSubTasks.Count)
                    {
                        var removedSub = _formSubTasks[idx];
                        int removedPos = idx;
                        _formSubTasks.RemoveAt(idx);
                        RebuildFormSubTasksList(ThemeCatalog.Get(_controller.Config.theme));

                        string preview = (removedSub.text ?? "").Trim();
                        if (preview.Length > 22) preview = preview.Substring(0, 21) + "…";
                        _controller.RegisterUndo(
                            string.Format("Đã xóa việc nhỏ \"{0}\"", preview),
                            delegate
                            {
                                if (_formSubTasks == null) _formSubTasks = new List<SubTaskItem>();
                                int pos = Math.Min(removedPos, _formSubTasks.Count);
                                _formSubTasks.Insert(pos, removedSub);
                                RebuildFormSubTasksList(ThemeCatalog.Get(_controller.Config.theme));
                            });
                    }
                };
                Grid.SetColumn(btnRm, 2);
                row.Children.Add(btnRm);

                var itemCard = new Border
                {
                    Background = ThemeCatalog.Brush(p.Surface),
                    BorderBrush = ThemeCatalog.Brush(p.OutlineSubtle),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(6, 3, 4, 3),
                    Margin = new Thickness(0, 0, 0, 3),
                    Child = row
                };
                _formSubTasksPanel.Children.Add(itemCard);
            }
        }

        private void RebuildSavedTagsRow(ThemePalette p)
        {
            if (_savedTagsRow == null) return;
            _savedTagsRow.Children.Clear();
            var saved = _controller.Config.savedTags;
            if (saved == null || saved.Count == 0)
            {
                _savedTagsRow.Visibility = Visibility.Collapsed;
                return;
            }
            _savedTagsRow.Visibility = Visibility.Visible;

            for (int i = 0; i < saved.Count; i++)
            {
                var st = saved[i];
                if (st == null || string.IsNullOrWhiteSpace(st.name)) continue;
                string tagName = st.name;
                string tagColor = st.color ?? "";
                string bgHex = ColorMePastel.ResolveTagColor(tagColor, _controller.Config.defaultTagColor, tagName);

                var chip = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = ThemeCatalog.Brush(bgHex),
                    Padding = new Thickness(8, 2.5, 8, 2.5),
                    Margin = new Thickness(0, 0, 5, 4),
                    Cursor = Cursors.Hand,
                    ToolTip = "Nhấp để chọn môn · Chuột phải để xóa khỏi danh sách gợi ý",
                    Child = new TextBlock
                    {
                        Text = tagName.ToUpperInvariant(),
                        FontFamily = ThemeCatalog.AppFont,
                        FontSize = 10.2,
                        FontWeight = FontWeights.Medium,
                        Foreground = ThemeCatalog.Brush(ColorMePastel.Ink)
                    }
                };
                chip.MouseLeftButtonUp += delegate
                {
                    _txtTag.Text = tagName;
                    _formTagColor = tagColor;
                    RebuildTagColorSwatches(ThemeCatalog.Get(_controller.Config.theme));
                };
                chip.MouseRightButtonUp += delegate
                {
                    _controller.RemoveSavedSubjectTag(tagName);
                    RebuildSavedTagsRow(ThemeCatalog.Get(_controller.Config.theme));
                };
                _savedTagsRow.Children.Add(chip);
            }
        }

        private void RebuildTagColorSwatches(ThemePalette p)
        {
            if (_tagColorRow == null) return;
            _tagColorRow.Children.Clear();

            _tagColorRow.Children.Add(new TextBlock
            {
                Text = "Màu nhãn:",
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 11.2,
                Foreground = ThemeCatalog.Brush(p.TextSecondary),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            });

            bool isAuto = string.IsNullOrWhiteSpace(_formTagColor);
            var btnAuto = UiControls.CreateButton(
                "Tự động",
                isAuto ? p.PrimaryContainer : "Transparent",
                p.SurfaceHover,
                isAuto ? p.OnPrimaryContainer : p.TextSecondary,
                11, new Thickness(7, 2.5, 7, 2.5), 10.5);
            btnAuto.BorderBrush = ThemeCatalog.Brush(isAuto ? p.PrimaryContainer : p.Outline);
            btnAuto.BorderThickness = new Thickness(1);
            btnAuto.FontWeight = isAuto ? FontWeights.Medium : FontWeights.Normal;
            btnAuto.Margin = new Thickness(0, 0, 6, 0);
            btnAuto.Click += delegate { _formTagColor = ""; RebuildTagColorSwatches(ThemeCatalog.Get(_controller.Config.theme)); };
            _tagColorRow.Children.Add(btnAuto);

            for (int i = 0; i < ColorMePastel.SwatchHexes.Length; i++)
            {
                string hex = ColorMePastel.SwatchHexes[i];
                string name = ColorMePastel.SwatchNames[i];
                bool sel = !isAuto && string.Equals(ColorMePastel.NormalizeHex(_formTagColor), hex, StringComparison.OrdinalIgnoreCase);

                var dot = new Border
                {
                    Width = 20,
                    Height = 20,
                    CornerRadius = new CornerRadius(10),
                    Background = ThemeCatalog.Brush(hex),
                    BorderBrush = ThemeCatalog.Brush(sel ? p.TextPrimary : p.Outline),
                    BorderThickness = new Thickness(sel ? 2.0 : 1.0),
                    Margin = new Thickness(0, 0, 5, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = name,
                    Child = sel ? UiControls.MakeCheckmark(ColorMePastel.Ink, 9) : null
                };
                dot.MouseLeftButtonUp += delegate
                {
                    _formTagColor = hex;
                    RebuildTagColorSwatches(ThemeCatalog.Get(_controller.Config.theme));
                };
                _tagColorRow.Children.Add(dot);
            }
        }

        private static void StyleInput(TextBox tb, ThemePalette p)
        {
            if (tb == null) return;
            tb.Foreground = ThemeCatalog.Brush(p.TextPrimary);
            tb.CaretBrush = ThemeCatalog.Brush(p.Primary);
            var parentGrid = tb.Parent as Grid;
            var parentBorder = parentGrid != null ? parentGrid.Parent as Border : null;
            if (parentBorder != null)
            {
                parentBorder.Background = ThemeCatalog.Brush(p.Surface);
                parentBorder.BorderBrush = ThemeCatalog.Brush(p.Outline);
            }
        }

        private void RebuildPriorityChips(ThemePalette p)
        {
            if (_priorityRow == null) return;
            _priorityRow.Children.Clear();
            string[] labels = { "Thường", "Cao", "Gấp" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                bool sel = _formPriority == idx;
                string bg = sel ? (idx == 2 ? p.DangerContainer : p.PrimaryContainer) : "Transparent";
                string fg = sel ? (idx == 2 ? p.Danger : p.OnPrimaryContainer) : p.TextSecondary;
                var b = UiControls.CreateButton(labels[idx], bg, p.SurfaceHover, fg, 14, new Thickness(8, 3.5, 8, 3.5), 11);
                b.FontWeight = sel ? FontWeights.Medium : FontWeights.Normal;
                b.Margin = new Thickness(idx == 0 ? 0 : 3, 0, 0, 0);
                b.Click += delegate
                {
                    _formPriority = idx;
                    RebuildPriorityChips(ThemeCatalog.Get(_controller.Config.theme));
                };
                _priorityRow.Children.Add(b);
            }
        }

        private void ShowFormWithItem(DeadlineItem editItem)
        {
            var p = ThemeCatalog.Get(_controller.Config.theme);
            if (_formBorder.Child == null) BuildForm(p);
            StyleForm(p);
            _txtErr.Visibility = Visibility.Collapsed;

            if (editItem == null)
            {
                _editingId = null;
                _formHeading.Text = "Thêm deadline mới";
                _btnSaveForm.Content = "Lưu";
                _txtTitle.Text = "";
                _dpDate.SelectedDate = DateTime.Today.AddDays(1);
                _txtTime.Text = "23:59";
                _txtTag.Text = "";
                _formTagColor = "";
                _txtNote.Text = "";
                _formPriority = 0;
                _formSubTasks = new List<SubTaskItem>();
            }
            else
            {
                _editingId = editItem.id;
                _formHeading.Text = "Chỉnh sửa deadline";
                _btnSaveForm.Content = "Cập nhật";
                _txtTitle.Text = editItem.title;
                DateTime due = editItem.GetDueDate();
                _dpDate.SelectedDate = due.Date;
                _txtTime.Text = due.ToString("HH:mm", CultureInfo.InvariantCulture);
                _txtTag.Text = editItem.tag ?? "";
                _formTagColor = editItem.tagColor ?? "";
                _txtNote.Text = editItem.note ?? "";
                _formPriority = editItem.priority;
                _formSubTasks = new List<SubTaskItem>();
                if (editItem.subTasks != null)
                {
                    for (int i = 0; i < editItem.subTasks.Count; i++)
                    {
                        var st = editItem.subTasks[i];
                        if (st != null && !string.IsNullOrWhiteSpace(st.text))
                            _formSubTasks.Add(new SubTaskItem(st.text, st.done));
                    }
                }
            }

            if (_txtNewSubTask != null) _txtNewSubTask.Text = "";
            RebuildPriorityChips(p);
            RebuildSavedTagsRow(p);
            RebuildTagColorSwatches(p);
            RebuildFormSubTasksList(p);
            _formBorder.Visibility = Visibility.Visible;
            _txtTitle.Focus();
            _txtTitle.SelectAll();
        }

        private void OnSaveForm(object sender, RoutedEventArgs e)
        {
            string title = (_txtTitle.Text ?? "").Trim();
            if (string.IsNullOrEmpty(title))
            {
                _txtErr.Text = "Vui lòng nhập tên công việc.";
                _txtErr.Visibility = Visibility.Visible;
                return;
            }
            if (!_dpDate.SelectedDate.HasValue)
            {
                _txtErr.Text = "Vui lòng chọn ngày hạn.";
                _txtErr.Visibility = Visibility.Visible;
                return;
            }

            string rawTime = (_txtTime.Text ?? "").Trim();
            TimeSpan ts;
            if (!TimeSpan.TryParse(rawTime, out ts) || ts.TotalHours >= 24 || ts.TotalSeconds < 0)
            {
                _txtErr.Text = "Nhập giờ từ 00:00 đến 23:59 (VD: 23:59).";
                _txtErr.Visibility = Visibility.Visible;
                return;
            }

            DateTime due = _dpDate.SelectedDate.Value.Date + ts;
            string dueStr = due.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            string tag = (_txtTag.Text ?? "").Trim();
            string note = (_txtNote.Text ?? "").Trim();
            if (_txtNewSubTask != null && !string.IsNullOrWhiteSpace(_txtNewSubTask.Text))
            {
                _formSubTasks.Add(new SubTaskItem(_txtNewSubTask.Text.Trim(), false));
                _txtNewSubTask.Text = "";
            }

            if (_editingId != null)
                _controller.UpdateDeadline(_editingId, title, dueStr, tag, _formPriority, note, _formTagColor, _formSubTasks);
            else
                _controller.AddDeadline(title, dueStr, tag, _formPriority, note, _formTagColor, _formSubTasks);

            _editingId = null;
            _formSubTasks = new List<SubTaskItem>();
            _formBorder.Visibility = Visibility.Collapsed;
        }

        private void RenderList(ThemePalette p)
        {
            _listPanel.Children.Clear();
            DateTime now = DateTime.Now;
            var cfg = _controller.Config;

            List<DeadlineItem> tabItems = GetItemsForCurrentTab(now);
            ValidateSelectedTagForCurrentTab();
            RebuildFilterBar(p, tabItems);

            IEnumerable<DeadlineItem> query = tabItems;
            bool hasTagFilter = !string.IsNullOrEmpty(_selectedTagFilter);
            bool hasSearch = !string.IsNullOrEmpty(_searchQuery);

            if (hasTagFilter)
            {
                string tagTarget = _selectedTagFilter;
                query = query.Where(x => !string.IsNullOrWhiteSpace(x.tag) &&
                    string.Equals(x.tag.Trim(), tagTarget, StringComparison.OrdinalIgnoreCase));
            }
            if (hasSearch)
            {
                string qRaw = _searchQuery;
                string qFold = FoldSearchText(qRaw);
                query = query.Where(x => MatchesSearch(x, qRaw, qFold));
            }

            List<DeadlineItem> items = cfg.sortBy == "priority"
                ? query.OrderByDescending(x => x.priority).ThenBy(x => x.GetDueDate()).ToList()
                : query.OrderBy(x => x.GetDueDate()).ToList();

            if (items.Count == 0)
            {
                string msg;
                if (hasTagFilter || hasSearch)
                    msg = "Không tìm thấy deadline phù hợp.";
                else if (_activeFilter == "done")
                    msg = "Chưa có việc nào hoàn thành.";
                else if (_activeFilter == "today")
                    msg = "Không có deadline nào trong hôm nay.";
                else
                    msg = "Danh sách đang trống. Nhấn \"Thêm deadline\" để bắt đầu.";

                _listPanel.Children.Add(new TextBlock
                {
                    Text = msg,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 12.5,
                    Foreground = ThemeCatalog.Brush(p.TextMuted),
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(24, 28, 24, 28)
                });
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                _listPanel.Children.Add(CreateDeadlineCard(items[i], now, p, cfg.compactCards));
            }

            if (_activeFilter == "done" && items.Count > 0)
            {
                var btnClear = UiControls.CreateButton("Xóa tất cả mục đã xong", "Transparent", p.SurfaceHover, p.Primary, 16, new Thickness(12, 6, 12, 6), 12);
                btnClear.FontWeight = FontWeights.Medium;
                btnClear.HorizontalAlignment = HorizontalAlignment.Center;
                btnClear.Margin = new Thickness(0, 6, 0, 4);
                btnClear.Click += delegate { _controller.ClearCompleted(); };
                _listPanel.Children.Add(btnClear);
            }
        }

        // Clean flat high-contrast Deadline Card matching exact 4-element layout:
        // 1. Top-left: Pentagon/Arrow subject tag
        // 2. Right of tag: Bold uppercase sans-serif title
        // 3. Below tag: Full-rounded due-date pill ("Hôm nay: 23g59")
        // 4. Right side: Color-changing flat countdown circle ("9g41")
        private Border CreateDeadlineCard(DeadlineItem it, DateTime now, ThemePalette p, bool compact)
        {
            DateTime due = it.GetDueDate();
            TimeSpan span = due - now;

            var card = new Border
            {
                Background = ThemeCatalog.Brush(p.Surface),
                BorderBrush = ThemeCatalog.Brush(p.Outline),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, compact ? 9 : 11, 12, compact ? 9 : 11),
                Margin = new Thickness(0, 0, 0, compact ? 6 : 8),
                SnapsToDevicePixels = true
            };

            var rootGrid = new Grid();
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Completion circle
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Tag + Title + Pill
            rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Countdown circle

            // Subtle completion checkbox on far left
            var check = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 2, 10, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.Hand,
                Background = it.completed ? ThemeCatalog.Brush(p.CircleDoneBg) : Brushes.Transparent,
                BorderBrush = ThemeCatalog.Brush(it.completed ? p.CircleDoneBg : p.TextMuted),
                BorderThickness = new Thickness(1.6),
                ToolTip = it.completed ? "Đánh dấu chưa xong" : "Hoàn thành",
                Child = it.completed ? UiControls.MakeCheckmark("#FFFFFFFF", 10) : null
            };
            string itemId = it.id;
            bool nextDone = !it.completed;
            check.MouseLeftButtonUp += delegate { _controller.MarkCompleted(itemId, nextDone); };
            Grid.SetColumn(check, 0);
            rootGrid.Children.Add(check);

            // Middle content stack
            var midStack = new StackPanel { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };

            // Row 1: [1. Arrow Subject Tag] + [2. Uppercase Bold Title]
            var topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var cfg = _controller.Config;
            bool usePastel = cfg.labelColorMode == "pastel";

            if (!string.IsNullOrWhiteSpace(it.tag))
            {
                string tagBgHex, tagFgHex;
                if (it.completed)
                {
                    tagBgHex = usePastel ? ColorMePastel.Sage : p.PillDone.Bg;
                    tagFgHex = usePastel ? ColorMePastel.Ink : p.PillDone.Fg;
                }
                else if (usePastel)
                {
                    tagBgHex = ColorMePastel.ResolveTagColor(it.tagColor, cfg.defaultTagColor, it.tag);
                    tagFgHex = ColorMePastel.Ink;
                }
                else
                {
                    tagBgHex = !string.IsNullOrWhiteSpace(it.tagColor) ? ColorMePastel.NormalizeHex(it.tagColor) : p.TagArrowBg;
                    tagFgHex = !string.IsNullOrWhiteSpace(it.tagColor) ? ColorMePastel.Ink : p.TagArrowFg;
                }
                var arrowTag = UiControls.CreateArrowTag(it.tag, tagBgHex, tagFgHex);
                arrowTag.Margin = new Thickness(0, 0, 8, 0);
                arrowTag.VerticalAlignment = VerticalAlignment.Top;
                arrowTag.Cursor = Cursors.Hand;
                string clickedTag = it.tag.Trim();
                bool isTagFiltered = !string.IsNullOrEmpty(_selectedTagFilter) &&
                    string.Equals(_selectedTagFilter, clickedTag, StringComparison.OrdinalIgnoreCase);
                arrowTag.ToolTip = isTagFiltered ? "Bấm để bỏ lọc nhãn này" : "Bấm để lọc theo nhãn này";
                arrowTag.MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs ev)
                {
                    ev.Handled = true;
                    _selectedTagFilter = isTagFiltered ? null : clickedTag;
                    _lastListRenderKey = null;
                    RefreshListOnly();
                };
                Grid.SetColumn(arrowTag, 0);
                topRow.Children.Add(arrowTag);
            }

            var titleTb = new TextBlock
            {
                Text = (it.title ?? "").ToUpperInvariant(),
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 13.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeCatalog.Brush(it.completed ? p.TextMuted : p.TextPrimary),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (it.completed) titleTb.TextDecorations = TextDecorations.Strikethrough;
            Grid.SetColumn(titleTb, 1);
            topRow.Children.Add(titleTb);
            midStack.Children.Add(topRow);

            // Row 2: [3. Full-Rounded Due Pill ("Hôm nay: 23g59")] + subtle hover Edit/Delete icons
            var bottomRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 7, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            // Time-tiered Date Pill colors (Light / Dark adaptive Bg + Fg)
            ColorPair pillColors = ThemeCatalog.GetDatePillColors(p, span, it.completed);

            var duePill = new Border
            {
                Background = ThemeCatalog.Brush(pillColors.Bg),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(12, 4, 12, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = FormatDuePillLabel(due, now, it.completed),
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.8,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeCatalog.Brush(pillColors.Fg)
                }
            };
            bottomRow.Children.Add(duePill);

            bool hasSubTasks = it.subTasks != null && it.subTasks.Count > 0;
            int subDone = 0;
            int subTotal = hasSubTasks ? it.subTasks.Count : 0;
            if (hasSubTasks)
            {
                for (int si = 0; si < subTotal; si++)
                    if (it.subTasks[si] != null && it.subTasks[si].done) subDone++;
            }
            bool subAllDone = hasSubTasks && subDone == subTotal;
            bool subExpanded = hasSubTasks && _expandedSubTasks.Contains(itemId);

            if (hasSubTasks && compact)
            {
                var compactBadge = BuildSubTaskBadge(subDone, subTotal, subAllDone, subExpanded, p, itemId);
                compactBadge.Margin = new Thickness(6, 0, 0, 0);
                bottomRow.Children.Add(compactBadge);
            }

            if (it.priority > 0 && !it.completed)
            {
                bottomRow.Children.Add(new TextBlock
                {
                    Text = it.priority == 2 ? "Gấp" : "Cao",
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeCatalog.Brush(it.priority == 2 ? p.Danger : p.Primary),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0)
                });
            }

            // Hover-only Pomodoro Focus, Edit & Delete icon buttons tucked neatly next to pill
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0),
                Opacity = 0.0
            };
            var itemCopy = it;
            if (!it.completed && _controller.Pomodoro != null)
            {
                var pomo = _controller.Pomodoro;
                bool isThisFocused = pomo.IsActive && pomo.ActiveDeadlineId == itemId;
                var btnFocus = UiControls.CreateIconButton(
                    UiControls.IconTimer,
                    isThisFocused ? p.Primary : p.TextSecondary,
                    p.PrimaryContainer,
                    24,
                    string.Format("Tập trung {0}p cho việc này", pomo.WorkMinutes));
                btnFocus.Click += delegate { pomo.StartWork(itemCopy.id, itemCopy.title, pomo.WorkMinutes); };
                actions.Children.Add(btnFocus);
            }

            var btnEdit = UiControls.CreateIconButton(UiControls.IconEdit, p.TextSecondary, p.SurfaceVariant, 24, "Chỉnh sửa");
            btnEdit.Click += delegate { ShowFormWithItem(itemCopy); };
            actions.Children.Add(btnEdit);

            var btnDel = UiControls.CreateIconButton(UiControls.IconTrash, p.TextSecondary, p.SurfaceVariant, 24, "Xóa");
            btnDel.Click += delegate { _controller.DeleteDeadline(itemId); };
            actions.Children.Add(btnDel);

            bottomRow.Children.Add(actions);
            midStack.Children.Add(bottomRow);

            // Sub-task progress badge + 3px slim progress bar (normal mode)
            if (hasSubTasks && !compact)
            {
                var progRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
                progRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                progRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var badge = BuildSubTaskBadge(subDone, subTotal, subAllDone, subExpanded, p, itemId);
                badge.Margin = new Thickness(0, 0, 8, 0);
                Grid.SetColumn(badge, 0);
                progRow.Children.Add(badge);

                var track = new Grid
                {
                    Height = 3,
                    VerticalAlignment = VerticalAlignment.Center
                };
                track.Children.Add(new Border
                {
                    Height = 3,
                    CornerRadius = new CornerRadius(1.5),
                    Background = ThemeCatalog.Brush(p.OutlineSubtle)
                });
                if (subDone > 0)
                {
                    var fillGrid = new Grid { Height = 3 };
                    fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(subDone, GridUnitType.Star) });
                    if (subDone < subTotal)
                        fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(subTotal - subDone, GridUnitType.Star) });
                    var fillBar = new Border
                    {
                        Height = 3,
                        CornerRadius = new CornerRadius(1.5),
                        Background = ThemeCatalog.Brush(subAllDone ? p.CircleDoneBg : p.Primary)
                    };
                    Grid.SetColumn(fillBar, 0);
                    fillGrid.Children.Add(fillBar);
                    track.Children.Add(fillGrid);
                }
                Grid.SetColumn(track, 1);
                progRow.Children.Add(track);
                midStack.Children.Add(progRow);
            }

            // Expanded inline sub-task checklist (works in both normal & compactCards modes!)
            if (subExpanded)
            {
                var subList = new StackPanel { Margin = new Thickness(2, 6, 0, 2) };
                for (int si = 0; si < subTotal; si++)
                {
                    int subIdx = si;
                    var st = it.subTasks[si];
                    if (st == null) continue;

                    var stRow = new Grid { Margin = new Thickness(0, 2.5, 0, 2.5), Cursor = Cursors.Hand, Background = Brushes.Transparent };
                    stRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    stRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    var stCheck = new Border
                    {
                        Width = 14,
                        Height = 14,
                        CornerRadius = new CornerRadius(7),
                        Margin = new Thickness(0, 1.5, 7, 0),
                        VerticalAlignment = VerticalAlignment.Top,
                        Background = st.done ? ThemeCatalog.Brush(p.CircleDoneBg) : Brushes.Transparent,
                        BorderBrush = ThemeCatalog.Brush(st.done ? p.CircleDoneBg : p.TextMuted),
                        BorderThickness = new Thickness(1.4),
                        Child = st.done ? UiControls.MakeCheckmark("#FFFFFFFF", 8) : null
                    };
                    Grid.SetColumn(stCheck, 0);
                    stRow.Children.Add(stCheck);

                    var stText = new TextBlock
                    {
                        Text = st.text,
                        FontFamily = ThemeCatalog.AppFont,
                        FontSize = 11.5,
                        Foreground = ThemeCatalog.Brush(st.done ? p.TextMuted : p.TextPrimary),
                        TextWrapping = TextWrapping.Wrap,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    if (st.done) stText.TextDecorations = TextDecorations.Strikethrough;
                    Grid.SetColumn(stText, 1);
                    stRow.Children.Add(stText);

                    stRow.MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs ev)
                    {
                        ev.Handled = true;
                        _controller.ToggleSubTask(itemId, subIdx);
                    };
                    subList.Children.Add(stRow);
                }
                midStack.Children.Add(subList);
            }

            if (!compact && !string.IsNullOrWhiteSpace(it.note))
            {
                midStack.Children.Add(new TextBlock
                {
                    Text = it.note,
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.5,
                    Foreground = ThemeCatalog.Brush(p.TextSecondary),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(2, 5, 0, 0)
                });
            }

            Grid.SetColumn(midStack, 1);
            rootGrid.Children.Add(midStack);

            // [4. Right Side: Cool-to-Warm Flat Countdown Circle]
            ColorPair circleColors = ThemeCatalog.GetCountdownCircleColors(p, span, it.completed);

            UIElement circleChild = it.completed
                ? UiControls.MakeCheckmark(circleColors.Fg, 18)
                : (UIElement)new TextBlock
                {
                    Text = it.GetCompactCircleText(now),
                    FontFamily = ThemeCatalog.AppFont,
                    FontSize = 11.2,
                    FontWeight = FontWeights.Bold,
                    Foreground = ThemeCatalog.Brush(circleColors.Fg),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                };

            var countdownCircle = new Border
            {
                Width = 46,
                Height = 46,
                CornerRadius = new CornerRadius(23),
                Background = ThemeCatalog.Brush(circleColors.Bg),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                ToolTip = it.GetRemainingText(now),
                Child = circleChild
            };
            Grid.SetColumn(countdownCircle, 2);
            rootGrid.Children.Add(countdownCircle);

            card.Child = rootGrid;

            var normalBg = ThemeCatalog.Brush(p.Surface);
            var hoverBg = ThemeCatalog.Brush(p.SurfaceVariant);
            card.MouseEnter += delegate { card.Background = hoverBg; actions.Opacity = 1.0; };
            card.MouseLeave += delegate { card.Background = normalBg; actions.Opacity = 0.0; };

            return card;
        }

        private Border BuildSubTaskBadge(int doneCount, int totalCount, bool allDone, bool expanded, ThemePalette p, string itemId)
        {
            string bgHex = allDone ? p.PillOver1w.Bg : p.SurfaceVariant;
            string fgHex = allDone ? p.PillOver1w.Fg : p.TextSecondary;
            string bdHex = allDone ? p.PillOver1w.Bg : p.Outline;

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock
            {
                Text = string.Format("{0}/{1}", doneCount, totalCount),
                FontFamily = ThemeCatalog.AppFont,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeCatalog.Brush(fgHex),
                VerticalAlignment = VerticalAlignment.Center
            });
            var chev = UiControls.MakeVectorIcon(expanded ? UiControls.IconChevronUp : UiControls.IconChevronDown, fgHex, 10, 1.8);
            var chevHost = new Border { Margin = new Thickness(3, 0.5, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = chev };
            row.Children.Add(chevHost);

            var badge = new Border
            {
                Background = ThemeCatalog.Brush(bgHex),
                BorderBrush = ThemeCatalog.Brush(bdHex),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(6, 1.5, 5, 1.5),
                Cursor = Cursors.Hand,
                ToolTip = expanded ? "Thu gọn việc nhỏ" : "Xem & đánh dấu việc nhỏ",
                Child = row
            };
            badge.MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs ev)
            {
                ev.Handled = true;
                if (_expandedSubTasks.Contains(itemId))
                    _expandedSubTasks.Remove(itemId);
                else
                    _expandedSubTasks.Add(itemId);
                _lastListRenderKey = null;
                RefreshListOnly();
            };
            return badge;
        }

        // Clean English date/time pill formatting ("Today · 23:59", "Tomorrow · 23:59", "24 Dec · 23:59", "Overdue · 14:23")
        private static string FormatDuePillLabel(DateTime due, DateTime now, bool done)
        {
            string tStr = DeadlineItem.FormatPillTime(due);
            if (done) return string.Format("Done · {0}", due.ToString("dd MMM", CultureInfo.InvariantCulture));
            if (due <= now) return string.Format("Overdue · {0}", due.Date == now.Date ? tStr : due.ToString("dd MMM", CultureInfo.InvariantCulture) + " " + tStr);
            if (due.Date == now.Date) return string.Format("Today · {0}", tStr);
            if (due.Date == now.Date.AddDays(1)) return string.Format("Tomorrow · {0}", tStr);
            return string.Format("{0} · {1}", due.ToString("dd MMM", CultureInfo.InvariantCulture), tStr);
        }
    }
}
