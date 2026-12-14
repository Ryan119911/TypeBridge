using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Switch = TypeBridgeApp.WpfUi.Switch;

namespace TypeBridgeApp
{
    /// <summary>
    /// 设置窗口（WPF）：双栏 Fluent 设置工作台，自适应明暗主题。
    /// </summary>
    internal sealed class WpfSettingsWindow : Window
    {
        private readonly WpfUi.Palette theme;

        private readonly TextBox hostBox = new TextBox();
        private readonly TextBox portBox = new TextBox();
        private readonly TextBox recvBox = new TextBox();
        private readonly TextBox remoteBox = new TextBox();
        private HotkeyCapture kbCapture;
        private HotkeyCapture mouseCapture;
        private HotkeyCapture activeCapture;
        private readonly Switch linkSwitch;
        private readonly Switch edgeSwitchToggle;
        private readonly Switch reverseSwitch;
        private readonly Switch autoStartSwitch;
        private readonly Switch autoStartAdminSwitch;
        private readonly Switch desktopShortcutSwitch;
        private readonly Switch startMenuSwitch;
        private readonly WpfUi.SegmentedChoice trayClickChoice;
        private readonly ScreenArranger arranger;

        private readonly TextBlock errorText = new TextBlock();
        private Border errorBanner;
        private TextBlock footerHint;

        private readonly TextBlock probeText = new TextBlock();
        private Border probeContainer;

        private readonly TextBlock routeText = new TextBlock();
        private Ellipse sidebarStatusDot;
        private TextBlock sidebarStatusTitle;
        private TextBlock sidebarStatusSub;
        private TextBlock sidebarHotkeyText;

        private ScrollViewer scroller;
        private StackPanel mainStack;
        private readonly List<UIElement> sectionElements = new List<UIElement>();
        private readonly List<Border> navItems = new List<Border>();
        private readonly List<Border> navIndicators = new List<Border>();
        private readonly List<TextBlock> navLabels = new List<TextBlock>();
        private int activeNavIndex;

        private readonly System.Windows.Threading.DispatcherTimer routeTimer = new System.Windows.Threading.DispatcherTimer();
        internal Func<string> ConnectionStatus;
        internal Func<string> DiagnosticSnapshot;
        private int probeGeneration;
        private bool windowClosed;
        private readonly bool isFirstRun;
        private readonly string initialEdge;
        private readonly string initialOffset;
        private readonly string initialRemotePosition;
        private readonly int remoteScreenWidth, remoteScreenHeight;
        private readonly IntegrationState integration;

        private bool linkMouse;
        private bool edgeSwitch;
        private bool reverseEnable;
        private bool autoStart;
        private bool autoStartAsAdmin;
        private bool desktopShortcut;
        private bool startMenuShortcut;
        private bool trayClickOpensSettings;

        internal string Host { get; private set; }
        internal int Port { get; private set; }
        internal Hotkey KeyboardHotkey { get; private set; }
        internal Hotkey MouseHotkey { get; private set; }
        internal string RecvDir { get; private set; }
        internal string RemoteDir { get; private set; }
        internal string SwitchEdge { get { return arranger.Edge; } }

        /// <summary>方块相对本机的偏移（"dx,dy"），用于把摆放位置存进配置。</summary>
        internal string LayoutOffset { get { return arranger.OffsetText; } }
        internal string RemotePosition { get { return arranger.PositionText; } }
        internal bool LinkMouse { get { return linkMouse; } }

        /// <summary>边缘切屏总开关，对应 ini 里的 edge_switch。</summary>
        internal bool EdgeSwitch { get { return edgeSwitch; } }

        /// <summary>是否允许 Ubuntu 端反向控制本机，对应 ini 里的 reverse_enable。</summary>
        internal bool ReverseEnable { get { return reverseEnable; } }

        internal bool AutoStart { get { return autoStart; } }
        internal bool AutoStartAsAdmin { get { return autoStartAsAdmin; } }
        internal bool DesktopShortcut { get { return desktopShortcut; } }
        internal bool StartMenuShortcut { get { return startMenuShortcut; } }
        internal bool TrayClickOpensSettings { get { return trayClickOpensSettings; } }

        /// <summary>只接受守护进程认识的四个方向，缺省与 BridgeApplicationContext 一致（Ubuntu 在右）。</summary>
        private static string NormalizeEdge(string value)
        {
            string lower = (value ?? string.Empty).Trim().ToLowerInvariant();
            return lower == "left" || lower == "right" || lower == "top" || lower == "bottom"
                ? lower : "right";
        }

        internal WpfSettingsWindow(string host, int port, Hotkey keyboardHotkey, Hotkey mouseHotkey,
            bool linkMouseValue, bool edgeSwitchValue, string switchEdgeValue,
            string recvDirValue, string remoteDirValue,
            bool firstRun, string layoutOffsetValue, bool reverseEnableValue,
            IntegrationState integrationValue, string remotePositionValue, int remoteWidthValue, int remoteHeightValue)
            : this(host, port, keyboardHotkey, mouseHotkey, linkMouseValue, edgeSwitchValue, switchEdgeValue,
                recvDirValue, remoteDirValue, firstRun, layoutOffsetValue, reverseEnableValue,
                integrationValue, remotePositionValue, remoteWidthValue, remoteHeightValue, false)
        {
        }

