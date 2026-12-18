using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace RealmeBudsPortable
{
    public sealed class MainWindow : Window
    {
        private readonly BudsSession _session = new BudsSession();
        private List<BtDeviceInfo> _devices = new List<BtDeviceInfo>();
        private bool _updatingUi;
        private bool _allowClose;
        private bool _isRinging;
        private int _currentPage;
        private readonly List<string> _logBuffer = new List<string>();

        private ThemePreference _themePref = ThemePreference.SystemAuto;
        private bool _useSystemAccent = true;
        private ThemePalette _palette;

        private readonly DispatcherTimer _toastTimer;
        private readonly DispatcherTimer _autoConnectTimer;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        // Scenic Backdrop
        private Canvas _scenicCanvas;
        private Border _scenicSkyOverlay;

        // Sidebar
        private readonly Button[] _navBtns = new Button[4];
        private readonly Border[] _navIndicators = new Border[4];
        private readonly UIElement[] _pages = new UIElement[4];
        private Ellipse _sideDot;
        private TextBlock _sideStatusText, _sideModelText;
        private Button _btnThemeCycle;

        // Top Bar & Toast
        private TextBlock _pageTitleText, _pageSubText;
        private ComboBox _cmbDevices;
        private Button _btnScan, _btnConnect, _btnSync;
        private Border _toastBorder;
        private TextBlock _toastText;

        // Onboarding Banner
        private Border _onboardingCard;
        private TextBlock _onboardingMsg;

        // Battery Cards
        private BatteryGauge _gaugeL, _gaugeR, _gaugeC;

        // Page 0: Overview & ANC
        private Border _ancWrapCard, _featWrapCard, _utilWrapCard;
        private Button _btnAncOn, _btnAncOff, _btnAncTrans;
        private Button _btnLvlSmart, _btnLvlDeep, _btnLvlMed, _btnLvlLight, _btnLvlAdaptive;
        private Border _ancIntensityRow;
        private TextBlock _txtSmartActive;
        private ToggleRowView _togGame, _togWind, _togVocal, _togWear, _togHiRes, _togSpatial, _togAutoAnswer, _togVolEnhance;
        private Button _btnFindBuds, _btnFitTest;
        private TextBlock _txtFitResult;

        // Page 1: Sound & EQ
        private readonly Button[] _eqPresetCards = new Button[4];
        private readonly TextBlock[] _eqPresetTitleBlocks = new TextBlock[4];
        private readonly TextBlock[] _eqPresetDescBlocks = new TextBlock[4];
        private readonly byte[] _eqPresetSlotIds = new byte[] { 0, 1, 2, 3 };
        private ToggleRowView _togBass;
        private Grid _singleBassGrid, _threeBandBassGrid;
        private Slider _sldBass;
        private TextBlock _txtBassVal;
        private readonly Slider[] _bassBandSliders = new Slider[3];
        private readonly TextBlock[] _bassBandValLabels = new TextBlock[3];
        private Border _customEqCard;
        private ComboBox _cmbCustomEq;
        private TextBox _txtCustomEqName;
        private readonly Slider[] _eqSliders = new Slider[6];
        private readonly TextBlock[] _eqDbLabels = new TextBlock[6];
        private Canvas _eqCurveCanvas;
        private Button _btnSaveCustomEq, _btnCreateCustomEq, _btnDeleteCustomEq;

        // Page 2: Touch & Dual
        private ComboBox _cmbLeftDouble, _cmbLeftTriple, _cmbLeftHold;
        private ComboBox _cmbRightDouble, _cmbRightTriple, _cmbRightHold;
        private CheckBox _chipAnc, _chipTrans, _chipOff;
        private Button _btnApplyTouch;
        private ToggleRowView _togDual;
        private StackPanel _dualListPanel;

        // Page 3: Diagnostics
        private ComboBox _cmbThemeMode;
        private ToggleRowView _togSystemAccent, _togAutoConnect, _togMinimizeTray;
        private TextBlock _txtDiagModel, _txtDiagPid, _txtDiagFw, _txtDiagSvc, _txtDiagCaps;
        private TextBox _txtLog;

        // Tray
        private System.Windows.Forms.NotifyIcon _trayIcon;
        private System.Windows.Forms.ToolStripMenuItem _trayHeaderItem;
        private System.Windows.Forms.ToolStripMenuItem _trayGameItem;

        private sealed class ActionOption
        {
            public byte Code;
            public string Label;
            public override string ToString() { return Label; }
        }

        private sealed class CustomEqComboItem
        {
            public readonly CustomEqPreset Preset;
            public CustomEqComboItem(CustomEqPreset p) { Preset = p; }
            public override string ToString() { return Preset.Name + (Preset.Selected ? " (Active)" : ""); }
        }

        private sealed class ToggleRowView
        {
            public Border Root;
            public CheckBox Switch;
            public TextBlock TitleBlock;
            public TextBlock SubBlock;
        }

        private sealed class BatteryGauge
        {
            public Border Card;
            public Path ArcPath;
            public TextBlock PctText;
            public TextBlock SubText;
            public Border BadgeBorder;
            public TextBlock BadgeText;
        }

        private static readonly ActionOption[] DoubleTapOptions = new[]
        {
            new ActionOption { Code = 0x01, Label = "Play / Pause" },
            new ActionOption { Code = 0x06, Label = "Next Track" },
            new ActionOption { Code = 0x05, Label = "Previous Track" },
            new ActionOption { Code = 0x03, Label = "Voice Assistant" },
            new ActionOption { Code = 0x00, Label = "None" }
        };

        private static readonly ActionOption[] TripleTapOptions = new[]
        {
            new ActionOption { Code = 0x06, Label = "Next Track" },
            new ActionOption { Code = 0x05, Label = "Previous Track" },
            new ActionOption { Code = 0x0B, Label = "Volume Up" },
            new ActionOption { Code = 0x0C, Label = "Volume Down" },
            new ActionOption { Code = 0x03, Label = "Voice Assistant" },
            new ActionOption { Code = 0x0D, Label = "Switch Device" },
            new ActionOption { Code = 0x11, Label = "Game Mode" },
            new ActionOption { Code = 0x00, Label = "None" }
        };

        private static readonly ActionOption[] HoldOptions = new[]
        {
            new ActionOption { Code = 0x08, Label = "Noise Control Cycle" },
            new ActionOption { Code = 0x03, Label = "Voice Assistant" },
            new ActionOption { Code = 0x11, Label = "Game Mode" },
            new ActionOption { Code = 0x00, Label = "None" }
        };

        public MainWindow()
        {
            Title = "OpenBuds Control";
            Width = 1040;
            Height = 760;
            MinWidth = 920;
            MinHeight = 660;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable, Segoe UI");

            _palette = WpfTheme.BuildPalette(_themePref, _useSystemAccent);
            Icon = LoadWindowIcon(_palette);
            Resources.MergedDictionaries.Add(WpfTheme.CreateResources(_palette));
            SetResourceReference(BackgroundProperty, "BgCanvas");
            SetResourceReference(ForegroundProperty, "TextPrimary");

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
            _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toastBorder.Visibility = Visibility.Collapsed; };

            _autoConnectTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _autoConnectTimer.Tick += (s, e) => TryAutoConnectTick();

            BuildUi();
            BuildTray();
            ApplyCurrentTheme();
            SwitchPage(0);

            _session.StateChanged += () => Dispatcher.BeginInvoke((Action)UpdateUiFromState);
            _session.LogMessage += line => Dispatcher.BeginInvoke((Action)(() => AppendLog(line)));
            _session.CommandFeedback += (msg, isErr) => Dispatcher.BeginInvoke((Action)(() => ShowToast(msg, isErr)));

            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            Loaded += (s, e) =>
            {
                ApplyWindowChrome();
                DrawScenicBackdrop();
                RefreshDevicesList();
                AutoConnectIfReady();
                _autoConnectTimer.Start();
            };
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
            {
                Dispatcher.BeginInvoke((Action)ApplyCurrentTheme);
            }
        }

        private void ApplyCurrentTheme()
        {
            _palette = WpfTheme.BuildPalette(_themePref, _useSystemAccent);
            WpfTheme.ApplyPalette(Resources, _palette);
            ApplyWindowChrome();
            DrawScenicBackdrop();
            UpdateThemeControlsVisuals();
            UpdateUiFromState();
            RedrawEqCurve();
        }

        private void ApplyWindowChrome()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int dark = _palette.IsDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
                Color c = _palette.SkyTop;
                int captionColor = (c.B << 16) | (c.G << 8) | c.R;
                DwmSetWindowAttribute(hwnd, 35, ref captionColor, sizeof(int));
            }
            catch { }
        }

        private void UpdateThemeControlsVisuals()
        {
            if (_btnThemeCycle != null)
            {
                string modeLabel = _themePref == ThemePreference.SystemAuto
                    ? ("Theme: Auto (" + (_palette.IsDark ? "Dark" : "Light") + ")")
                    : (_themePref == ThemePreference.Dark ? "Theme: Dark" : "Theme: Light");
                _btnThemeCycle.Content = modeLabel;
            }
            if (_scenicSkyOverlay != null)
            {
                _scenicSkyOverlay.Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(_palette.SkyTop, 0.0),
                        new GradientStop(_palette.SkyHorizon, 0.55),
                        new GradientStop(_palette.SkyGlow, 0.78),
                        new GradientStop(_palette.WindowBottom, 1.0)
                    },
                    new Point(0.5, 0), new Point(0.5, 1));
            }
            if (_onboardingCard != null)
            {
                _onboardingCard.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            }
            Icon = LoadWindowIcon(_palette);
            if (_trayIcon != null)
            {
                var old = _trayIcon.Icon;
                _trayIcon.Icon = CreateTrayIcon(_palette);
                if (old != null) old.Dispose();
            }
        }

        private void DrawScenicBackdrop()
        {
            if (_scenicCanvas == null) return;
            double w = _scenicCanvas.ActualWidth;
            double h = _scenicCanvas.ActualHeight;
            if (w < 60 || h < 60) return;

            _scenicCanvas.Children.Clear();

            // Soft dusk horizon glow ellipse behind the distant ridge
            var glow = new Ellipse
            {
                Width = w * 0.58,
                Height = h * 0.28,
                Fill = new RadialGradientBrush(
                    Color.FromArgb((byte)(_palette.IsDark ? 60 : 85), _palette.SkyGlow.R, _palette.SkyGlow.G, _palette.SkyGlow.B),
                    Color.FromArgb(0, _palette.SkyGlow.R, _palette.SkyGlow.G, _palette.SkyGlow.B))
            };
            Canvas.SetLeft(glow, w * 0.45);
            Canvas.SetTop(glow, h * 0.40);
            _scenicCanvas.Children.Add(glow);

            // Layer 1: Distant misty ridge
            var farPts = new[]
            {
                new Point(0, h * 0.62),
                new Point(w * 0.08, h * 0.56),
                new Point(w * 0.16, h * 0.60),
                new Point(w * 0.27, h * 0.53),
                new Point(w * 0.39, h * 0.59),
                new Point(w * 0.52, h * 0.54),
                new Point(w * 0.65, h * 0.60),
                new Point(w * 0.78, h * 0.52),
                new Point(w * 0.90, h * 0.58),
                new Point(w, h * 0.55)
            };
            _scenicCanvas.Children.Add(MakeRidgePath(farPts, w, h, _palette.HillFar));

            // Layer 2: Mid mountain / garden slopes
            var midPts = new[]
            {
                new Point(0, h * 0.70),
                new Point(w * 0.11, h * 0.63),
                new Point(w * 0.22, h * 0.69),
                new Point(w * 0.35, h * 0.65),
                new Point(w * 0.48, h * 0.73),
                new Point(w * 0.63, h * 0.64),
                new Point(w * 0.77, h * 0.69),
                new Point(w * 0.91, h * 0.61),
                new Point(w, h * 0.66)
            };
            _scenicCanvas.Children.Add(MakeRidgePath(midPts, w, h, _palette.HillMid));

            // Layer 3: Near valley slope
            var nearPts = new[]
            {
                new Point(0, h * 0.73),
                new Point(w * 0.14, h * 0.79),
                new Point(w * 0.28, h * 0.85),
                new Point(w * 0.44, h * 0.87),
                new Point(w * 0.62, h * 0.80),
                new Point(w * 0.81, h * 0.76),
                new Point(w, h * 0.71)
            };
            _scenicCanvas.Children.Add(MakeRidgePath(nearPts, w, h, _palette.HillNear));

            // Layer 4: Minimalist garden / pine horizon silhouette
            var foliageFig = new PathFigure { StartPoint = new Point(0, h), IsClosed = true };
            foliageFig.Segments.Add(new LineSegment(new Point(0, h * 0.84), true));
            int treeCount = Math.Max(26, (int)(w / 26));
            for (int i = 0; i < treeCount; i++)
            {
                double x0 = (w * i) / treeCount;
                double xm = (w * (i + 0.5)) / treeCount;
                double x1 = (w * (i + 1.0)) / treeCount;
                // Gentle dip in center valley, higher garden/pine silhouettes on left and right edges
                double edgeFactor = Math.Abs((i / (double)treeCount) - 0.5) * 2.0;
                double baseH = h * (0.94 - 0.08 * edgeFactor);
                double tipH = baseH - (14 + ((i * 19) % 24)) * (0.55 + 0.55 * edgeFactor);
                foliageFig.Segments.Add(new LineSegment(new Point(x0, baseH), true));
                foliageFig.Segments.Add(new LineSegment(new Point(xm, tipH), true));
                foliageFig.Segments.Add(new LineSegment(new Point(x1, baseH), true));
            }
            foliageFig.Segments.Add(new LineSegment(new Point(w, h), true));

            var foliageGeo = new PathGeometry();
            foliageGeo.Figures.Add(foliageFig);
            _scenicCanvas.Children.Add(new Path { Data = foliageGeo, Fill = new SolidColorBrush(_palette.Foliage) });
        }

        private static Path MakeRidgePath(Point[] pts, double w, double h, Color fill)
        {
            var fig = new PathFigure { StartPoint = new Point(0, h), IsClosed = true };
            foreach (Point p in pts) fig.Segments.Add(new LineSegment(p, true));
            fig.Segments.Add(new LineSegment(new Point(w, h), true));
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            return new Path { Data = geo, Fill = new SolidColorBrush(fill) };
        }

        private void BuildUi()
        {
            var outer = new Grid();
            Content = outer;

            // Layer 0: Minimal scenic sky + layered garden/mountain vector background
            _scenicSkyOverlay = new Border { IsHitTestVisible = false };
            _scenicCanvas = new Canvas { IsHitTestVisible = false, Opacity = 0.68 };
            _scenicCanvas.SizeChanged += (s, e) => DrawScenicBackdrop();
            outer.Children.Add(_scenicSkyOverlay);
            outer.Children.Add(_scenicCanvas);

            // Layer 1: App Layout
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(228) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            outer.Children.Add(root);

            // === LEFT SIDEBAR ===
            var sidebar = new Border
            {
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(14, 18, 14, 16)
            };
            sidebar.SetResourceReference(Border.BackgroundProperty, "BgSidebar");
            sidebar.SetResourceReference(Border.BorderBrushProperty, "SidebarBorder");
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            var sideDock = new DockPanel();
            sidebar.Child = sideDock;

            // Brand header
            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 0, 22) };
            DockPanel.SetDock(brandRow, Dock.Top);
            var logoBox = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 11, 0)
            };
            logoBox.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
            var logoPath = new Path
            {
                Data = Geometry.Parse("M9,3 A4,4 0 0,1 15,7 C15,10 13,11 13,14 V20 H10 V13 C10,11 7,10 7,7 A4,4 0 0,1 9,3 Z"),
                StrokeThickness = 1.9,
                Width = 19,
                Height = 19,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            logoPath.SetResourceReference(Shape.StrokeProperty, "AccentOnTextBrush");
            logoBox.Child = logoPath;

            var brandTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var appTitle = new TextBlock { Text = "OpenBuds", FontSize = 15, FontWeight = FontWeights.Bold };
            appTitle.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            var appSub = new TextBlock { Text = "for realme • OnePlus • OPPO", FontSize = 10.5 };
            appSub.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            brandTitles.Children.Add(appTitle);
            brandTitles.Children.Add(appSub);
            brandRow.Children.Add(logoBox);
            brandRow.Children.Add(brandTitles);
            sideDock.Children.Add(brandRow);

            // Sidebar footer status card + Theme quick switch
            var footerStack = new StackPanel();
            DockPanel.SetDock(footerStack, Dock.Bottom);

            _btnThemeCycle = new Button
            {
                Content = "Theme: Auto",
                Height = 32,
                FontSize = 11.5,
                Style = (Style)Resources["SecondaryButton"],
                Margin = new Thickness(0, 0, 0, 8),
                ToolTip = "Click to cycle: System (Auto) -> Light -> Dark"
            };
            _btnThemeCycle.Click += (s, e) =>
            {
                _themePref = (ThemePreference)(((int)_themePref + 1) % 3);
                if (_cmbThemeMode != null) _cmbThemeMode.SelectedIndex = (int)_themePref;
                ApplyCurrentTheme();
            };
            footerStack.Children.Add(_btnThemeCycle);

            var sideFooter = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 10)
            };
            sideFooter.SetResourceReference(Border.BackgroundProperty, "BgCard");
            sideFooter.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            var sfStack = new StackPanel();
            var sfRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };
            _sideDot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) };
            _sideDot.SetResourceReference(Shape.FillProperty, "RedBrush");
            _sideStatusText = new TextBlock { Text = "Disconnected", FontSize = 12, FontWeight = FontWeights.SemiBold };
            _sideStatusText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            sfRow.Children.Add(_sideDot);
            sfRow.Children.Add(_sideStatusText);
            _sideModelText = new TextBlock { Text = "Waiting for earbuds", FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
            _sideModelText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            sfStack.Children.Add(sfRow);
            sfStack.Children.Add(_sideModelText);
            sideFooter.Child = sfStack;
            footerStack.Children.Add(sideFooter);
            sideDock.Children.Add(footerStack);

            // Nav items
            var navStack = new StackPanel();
            string[] navNames = { "Overview & ANC", "Sound & EQ", "Touch & Dual", "Diagnostics" };
            string[] navIcons =
            {
                "M12,3 A9,9 0 1,0 21,12 A9,9 0 1,0 12,3 M12,7 A5,5 0 1,1 7,12",
                "M4,15 L4,9 M8,18 L8,6 M12,15 L12,9 M16,19 L16,5 M20,14 L20,10",
                "M9,11 V6 A3,3 0 0,1 15,6 V11 M7,11 H17 V18 A4,4 0 0,1 13,22 H11 A4,4 0 0,1 7,18 Z",
                "M4,17 L9,12 L4,7 M12,19 H20"
            };

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var rowGrid = new Grid { Height = 44, Margin = new Thickness(0, 0, 0, 4) };
                var ind = new Border
                {
                    Width = 3.5,
                    Height = 20,
                    CornerRadius = new CornerRadius(2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(2, 0, 0, 0),
                    Visibility = Visibility.Collapsed
                };
                ind.SetResourceReference(Border.BackgroundProperty, "AccentBrush");

                var btn = new Button
                {
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Cursor = Cursors.Hand,
                    Padding = new Thickness(14, 0, 10, 0)
                };
                var contentStack = new StackPanel { Orientation = Orientation.Horizontal };
                var iconPath = new Path
                {
                    Data = Geometry.Parse(navIcons[i]),
                    StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Width = 18,
                    Height = 18,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 0, 11, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                iconPath.SetResourceReference(Shape.StrokeProperty, "TextSecondary");
                var lbl = new TextBlock
                {
                    Text = navNames[i],
                    FontSize = 13,
                    VerticalAlignment = VerticalAlignment.Center
                };
                lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                contentStack.Children.Add(iconPath);
                contentStack.Children.Add(lbl);
                btn.Content = contentStack;
                btn.Template = CreateNavButtonTemplate();
                btn.Click += (s, e) => SwitchPage(idx);

                rowGrid.Children.Add(btn);
                rowGrid.Children.Add(ind);
                _navBtns[i] = btn;
                _navIndicators[i] = ind;
                navStack.Children.Add(rowGrid);
            }
            sideDock.Children.Add(navStack);

            // === MAIN CONTENT AREA ===
            var mainDock = new DockPanel { Margin = new Thickness(24, 18, 24, 18) };
            Grid.SetColumn(mainDock, 1);
            root.Children.Add(mainDock);

            // Top Header & Device Controls
            var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            DockPanel.SetDock(topGrid, Dock.Top);
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _pageTitleText = new TextBlock { Text = "Overview & ANC", FontSize = 22, FontWeight = FontWeights.Bold };
            _pageTitleText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _pageSubText = new TextBlock { Text = "Noise cancellation, battery status & smart audio modes", FontSize = 12.5, Margin = new Thickness(0, 2, 0, 0) };
            _pageSubText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            titleStack.Children.Add(_pageTitleText);
            titleStack.Children.Add(_pageSubText);
            Grid.SetColumn(titleStack, 0);
            topGrid.Children.Add(titleStack);

            var devControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _cmbDevices = new ComboBox { Width = 240, Height = 36, Margin = new Thickness(0, 0, 8, 0) };
            _btnScan = new Button { Content = "Scan", Height = 36, Style = (Style)Resources["SecondaryButton"], Margin = new Thickness(0, 0, 8, 0) };
            _btnScan.Click += (s, e) => RefreshDevicesList();
            _btnConnect = new Button { Content = "Connect", Height = 36, MinWidth = 96, Style = (Style)Resources["PrimaryButton"], Margin = new Thickness(0, 0, 8, 0) };
            _btnConnect.Click += (s, e) => ToggleConnection();
            _btnSync = new Button { Content = "↻", ToolTip = "Refresh all status from earbuds", Width = 36, Height = 36, Style = (Style)Resources["SecondaryButton"] };
            _btnSync.Click += (s, e) => _session.RefreshAll();

            devControls.Children.Add(_cmbDevices);
            devControls.Children.Add(_btnScan);
            devControls.Children.Add(_btnConnect);
            devControls.Children.Add(_btnSync);
            Grid.SetColumn(devControls, 1);
            topGrid.Children.Add(devControls);
            mainDock.Children.Add(topGrid);

            // Toast notification banner
            _toastBorder = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };
            DockPanel.SetDock(_toastBorder, Dock.Top);
            _toastText = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            _toastText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            _toastBorder.Child = _toastText;
            mainDock.Children.Add(_toastBorder);

            // Disconnected Onboarding Banner
            _onboardingCard = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 14, 18, 14),
                Margin = new Thickness(0, 0, 0, 14)
            };
            _onboardingCard.SetResourceReference(Border.BackgroundProperty, "BgCard");
            _onboardingCard.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            DockPanel.SetDock(_onboardingCard, Dock.Top);

            var obGrid = new Grid();
            obGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            obGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var obTextStack = new StackPanel();
            var obHdr = new TextBlock
            {
                Text = "Ready to connect your earbuds",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold
            };
            obHdr.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            _onboardingMsg = new TextBlock
            {
                Text = "Open your charging case lid (or wear an earbud) so Windows audio connects, then click Connect.",
                FontSize = 12,
                Margin = new Thickness(0, 3, 12, 0),
                TextWrapping = TextWrapping.Wrap
            };
            _onboardingMsg.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            obTextStack.Children.Add(obHdr);
            obTextStack.Children.Add(_onboardingMsg);
            obGrid.Children.Add(obTextStack);

            var obBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var btnWinBt = new Button { Content = "Windows Bluetooth", Height = 34, Style = (Style)Resources["SecondaryButton"], Margin = new Thickness(0, 0, 8, 0) };
            btnWinBt.Click += (s, e) => { try { Process.Start("ms-settings:bluetooth"); } catch { } };
            var btnQuickConn = new Button { Content = "Connect Now", Height = 34, Style = (Style)Resources["PrimaryButton"] };
            btnQuickConn.Click += (s, e) => ToggleConnection();
            obBtns.Children.Add(btnWinBt);
            obBtns.Children.Add(btnQuickConn);
            Grid.SetColumn(obBtns, 1);
            obGrid.Children.Add(obBtns);
            _onboardingCard.Child = obGrid;
            mainDock.Children.Add(_onboardingCard);

            // Battery Strip
            var batGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            DockPanel.SetDock(batGrid, Dock.Top);
            batGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            batGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            batGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            batGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            batGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _gaugeL = CreateBatteryGauge("Left Earbud", isCase: false);
            _gaugeR = CreateBatteryGauge("Right Earbud", isCase: false);
            _gaugeC = CreateBatteryGauge("Charging Case", isCase: true);
            Grid.SetColumn(_gaugeL.Card, 0);
            Grid.SetColumn(_gaugeR.Card, 2);
            Grid.SetColumn(_gaugeC.Card, 4);
            batGrid.Children.Add(_gaugeL.Card);
            batGrid.Children.Add(_gaugeR.Card);
            batGrid.Children.Add(_gaugeC.Card);
            mainDock.Children.Add(batGrid);

            // Pages Host
            var pagesHost = new Grid();
            _pages[0] = BuildOverviewPage();
            _pages[1] = BuildSoundPage();
            _pages[2] = BuildTouchPage();
            _pages[3] = BuildDiagPage();
            foreach (var p in _pages) pagesHost.Children.Add(p);
            mainDock.Children.Add(pagesHost);
        }

        private UIElement BuildOverviewPage()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var stack = new StackPanel();
            sv.Content = stack;

            // Noise Control Card
            _ancWrapCard = MakeCard();
            var ancStack = new StackPanel();
            _ancWrapCard.Child = ancStack;
            ancStack.Children.Add(MakeCardTitle("NOISE CONTROL"));

            var modeBar = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(4),
                Margin = new Thickness(0, 10, 0, 0)
            };
            modeBar.SetResourceReference(Border.BackgroundProperty, "SegmentBg");

            var modeGrid = new Grid();
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _btnAncOn = MakeSegmentButton("Noise Cancellation");
            _btnAncOff = MakeSegmentButton("Off");
            _btnAncTrans = MakeSegmentButton("Transparency");
            _btnAncOn.Click += (s, e) => _session.SetAncMode("ANC-Deep");
            _btnAncOff.Click += (s, e) => _session.SetAncMode("Off");
            _btnAncTrans.Click += (s, e) => _session.SetAncMode("Transparency");

            Grid.SetColumn(_btnAncOn, 0);
            Grid.SetColumn(_btnAncOff, 1);
            Grid.SetColumn(_btnAncTrans, 2);
            modeGrid.Children.Add(_btnAncOn);
            modeGrid.Children.Add(_btnAncOff);
            modeGrid.Children.Add(_btnAncTrans);
            modeBar.Child = modeGrid;
            ancStack.Children.Add(modeBar);

            // ANC Intensity Row
            _ancIntensityRow = new Border { Margin = new Thickness(0, 12, 0, 0) };
            var intDock = new DockPanel();
            _ancIntensityRow.Child = intDock;

            _txtSmartActive = new TextBlock
            {
                Text = "",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            _txtSmartActive.SetResourceReference(TextBlock.ForegroundProperty, "GreenBrush");
            DockPanel.SetDock(_txtSmartActive, Dock.Right);
            intDock.Children.Add(_txtSmartActive);

            var lvlBar = new StackPanel { Orientation = Orientation.Horizontal };
            var lvlLbl = new TextBlock { Text = "Intensity:", FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            lvlLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            lvlBar.Children.Add(lvlLbl);

            _btnLvlSmart = MakePillOption("Smart");
            _btnLvlDeep = MakePillOption("Deep");
            _btnLvlMed = MakePillOption("Medium");
            _btnLvlLight = MakePillOption("Light");
            _btnLvlAdaptive = MakePillOption("Adaptive");
            _btnLvlAdaptive.Visibility = Visibility.Collapsed;
            _btnLvlSmart.Click += (s, e) => _session.SetAncMode("ANC-Smart");
            _btnLvlDeep.Click += (s, e) => _session.SetAncMode("ANC-Deep");
            _btnLvlMed.Click += (s, e) => _session.SetAncMode("ANC-Medium");
            _btnLvlLight.Click += (s, e) => _session.SetAncMode("ANC-Light");
            _btnLvlAdaptive.Click += (s, e) => _session.SetAncMode("Adaptive");
            lvlBar.Children.Add(_btnLvlSmart);
            lvlBar.Children.Add(_btnLvlDeep);
            lvlBar.Children.Add(_btnLvlMed);
            lvlBar.Children.Add(_btnLvlLight);
            lvlBar.Children.Add(_btnLvlAdaptive);
            intDock.Children.Add(lvlBar);
            ancStack.Children.Add(_ancIntensityRow);
            stack.Children.Add(_ancWrapCard);

            // Smart Features Card
            _featWrapCard = MakeCard();
            var featStack = new StackPanel();
            _featWrapCard.Child = featStack;
            featStack.Children.Add(MakeCardTitle("SMART FEATURES & AUDIO MODES"));

            var featGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            featGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            featGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            featGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 4; r++) featGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _togGame = MakeToggleRow("Game Mode", "55ms ultra-low latency sync for gaming");
            _togWind = MakeToggleRow("Wind Noise Reduction", "Attenuate outdoor wind gusts during ANC");
            _togVocal = MakeToggleRow("Vocal Enhancement", "Boost voice clarity in Transparency mode");
            _togWear = MakeToggleRow("In-Ear Detection", "Auto pause & resume when removing buds");
            _togHiRes = MakeToggleRow("Hi-Res Audio", "Enable high-bitrate LDAC / LHDC codec");
            _togSpatial = MakeToggleRow("3D Spatial Audio", "Immersive surround audio (Air 6 Pro only)");
            _togAutoAnswer = MakeToggleRow("Auto-Answer Calls", "Automatically pick up when putting on buds");
            _togVolEnhance = MakeToggleRow("Volume Enhancer", "Extra output loudness headroom");

            _togGame.Switch.Click += (s, e) =>
            {
                if (_updatingUi) return;
                var snap = _session.Snapshot();
                byte gid = (snap.Profile != null && snap.Profile.GameId > 0)
                    ? snap.Profile.GameId
                    : (snap.SupportedCommands.Contains(0x0423) ? OppoProtocol.FEAT_GAME_MODE_MAIN : OppoProtocol.FEAT_GAME_MODE);
                _session.SetSwitch(gid, _togGame.Switch.IsChecked == true);
            };
            _togWind.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_WIND_NOISE, _togWind.Switch.IsChecked == true); };
            _togVocal.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_VOICE_BOOST, _togVocal.Switch.IsChecked == true); };
            _togWear.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_WEAR, _togWear.Switch.IsChecked == true); };
            _togHiRes.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_HIRES, _togHiRes.Switch.IsChecked == true); };
            _togSpatial.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_SPATIAL, _togSpatial.Switch.IsChecked == true); };
            _togAutoAnswer.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_AUTO_ANSWER, _togAutoAnswer.Switch.IsChecked == true); };
            _togVolEnhance.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetVolumeEnhancer(_togVolEnhance.Switch.IsChecked == true); };

            PlaceInGrid(featGrid, _togGame.Root, 0, 0);
            PlaceInGrid(featGrid, _togWind.Root, 0, 2);
            PlaceInGrid(featGrid, _togVocal.Root, 1, 0);
            PlaceInGrid(featGrid, _togWear.Root, 1, 2);
            PlaceInGrid(featGrid, _togHiRes.Root, 2, 0);
            PlaceInGrid(featGrid, _togSpatial.Root, 2, 2);
            PlaceInGrid(featGrid, _togAutoAnswer.Root, 3, 0);
            PlaceInGrid(featGrid, _togVolEnhance.Root, 3, 2);

            featStack.Children.Add(featGrid);
            stack.Children.Add(_featWrapCard);

            // Utilities Card
            _utilWrapCard = MakeCard();
            var utilStack = new StackPanel();
            _utilWrapCard.Child = utilStack;
            utilStack.Children.Add(MakeCardTitle("EARBUD TOOLS"));

            var utilRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            _btnFindBuds = new Button { Content = "Find My Earbuds (Ring)", Height = 36, Style = (Style)Resources["SecondaryButton"], Margin = new Thickness(0, 0, 10, 0) };
            _btnFindBuds.Click += (s, e) =>
            {
                _isRinging = !_isRinging;
                _btnFindBuds.Content = _isRinging ? "Stop Ringing" : "Find My Earbuds (Ring)";
                _btnFindBuds.Style = (Style)Resources[_isRinging ? "DangerButton" : "SecondaryButton"];
                _session.SetFindBuds(_isRinging);
            };
            _btnFitTest = new Button { Content = "Ear Tip Fit Test", Height = 36, Style = (Style)Resources["SecondaryButton"], Margin = new Thickness(0, 0, 14, 0) };
            _btnFitTest.Click += (s, e) =>
            {
                _txtFitResult.Text = "Testing ear seal — keep both earbuds in your ears...";
                _session.SetFitTest(true);
            };
            _txtFitResult = new TextBlock { Text = "", FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _txtFitResult.SetResourceReference(TextBlock.ForegroundProperty, "GreenBrush");

            utilRow.Children.Add(_btnFindBuds);
            utilRow.Children.Add(_btnFitTest);
            utilRow.Children.Add(_txtFitResult);
            utilStack.Children.Add(utilRow);
            stack.Children.Add(_utilWrapCard);

            return sv;
        }

        private UIElement BuildSoundPage()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var stack = new StackPanel();
            sv.Content = stack;

            // Master Sound Presets
            var eqCard = MakeCard();
            var eqStack = new StackPanel();
            eqCard.Child = eqStack;
            eqStack.Children.Add(MakeCardTitle("MASTER SOUND PRESETS"));

            var presetGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            for (int i = 0; i < 4; i++)
            {
                if (i > 0) presetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                presetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            string[] titles = { "Balanced", "Bass Boost", "Clear Vocals", "Clear Bass" };
            string[] descs = { "Natural studio curve", "Deep punchy lows", "Crisp voice presence", "Clean sub-bass lift" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var btn = new Button
                {
                    Height = 64,
                    Cursor = Cursors.Hand,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(14, 10, 14, 10)
                };
                var sp = new StackPanel();
                var tBlk = new TextBlock { Text = titles[i], FontSize = 13.5, FontWeight = FontWeights.SemiBold };
                var dBlk = new TextBlock { Text = descs[i], FontSize = 11, Opacity = 0.72, Margin = new Thickness(0, 2, 0, 0) };
                sp.Children.Add(tBlk);
                sp.Children.Add(dBlk);
                btn.Content = sp;
                btn.Template = CreateSelectableCardTemplate();
                btn.Click += (s, e) => _session.SetEqPreset(_eqPresetSlotIds[idx]);
                _eqPresetTitleBlocks[i] = tBlk;
                _eqPresetDescBlocks[i] = dBlk;
                _eqPresetCards[i] = btn;
                Grid.SetColumn(btn, i * 2);
                presetGrid.Children.Add(btn);
            }
            eqStack.Children.Add(presetGrid);
            stack.Children.Add(eqCard);

            // Dynamic Bass Engine (supports both 1-slider BassWave & 3-band Dynamic Sound)
            var bassCard = MakeCard();
            var bassStack = new StackPanel();
            bassCard.Child = bassStack;
            bassStack.Children.Add(MakeCardTitle("DYNAMIC BASS / SOUND ENGINE"));

            _togBass = MakeToggleRow("Dynamic Bass", "Real-time low-frequency enhancement");
            _togBass.Root.Margin = new Thickness(0, 10, 0, 8);
            _togBass.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_BASS_WAVE, _togBass.Switch.IsChecked == true); };
            bassStack.Children.Add(_togBass.Root);

            _singleBassGrid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            _singleBassGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            _singleBassGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _singleBassGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
            var sbLbl = new TextBlock { Text = "Bass Level", FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
            sbLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            _singleBassGrid.Children.Add(sbLbl);

            _sldBass = new Slider
            {
                Minimum = -5,
                Maximum = 5,
                Value = 0,
                IsSnapToTickEnabled = true,
                TickFrequency = 1,
                Style = (Style)Resources["DarkSlider"],
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 12, 0)
            };
            _sldBass.ValueChanged += (s, e) => _txtBassVal.Text = ((int)_sldBass.Value).ToString("+#;-#;0");
            _sldBass.PreviewMouseUp += (s, e) => { if (!_updatingUi) _session.SetBassLevel((sbyte)_sldBass.Value); };
            _sldBass.KeyUp += (s, e) => { if (!_updatingUi) _session.SetBassLevel((sbyte)_sldBass.Value); };
            Grid.SetColumn(_sldBass, 1);
            _singleBassGrid.Children.Add(_sldBass);

            _txtBassVal = new TextBlock
            {
                Text = "0",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _txtBassVal.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            Grid.SetColumn(_txtBassVal, 2);
            _singleBassGrid.Children.Add(_txtBassVal);
            bassStack.Children.Add(_singleBassGrid);

            _threeBandBassGrid = new Grid { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
            string[] bandNames = { "Bass (Low)", "Vocals (Mid)", "Treble (High)" };
            for (int b = 0; b < 3; b++)
            {
                _threeBandBassGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(34) });
            }
            _threeBandBassGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            _threeBandBassGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _threeBandBassGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });

            for (int b = 0; b < 3; b++)
            {
                byte bandNum = (byte)(b + 1);
                var bLbl = new TextBlock { Text = bandNames[b], FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
                bLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                PlaceInGrid(_threeBandBassGrid, bLbl, b, 0);

                var bVal = new TextBlock { Text = "0", FontSize = 14, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
                bVal.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                var bSld = new Slider { Minimum = -5, Maximum = 5, Value = 0, IsSnapToTickEnabled = true, TickFrequency = 1, Style = (Style)Resources["DarkSlider"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 12, 0) };
                bSld.ValueChanged += (s, e) => bVal.Text = ((int)bSld.Value).ToString("+#;-#;0");
                bSld.PreviewMouseUp += (s, e) => { if (!_updatingUi) _session.SetBassLevel((sbyte)bSld.Value, bandNum); };
                bSld.KeyUp += (s, e) => { if (!_updatingUi) _session.SetBassLevel((sbyte)bSld.Value, bandNum); };
                PlaceInGrid(_threeBandBassGrid, bSld, b, 1);
                PlaceInGrid(_threeBandBassGrid, bVal, b, 2);
                _bassBandSliders[b] = bSld;
                _bassBandValLabels[b] = bVal;
            }
            bassStack.Children.Add(_threeBandBassGrid);
            stack.Children.Add(bassCard);

            // Custom 6-Band Equalizer
            _customEqCard = MakeCard();
            var custStack = new StackPanel();
            _customEqCard.Child = custStack;
            custStack.Children.Add(MakeCardTitle("CUSTOM 6-BAND EQUALIZER"));

            var eqTop = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 12) };
            _cmbCustomEq = new ComboBox { Width = 175, Height = 34, Margin = new Thickness(0, 0, 8, 0) };
            _cmbCustomEq.SelectionChanged += (s, e) => LoadSelectedCustomEqToSliders();
            _txtCustomEqName = new TextBox { Text = "My Custom EQ", Width = 155, Height = 34, Style = (Style)Resources["DarkTextBox"], Margin = new Thickness(0, 0, 8, 0) };
            _btnSaveCustomEq = new Button { Content = "Save & Apply", Height = 34, Style = (Style)Resources["PrimaryButton"], Margin = new Thickness(0, 0, 8, 0) };
            _btnSaveCustomEq.Click += (s, e) => SaveCustomEq(isNew: false);
            _btnCreateCustomEq = new Button { Content = "Add New", Height = 34, Style = (Style)Resources["SecondaryButton"], Margin = new Thickness(0, 0, 8, 0) };
            _btnCreateCustomEq.Click += (s, e) => SaveCustomEq(isNew: true);
            _btnDeleteCustomEq = new Button { Content = "Delete", Height = 34, Style = (Style)Resources["DangerButton"] };
            _btnDeleteCustomEq.Click += (s, e) => DeleteSelectedCustomEq();
            eqTop.Children.Add(_cmbCustomEq);
            eqTop.Children.Add(_txtCustomEqName);
            eqTop.Children.Add(_btnSaveCustomEq);
            eqTop.Children.Add(_btnCreateCustomEq);
            eqTop.Children.Add(_btnDeleteCustomEq);
            custStack.Children.Add(eqTop);

            var curveHost = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Height = 96,
                Margin = new Thickness(0, 0, 0, 14),
                ClipToBounds = true
            };
            curveHost.SetResourceReference(Border.BackgroundProperty, "InputBg");
            curveHost.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            _eqCurveCanvas = new Canvas();
            _eqCurveCanvas.SizeChanged += (s, e) => RedrawEqCurve();
            curveHost.Child = _eqCurveCanvas;
            custStack.Children.Add(curveHost);

            var slidersGrid = new Grid();
            string[] freqs = { "62 Hz", "250 Hz", "1 kHz", "4 kHz", "8 kHz", "16 kHz" };
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                slidersGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                var dbLbl = new TextBlock { Text = "0 dB", FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) };
                dbLbl.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                var sld = new Slider
                {
                    Minimum = -6,
                    Maximum = 6,
                    Value = 0,
                    IsSnapToTickEnabled = true,
                    TickFrequency = 1,
                    Height = 128,
                    Style = (Style)Resources["DarkVerticalSlider"],
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                sld.ValueChanged += (s, e) =>
                {
                    dbLbl.Text = ((int)sld.Value).ToString("+#;-#;0") + " dB";
                    RedrawEqCurve();
                };
                var fLbl = new TextBlock { Text = freqs[i], FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
                fLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                col.Children.Add(dbLbl);
                col.Children.Add(sld);
                col.Children.Add(fLbl);
                _eqDbLabels[idx] = dbLbl;
                _eqSliders[idx] = sld;
                Grid.SetColumn(col, i);
                slidersGrid.Children.Add(col);
            }
            custStack.Children.Add(slidersGrid);
            stack.Children.Add(_customEqCard);

            return sv;
        }

        private UIElement BuildTouchPage()
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var stack = new StackPanel();
            sv.Content = stack;

            var touchCard = MakeCard();
            var touchStack = new StackPanel();
            touchCard.Child = touchStack;
            touchStack.Children.Add(MakeCardTitle("TOUCH CONTROLS"));

            var lrGrid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            lrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            lrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            lrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _cmbLeftDouble = new ComboBox { Height = 34 };
            _cmbLeftTriple = new ComboBox { Height = 34 };
            _cmbLeftHold = new ComboBox { Height = 34 };
            _cmbRightDouble = new ComboBox { Height = 34 };
            _cmbRightTriple = new ComboBox { Height = 34 };
            _cmbRightHold = new ComboBox { Height = 34 };

            PopulateOptions(_cmbLeftDouble, DoubleTapOptions);
            PopulateOptions(_cmbRightDouble, DoubleTapOptions);
            PopulateOptions(_cmbLeftTriple, TripleTapOptions);
            PopulateOptions(_cmbRightTriple, TripleTapOptions);
            PopulateOptions(_cmbLeftHold, HoldOptions);
            PopulateOptions(_cmbRightHold, HoldOptions);

            var leftPanel = BuildEarbudTouchColumn("L", "Left Earbud", _cmbLeftDouble, _cmbLeftTriple, _cmbLeftHold);
            var rightPanel = BuildEarbudTouchColumn("R", "Right Earbud", _cmbRightDouble, _cmbRightTriple, _cmbRightHold);
            Grid.SetColumn(leftPanel, 0);
            Grid.SetColumn(rightPanel, 2);
            lrGrid.Children.Add(leftPanel);
            lrGrid.Children.Add(rightPanel);
            touchStack.Children.Add(lrGrid);

            var cycleDock = new DockPanel { Margin = new Thickness(0, 16, 0, 0) };
            _btnApplyTouch = new Button { Content = "Apply Touch Settings", Height = 36, Style = (Style)Resources["PrimaryButton"] };
            _btnApplyTouch.Click += (s, e) => ApplyTouchSettings();
            DockPanel.SetDock(_btnApplyTouch, Dock.Right);
            cycleDock.Children.Add(_btnApplyTouch);

            var chipsStack = new StackPanel { Orientation = Orientation.Vertical };
            var cycLbl = new TextBlock { Text = "Long-press noise control cycle (pick at least 2)", FontSize = 12, Margin = new Thickness(0, 0, 0, 8) };
            cycLbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            chipsStack.Children.Add(cycLbl);

            var chipsRow = new StackPanel { Orientation = Orientation.Horizontal };
            _chipAnc = new CheckBox { Content = "ANC On", IsChecked = true, Style = (Style)Resources["PillChip"], Margin = new Thickness(0, 0, 8, 0) };
            _chipTrans = new CheckBox { Content = "Transparency", IsChecked = true, Style = (Style)Resources["PillChip"], Margin = new Thickness(0, 0, 8, 0) };
            _chipOff = new CheckBox { Content = "Off", IsChecked = true, Style = (Style)Resources["PillChip"] };
            chipsRow.Children.Add(_chipAnc);
            chipsRow.Children.Add(_chipTrans);
            chipsRow.Children.Add(_chipOff);
            chipsStack.Children.Add(chipsRow);
            cycleDock.Children.Add(chipsStack);
            touchStack.Children.Add(cycleDock);
            stack.Children.Add(touchCard);

            // Dual Device Card
            var dualCard = MakeCard();
            var dualStack = new StackPanel();
            dualCard.Child = dualStack;
            dualStack.Children.Add(MakeCardTitle("DUAL-DEVICE CONNECTION (MULTIPOINT)"));

            _togDual = MakeToggleRow("Dual-Device Connection", "Keep earbuds simultaneously paired to two devices");
            _togDual.Root.Margin = new Thickness(0, 10, 0, 12);
            _togDual.Switch.Click += (s, e) => { if (!_updatingUi) _session.SetSwitch(OppoProtocol.FEAT_DUAL, _togDual.Switch.IsChecked == true); };
            dualStack.Children.Add(_togDual.Root);

            _dualListPanel = new StackPanel();
            dualStack.Children.Add(_dualListPanel);
            stack.Children.Add(dualCard);

            return sv;
        }

        private Border BuildEarbudTouchColumn(string badge, string title, ComboBox dbl, ComboBox trp, ComboBox hld)
        {
            var box = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14)
            };
            box.SetResourceReference(Border.BackgroundProperty, "RowBg");
            box.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var sp = new StackPanel();
            var hdr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var bdg = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 8, 0) };
            bdg.SetResourceReference(Border.BackgroundProperty, "AccentDimBrush");
            var bdgTxt = new TextBlock { Text = badge, FontSize = 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            bdgTxt.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            bdg.Child = bdgTxt;

            var titleTxt = new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            titleTxt.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            hdr.Children.Add(bdg);
            hdr.Children.Add(titleTxt);
            sp.Children.Add(hdr);

            sp.Children.Add(MakeGesturePickerRow("Double Tap", dbl));
            sp.Children.Add(MakeGesturePickerRow("Triple Tap", trp));
            sp.Children.Add(MakeGesturePickerRow("Long Press (1s)", hld));

            box.Child = sp;
            return box;
        }

        private static UIElement MakeGesturePickerRow(string label, ComboBox cmb)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var tb = new TextBlock { Text = label, FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            Grid.SetColumn(cmb, 1);
            g.Children.Add(tb);
            g.Children.Add(cmb);
            return g;
        }

        private UIElement BuildDiagPage()
        {
            var dock = new DockPanel();

            var prefCard = MakeCard();
            DockPanel.SetDock(prefCard, Dock.Top);
            var pStack = new StackPanel();
            prefCard.Child = pStack;
            pStack.Children.Add(MakeCardTitle("APPEARANCE, PREFERENCES & TELEMETRY"));

            // Theme row
            var themeRow = new Grid { Margin = new Thickness(0, 10, 0, 10) };
            themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            themeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var modeBox = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11), Padding = new Thickness(14, 10, 14, 10) };
            modeBox.SetResourceReference(Border.BackgroundProperty, "RowBg");
            modeBox.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            var mDock = new DockPanel();
            _cmbThemeMode = new ComboBox { Width = 148, Height = 32, VerticalAlignment = VerticalAlignment.Center };
            _cmbThemeMode.Items.Add("System (Auto)");
            _cmbThemeMode.Items.Add("Light Mode");
            _cmbThemeMode.Items.Add("Dark Mode");
            _cmbThemeMode.SelectedIndex = 0;
            _cmbThemeMode.SelectionChanged += (s, e) =>
            {
                if (_cmbThemeMode.SelectedIndex >= 0)
                {
                    _themePref = (ThemePreference)_cmbThemeMode.SelectedIndex;
                    ApplyCurrentTheme();
                }
            };
            DockPanel.SetDock(_cmbThemeMode, Dock.Right);
            mDock.Children.Add(_cmbThemeMode);
            var mTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            var mT1 = new TextBlock { Text = "Appearance Mode", FontSize = 13, FontWeight = FontWeights.SemiBold };
            mT1.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            var mT2 = new TextBlock { Text = "Follow Windows Light/Dark setting or override", FontSize = 11 };
            mT2.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            mTxt.Children.Add(mT1);
            mTxt.Children.Add(mT2);
            mDock.Children.Add(mTxt);
            modeBox.Child = mDock;
            Grid.SetColumn(modeBox, 0);
            themeRow.Children.Add(modeBox);

            _togSystemAccent = MakeToggleRow("Sync Windows Theme Accent", "Harmonize colors with your selected Windows theme");
            _togSystemAccent.Switch.IsChecked = true;
            _togSystemAccent.Root.Margin = new Thickness(0);
            _togSystemAccent.Switch.Click += (s, e) =>
            {
                _useSystemAccent = _togSystemAccent.Switch.IsChecked == true;
                ApplyCurrentTheme();
            };
            Grid.SetColumn(_togSystemAccent.Root, 2);
            themeRow.Children.Add(_togSystemAccent.Root);
            pStack.Children.Add(themeRow);

            var prefGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            prefGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            prefGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            prefGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _togAutoConnect = MakeToggleRow("Auto-Connect Earbuds", "Automatically link when earbuds connect to Windows");
            _togAutoConnect.Switch.IsChecked = true;
            _togAutoConnect.Root.Margin = new Thickness(0);
            _togMinimizeTray = MakeToggleRow("Minimize to System Tray", "Keep quick ANC & battery menu running in tray");
            _togMinimizeTray.Switch.IsChecked = true;
            _togMinimizeTray.Root.Margin = new Thickness(0);

            Grid.SetColumn(_togAutoConnect.Root, 0);
            Grid.SetColumn(_togMinimizeTray.Root, 2);
            prefGrid.Children.Add(_togAutoConnect.Root);
            prefGrid.Children.Add(_togMinimizeTray.Root);
            pStack.Children.Add(prefGrid);

            var telGrid = new Grid();
            for (int i = 0; i < 5; i++) telGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            telGrid.Children.Add(MakeTelemetryBox("MODEL", out _txtDiagModel, 0));
            telGrid.Children.Add(MakeTelemetryBox("PRODUCT ID", out _txtDiagPid, 1));
            telGrid.Children.Add(MakeTelemetryBox("FIRMWARE", out _txtDiagFw, 2));
            telGrid.Children.Add(MakeTelemetryBox("RFCOMM UUID", out _txtDiagSvc, 3));
            telGrid.Children.Add(MakeTelemetryBox("CAPABILITIES", out _txtDiagCaps, 4));
            pStack.Children.Add(telGrid);
            var disc = new TextBlock
            {
                Text = "OpenBuds Control is an unofficial open-source companion utility. Not affiliated with or endorsed by realme, OnePlus, or OPPO.",
                FontSize = 10.5,
                Margin = new Thickness(0, 10, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            disc.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
            pStack.Children.Add(disc);
            dock.Children.Add(prefCard);

            // Log Console Card
            var logCard = MakeCard();
            logCard.Margin = new Thickness(0);
            var logDock = new DockPanel();
            logCard.Child = logDock;

            var logHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            DockPanel.SetDock(logHdr, Dock.Top);
            var logBtns = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(logBtns, Dock.Right);
            var btnClear = new Button { Content = "Clear", Height = 28, Padding = new Thickness(12, 4, 12, 4), Style = (Style)Resources["SecondaryButton"], Margin = new Thickness(0, 0, 6, 0) };
            btnClear.Click += (s, e) => { _logBuffer.Clear(); _txtLog.Clear(); };
            var btnCopy = new Button { Content = "Copy", Height = 28, Padding = new Thickness(12, 4, 12, 4), Style = (Style)Resources["SecondaryButton"] };
            btnCopy.Click += (s, e) => { if (!string.IsNullOrEmpty(_txtLog.Text)) Clipboard.SetText(_txtLog.Text); };
            logBtns.Children.Add(btnClear);
            logBtns.Children.Add(btnCopy);
            logHdr.Children.Add(logBtns);
            logHdr.Children.Add(MakeCardTitle("PROTOCOL PACKET LOG"));
            logDock.Children.Add(logHdr);

            _txtLog = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10)
            };
            _txtLog.SetResourceReference(TextBox.BackgroundProperty, "InputBg");
            _txtLog.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _txtLog.SetResourceReference(TextBox.BorderBrushProperty, "BorderSubtle");
            logDock.Children.Add(_txtLog);
            dock.Children.Add(logCard);

            return dock;
        }

        private static UIElement MakeTelemetryBox(string label, out TextBlock valBlock, int col)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(col == 0 ? 0 : 4, 0, col == 4 ? 0 : 4, 0)
            };
            b.SetResourceReference(Border.BackgroundProperty, "RowBg");
            var sp = new StackPanel();
            var lbl = new TextBlock { Text = label, FontSize = 9.5, FontWeight = FontWeights.Bold };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
            valBlock = new TextBlock { Text = "—", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            valBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            sp.Children.Add(lbl);
            sp.Children.Add(valBlock);
            b.Child = sp;
            Grid.SetColumn(b, col);
            return b;
        }

        private void SwitchPage(int idx)
        {
            _currentPage = idx;
            string[] titles = { "Overview & ANC", "Sound & Equalizer", "Touch & Dual Device", "Diagnostics" };
            string[] subs =
            {
                "Noise cancellation, battery status & smart audio modes",
                "Sound presets, Dynamic Bass & custom 6-band EQ",
                "Customize Left & Right earbud gestures and multipoint connections",
                "Theme appearance, telemetry & live RFCOMM protocol log"
            };
            _pageTitleText.Text = titles[idx];
            _pageSubText.Text = subs[idx];

            for (int i = 0; i < 4; i++)
            {
                bool active = i == idx;
                _pages[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                _navIndicators[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                if (active) _navBtns[i].SetResourceReference(Button.BackgroundProperty, "BgElevated");
                else _navBtns[i].Background = Brushes.Transparent;

                var sp = (StackPanel)_navBtns[i].Content;
                ((Path)sp.Children[0]).SetResourceReference(Shape.StrokeProperty, active ? "AccentBrush" : "TextSecondary");
                var tb = (TextBlock)sp.Children[1];
                tb.SetResourceReference(TextBlock.ForegroundProperty, active ? "TextPrimary" : "TextSecondary");
                tb.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        private BatteryGauge CreateBatteryGauge(string title, bool isCase)
        {
            var card = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 12, 14, 12)
            };
            card.SetResourceReference(Border.BackgroundProperty, "BgCard");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ringCanvas = new Canvas { Width = 56, Height = 56, HorizontalAlignment = HorizontalAlignment.Left };
            var bgRing = new Ellipse { Width = 56, Height = 56, StrokeThickness = 5 };
            bgRing.SetResourceReference(Shape.StrokeProperty, "SliderTrack");
            ringCanvas.Children.Add(bgRing);

            var arcPath = new Path { StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            arcPath.SetResourceReference(Shape.StrokeProperty, "GreenBrush");
            ringCanvas.Children.Add(arcPath);

            var pctText = new TextBlock
            {
                Text = "—",
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Width = 56,
                Height = 56,
                TextAlignment = TextAlignment.Center,
                Padding = new Thickness(0, 19, 0, 0)
            };
            pctText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            ringCanvas.Children.Add(pctText);
            Grid.SetColumn(ringCanvas, 0);
            g.Children.Add(ringCanvas);

            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            var hdr = new StackPanel { Orientation = Orientation.Horizontal };
            string iconData = isCase
                ? "M4,6 A4,4 0 0,1 8,2 H16 A4,4 0 0,1 20,6 V16 A4,4 0 0,1 16,20 H8 A4,4 0 0,1 4,16 Z M4,9 H20"
                : "M9,3 A4,4 0 0,1 15,7 C15,10 13,11 13,14 V20 H10 V13 C10,11 7,10 7,7 A4,4 0 0,1 9,3 Z";
            var ico = new Path { Data = Geometry.Parse(iconData), StrokeThickness = 1.5, Width = 13, Height = 13, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 6, 0) };
            ico.SetResourceReference(Shape.StrokeProperty, "TextSecondary");
            var ttl = new TextBlock { Text = title, FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            ttl.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            hdr.Children.Add(ico);
            hdr.Children.Add(ttl);
            right.Children.Add(hdr);

            var subText = new TextBlock { Text = "Offline", FontSize = 11, Margin = new Thickness(0, 2, 0, 6) };
            subText.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
            right.Children.Add(subText);

            var badgeBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 3, 9, 3),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            badgeBorder.SetResourceReference(Border.BackgroundProperty, "BgElevated");
            var badgeText = new TextBlock { Text = "—", FontSize = 10.5, FontWeight = FontWeights.SemiBold };
            badgeText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            badgeBorder.Child = badgeText;
            right.Children.Add(badgeBorder);

            Grid.SetColumn(right, 1);
            g.Children.Add(right);
            card.Child = g;

            return new BatteryGauge
            {
                Card = card,
                ArcPath = arcPath,
                PctText = pctText,
                SubText = subText,
                BadgeBorder = badgeBorder,
                BadgeText = badgeText
            };
        }

        private void UpdateGauge(BatteryGauge g, int? pct, bool charging, string wear)
        {
            if (pct.HasValue)
            {
                int v = Math.Max(0, Math.Min(100, pct.Value));
                g.PctText.Text = v + "%";
                string colorKey = v <= 20 ? "RedBrush" : (v <= 45 ? "AccentBrush" : "GreenBrush");
                g.ArcPath.SetResourceReference(Shape.StrokeProperty, colorKey);
                g.ArcPath.Data = CreateArcGeometry(28, 28, 25.5, v);
                g.SubText.Text = charging ? "⚡ Charging" : "Connected";
                g.SubText.SetResourceReference(TextBlock.ForegroundProperty, charging ? "AccentBrush" : "TextSecondary");
            }
            else
            {
                g.PctText.Text = "—";
                g.ArcPath.Data = null;
                g.SubText.Text = "Offline";
                g.SubText.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
            }

            string badge = string.IsNullOrEmpty(wear) ? "—" : wear;
            g.BadgeText.Text = badge;
            if (badge == "In Ear")
            {
                g.BadgeBorder.SetResourceReference(Border.BackgroundProperty, "GreenDimBrush");
                g.BadgeText.SetResourceReference(TextBlock.ForegroundProperty, "GreenBrush");
            }
            else if (badge == "In Case" || badge == "Case Closed")
            {
                g.BadgeBorder.SetResourceReference(Border.BackgroundProperty, "BlueDimBrush");
                g.BadgeText.SetResourceReference(TextBlock.ForegroundProperty, "BlueBrush");
            }
            else
            {
                g.BadgeBorder.SetResourceReference(Border.BackgroundProperty, "BgElevated");
                g.BadgeText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            }
        }

        private static Geometry CreateArcGeometry(double cx, double cy, double r, int percent)
        {
            if (percent <= 0) return null;
            if (percent >= 100) return new EllipseGeometry(new Point(cx, cy), r, r);

            double angle = (percent / 100.0) * 360.0;
            double startRad = -Math.PI / 2.0;
            double endRad = startRad + angle * Math.PI / 180.0;

            Point start = new Point(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad));
            Point end = new Point(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad));

            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new ArcSegment(end, new Size(r, r), 0, angle > 180.0, SweepDirection.Clockwise, true));
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            return geo;
        }

        private void RedrawEqCurve()
        {
            if (_eqCurveCanvas == null || _eqCurveCanvas.ActualWidth < 40 || _palette == null) return;
            _eqCurveCanvas.Children.Clear();

            double w = _eqCurveCanvas.ActualWidth;
            double h = _eqCurveCanvas.ActualHeight;
            double padX = 24;
            double padY = 14;

            double midY = h / 2.0;
            _eqCurveCanvas.Children.Add(new Line
            {
                X1 = 0, Y1 = midY, X2 = w, Y2 = midY,
                Stroke = new SolidColorBrush(Color.FromArgb(75, _palette.TextSecondary.R, _palette.TextSecondary.G, _palette.TextSecondary.B)),
                StrokeDashArray = new DoubleCollection(new[] { 3.0, 3.0 }),
                StrokeThickness = 1
            });

            var pts = new Point[6];
            for (int i = 0; i < 6; i++)
            {
                double x = padX + (w - 2 * padX) * (i / 5.0);
                double gVal = _eqSliders[i] != null ? _eqSliders[i].Value : 0;
                double norm = (6.0 - gVal) / 12.0;
                double y = padY + norm * (h - 2 * padY);
                pts[i] = new Point(x, y);
            }

            var fig = new PathFigure { StartPoint = pts[0], IsClosed = false };
            var fillFig = new PathFigure { StartPoint = new Point(pts[0].X, h), IsClosed = true };
            fillFig.Segments.Add(new LineSegment(pts[0], true));

            for (int i = 0; i < 5; i++)
            {
                Point p0 = pts[i];
                Point p1 = pts[i + 1];
                double cx = (p0.X + p1.X) / 2.0;
                fig.Segments.Add(new BezierSegment(new Point(cx, p0.Y), new Point(cx, p1.Y), p1, true));
                fillFig.Segments.Add(new BezierSegment(new Point(cx, p0.Y), new Point(cx, p1.Y), p1, true));
            }
            fillFig.Segments.Add(new LineSegment(new Point(pts[5].X, h), true));

            var fillGeo = new PathGeometry();
            fillGeo.Figures.Add(fillFig);
            var grad = new LinearGradientBrush(
                Color.FromArgb(88, _palette.Accent.R, _palette.Accent.G, _palette.Accent.B),
                Color.FromArgb(5, _palette.Accent.R, _palette.Accent.G, _palette.Accent.B),
                new Point(0, 0), new Point(0, 1));
            _eqCurveCanvas.Children.Add(new Path { Data = fillGeo, Fill = grad });

            var lineGeo = new PathGeometry();
            lineGeo.Figures.Add(fig);
            _eqCurveCanvas.Children.Add(new Path
            {
                Data = lineGeo,
                Stroke = new SolidColorBrush(_palette.Accent),
                StrokeThickness = 2.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });

            foreach (Point pt in pts)
            {
                var dot = new Ellipse
                {
                    Width = 7,
                    Height = 7,
                    Fill = new SolidColorBrush(_palette.TextPrimary),
                    Stroke = new SolidColorBrush(_palette.Accent),
                    StrokeThickness = 2
                };
                Canvas.SetLeft(dot, pt.X - 3.5);
                Canvas.SetTop(dot, pt.Y - 3.5);
                _eqCurveCanvas.Children.Add(dot);
            }
        }

        private void RefreshDevicesList()
        {
            _devices = BluetoothTransport.GetPairedDevices();
            _cmbDevices.Items.Clear();
            foreach (var d in _devices) _cmbDevices.Items.Add(d);
            if (_devices.Count > 0)
            {
                int preferred = _devices.FindIndex(d => d.IsLikelyRealmeOrOppo && d.Connected);
                if (preferred < 0) preferred = _devices.FindIndex(d => d.IsLikelyRealmeOrOppo);
                if (preferred < 0) preferred = 0;
                _cmbDevices.SelectedIndex = preferred;
            }
        }

        private void AutoConnectIfReady()
        {
            BtDeviceInfo dev = _cmbDevices.SelectedItem as BtDeviceInfo;
            if (dev != null && dev.Connected && dev.IsLikelyRealmeOrOppo)
            {
                _session.Connect(dev);
            }
        }

        private void TryAutoConnectTick()
        {
            if (_togAutoConnect == null || _togAutoConnect.Switch.IsChecked != true) return;
            BudsState snap = _session.Snapshot();
            if (snap.Connected || snap.Connecting) return;

            var latest = BluetoothTransport.GetPairedDevices();
            BtDeviceInfo target = latest.FirstOrDefault(d => d.IsLikelyRealmeOrOppo && d.Connected);
            if (target != null)
            {
                _devices = latest;
                _cmbDevices.Items.Clear();
                foreach (var d in _devices) _cmbDevices.Items.Add(d);
                _cmbDevices.SelectedItem = target;
                _session.Connect(target);
            }
        }

        private void ToggleConnection()
        {
            var snap = _session.Snapshot();
            if (snap.Connected)
            {
                _session.Disconnect();
                return;
            }
            BtDeviceInfo dev = _cmbDevices.SelectedItem as BtDeviceInfo;
            if (dev != null)
            {
                _session.Connect(dev);
            }
            else
            {
                ShowToast("Pair your realme Buds Air 6 in Windows Bluetooth Settings first", true);
            }
        }

        private void ShowToast(string message, bool isError)
        {
            _toastText.Text = message;
            _toastBorder.SetResourceReference(Border.BackgroundProperty, isError ? "RedDimBrush" : "GreenDimBrush");
            _toastBorder.SetResourceReference(Border.BorderBrushProperty, isError ? "RedBrush" : "GreenBrush");
            _toastBorder.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private void UpdateUiFromState()
        {
            _updatingUi = true;
            try
            {
                BudsState s = _session.Snapshot();
                bool online = s.Connected;

                _onboardingCard.Visibility = online ? Visibility.Collapsed : Visibility.Visible;
                if (s.Connecting)
                {
                    _onboardingMsg.Text = "Connecting to " + s.DeviceName + "... please keep the case lid open or an earbud out.";
                }
                else if (!string.IsNullOrEmpty(s.LastError))
                {
                    _onboardingMsg.Text = s.LastError + " — make sure the earbuds are awake and paired to Windows.";
                }
                else
                {
                    _onboardingMsg.Text = "Open your charging case lid (or wear an earbud) so Windows audio connects, then click Connect.";
                }

                _btnConnect.Content = online ? "Disconnect" : (s.Connecting ? "Connecting..." : "Connect");
                _btnConnect.IsEnabled = !s.Connecting;
                _btnConnect.Style = (Style)Resources[online ? "DangerButton" : "PrimaryButton"];
                _btnSync.IsEnabled = online;

                _sideDot.SetResourceReference(Shape.FillProperty, online ? "GreenBrush" : (s.Connecting ? "AccentBrush" : "RedBrush"));
                _sideStatusText.Text = online ? "Connected" : (s.Connecting ? "Connecting..." : "Disconnected");
                _sideModelText.Text = online
                    ? s.ModelName + (string.IsNullOrEmpty(s.Firmware) ? "" : " • " + s.Firmware)
                    : "Waiting for earbuds";

                UpdateGauge(_gaugeL, s.BatteryLeft, s.ChargingLeft, OppoProtocol.WearText(s.WearLeft));
                UpdateGauge(_gaugeR, s.BatteryRight, s.ChargingRight, OppoProtocol.WearText(s.WearRight));
                UpdateGauge(_gaugeC, s.BatteryCase, s.ChargingCase, OppoProtocol.WearText(s.WearCase));

                _ancWrapCard.IsEnabled = online;
                _featWrapCard.IsEnabled = online;
                _utilWrapCard.IsEnabled = online;
                _ancWrapCard.Opacity = online ? 1.0 : 0.62;
                _featWrapCard.Opacity = online ? 1.0 : 0.62;
                _utilWrapCard.Opacity = online ? 1.0 : 0.62;

                bool ancSupported = !online || !s.CapsKnown || s.SupportedCommands.Contains(OppoProtocol.CMD_SET_ANC);
                _ancWrapCard.Visibility = ancSupported ? Visibility.Visible : Visibility.Collapsed;

                bool isAnc = s.AncMode.StartsWith("ANC", StringComparison.Ordinal) || s.AncMode == "Adaptive";
                SetSegmentActive(_btnAncOn, isAnc);
                SetSegmentActive(_btnAncOff, s.AncMode == "Off");
                SetSegmentActive(_btnAncTrans, s.AncMode == "Transparency");

                _ancIntensityRow.Opacity = isAnc ? 1.0 : 0.45;
                if (s.Profile != null && s.Profile.AncSetModes != null)
                {
                    _btnLvlSmart.Visibility = s.Profile.GetSetBit("ANC-Smart").HasValue ? Visibility.Visible : Visibility.Collapsed;
                    _btnLvlDeep.Visibility = s.Profile.GetSetBit("ANC-Deep").HasValue ? Visibility.Visible : Visibility.Collapsed;
                    _btnLvlMed.Visibility = s.Profile.GetSetBit("ANC-Medium").HasValue ? Visibility.Visible : Visibility.Collapsed;
                    _btnLvlLight.Visibility = s.Profile.GetSetBit("ANC-Light").HasValue ? Visibility.Visible : Visibility.Collapsed;
                    _btnLvlAdaptive.Visibility = s.Profile.GetSetBit("Adaptive").HasValue ? Visibility.Visible : Visibility.Collapsed;
                }
                else
                {
                    _btnLvlSmart.Visibility = Visibility.Visible;
                    _btnLvlDeep.Visibility = Visibility.Visible;
                    _btnLvlMed.Visibility = Visibility.Visible;
                    _btnLvlLight.Visibility = Visibility.Visible;
                    _btnLvlAdaptive.Visibility = Visibility.Collapsed;
                }

                SetPillActive(_btnLvlSmart, s.AncMode == "ANC-Smart");
                SetPillActive(_btnLvlDeep, s.AncMode == "ANC-Deep");
                SetPillActive(_btnLvlMed, s.AncMode == "ANC-Medium");
                SetPillActive(_btnLvlLight, s.AncMode == "ANC-Light");
                SetPillActive(_btnLvlAdaptive, s.AncMode == "Adaptive");
                _txtSmartActive.Text = (s.AncMode == "ANC-Smart" && !string.IsNullOrEmpty(s.SmartAncLevel))
                    ? "Active: " + s.SmartAncLevel.Replace("ANC-", "")
                    : "";

                byte gameVal = 0;
                byte gMain;
                if (s.Features.TryGetValue(OppoProtocol.FEAT_GAME_MODE_MAIN, out gMain)) gameVal = gMain;
                else s.Features.TryGetValue(OppoProtocol.FEAT_GAME_MODE, out gameVal);
                _togGame.Switch.IsChecked = gameVal == 1;
                _trayGameItem.Checked = gameVal == 1;

                _togWind.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_WIND_NOISE);
                _togVocal.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_VOICE_BOOST);
                _togWear.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_WEAR);
                _togHiRes.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_HIRES);
                _togSpatial.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_SPATIAL);
                _togAutoAnswer.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_AUTO_ANSWER);
                _togDual.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_DUAL);
                _togBass.Switch.IsChecked = GetSwitch(s, OppoProtocol.FEAT_BASS_WAVE);

                bool spatialSupported = !online || (s.Profile != null && s.Profile.SpatialToggle) || s.Features.ContainsKey(OppoProtocol.FEAT_SPATIAL) || s.SupportedCommands.Contains(0x0422);
                _togSpatial.Root.Visibility = spatialSupported ? Visibility.Visible : Visibility.Collapsed;

                bool customEqSupported = !online || !s.CapsKnown || s.SupportedCommands.Contains(OppoProtocol.CMD_SAVE_CUSTOM_EQ);
                _customEqCard.Visibility = customEqSupported ? Visibility.Visible : Visibility.Collapsed;

                if (!string.IsNullOrEmpty(s.FitResultText)) _txtFitResult.Text = s.FitResultText;

                if (s.Profile != null && s.Profile.EqPresets != null && s.Profile.EqPresets.Length > 0)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        if (i < s.Profile.EqPresets.Length)
                        {
                            _eqPresetCards[i].Visibility = Visibility.Visible;
                            _eqPresetSlotIds[i] = s.Profile.EqPresets[i].Slot;
                            _eqPresetTitleBlocks[i].Text = s.Profile.EqPresets[i].Label;
                            SetCardActive(_eqPresetCards[i], s.EqPresetId.HasValue && s.EqPresetId.Value == _eqPresetSlotIds[i]);
                        }
                        else
                        {
                            _eqPresetCards[i].Visibility = Visibility.Collapsed;
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < 4; i++)
                    {
                        _eqPresetCards[i].Visibility = Visibility.Visible;
                        _eqPresetSlotIds[i] = (byte)i;
                        SetCardActive(_eqPresetCards[i], s.EqPresetId.HasValue && s.EqPresetId.Value == i);
                    }
                }

                bool threeBandBass = (s.Profile != null && s.Profile.BassBands == 3) || (s.CapsKnown && s.SupportedCommands.Contains(OppoProtocol.CMD_BASS_BANDS_GET));
                _singleBassGrid.Visibility = threeBandBass ? Visibility.Collapsed : Visibility.Visible;
                _threeBandBassGrid.Visibility = threeBandBass ? Visibility.Visible : Visibility.Collapsed;

                if (s.BassLevel.HasValue)
                {
                    int bv = Math.Max(-5, Math.Min(5, (int)s.BassLevel.Value));
                    _sldBass.Value = bv;
                    _txtBassVal.Text = bv.ToString("+#;-#;0");
                }
                for (int b = 0; b < 3; b++)
                {
                    if (s.BassBands != null && s.BassBands[b].HasValue)
                    {
                        int bv = Math.Max(-5, Math.Min(5, (int)s.BassBands[b].Value));
                        _bassBandSliders[b].Value = bv;
                        _bassBandValLabels[b].Text = bv.ToString("+#;-#;0");
                    }
                }

                _cmbCustomEq.Items.Clear();
                foreach (var p in s.CustomEqs) _cmbCustomEq.Items.Add(new CustomEqComboItem(p));
                if (_cmbCustomEq.Items.Count > 0)
                {
                    int selIdx = s.CustomEqs.FindIndex(x => x.Selected);
                    _cmbCustomEq.SelectedIndex = selIdx >= 0 ? selIdx : 0;
                }

                SelectComboByFunc(_cmbLeftDouble, FindBinding(s.KeyBindings, 1, 1, 2));
                SelectComboByFunc(_cmbRightDouble, FindBinding(s.KeyBindings, 2, 1, 2));
                SelectComboByFunc(_cmbLeftTriple, FindBinding(s.KeyBindings, 1, 1, 3));
                SelectComboByFunc(_cmbRightTriple, FindBinding(s.KeyBindings, 2, 1, 3));
                SelectComboByFunc(_cmbLeftHold, FindBinding(s.KeyBindings, 1, 1, 4));
                SelectComboByFunc(_cmbRightHold, FindBinding(s.KeyBindings, 2, 1, 4));

                int offBit = OppoProtocol.AncBitForName(s, "Off");
                int transBit = OppoProtocol.AncBitForName(s, "Transparency");
                int ancBit = OppoProtocol.AncBitForName(s, "ANC-Deep");
                _chipOff.IsChecked = (s.HoldCycleMask & (1u << offBit)) != 0;
                _chipTrans.IsChecked = (s.HoldCycleMask & (1u << transBit)) != 0;
                _chipAnc.IsChecked = (s.HoldCycleMask & (1u << ancBit)) != 0;

                RebuildDualDevicesList(s);

                _txtDiagModel.Text = online ? s.ModelName : "—";
                _txtDiagPid.Text = string.IsNullOrEmpty(s.ProductId) ? "—" : s.ProductId;
                _txtDiagFw.Text = string.IsNullOrEmpty(s.Firmware) ? "—" : s.Firmware;
                _txtDiagSvc.Text = string.IsNullOrEmpty(s.RfcommService) ? "—" : s.RfcommService;
                _txtDiagCaps.Text = s.CapsKnown ? (s.SupportedCommands.Count + " cmds") : "—";

                string trayText = online
                    ? string.Format("{0} | L:{1}% R:{2}% | {3}",
                        s.ModelName,
                        s.BatteryLeft.HasValue ? s.BatteryLeft.Value.ToString() : "?",
                        s.BatteryRight.HasValue ? s.BatteryRight.Value.ToString() : "?",
                        s.AncMode)
                    : "OpenBuds Control (Disconnected)";
                _trayHeaderItem.Text = trayText;
                _trayIcon.Text = trayText.Length > 63 ? trayText.Substring(0, 63) : trayText;
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void RebuildDualDevicesList(BudsState s)
        {
            _dualListPanel.Children.Clear();
            if (!s.Connected)
            {
                var t = new TextBlock { Text = "Connect your earbuds to view paired devices.", FontSize = 12 };
                t.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
                _dualListPanel.Children.Add(t);
                return;
            }
            if (s.PairedDevices.Count == 0)
            {
                var t = new TextBlock { Text = "No multipoint paired devices reported by earbuds yet.", FontSize = 12 };
                t.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
                _dualListPanel.Children.Add(t);
                return;
            }

            foreach (var d in s.PairedDevices)
            {
                var dev = d;
                var row = new Border
                {
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(14, 10, 14, 10),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                row.SetResourceReference(Border.BackgroundProperty, "RowBg");
                row.SetResourceReference(Border.BorderBrushProperty, d.Connected ? "GreenBrush" : "BorderSubtle");

                var dock = new DockPanel();
                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(btns, Dock.Right);

                if (!d.ThisDevice)
                {
                    var btnAct = new Button
                    {
                        Content = d.Connected ? "Disconnect" : "Connect",
                        Height = 30,
                        Padding = new Thickness(12, 4, 12, 4),
                        Style = (Style)Resources["SecondaryButton"],
                        Margin = new Thickness(0, 0, 6, 0)
                    };
                    btnAct.Click += (sender, args) => _session.DeviceAction(dev.Mac, (byte)(dev.Connected ? 0 : 1));
                    var btnForget = new Button
                    {
                        Content = "Forget",
                        Height = 30,
                        Padding = new Thickness(12, 4, 12, 4),
                        Style = (Style)Resources["DangerButton"]
                    };
                    btnForget.Click += (sender, args) => _session.DeviceAction(dev.Mac, 2);
                    btns.Children.Add(btnAct);
                    btns.Children.Add(btnForget);
                }
                else
                {
                    var thisBadge = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 4, 9, 4) };
                    thisBadge.SetResourceReference(Border.BackgroundProperty, "GreenDimBrush");
                    var tb = new TextBlock { Text = "This PC", FontSize = 11, FontWeight = FontWeights.SemiBold };
                    tb.SetResourceReference(TextBlock.ForegroundProperty, "GreenBrush");
                    thisBadge.Child = tb;
                    btns.Children.Add(thisBadge);
                }
                dock.Children.Add(btns);

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var nm = new TextBlock { Text = d.Name, FontSize = 13, FontWeight = FontWeights.SemiBold };
                nm.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
                var st = new TextBlock
                {
                    Text = d.MacString + " • " + (d.Connected ? "Connected" : "Paired"),
                    FontSize = 11,
                    Margin = new Thickness(0, 2, 0, 0)
                };
                st.SetResourceReference(TextBlock.ForegroundProperty, d.Connected ? "GreenBrush" : "TextSecondary");
                info.Children.Add(nm);
                info.Children.Add(st);
                dock.Children.Add(info);
                row.Child = dock;
                _dualListPanel.Children.Add(row);
            }
        }

        private void ApplyTouchSettings()
        {
            var snap = _session.Snapshot();
            var updated = new List<KeyBinding>();
            foreach (var b in snap.KeyBindings)
            {
                updated.Add(new KeyBinding { Dev = b.Dev, Button = b.Button, Action = b.Action, Func = b.Func });
            }

            SetOrAddBinding(updated, 1, 1, 2, SelectedCode(_cmbLeftDouble, 0x01));
            SetOrAddBinding(updated, 2, 1, 2, SelectedCode(_cmbRightDouble, 0x01));
            SetOrAddBinding(updated, 1, 1, 3, SelectedCode(_cmbLeftTriple, 0x06));
            SetOrAddBinding(updated, 2, 1, 3, SelectedCode(_cmbRightTriple, 0x06));
            SetOrAddBinding(updated, 1, 1, 4, SelectedCode(_cmbLeftHold, 0x08));
            SetOrAddBinding(updated, 2, 1, 4, SelectedCode(_cmbRightHold, 0x08));

            uint mask = 0;
            int offBit = OppoProtocol.AncBitForName(snap, "Off");
            int transBit = OppoProtocol.AncBitForName(snap, "Transparency");
            int ancBit = OppoProtocol.AncBitForName(snap, "ANC-Deep");
            if (_chipOff.IsChecked == true) mask |= (1u << offBit);
            if (_chipTrans.IsChecked == true) mask |= (1u << transBit);
            if (_chipAnc.IsChecked == true) mask |= (1u << ancBit);

            int count = (_chipOff.IsChecked == true ? 1 : 0) + (_chipTrans.IsChecked == true ? 1 : 0) + (_chipAnc.IsChecked == true ? 1 : 0);
            if (count < 2)
            {
                ShowToast("Select at least 2 noise control modes for the long-press cycle", true);
                return;
            }

            _session.SetGestures(updated);
            _session.SetHoldCycleMask(mask);
        }

        private static void SetOrAddBinding(List<KeyBinding> table, byte dev, byte btn, byte act, byte func)
        {
            var existing = table.FirstOrDefault(b => b.Dev == dev && b.Button == btn && b.Action == act);
            if (existing != null) existing.Func = func;
            else table.Add(new KeyBinding { Dev = dev, Button = btn, Action = act, Func = func });
        }

        private void LoadSelectedCustomEqToSliders()
        {
            CustomEqComboItem item = _cmbCustomEq.SelectedItem as CustomEqComboItem;
            if (item != null)
            {
                _txtCustomEqName.Text = item.Preset.Name;
                for (int i = 0; i < 6 && i < item.Preset.Gains.Count; i++)
                {
                    int g = Math.Max(-6, Math.Min(6, (int)item.Preset.Gains[i]));
                    _eqSliders[i].Value = g;
                    _eqDbLabels[i].Text = g.ToString("+#;-#;0") + " dB";
                }
                RedrawEqCurve();
            }
        }

        private void SaveCustomEq(bool isNew)
        {
            CustomEqComboItem cur = _cmbCustomEq.SelectedItem as CustomEqComboItem;
            var preset = new CustomEqPreset
            {
                Id = (!isNew && cur != null) ? cur.Preset.Id : (byte)0,
                Name = string.IsNullOrWhiteSpace(_txtCustomEqName.Text) ? "Custom" : _txtCustomEqName.Text.Trim(),
                Freqs = new List<ushort> { 62, 250, 1000, 4000, 8000, 16000 },
                Gains = _eqSliders.Select(s => (sbyte)s.Value).ToList()
            };
            _session.SaveCustomEq((byte)(isNew ? 1 : 2), preset);
        }

        private void DeleteSelectedCustomEq()
        {
            CustomEqComboItem cur = _cmbCustomEq.SelectedItem as CustomEqComboItem;
            if (cur != null) _session.SaveCustomEq(3, cur.Preset);
        }

        private void AppendLog(string line)
        {
            _logBuffer.Add(line);
            if (_logBuffer.Count > 300) _logBuffer.RemoveAt(0);
            if (_txtLog != null)
            {
                _txtLog.Text = string.Join(Environment.NewLine, _logBuffer.ToArray());
                _txtLog.ScrollToEnd();
            }
        }

        private static bool GetSwitch(BudsState s, byte id)
        {
            byte val;
            return s.Features.TryGetValue(id, out val) && val == 1;
        }

        private static byte? FindBinding(List<KeyBinding> list, byte dev, byte btn, byte act)
        {
            var found = list.FirstOrDefault(b => b.Dev == dev && b.Button == btn && b.Action == act);
            return found != null ? (byte?)found.Func : null;
        }

        private static void SelectComboByFunc(ComboBox cmb, byte? func)
        {
            if (!func.HasValue) return;
            byte target = func.Value == 0x04 ? (byte)0x03 : func.Value;
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                ActionOption opt = cmb.Items[i] as ActionOption;
                if (opt != null && opt.Code == target)
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
        }

        private static byte SelectedCode(ComboBox cmb, byte fallback)
        {
            ActionOption opt = cmb.SelectedItem as ActionOption;
            return opt != null ? opt.Code : fallback;
        }

        private static void PopulateOptions(ComboBox cmb, ActionOption[] opts)
        {
            foreach (var o in opts) cmb.Items.Add(o);
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }

        // === UI FACTORY HELPERS ===

        private static Border MakeCard()
        {
            var b = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 14, 18, 16),
                Margin = new Thickness(0, 0, 0, 12)
            };
            b.SetResourceReference(Border.BackgroundProperty, "BgCard");
            b.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
            return b;
        }

        private static TextBlock MakeCardTitle(string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 11,
                FontWeight = FontWeights.Bold
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            return tb;
        }

        private ToggleRowView MakeToggleRow(string title, string subtitle)
        {
            var bd = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };
            bd.SetResourceReference(Border.BackgroundProperty, "RowBg");
            bd.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");

            var dock = new DockPanel();
            var sw = new CheckBox { Style = (Style)Resources["ToggleSwitch"], VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(sw, Dock.Right);
            dock.Children.Add(sw);

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            var t = new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeights.SemiBold };
            t.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            var sub = new TextBlock { Text = subtitle, FontSize = 11, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            sub.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            sp.Children.Add(t);
            sp.Children.Add(sub);
            dock.Children.Add(sp);
            bd.Child = dock;

            bd.MouseLeftButtonUp += (s, e) =>
            {
                if (!(e.OriginalSource is CheckBox))
                {
                    sw.IsChecked = !(sw.IsChecked == true);
                    sw.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                }
            };
            bd.MouseEnter += (s, e) => bd.SetResourceReference(Border.BackgroundProperty, "RowHoverBg");
            bd.MouseLeave += (s, e) => bd.SetResourceReference(Border.BackgroundProperty, "RowBg");

            return new ToggleRowView { Root = bd, Switch = sw, TitleBlock = t, SubBlock = sub };
        }

        private static void PlaceInGrid(Grid g, UIElement el, int row, int col)
        {
            Grid.SetRow(el, row);
            Grid.SetColumn(el, col);
            g.Children.Add(el);
        }

        private static Button MakeSegmentButton(string text)
        {
            var b = new Button
            {
                Content = text,
                Height = 36,
                FontSize = 13,
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            b.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
            b.Template = CreateSelectableCardTemplate(cornerRadius: 8, pad: new Thickness(8, 4, 8, 4), center: true);
            return b;
        }

        private static Button MakePillOption(string text)
        {
            var b = new Button
            {
                Content = text,
                Height = 32,
                MinWidth = 78,
                FontSize = 12.5,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 8, 0)
            };
            b.SetResourceReference(Button.BackgroundProperty, "BgElevated");
            b.SetResourceReference(Button.ForegroundProperty, "TextPrimary");
            b.Template = CreateSelectableCardTemplate(cornerRadius: 16, pad: new Thickness(14, 4, 14, 4), center: true);
            return b;
        }

        private static void SetSegmentActive(Button btn, bool active)
        {
            if (active)
            {
                btn.SetResourceReference(Button.BackgroundProperty, "AccentBrush");
                btn.SetResourceReference(Button.ForegroundProperty, "AccentOnTextBrush");
            }
            else
            {
                btn.Background = Brushes.Transparent;
                btn.SetResourceReference(Button.ForegroundProperty, "TextSecondary");
            }
            btn.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
        }

        private static void SetPillActive(Button btn, bool active)
        {
            btn.SetResourceReference(Button.BackgroundProperty, active ? "AccentBrush" : "BgElevated");
            btn.SetResourceReference(Button.ForegroundProperty, active ? "AccentOnTextBrush" : "TextPrimary");
            btn.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
        }

        private static void SetCardActive(Button btn, bool active)
        {
            btn.SetResourceReference(Button.BackgroundProperty, active ? "AccentDimBrush" : "RowBg");
            btn.SetResourceReference(Button.BorderBrushProperty, active ? "AccentBrush" : "BorderSubtle");
            btn.SetResourceReference(Button.ForegroundProperty, active ? "AccentBrush" : "TextPrimary");
        }

        private static ControlTemplate CreateNavButtonTemplate()
        {
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            var trig = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            trig.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("BgElevated"), "bd"));
            tpl.Triggers.Add(trig);
            return tpl;
        }

        private static ControlTemplate CreateSelectableCardTemplate(double cornerRadius = 11, Thickness? pad = null, bool center = false)
        {
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(cornerRadius));
            bd.SetValue(Border.PaddingProperty, pad ?? new Thickness(14, 10, 14, 10));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, center ? HorizontalAlignment.Center : HorizontalAlignment.Left);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            return tpl;
        }

        // === SYSTEM TRAY ===

        private void BuildTray()
        {
            var menu = new System.Windows.Forms.ContextMenuStrip();
            _trayHeaderItem = new System.Windows.Forms.ToolStripMenuItem("OpenBuds Control (Disconnected)") { Enabled = false };
            menu.Items.Add(_trayHeaderItem);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            var ancMenu = new System.Windows.Forms.ToolStripMenuItem("Noise Control");
            ancMenu.DropDownItems.Add("ANC - Smart", null, (s, e) => _session.SetAncMode("ANC-Smart"));
            ancMenu.DropDownItems.Add("ANC - Deep", null, (s, e) => _session.SetAncMode("ANC-Deep"));
            ancMenu.DropDownItems.Add("ANC - Medium", null, (s, e) => _session.SetAncMode("ANC-Medium"));
            ancMenu.DropDownItems.Add("ANC - Light", null, (s, e) => _session.SetAncMode("ANC-Light"));
            ancMenu.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());
            ancMenu.DropDownItems.Add("Transparency", null, (s, e) => _session.SetAncMode("Transparency"));
            ancMenu.DropDownItems.Add("Off", null, (s, e) => _session.SetAncMode("Off"));
            menu.Items.Add(ancMenu);

            _trayGameItem = new System.Windows.Forms.ToolStripMenuItem("Game Mode (Low Latency)") { CheckOnClick = true };
            _trayGameItem.Click += (s, e) =>
            {
                var snap = _session.Snapshot();
                byte gid = snap.SupportedCommands.Contains(0x0423) ? OppoProtocol.FEAT_GAME_MODE_MAIN : OppoProtocol.FEAT_GAME_MODE;
                _session.SetSwitch(gid, _trayGameItem.Checked);
            };
            menu.Items.Add(_trayGameItem);

            menu.Items.Add("Open Window", null, (s, e) => RestoreFromTray());
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) => { _allowClose = true; Close(); });

            _trayIcon = new System.Windows.Forms.NotifyIcon
            {
                Icon = CreateTrayIcon(_palette),
                Text = "OpenBuds Control",
                Visible = true,
                ContextMenuStrip = menu
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
        }

        public void BringToFront()
        {
            RestoreFromTray();
        }

        private void RestoreFromTray()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    ShowWindow(hwnd, 9);
                    SetForegroundWindow(hwnd);
                }
            }
            catch { }
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowClose && _togMinimizeTray != null && _togMinimizeTray.Switch.IsChecked == true)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _autoConnectTimer.Stop();
            _toastTimer.Stop();
            _session.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            base.OnClosing(e);
        }

        private static System.IO.Stream OpenThemeIconStream(bool isDark)
        {
            string fileName = isDark ? "IconDark.ico" : "IconLight.ico";
            string resName = "RealmeBudsPortable." + fileName;
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                var s = asm.GetManifestResourceStream(resName);
                if (s != null) return s;
            }
            catch { }

            try
            {
                string diskPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
                if (System.IO.File.Exists(diskPath)) return System.IO.File.OpenRead(diskPath);
                string subPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RealmeBudsPortable", fileName);
                if (System.IO.File.Exists(subPath)) return System.IO.File.OpenRead(subPath);
            }
            catch { }
            return null;
        }

        private static ImageSource LoadWindowIcon(ThemePalette pal)
        {
            try
            {
                using (var s = OpenThemeIconStream(pal != null && pal.IsDark))
                {
                    if (s != null)
                    {
                        var frame = System.Windows.Media.Imaging.BitmapFrame.Create(
                            s,
                            System.Windows.Media.Imaging.BitmapCreateOptions.None,
                            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                        frame.Freeze();
                        return frame;
                    }
                }
            }
            catch { }

            using (var ico = CreateTrayIcon(pal))
            {
                return Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            }
        }

        private static System.Drawing.Icon CreateTrayIcon(ThemePalette pal)
        {
            try
            {
                using (var s = OpenThemeIconStream(pal != null && pal.IsDark))
                {
                    if (s != null) return new System.Drawing.Icon(s, 32, 32);
                }
            }
            catch { }

            using (var bmp = new System.Drawing.Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                var bgC = System.Drawing.Color.FromArgb(255, 52, 36, 74);
                var acC = System.Drawing.Color.FromArgb(255, 236, 168, 152);
                var budC = System.Drawing.Color.FromArgb(255, 250, 244, 248);
                using (var bg = new System.Drawing.SolidBrush(bgC))
                    g.FillEllipse(bg, 1, 1, 30, 30);
                using (var pen = new System.Drawing.Pen(acC, 1.8f))
                    g.DrawEllipse(pen, 1.5f, 1.5f, 29, 29);
                using (var budB = new System.Drawing.SolidBrush(budC))
                using (var tipB = new System.Drawing.SolidBrush(acC))
                {
                    g.FillEllipse(budB, 8f, 7.5f, 11f, 10.5f);
                    g.FillEllipse(tipB, 6f, 9.5f, 4.5f, 6.5f);
                    g.FillRectangle(budB, 14f, 14.5f, 4.2f, 10.5f);
                }
                using (var waveP = new System.Drawing.Pen(acC, 1.8f))
                {
                    waveP.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    waveP.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    g.DrawArc(waveP, 16f, 9f, 7f, 9f, -50, 100);
                    g.DrawArc(waveP, 17.5f, 6.5f, 9.5f, 14f, -48, 96);
                }
                return System.Drawing.Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