        internal WpfSettingsWindow(string host, int port, Hotkey keyboardHotkey, Hotkey mouseHotkey,
            bool linkMouseValue, bool edgeSwitchValue, string switchEdgeValue,
            string recvDirValue, string remoteDirValue,
            bool firstRun, string layoutOffsetValue, bool reverseEnableValue,
            IntegrationState integrationValue, string remotePositionValue, int remoteWidthValue, int remoteHeightValue,
            bool trayClickOpensSettingsValue)
        {
            theme = WpfUi.Palette.ForSystem();
            linkSwitch = new Switch(theme);
            edgeSwitchToggle = new Switch(theme);
            reverseSwitch = new Switch(theme);
            autoStartSwitch = new Switch(theme);
            autoStartAdminSwitch = new Switch(theme);
            desktopShortcutSwitch = new Switch(theme);
            startMenuSwitch = new Switch(theme);
            trayClickChoice = new WpfUi.SegmentedChoice(theme, "双击切换键鼠", "单击打开设置");
            arranger = new ScreenArranger(theme);

            Host = host;
            Port = port;
            KeyboardHotkey = keyboardHotkey;
            MouseHotkey = mouseHotkey;
            RecvDir = recvDirValue ?? string.Empty;
            RemoteDir = remoteDirValue ?? string.Empty;
            linkMouse = linkMouseValue;
            edgeSwitch = edgeSwitchValue;
            reverseEnable = reverseEnableValue;
            isFirstRun = firstRun;
            integration = integrationValue;
            autoStartAsAdmin = integrationValue != null && integrationValue.AutoStartAsAdmin;
            autoStart = (integrationValue != null && integrationValue.AutoStart) || autoStartAsAdmin;
            desktopShortcut = integrationValue != null && integrationValue.DesktopShortcut;
            startMenuShortcut = integrationValue != null && integrationValue.StartMenuShortcut;
            trayClickOpensSettings = trayClickOpensSettingsValue;
            initialEdge = NormalizeEdge(switchEdgeValue);
            initialOffset = layoutOffsetValue ?? string.Empty;
            initialRemotePosition = remotePositionValue;
            remoteScreenWidth = remoteWidthValue;
            remoteScreenHeight = remoteHeightValue;

            Title = firstRun ? "TypeBridge 首次设置" : "TypeBridge 设置";
            WindowStyle = WindowStyle.SingleBorderWindow;
            AllowsTransparency = false;
            Background = new SolidColorBrush(theme.CanvasBg);
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Width = 896;
            Height = Math.Min(700, SystemParameters.WorkArea.Height - 60);
            MinWidth = 716;
            MinHeight = 500;
            MaxWidth = 1140;
            MaxHeight = SystemParameters.WorkArea.Height - 12;

            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            kbCapture = new HotkeyCapture(theme, ActivateCapture);
            kbCapture.SetValue(keyboardHotkey);
            mouseCapture = new HotkeyCapture(theme, ActivateCapture);
            mouseCapture.SetValue(mouseHotkey);

            Content = BuildContent();
            routeTimer.Interval = TimeSpan.FromSeconds(1);
            routeTimer.Tick += delegate { RefreshConnectionStatus(); };
            Loaded += delegate { RefreshConnectionStatus(); routeTimer.Start(); };
            Closed += delegate { windowClosed = true; probeGeneration++; routeTimer.Stop(); dragPoller.Stop(); };
            PreviewKeyDown += OnWindowKeyDown;

            dragPoller.Interval = TimeSpan.FromMilliseconds(16);
            dragPoller.Tick += delegate { PollDrag(); };

            PreviewMouseDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton != MouseButton.Left)
                    return;
                if (arranger.BeginDrag(e.GetPosition(arranger)))
                {
                    e.Handled = true;
                    dragPoller.Start();
                }
            };
            PreviewMouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!arranger.IsDragging)
                    return;
                dragPoller.Stop();
                arranger.EndDrag();
                e.Handled = true;
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WpfUi.ApplyWindowChrome(this, theme);
        }

        // ---------- 快捷键捕获 ----------

        private void ActivateCapture(HotkeyCapture capture)
        {
            if (activeCapture != null)
                activeCapture.IsActive = false;
            activeCapture = capture;
            if (capture != null)
                capture.IsActive = true;
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (activeCapture == null)
            {
                if (e.Key == Key.Escape) { DialogResult = false; Close(); }
                return;
            }

            Key key = e.Key == Key.System ? e.SystemKey : e.Key;

            if (key == Key.Escape)
            {
                ActivateCapture(null);
                e.Handled = true;
                return;
            }

            if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift || key == Key.LWin || key == Key.RWin)
            {
                e.Handled = true;
                return;
            }

            ModifierKeys mods = Keyboard.Modifiers;

            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (mods == ModifierKeys.None)
            {
                if (!Hotkey.IsSafeBareKey((System.Windows.Forms.Keys)vk))
                {
                    e.Handled = true;
                    return;
                }
                activeCapture.SetValue(new Hotkey(false, false, false, false, (System.Windows.Forms.Keys)vk));
                UpdateSidebarHotkey();
                ActivateCapture(null);
                e.Handled = true;
                return;
            }

            activeCapture.SetValue(new Hotkey((mods & ModifierKeys.Control) != 0, (mods & ModifierKeys.Alt) != 0,
                (mods & ModifierKeys.Shift) != 0, (mods & ModifierKeys.Windows) != 0, (System.Windows.Forms.Keys)vk));
            UpdateSidebarHotkey();
            ActivateCapture(null);
            e.Handled = true;
        }

        private void UpdateSidebarHotkey()
        {
            if (sidebarHotkeyText != null && kbCapture != null && kbCapture.Value != null)
                sidebarHotkeyText.Text = kbCapture.Value.ToString();
        }

        private readonly System.Windows.Threading.DispatcherTimer dragPoller =
            new System.Windows.Threading.DispatcherTimer();

        private void PollDrag()
        {
            if (!arranger.IsDragging)
            {
                dragPoller.Stop();
                return;
            }
            arranger.DragTo(System.Windows.Input.Mouse.GetPosition(arranger));
        }

        // ---------- 界面骨架 ----------

        private UIElement BuildContent()
        {
            Grid root = new Grid
            {
                Background = new SolidColorBrush(theme.CanvasBg)
            };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(228) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            UIElement sidebar = BuildSidebar();
            root.Children.Add(sidebar);

            Grid rightArea = new Grid();
            rightArea.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rightArea.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(rightArea, 1);

            mainStack = new StackPanel { Margin = new Thickness(26, 20, 24, 22) };
            mainStack.Children.Add(BuildPageHeader());

            UIElement addressCard = BuildAddressCard();
            UIElement layoutCard = BuildLayoutCard();
            UIElement inputCard = BuildInputAndReverseCard();
            UIElement diagnosticsCard = BuildDiagnosticsCard();
            UIElement fileCard = BuildFileCard();
            UIElement startupCard = BuildStartupCard();

            sectionElements.Clear();
            sectionElements.Add(addressCard);
            sectionElements.Add(layoutCard);
            sectionElements.Add(inputCard);
            sectionElements.Add(diagnosticsCard);
            sectionElements.Add(fileCard);
            sectionElements.Add(startupCard);

            for (int i = 0; i < sectionElements.Count; i++)
                mainStack.Children.Add(sectionElements[i]);

            scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = mainStack
            };
            WpfUi.ApplyModernScrollBar(scroller, theme);
            scroller.ScrollChanged += OnScrollerChanged;
            rightArea.Children.Add(scroller);

            UIElement footer = BuildFooter();
            Grid.SetRow(footer, 1);
            rightArea.Children.Add(footer);

            root.Children.Add(rightArea);
            SetActiveNav(0);
            return root;
        }

        private UIElement BuildSidebar()
        {
            Border shell = new Border
            {
                Background = new SolidColorBrush(theme.SidebarBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(14, 18, 14, 16)
            };

            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 品牌区
            StackPanel brandRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(4, 0, 2, 16)
            };
            brandRow.Children.Add(WpfUi.BrandBadge(32));
            StackPanel brandText = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(9, 0, 0, 0)
            };
            StackPanel titleLine = new StackPanel { Orientation = Orientation.Horizontal };
            titleLine.Children.Add(new TextBlock
            {
                Text = "TypeBridge",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(theme.Ink),
                VerticalAlignment = VerticalAlignment.Center
            });
            string version = FormatShortVersion();
            if (!string.IsNullOrEmpty(version))
            {
                Border vBadge = WpfUi.PillBadge(version, theme.AccentSoft, theme.AccentSoftBorder, theme.Accent);
                vBadge.Padding = new Thickness(6, 1.5, 6, 1.5);
                vBadge.Margin = new Thickness(6, 0, 0, 0);
                TextBlock badgeText = vBadge.Child as TextBlock;
                if (badgeText != null) badgeText.FontSize = 10;
                titleLine.Children.Add(vBadge);
            }
            brandText.Children.Add(titleLine);
            brandText.Children.Add(new TextBlock
            {
                Text = "Windows ⇄ Ubuntu",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(theme.Muted),
                Margin = new Thickness(0, 2, 0, 0)
            });
            brandRow.Children.Add(brandText);
            layout.Children.Add(brandRow);

            // 实时连接状态卡片
            Border statusCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(theme.CardBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel statusStack = new StackPanel();
            StackPanel statusTop = new StackPanel { Orientation = Orientation.Horizontal };
            sidebarStatusDot = new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = new SolidColorBrush(theme.Warning),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0)
            };
            sidebarStatusTitle = new TextBlock
            {
                Text = "正在检测连接",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(theme.Ink),
                VerticalAlignment = VerticalAlignment.Center
            };
            statusTop.Children.Add(sidebarStatusDot);
            statusTop.Children.Add(sidebarStatusTitle);
            statusStack.Children.Add(statusTop);

            sidebarStatusSub = new TextBlock
            {
                Text = "等待状态刷新…",
                FontSize = 11,
                Foreground = new SolidColorBrush(theme.Muted),
                Margin = new Thickness(15, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            statusStack.Children.Add(sidebarStatusSub);
            statusCard.Child = statusStack;
            Grid.SetRow(statusCard, 1);
            layout.Children.Add(statusCard);

            // 导航项列表
            StackPanel navList = new StackPanel();
            navItems.Clear();
            navIndicators.Clear();
            navLabels.Clear();
            navList.Children.Add(BuildNavItem(0, "连接地址", WpfUi.IconGlobe));
            navList.Children.Add(BuildNavItem(1, "屏幕排列", WpfUi.IconMonitor));
            navList.Children.Add(BuildNavItem(2, "键鼠与切换", WpfUi.IconKeyboard));
            navList.Children.Add(BuildNavItem(3, "通道与诊断", WpfUi.IconActivity));
            navList.Children.Add(BuildNavItem(4, "文件路径", WpfUi.IconFolder));
            navList.Children.Add(BuildNavItem(5, "系统集成", WpfUi.IconRocket));
            Grid.SetRow(navList, 2);
            layout.Children.Add(navList);

            // 底部快捷键提示条
            Border tipBox = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(theme.CardBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8)
            };
            Grid tipGrid = new Grid();
            tipGrid.ColumnDefinitions.Add(new ColumnDefinition());
            tipGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tipGrid.Children.Add(new TextBlock
            {
                Text = "快速切换键",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(theme.Muted),
                VerticalAlignment = VerticalAlignment.Center
            });
            Border keyBadge = new Border
            {
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(theme.InsetBg),
                BorderBrush = new SolidColorBrush(theme.FieldBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(7, 2, 7, 2)
            };
            sidebarHotkeyText = new TextBlock
            {
                Text = KeyboardHotkey != null ? KeyboardHotkey.ToString() : "Ctrl+Alt+U",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(theme.Ink)
            };
            keyBadge.Child = sidebarHotkeyText;
            Grid.SetColumn(keyBadge, 1);
            tipGrid.Children.Add(keyBadge);
            tipBox.Child = tipGrid;
            Grid.SetRow(tipBox, 3);
            layout.Children.Add(tipBox);

            shell.Child = layout;
            return shell;
        }

        private static string FormatShortVersion()
        {
            try
            {
                string raw = System.Windows.Forms.Application.ProductVersion ?? string.Empty;
                string[] parts = raw.Split('.');
                if (parts.Length >= 3)
                    return "v" + parts[0] + "." + parts[1] + "." + parts[2];
                if (raw.Length > 0)
                    return "v" + raw;
            }
            catch { }
            return string.Empty;
        }

        private UIElement BuildNavItem(int index, string label, string iconPath)
        {
            Border item = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand
            };

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());

            Border indicator = new Border
            {
                Width = 3,
                Height = 14,
                CornerRadius = new CornerRadius(1.5),
                Background = new SolidColorBrush(theme.Accent),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Hidden
            };
            row.Children.Add(indicator);

            UIElement icon = WpfUi.Icon(iconPath, theme.Sub, 15, 1.7);
            FrameworkElement iconEl = icon as FrameworkElement;
            if (iconEl != null)
            {
                iconEl.Margin = new Thickness(0, 0, 9, 0);
                iconEl.VerticalAlignment = VerticalAlignment.Center;
            }
            Grid.SetColumn(icon, 1);
            row.Children.Add(icon);

            TextBlock text = new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(theme.Sub),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(text, 2);
            row.Children.Add(text);

            item.Child = row;
            item.MouseEnter += delegate
            {
                if (activeNavIndex != index)
                    item.Background = new SolidColorBrush(theme.NavHover);
            };
            item.MouseLeave += delegate
            {
                if (activeNavIndex != index)
                    item.Background = Brushes.Transparent;
            };
            item.MouseLeftButtonDown += delegate { ScrollToSection(index); };

            navItems.Add(item);
            navIndicators.Add(indicator);
            navLabels.Add(text);
            return item;
        }

        private void SetActiveNav(int index)
        {
            if (index < 0 || index >= navItems.Count) return;
            activeNavIndex = index;
            for (int i = 0; i < navItems.Count; i++)
            {
                bool active = i == index;
                navItems[i].Background = active ? new SolidColorBrush(theme.NavActive) : Brushes.Transparent;
                navItems[i].BorderBrush = active ? new SolidColorBrush(theme.NavActiveBorder) : Brushes.Transparent;
                navIndicators[i].Visibility = active ? Visibility.Visible : Visibility.Hidden;
                navLabels[i].Foreground = new SolidColorBrush(active ? theme.Ink : theme.Sub);
                navLabels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
            }
        }

        private void ScrollToSection(int index)
        {
            SetActiveNav(index);
            if (scroller == null || mainStack == null || index < 0 || index >= sectionElements.Count)
                return;
            UIElement target = sectionElements[index];
            try
            {
                Point offset = target.TransformToAncestor(mainStack).Transform(new Point(0, 0));
                scroller.ScrollToVerticalOffset(Math.Max(0, offset.Y - 12));
            }
            catch { }
        }

        private void OnScrollerChanged(object sender, ScrollChangedEventArgs e)
        {
            if (scroller == null || mainStack == null || sectionElements.Count == 0)
                return;
            double viewTop = scroller.VerticalOffset;
            if (scroller.ScrollableHeight > 0 && viewTop >= scroller.ScrollableHeight - 8)
            {
                SetActiveNav(sectionElements.Count - 1);
                return;
            }

            int best = 0;
            for (int i = 0; i < sectionElements.Count; i++)
            {
                try
                {
                    double top = sectionElements[i].TransformToAncestor(mainStack).Transform(new Point(0, 0)).Y;
                    if (top <= viewTop + 90)
                        best = i;
                }
                catch { }
            }
            if (best != activeNavIndex)
                SetActiveNav(best);
        }

        private UIElement BuildPageHeader()
        {
            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
            header.Children.Add(new TextBlock
            {
                Text = isFirstRun ? "欢迎使用 TypeBridge" : "偏好设置",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(theme.Ink)
            });
            header.Children.Add(new TextBlock
            {
                Text = isFirstRun
                    ? "填写 Ubuntu 地址与端口即可开始使用，一套键鼠同时操控两台电脑。"
                    : "调整连接、跨屏边缘、快捷键与文件同步行为，保存后立即生效。",
                FontSize = 12.5,
                Foreground = new SolidColorBrush(theme.Muted),
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            return header;
        }

        // ---------- 设置卡片 ----------

        private UIElement BuildAddressCard()
        {
            StackPanel body = new StackPanel();

            Grid inputGrid = new Grid();
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition());
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(122) });
            inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel hostCol = new StackPanel();
            hostCol.Children.Add(Label("Ubuntu 地址（多个用逗号分隔，自动优选最快）"));
            hostBox.Text = Host;
            hostCol.Children.Add(Field(hostBox));
            inputGrid.Children.Add(hostCol);

            StackPanel portCol = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
            portCol.Children.Add(Label("端口（默认 4321）"));
            portBox.Text = Port.ToString(CultureInfo.InvariantCulture);
            portCol.Children.Add(Field(portBox));
            Grid.SetColumn(portCol, 1);
            inputGrid.Children.Add(portCol);

            Button detect = SecondaryButton("测一下");
            detect.Margin = new Thickness(10, 0, 0, 0);
            detect.VerticalAlignment = VerticalAlignment.Bottom;
            detect.Click += delegate
            {
                string target = hostBox.Text.Trim();
                int targetPort;
                if (target.Length == 0) { Fail("先填地址"); return; }
                if (!int.TryParse(portBox.Text.Trim(), out targetPort) || targetPort < 1 || targetPort > 65535)
                { Fail("端口必须是 1 到 65535 之间的数字"); return; }
                string[] candidates = Program.ParseHostList(target);
                int generation = ++probeGeneration;
                string capturedPort = portBox.Text;
                detect.IsEnabled = false;
                detect.Content = "测试中";
                SetProbeText("正在并行测试全部地址…");
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    string report;
                    try
                    {
                        using (ProbeBatch batch = ProbeBatch.Run(candidates, targetPort, 1500, 1000))
                        {
                            report = DateTime.Now.ToString("HH:mm:ss") + "  地址测试（" + targetPort + "）\r\n" + batch.Report()
                                + (batch.Best == null ? "\r\n全部地址均未收到有效 TypeBridge 回应。"
                                    : "\r\n本次推荐：" + NetworkPath.Endpoint(batch.Best.Host, targetPort))
                                + "\r\n测试不会切换当前连接；保存后重新探测并选路。";
                        }
                    }
                    catch (Exception error) { report = "测试失败：" + error.Message; }
                    Diagnostics.LastManualProbe = DateTimeOffset.Now.ToString("o") + "\r\n" + report;
                    Log.Write("manual address test:\r\n" + report);
                    try
                    {
                        Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (windowClosed) return;
                            detect.IsEnabled = true;
                            detect.Content = "测一下";
                            if (generation != probeGeneration || hostBox.Text.Trim() != target || portBox.Text != capturedPort)
                            { SetProbeText("地址或端口已修改，请重新测试。"); return; }
                            SetProbeText(report);
                            ClearError();
                        }));
                    }
                    catch { }
                });
            };
            Grid.SetColumn(detect, 2);
            inputGrid.Children.Add(detect);

            body.Children.Add(inputGrid);

            probeText.FontFamily = new FontFamily("Consolas, Microsoft YaHei UI");
            probeText.FontSize = 12;
            probeText.Foreground = new SolidColorBrush(theme.Sub);
            probeText.TextWrapping = TextWrapping.Wrap;

            probeContainer = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(theme.InsetBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 12, 0, 0),
                Visibility = Visibility.Collapsed,
                Child = probeText
            };
            body.Children.Add(probeContainer);

            hostBox.TextChanged += delegate { InvalidateProbe(); };
            portBox.TextChanged += delegate { InvalidateProbe(); };

            return WpfUi.SectionCard(theme, "连接地址", "自动选路", WpfUi.IconGlobe, null, body);
        }

        private void SetProbeText(string text)
        {
            probeText.Text = text ?? string.Empty;
            if (probeContainer != null)
                probeContainer.Visibility = probeText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void InvalidateProbe()
        {
            probeGeneration++;
            if (probeText.Text.Length > 0)
                SetProbeText("地址或端口已修改，请重新测试。");
        }

        private UIElement BuildLayoutCard()
        {
            StackPanel body = new StackPanel();

            Button refreshScreens = WpfUi.CompactButton(theme, "刷新本机屏幕");
            refreshScreens.Click += delegate { arranger.RefreshScreens(); };

            arranger.Configure(initialRemotePosition, remoteScreenWidth, remoteScreenHeight, initialEdge);
            Border canvasFrame = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Child = arranger
            };
            body.Children.Add(canvasFrame);

            // 图例条
            StackPanel legend = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(2, 10, 0, 2)
            };
            legend.Children.Add(BuildLegendItem(WpfUi.WindowsLogo(12, Color.FromRgb(59, 130, 246)), "本机屏幕（跟随系统）"));
            legend.Children.Add(BuildLegendItem(WpfUi.UbuntuLogo(14, Color.FromRgb(249, 115, 22)), "Ubuntu（拖动贴边）"));
            legend.Children.Add(BuildLegendDot(Color.FromRgb(16, 185, 129), "绿色共享边可切换"));
            body.Children.Add(legend);

            edgeSwitchToggle.IsOn = edgeSwitch;
            edgeSwitchToggle.Toggled += delegate
            {
                edgeSwitch = edgeSwitchToggle.IsOn;
                arranger.Opacity = edgeSwitch ? 1.0 : 0.45;
            };
            arranger.Opacity = edgeSwitch ? 1.0 : 0.45;
            body.Children.Add(WpfUi.SettingToggleRow(theme, edgeSwitchToggle,
                "启用边缘切屏", "指针推出绿色接壤边段即切换过去，本机多屏内部接缝照常通行", true));

            return WpfUi.SectionCard(theme, "屏幕排列", "多屏感知", WpfUi.IconMonitor, refreshScreens, body);
        }

        private UIElement BuildLegendItem(UIElement icon, string text)
        {
            StackPanel item = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 16, 0)
            };
            FrameworkElement fe = icon as FrameworkElement;
            if (fe != null)
            {
                fe.VerticalAlignment = VerticalAlignment.Center;
                fe.Margin = new Thickness(0, 0, 6, 0);
            }
            item.Children.Add(icon);
            item.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(theme.Muted),
                VerticalAlignment = VerticalAlignment.Center
            });
            return item;
        }

        private UIElement BuildLegendDot(Color color, string text)
        {
            return BuildLegendItem(new Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = new SolidColorBrush(color)
            }, text);
        }

        private UIElement BuildInputAndReverseCard()
        {
            StackPanel body = new StackPanel();

            linkSwitch.IsOn = linkMouse;
            linkSwitch.Toggled += delegate
            {
                linkMouse = linkSwitch.IsOn;
                mouseCapture.IsEnabled = !linkMouse;
                mouseCapture.Opacity = linkMouse ? 0.45 : 1.0;
            };
            mouseCapture.IsEnabled = !linkMouse;
            mouseCapture.Opacity = linkMouse ? 0.45 : 1.0;

            body.Children.Add(WpfUi.SettingToggleRow(theme, linkSwitch,
                "键盘和鼠标一起切换", "联动模式下使用同一个快捷键同时切换键鼠；取消后可各自独立切换", false));

            body.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(theme.Divider),
                Margin = new Thickness(0, 12, 0, 12)
            });

            body.Children.Add(BuildHotkeyRow("键盘切换快捷键", "同时也是联动模式总开关", kbCapture));
            body.Children.Add(BuildHotkeyRow("鼠标独立快捷键", "取消联动后生效，可单独保留鼠标在 Windows", mouseCapture));

            reverseSwitch.IsOn = reverseEnable;
            reverseSwitch.Toggled += delegate { reverseEnable = reverseSwitch.IsOn; };
            body.Children.Add(WpfUi.SettingToggleRow(theme, reverseSwitch,
                "允许 Ubuntu 用它的键鼠操作这台电脑（双向共享）",
                "在 Ubuntu 上按 Ctrl+Alt+U 或推出共享边即可接管本机；本机按 " + KeyboardHotkey + " 随时收回，两边不会互抢",
                true));

            body.Children.Add(Note("快捷键需含 Ctrl / Alt / Shift 之一，也可单独按 ScrollLock / Pause / Menu 捕获。"));

            return WpfUi.SectionCard(theme, "键鼠与切换", null, WpfUi.IconKeyboard, null, body);
        }

        private UIElement BuildHotkeyRow(string title, string detail, HotkeyCapture capture)
        {
            Grid row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel text = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            };
            text.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(theme.Ink)
            });
            text.Children.Add(new TextBlock
            {
                Text = detail,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(theme.Muted),
                Margin = new Thickness(0, 2, 0, 0)
            });
            row.Children.Add(text);

            capture.MinWidth = 176;
            capture.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(capture, 1);
            row.Children.Add(capture);
            return row;
        }

        private UIElement BuildDiagnosticsCard()
        {
            StackPanel body = new StackPanel();

            Button export = WpfUi.CompactButton(theme, "导出诊断日志…");
            export.Click += delegate { Diagnostics.ExportDialog(this, DiagnosticSnapshot); };

            routeText.FontSize = 12.5;
            routeText.Foreground = new SolidColorBrush(theme.Ink);
            routeText.TextWrapping = TextWrapping.Wrap;

            Border routeBox = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(theme.InsetBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 11, 14, 11),
                Child = routeText
            };
            body.Children.Add(routeBox);
            body.Children.Add(Note("日志自动记录连接、切换、异常与延迟，不包含输入正文或剪贴板正文。跨机排查时请导出两端 ZIP 并注明时间。"));

            return WpfUi.SectionCard(theme, "当前通道与诊断日志", null, WpfUi.IconActivity, export, body);
        }

        private UIElement BuildFileCard()
        {
            StackPanel body = new StackPanel();

            body.Children.Add(Label("从 Ubuntu 收到的文件保存到"));
            Grid recvRow = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            recvRow.ColumnDefinitions.Add(new ColumnDefinition());
            recvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            recvBox.Text = RecvDir;
            recvRow.Children.Add(Field(recvBox));

            Button browse = SecondaryButton("浏览…");
            browse.Margin = new Thickness(8, 0, 0, 0);
            browse.Click += delegate
            {
                using (System.Windows.Forms.FolderBrowserDialog dialog = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dialog.Description = "选择从 Ubuntu 收到的文件保存位置";
                    if (recvBox.Text.Length > 0 && System.IO.Directory.Exists(recvBox.Text))
                        dialog.SelectedPath = recvBox.Text;
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        recvBox.Text = dialog.SelectedPath;
                }
            };
            Grid.SetColumn(browse, 1);
            recvRow.Children.Add(browse);
            body.Children.Add(recvRow);

            body.Children.Add(Label("发送到 Ubuntu 的目录（留空 = Ubuntu 桌面）"));
            remoteBox.Text = RemoteDir;
            body.Children.Add(Field(remoteBox));

            return WpfUi.SectionCard(theme, "文件路径", null, WpfUi.IconFolder, null, body);
        }

        private UIElement BuildStartupCard()
        {
            StackPanel body = new StackPanel();

            // 托盘左键点击行为
            Grid trayRow = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            trayRow.ColumnDefinitions.Add(new ColumnDefinition());
            trayRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel trayText = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            };
            trayText.Children.Add(new TextBlock
            {
                Text = "点击托盘图标行为",
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(theme.Ink)
            });
            trayText.Children.Add(new TextBlock
            {
                Text = "设置左键点击托盘图标时默认执行的操作（右键始终打开菜单）",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(theme.Muted),
                Margin = new Thickness(0, 3, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            trayRow.Children.Add(trayText);

            trayClickChoice.SecondSelected = trayClickOpensSettings;
            trayClickChoice.Changed += delegate { trayClickOpensSettings = trayClickChoice.SecondSelected; };
            Grid.SetColumn(trayClickChoice, 1);
            trayRow.Children.Add(trayClickChoice);
            body.Children.Add(trayRow);

            autoStartSwitch.IsOn = autoStart;
            autoStartAdminSwitch.IsOn = autoStartAsAdmin;
            SyncAdminSwitchState();

            autoStartSwitch.Toggled += delegate
            {
                autoStart = autoStartSwitch.IsOn;
                if (!autoStart && autoStartAsAdmin)
                {
                    autoStartAsAdmin = false;
                    autoStartAdminSwitch.IsOn = false;
                }
                SyncAdminSwitchState();
            };

            autoStartAdminSwitch.Toggled += delegate
            {
                autoStartAsAdmin = autoStartAdminSwitch.IsOn;
                if (autoStartAsAdmin && !autoStart)
                {
                    autoStart = true;
                    autoStartSwitch.IsOn = true;
                }
                SyncAdminSwitchState();
            };

            body.Children.Add(WpfUi.SettingToggleRow(theme, autoStartSwitch,
                "开机自动启动", "登录 Windows 后自动在托盘运行，不用每次手动打开", true));

            body.Children.Add(WpfUi.SettingToggleRow(theme, autoStartAdminSwitch,
                "以管理员权限开机自启", "通过 Windows 计划任务免 UAC 弹窗提权自启，兼容管理员终端与游戏窗口（保存时需授权一次）", true));

            desktopShortcutSwitch.IsOn = desktopShortcut;
            desktopShortcutSwitch.Toggled += delegate { desktopShortcut = desktopShortcutSwitch.IsOn; };
            body.Children.Add(WpfUi.SettingToggleRow(theme, desktopShortcutSwitch,
                "桌面快捷方式", "在桌面放置一个 TypeBridge 图标", true));

            startMenuSwitch.IsOn = startMenuShortcut;
            startMenuSwitch.Toggled += delegate { startMenuShortcut = startMenuSwitch.IsOn; };
            body.Children.Add(WpfUi.SettingToggleRow(theme, startMenuSwitch,
                "开始菜单快捷方式", "在开始菜单和应用列表里显示 TypeBridge", true));

            string integrationTarget = integration != null
                ? integration.ExecutablePath : WindowsInstall.CurrentExecutable;
            string statusMsg = integration != null && integration.Installed
                ? "当前已安装到 " + integration.InstallDirectory
                : "当前为免安装运行（" + integrationTarget + "）；如需固定目录，请运行 TypeBridgeSetup.exe";

            Border infoStrip = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(theme.InsetBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 14, 0, 0),
                Child = new TextBlock
                {
                    Text = statusMsg,
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(theme.Muted),
                    TextWrapping = TextWrapping.Wrap
                }
            };
            body.Children.Add(infoStrip);

            return WpfUi.SectionCard(theme, "托盘与系统集成", null, WpfUi.IconRocket, null, body);
        }

        private void SyncAdminSwitchState()
        {
            autoStartAdminSwitch.IsEnabled = autoStart;
            autoStartAdminSwitch.Opacity = autoStart ? 1.0 : 0.45;
        }

        private UIElement BuildFooter()
        {
            Border bar = new Border
            {
                Background = new SolidColorBrush(theme.FooterBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(26, 12, 24, 12)
            };

            Grid footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid statusHost = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            footerHint = new TextBlock
            {
                Text = "保存设置后立即生效，并重新探测最快通道",
                FontSize = 12,
                Foreground = new SolidColorBrush(theme.Muted),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            statusHost.Children.Add(footerHint);

            errorText.Foreground = new SolidColorBrush(theme.Danger);
            errorText.FontSize = 12;
            errorText.FontWeight = FontWeights.Medium;
            errorText.TextWrapping = TextWrapping.Wrap;

            errorBanner = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(theme.DangerSoft),
                BorderBrush = new SolidColorBrush(theme.DangerSoftBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                Visibility = Visibility.Collapsed,
                Child = errorText
            };
            statusHost.Children.Add(errorBanner);
            footer.Children.Add(statusHost);

            Button cancel = SecondaryButton("取消");
            cancel.Width = 92;
            cancel.Click += delegate { DialogResult = false; Close(); };
            Grid.SetColumn(cancel, 1);
            footer.Children.Add(cancel);

            Button save = PrimaryButton("保存");
            save.Width = 104;
            save.Margin = new Thickness(10, 0, 0, 0);
            save.Click += delegate { Save(); };
            Grid.SetColumn(save, 2);
            footer.Children.Add(save);

            bar.Child = footer;
            return bar;
        }

        // ---------- 状态刷新 ----------

        private void RefreshConnectionStatus()
        {
            string summary = ConnectionStatus == null ? "控制通道：尚未连接" : ConnectionStatus();
            routeText.Text = summary;
            if (sidebarStatusDot == null || sidebarStatusTitle == null || sidebarStatusSub == null)
                return;

            bool connected = !string.IsNullOrEmpty(summary)
                && summary.IndexOf("尚未连接", StringComparison.Ordinal) < 0
                && summary.IndexOf("未连接", StringComparison.Ordinal) < 0;

            if (connected)
            {
                sidebarStatusDot.Fill = new SolidColorBrush(theme.Success);
                sidebarStatusTitle.Text = "已连接 Ubuntu";
                string firstLine = summary.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                int colon = firstLine.LastIndexOf("：", StringComparison.Ordinal);
                sidebarStatusSub.Text = colon >= 0 && colon + 1 < firstLine.Length
                    ? firstLine.Substring(colon + 1).Trim()
                    : firstLine;
            }
            else
            {
                sidebarStatusDot.Fill = new SolidColorBrush(theme.Warning);
                sidebarStatusTitle.Text = "等待连接";
                sidebarStatusSub.Text = "正在自动重连…";
            }
        }

        private static bool TryParseOffset(string text, out double x, out double y)
        {
            x = 0;
            y = 0;
            if (string.IsNullOrEmpty(text))
                return false;
            string[] parts = text.Split(',');
            if (parts.Length != 2)
                return false;
            return double.TryParse(parts[0].Trim(), out x)
                && double.TryParse(parts[1].Trim(), out y);
        }

        // ---------- 保存 ----------

        private void Save()
        {
            ClearError();

            string newHost = hostBox.Text.Trim();
            if (newHost.Length == 0) { Fail("请输入 Ubuntu 地址"); ScrollToSection(0); return; }

            int newPort;
            if (!int.TryParse(portBox.Text.Trim(), out newPort) || newPort < 1 || newPort > 65535)
            { Fail("端口必须是 1 到 65535 之间的数字"); ScrollToSection(0); return; }

            Hotkey newKeyboard = kbCapture.Value;
            if (newKeyboard == null || !newKeyboard.IsValidHotkey)
            { Fail("键盘快捷键需要至少一个修饰键（Ctrl / Alt / Shift），或使用 ScrollLock / Pause / Menu"); ScrollToSection(2); return; }

            Hotkey newMouse = mouseCapture.Value ?? Hotkey.DefaultMouse();
            if (!newMouse.IsValidHotkey)
            { Fail("鼠标快捷键需要至少一个修饰键（Ctrl / Alt / Shift），或使用 ScrollLock / Pause / Menu"); ScrollToSection(2); return; }
            if (!linkMouse && newKeyboard.Key == newMouse.Key
                && newKeyboard.Ctrl == newMouse.Ctrl && newKeyboard.Alt == newMouse.Alt
                && newKeyboard.Shift == newMouse.Shift && newKeyboard.Win == newMouse.Win)
            { Fail("键盘和鼠标快捷键不能相同，分开切换时鼠标快捷键会失效"); ScrollToSection(2); return; }

            string exePath = integration != null && !string.IsNullOrEmpty(integration.ExecutablePath)
                ? integration.ExecutablePath : WindowsInstall.CurrentExecutable;
            string integrationError;
            if (!WindowsInstall.ApplySettings(exePath, autoStart, autoStartAsAdmin, startMenuShortcut, desktopShortcut,
                    WindowsInstall.LayoutFor(exePath), out integrationError))
            {
                Fail("无法更新开机启动或快捷方式：" + integrationError);
                ScrollToSection(5);
                return;
            }

            Host = newHost;
            Port = newPort;
            KeyboardHotkey = newKeyboard;
            MouseHotkey = newMouse;
            RecvDir = recvBox.Text.Trim();
            RemoteDir = remoteBox.Text.Trim();
            DialogResult = true;
            Close();
        }

        private void ClearError()
        {
            errorText.Visibility = Visibility.Collapsed;
            if (errorBanner != null) errorBanner.Visibility = Visibility.Collapsed;
            if (footerHint != null) footerHint.Visibility = Visibility.Visible;
        }

        private void Fail(string message)
        {
            errorText.Text = message;
            errorText.Visibility = Visibility.Visible;
            if (errorBanner != null) errorBanner.Visibility = Visibility.Visible;
            if (footerHint != null) footerHint.Visibility = Visibility.Collapsed;
        }

        // ---------- 控件工厂（接入当前主题） ----------

        private TextBlock Label(string text)
        {
            return WpfUi.Label(theme, text);
        }

        private TextBlock Note(string text)
        {
            return WpfUi.Note(theme, text);
        }

        private UIElement Field(TextBox box)
        {
            return WpfUi.Field(theme, box);
        }

        private Button SecondaryButton(string text)
        {
            return WpfUi.SecondaryButton(theme, text);
        }

        private Button PrimaryButton(string text)
        {
            return WpfUi.PrimaryButton(theme, text);
        }

        // ---------- 内部控件 ----------

        /// <summary>按键捕获框：键帽胶囊样式，点击后按组合键即可。</summary>
        private sealed class HotkeyCapture : Border
        {
            private readonly WpfUi.Palette theme;
            private readonly TextBlock text = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            internal Hotkey Value { get; set; }
            internal bool IsActive
            {
                set
                {
                    BorderBrush = new SolidColorBrush(value ? theme.Accent : theme.FieldBorder);
                    Background = new SolidColorBrush(value ? theme.AccentSoft : theme.InsetBg);
                    BorderThickness = new Thickness(value ? 1.5 : 1);
                    if (value)
                        text.Text = "请按下组合键…";
                    else
                        Refresh();
                }
            }

            internal HotkeyCapture(WpfUi.Palette palette, Action<HotkeyCapture> activate)
            {
                theme = palette;
                CornerRadius = new CornerRadius(8);
                Background = new SolidColorBrush(theme.InsetBg);
                BorderThickness = new Thickness(1);
                BorderBrush = new SolidColorBrush(theme.FieldBorder);
                Padding = new Thickness(14, 7, 14, 7);
                MinHeight = 34;
                Cursor = Cursors.Hand;
                Child = text;

                MouseLeftButtonDown += delegate
                {
                    if (activate != null) activate(this);
                };
            }

            internal void SetValue(Hotkey value)
            {
                Value = value;
                Refresh();
            }

            private void Refresh()
            {
                text.Text = Value == null ? "未设置" : Value.ToString();
                text.Foreground = new SolidColorBrush(Value == null ? theme.Muted : theme.Ink);
            }
        }

        /// <summary>Real local monitors plus one draggable Ubuntu display, in desktop coordinates.</summary>
        private sealed class ScreenArranger : Canvas
        {
            private const double CanvasH = 290, Padding = 28;
            private readonly WpfUi.Palette theme;
            private System.Drawing.Rectangle[] locals = new System.Drawing.Rectangle[0];
            private System.Drawing.Size remoteSize = new System.Drawing.Size(1920, 1080);
            private System.Drawing.Point remotePosition;
            private string preferredEdge = "right";
            private readonly Border ubuntu;
            private TextBlock ubuntuResolutionText;
            private readonly List<Border> localBoxes = new List<Border>();
            private readonly List<Line> portalLines = new List<Line>();
            private bool dragging;
            private Point grab;
            private double scale = 0.1, originX, originY;
            internal event Action Changed;
            internal string Edge
            {
                get { return Model.PrimarySide; }
                set
                {
                    preferredEdge = NormalizeEdge(value);
                    remotePosition = ScreenLayout.Snap(locals, remoteSize,
                        ScreenLayout.LegacyPosition(System.Windows.Forms.Screen.PrimaryScreen.Bounds, remoteSize, preferredEdge));
                    ArrangeScreens(true);
                }
            }
            internal string OffsetText
            {
                get { return Edge == "left" ? "-150,0" : Edge == "top" ? "0,-100" : Edge == "bottom" ? "0,100" : "150,0"; }
            }
            internal string PositionText { get { return ScreenLayout.PositionText(remotePosition); } }
            internal bool IsDragging { get { return dragging; } }
            internal ScreenLayout Model { get { return new ScreenLayout(locals, new System.Drawing.Rectangle(remotePosition, remoteSize)); } }
            private double ViewWidth { get { return ActualWidth > 1 ? ActualWidth : 540; } }

            internal ScreenArranger(WpfUi.Palette palette)
            {
                theme = palette;
                ubuntu = MakeBox(remoteSize.Width + " × " + remoteSize.Height, true, out ubuntuResolutionText);
                Height = CanvasH;
                MinWidth = 300;
                Background = CreateGridBrush(theme);
                ClipToBounds = true;
                Children.Add(ubuntu);
                LostMouseCapture += delegate
                {
                    if (!dragging) return;
                    dragging = false;
                    CommitDrop();
                };
                SizeChanged += delegate { if (!dragging) ArrangeScreens(true); };
                Loaded += delegate
                {
                    Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
                    RefreshScreens();
                };
                Unloaded += delegate { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged; };
            }

            private static Brush CreateGridBrush(WpfUi.Palette palette)
            {
                Color baseColor = palette.IsDark ? Color.FromRgb(14, 20, 33) : Color.FromRgb(237, 242, 248);
                Color dotColor = palette.IsDark ? Color.FromArgb(40, 148, 163, 184) : Color.FromArgb(55, 100, 116, 139);

                DrawingGroup group = new DrawingGroup();
                group.Children.Add(new GeometryDrawing(
                    new SolidColorBrush(baseColor), null, new RectangleGeometry(new Rect(0, 0, 18, 18))));
                group.Children.Add(new GeometryDrawing(
                    new SolidColorBrush(dotColor), null, new EllipseGeometry(new Point(9, 9), 1.0, 1.0)));

                return new DrawingBrush(group)
                {
                    TileMode = TileMode.Tile,
                    Viewport = new Rect(0, 0, 18, 18),
                    ViewportUnits = BrushMappingMode.Absolute
                };
            }

            private void DisplayChanged(object sender, EventArgs args)
            {
                Dispatcher.BeginInvoke(new Action(delegate { if (IsLoaded) RefreshScreens(); }));
            }

            internal void Configure(string position, int width, int height, string edge)
            {
                remoteSize = new System.Drawing.Size(Math.Max(1, width), Math.Max(1, height));
                if (ubuntuResolutionText != null)
                    ubuntuResolutionText.Text = remoteSize.Width + " × " + remoteSize.Height;
                preferredEdge = NormalizeEdge(edge);
                locals = ScreenLayout.CurrentScreens();
                if (!ScreenLayout.TryPosition(position, out remotePosition))
                    remotePosition = ScreenLayout.LegacyPosition(System.Windows.Forms.Screen.PrimaryScreen.Bounds, remoteSize, preferredEdge);
                RefreshScreens();
            }

            internal void RefreshScreens()
            {
                if (dragging) EndDrag();
                locals = ScreenLayout.CurrentScreens();
                foreach (Border box in localBoxes) Children.Remove(box);
                localBoxes.Clear();
                System.Drawing.Rectangle primary = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                int number = 0;
                foreach (System.Drawing.Rectangle rectangle in locals)
                {
                    number++;
                    string res = rectangle.Width + " × " + rectangle.Height;
                    string label = rectangle == primary ? "主屏 · " + res : "扩展屏 " + number + " · " + res;
                    TextBlock unused;
                    Border box = MakeBox(label, false, out unused);
                    box.ToolTip = (rectangle == primary ? "Windows 主屏  " : "Windows 扩展屏 " + number + "  ")
                        + res + "  (" + rectangle.X + ", " + rectangle.Y + ")";
                    localBoxes.Add(box);
                    Children.Add(box);
                }
                remotePosition = ScreenLayout.Snap(locals, remoteSize, remotePosition);
                ArrangeScreens(true);
            }

            protected override Size MeasureOverride(Size constraint)
            {
                base.MeasureOverride(constraint);
                return new Size(double.IsInfinity(constraint.Width) ? 540 : constraint.Width, CanvasH);
            }

            internal bool BeginDrag(Point point)
            {
                double left = GetLeft(ubuntu), top = GetTop(ubuntu);
                if (point.X < left || point.X > left + ubuntu.Width || point.Y < top || point.Y > top + ubuntu.Height) return false;
                dragging = true;
                grab = new Point((point.X - left) / scale, (point.Y - top) / scale);
                CaptureMouse();
                return true;
            }

            internal void DragTo(Point cursor)
            {
                if (!dragging) return;
                int x = (int)Math.Round((cursor.X - originX) / scale - grab.X);
                int y = (int)Math.Round((cursor.Y - originY) / scale - grab.Y);
                x = Math.Max(-1000000, Math.Min(1000000, x));
                y = Math.Max(-1000000, Math.Min(1000000, y));
                System.Drawing.Point desired = new System.Drawing.Point(x, y);
                System.Drawing.Point snapped = ScreenLayout.Snap(locals, remoteSize, desired);
                double dx = (double)snapped.X - x, dy = (double)snapped.Y - y;
                remotePosition = Math.Sqrt(dx * dx + dy * dy) * scale <= 18 ? snapped : desired;
                ArrangeScreens(false);
            }

            internal void EndDrag()
            {
                if (!dragging) return;
                dragging = false;
                ReleaseMouseCapture();
                CommitDrop();
            }

            private void CommitDrop()
            {
                remotePosition = ScreenLayout.Snap(locals, remoteSize, remotePosition);
                ArrangeScreens(true);
                if (Changed != null) Changed();
            }

            private void ArrangeScreens(bool fit)
            {
                ScreenLayout model = Model;
                if (fit)
                {
                    System.Drawing.Rectangle union = model.Remote;
                    foreach (System.Drawing.Rectangle local in locals) union = System.Drawing.Rectangle.Union(union, local);
                    scale = Math.Min((ViewWidth - Padding * 2) / Math.Max(1, union.Width),
                        (CanvasH - Padding * 2) / Math.Max(1, union.Height));
                    scale = Math.Max(0.00001, scale);
                    originX = (ViewWidth - union.Width * scale) / 2 - union.Left * scale;
                    originY = (CanvasH - union.Height * scale) / 2 - union.Top * scale;
                }
                for (int i = 0; i < localBoxes.Count; i++) Place(localBoxes[i], locals[i]);
                Place(ubuntu, model.Remote);
                ubuntu.ToolTip = remoteSize.Width + " × " + remoteSize.Height + " · 按住拖动贴边";
                foreach (Line line in portalLines) Children.Remove(line);
                portalLines.Clear();
                foreach (ScreenPortal portal in model.Portals)
                {
                    double fixedCoordinate = portal.Side == "left" ? portal.Local.Left
                        : portal.Side == "right" ? portal.Local.Right
                        : portal.Side == "top" ? portal.Local.Top : portal.Local.Bottom;
                    Line line = new Line
                    {
                        Stroke = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                        StrokeThickness = 5,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        IsHitTestVisible = false
                    };
                    if (portal.Vertical)
                    {
                        line.X1 = line.X2 = originX + fixedCoordinate * scale;
                        line.Y1 = originY + portal.Start * scale; line.Y2 = originY + portal.End * scale;
                    }
                    else
                    {
                        line.Y1 = line.Y2 = originY + fixedCoordinate * scale;
                        line.X1 = originX + portal.Start * scale; line.X2 = originX + portal.End * scale;
                    }
                    SetZIndex(line, 10);
                    portalLines.Add(line); Children.Add(line);
                }
            }

            private void Place(Border box, System.Drawing.Rectangle rectangle)
            {
                box.Width = Math.Max(1, rectangle.Width * scale);
                box.Height = Math.Max(1, rectangle.Height * scale);
                SetLeft(box, originX + rectangle.Left * scale);
                SetTop(box, originY + rectangle.Top * scale);
            }

            private static Border MakeBox(string subtitle, bool remote, out TextBlock subtitleText)
            {
                StackPanel content = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 8, 10, 8)
                };

                UIElement logo = remote
                    ? WpfUi.UbuntuLogo(34, Colors.White)
                    : WpfUi.WindowsLogo(28, Colors.White);
                FrameworkElement logoEl = logo as FrameworkElement;
                if (logoEl != null)
                {
                    logoEl.HorizontalAlignment = HorizontalAlignment.Center;
                    logoEl.Margin = new Thickness(0, 0, 0, 6);
                }
                content.Children.Add(logo);

                subtitleText = new TextBlock
                {
                    Text = subtitle,
                    FontSize = 11,
                    FontWeight = FontWeights.Medium,
                    Foreground = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                };
                content.Children.Add(subtitleText);

                Viewbox scaler = new Viewbox
                {
                    Stretch = Stretch.Uniform,
                    StretchDirection = StretchDirection.DownOnly,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = content
                };

                LinearGradientBrush fill = remote
                    ? new LinearGradientBrush(Color.FromRgb(249, 115, 22), Color.FromRgb(194, 65, 12), 90)
                    : new LinearGradientBrush(Color.FromRgb(59, 130, 246), Color.FromRgb(29, 78, 216), 90);

                return new Border
                {
                    Background = fill,
                    BorderBrush = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                    BorderThickness = new Thickness(1.2),
                    CornerRadius = new CornerRadius(9),
                    Child = scaler,
                    Cursor = remote ? Cursors.SizeAll : Cursors.Arrow
                };
            }
        }
    }
}
