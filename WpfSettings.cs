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
using System.Windows.Shell;
using Switch = TypeBridgeApp.WpfUi.Switch;

namespace TypeBridgeApp
{
    /// <summary>
    /// 设置窗口（WPF）：矢量文字 + 真实投影/圆角，不再依赖 GDI+ 手绘。
    /// </summary>
    internal sealed class WpfSettingsWindow : Window
    {
        // 共享控件的颜色与工厂在 WpfUi；这里保留短名，设置页里的大量调用不用改
        private static readonly Color Ink = WpfUi.Ink;
        private static readonly Color Sub = WpfUi.Sub;
        private static readonly Color Line = WpfUi.Line;
        private static readonly Color FieldBg = WpfUi.FieldBg;
        private static readonly Color Accent = WpfUi.Accent;

        private readonly TextBox hostBox = new TextBox();
        private readonly TextBox portBox = new TextBox();
        private readonly TextBox recvBox = new TextBox();
        private readonly TextBox remoteBox = new TextBox();
        private HotkeyCapture kbCapture;
        private HotkeyCapture mouseCapture;
        private HotkeyCapture activeCapture;
        private readonly Switch linkSwitch = new Switch();
        private readonly Switch edgeSwitchToggle = new Switch();
        private readonly Switch reverseSwitch = new Switch();
        private readonly Switch autoStartSwitch = new Switch();
        private readonly Switch desktopShortcutSwitch = new Switch();
        private readonly Switch startMenuSwitch = new Switch();
        private readonly ScreenArranger arranger = new ScreenArranger();
        private readonly TextBlock errorText = new TextBlock();
        private readonly TextBlock probeText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 12, 0, 0) };
        private readonly TextBlock routeText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        private readonly System.Windows.Threading.DispatcherTimer routeTimer = new System.Windows.Threading.DispatcherTimer();
        internal Func<string> ConnectionStatus;
        internal Func<string> DiagnosticSnapshot;
        private int probeGeneration;
        private bool windowClosed;
        private readonly string initialEdge;
        private readonly string initialOffset;
        private readonly string initialRemotePosition;
        private readonly int remoteScreenWidth, remoteScreenHeight;
        private readonly IntegrationState integration;

        private bool linkMouse;
        private bool edgeSwitch;
        private bool reverseEnable;
        private bool autoStart;
        private bool desktopShortcut;
        private bool startMenuShortcut;

        [System.Runtime.InteropServices.DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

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
        internal bool DesktopShortcut { get { return desktopShortcut; } }
        internal bool StartMenuShortcut { get { return startMenuShortcut; } }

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
        {
            Host = host;
            Port = port;
            KeyboardHotkey = keyboardHotkey;
            MouseHotkey = mouseHotkey;
            RecvDir = recvDirValue ?? string.Empty;
            RemoteDir = remoteDirValue ?? string.Empty;
            linkMouse = linkMouseValue;
            edgeSwitch = edgeSwitchValue;
            reverseEnable = reverseEnableValue;
            integration = integrationValue;
            autoStart = integrationValue != null && integrationValue.AutoStart;
            desktopShortcut = integrationValue != null && integrationValue.DesktopShortcut;
            startMenuShortcut = integrationValue != null && integrationValue.StartMenuShortcut;
            initialEdge = NormalizeEdge(switchEdgeValue);
            initialOffset = layoutOffsetValue ?? string.Empty;
            initialRemotePosition = remotePositionValue;
            remoteScreenWidth = remoteWidthValue;
            remoteScreenHeight = remoteHeightValue;

            Title = firstRun ? "TypeBridge 首次设置" : "TypeBridge 设置";
            // 普通窗口：标题栏、最小化/最大化/关闭、四边缩放全部交给系统，
            // 和任意 Windows 软件一样，按钮不会跟着内容滚走。
            WindowStyle = WindowStyle.SingleBorderWindow;
            AllowsTransparency = false;
            Background = new SolidColorBrush(Color.FromRgb(245, 248, 254));
            ResizeMode = ResizeMode.CanResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;   // 最小化后才能从任务栏恢复
            Width = 560;
            Height = Math.Min(780, SystemParameters.WorkArea.Height - 80);
            MinWidth = 470;
            MinHeight = 400;
            MaxWidth = 920;
            MaxHeight = SystemParameters.WorkArea.Height - 12;

            // 文字清晰度：明确中文字体、小字号用 Display 模式对齐整像素、布局按整像素舍入。
            // 阴影单独成层，不给含文字的容器挂 Effect，否则整棵树会被光栅化。
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            kbCapture = new HotkeyCapture(ActivateCapture);
            kbCapture.SetValue(keyboardHotkey);
            mouseCapture = new HotkeyCapture(ActivateCapture);
            mouseCapture.SetValue(mouseHotkey);

            Content = BuildContent();
            routeTimer.Interval = TimeSpan.FromSeconds(1);
            routeTimer.Tick += delegate { RefreshConnectionStatus(); };
            Loaded += delegate { RefreshConnectionStatus(); routeTimer.Start(); };
            Closed += delegate { windowClosed = true; probeGeneration++; routeTimer.Stop(); dragPoller.Stop(); };
            PreviewKeyDown += OnWindowKeyDown;

            // 拖动"屏幕排列"里的方块：挂在窗口级 Preview 事件上，
            // 这样不依赖画布/方块自己能不能收到鼠标事件（窗口一定能收到）。
            // 按住方块期间用定时器轮询光标位置来移动它：不依赖 MouseMove 事件
            // （按下并捕获鼠标后，实测移动事件并不会稳定送到窗口，方块就"拖不动"）。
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

        /// <summary>Win11 下让 DWM 给系统窗口画圆角；Win10 不认识这个属性，直接忽略。</summary>
        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
            }
            catch { }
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
                // 无修饰键只放行安全整键（ScrollLock / Pause / Menu / F13–F24）。
                // 普通键盘没有 F13–F24，但前三个键都存在且几乎不被软件占用。
                if (!Hotkey.IsSafeBareKey((System.Windows.Forms.Keys)vk))
                {
                    e.Handled = true;
                    return;
                }
                activeCapture.SetValue(new Hotkey(false, false, false, false, (System.Windows.Forms.Keys)vk));
                ActivateCapture(null);
                e.Handled = true;
                return;
            }

            activeCapture.SetValue(new Hotkey((mods & ModifierKeys.Control) != 0, (mods & ModifierKeys.Alt) != 0,
                (mods & ModifierKeys.Shift) != 0, (mods & ModifierKeys.Windows) != 0, (System.Windows.Forms.Keys)vk));
            ActivateCapture(null);
            e.Handled = true;
        }

        private readonly System.Windows.Threading.DispatcherTimer dragPoller =
            new System.Windows.Threading.DispatcherTimer();

        /// <summary>按住方块时每 16ms 取一次光标位置推着方块走。</summary>
        private void PollDrag()
        {
            if (!arranger.IsDragging)
            {
                dragPoller.Stop();
                return;
            }
            arranger.DragTo(System.Windows.Input.Mouse.GetPosition(arranger));
        }

        // ---------- 结构 ----------



        private UIElement BuildContent()
        {
            Border shell = new Border
            {
                // 系统窗口自带圆角与投影，内容铺满即可；四角由 DWM 裁成圆角
                Margin = new Thickness(0),
                Background = new LinearGradientBrush(
                    Color.FromRgb(255, 255, 255), Color.FromRgb(240, 245, 253), new Point(0, 0), new Point(0.3, 1))
            };
            StackPanel stack = new StackPanel { Margin = new Thickness(22, 16, 22, 20) };

            stack.Children.Add(new TextBlock
            {
                Text = "Windows ⇄ Ubuntu 键鼠与文件",
                FontSize = 12.5,
                Margin = new Thickness(2, 0, 0, 12),
                Foreground = new SolidColorBrush(Sub)
            });
            stack.Children.Add(BuildAddressCard());
            StackPanel diagnostics = new StackPanel();
            UIElement diagnosticsCard = Card("当前通道与诊断日志", diagnostics);
            diagnostics.Children.Add(routeText);
            diagnostics.Children.Add(Note("日志自动记录连接、切换、异常与延迟，不记录输入或剪贴板正文。复现后导出两端日志，并注明故障时间。"));
            Button export = SecondaryButton("导出诊断日志…");
            export.HorizontalAlignment = HorizontalAlignment.Left;
            export.Click += delegate { Diagnostics.ExportDialog(this, DiagnosticSnapshot); };
            diagnostics.Children.Add(export);
            stack.Children.Add(diagnosticsCard);

            StackPanel hotkeyBody = new StackPanel();
            UIElement hotkeyCard = Card("切换快捷键", hotkeyBody);
            hotkeyBody.Children.Add(BuildLinkRow());
            hotkeyBody.Children.Add(Row("键盘快捷键", kbCapture, 150));
            hotkeyBody.Children.Add(Row("鼠标快捷键", mouseCapture, 150));
            hotkeyBody.Children.Add(Note("点输入框后按下组合键，至少含 Ctrl / Alt / Shift；也可单独用 ScrollLock / Pause / Menu"));
            stack.Children.Add(hotkeyCard);

            StackPanel reverseBody = new StackPanel();
            UIElement reverseCard = Card("双向共享", reverseBody);
            reverseSwitch.IsOn = reverseEnable;
            reverseSwitch.Toggled += delegate { reverseEnable = reverseSwitch.IsOn; };
            reverseBody.Children.Add(ToggleRow(reverseSwitch,
                "允许 Ubuntu 用它的键鼠操作这台电脑",
                "在 Ubuntu 上按 Ctrl+Alt+U（可在 Ubuntu 端配置），或把指针推出共享边就切过去；在本机按 "
                    + KeyboardHotkey + " 收回"));
            reverseBody.Children.Add(Note("两边不会同时生效：本机正在把键鼠送往 Ubuntu 时，Ubuntu 那边的接管请求会被拒绝"));
            stack.Children.Add(reverseCard);

            StackPanel layoutBody = new StackPanel();
            UIElement layoutCard = Card("屏幕排列", layoutBody);
            // 有摆放位置就以它为准（SetOffset 会按主方向派生切屏方向）；
            // 只有没有位置时才用 ini 里的 switch_edge，避免先设再被静默覆盖。
            arranger.Configure(initialRemotePosition, remoteScreenWidth, remoteScreenHeight, initialEdge);
            layoutBody.Children.Add(arranger);
            TextBlock hint = Note("本机屏幕跟随 Windows 显示设置。拖动 Ubuntu 与任一屏幕贴边；绿色边段可切换，本机屏幕之间照常通行。");
            hint.Margin = new Thickness(0, 8, 0, 0);
            layoutBody.Children.Add(hint);
            Button refreshScreens = SecondaryButton("刷新本机屏幕");
            refreshScreens.HorizontalAlignment = HorizontalAlignment.Left;
            refreshScreens.Margin = new Thickness(0, 8, 0, 8);
            refreshScreens.Click += delegate { arranger.RefreshScreens(); };
            layoutBody.Children.Add(refreshScreens);

            // 边缘切屏总开关：以前只能改 ini 里的 edge_switch，设置页没入口
            edgeSwitchToggle.IsOn = edgeSwitch;
            edgeSwitchToggle.Toggled += delegate
            {
                edgeSwitch = edgeSwitchToggle.IsOn;
                arranger.Opacity = edgeSwitch ? 1.0 : 0.45;
            };
            arranger.Opacity = edgeSwitch ? 1.0 : 0.45;
            layoutBody.Children.Add(ToggleRow(edgeSwitchToggle,
                "启用边缘切屏", "只在绿色接壤边段切换；关闭后使用快捷键切换"));
            stack.Children.Add(layoutCard);

            StackPanel fileBody = new StackPanel();
            UIElement fileCard = Card("文件路径", fileBody);
            fileBody.Children.Add(Label("从 Ubuntu 收到的文件保存到"));
            Grid recvRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            recvRow.ColumnDefinitions.Add(new ColumnDefinition());
            recvRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            recvBox.Text = RecvDir;
            recvRow.Children.Add(Field(recvBox));
            Button browse = SecondaryButton("浏览");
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
            fileBody.Children.Add(recvRow);
            fileBody.Children.Add(Label("发送到 Ubuntu 的目录（留空 = Ubuntu 桌面）"));
            remoteBox.Text = RemoteDir;
            fileBody.Children.Add(Field(remoteBox));
            stack.Children.Add(fileCard);

            StackPanel startupBody = new StackPanel();
            UIElement startupCard = Card("开机与快捷方式", startupBody);
            autoStartSwitch.IsOn = autoStart;
            autoStartSwitch.Toggled += delegate { autoStart = autoStartSwitch.IsOn; };
            startupBody.Children.Add(ToggleRow(autoStartSwitch,
                "开机自动启动", "登录 Windows 后自动在托盘运行，不用每次手动打开"));
            desktopShortcutSwitch.IsOn = desktopShortcut;
            desktopShortcutSwitch.Toggled += delegate { desktopShortcut = desktopShortcutSwitch.IsOn; };
            startupBody.Children.Add(ToggleRow(desktopShortcutSwitch,
                "桌面快捷方式", "在桌面放一个 TypeBridge 图标"));
            startMenuSwitch.IsOn = startMenuShortcut;
            startMenuSwitch.Toggled += delegate { startMenuShortcut = startMenuSwitch.IsOn; };
            startupBody.Children.Add(ToggleRow(startMenuSwitch,
                "开始菜单快捷方式", "在开始菜单和应用列表里显示 TypeBridge"));
            string integrationTarget = integration != null
                ? integration.ExecutablePath : WindowsInstall.CurrentExecutable;
            startupBody.Children.Add(Note(integration != null && integration.Installed
                ? "当前已安装到 " + integration.InstallDirectory
                : "当前是免安装运行，快捷方式指向 " + integrationTarget
                    + "；想固定到本机请运行 TypeBridgeSetup.exe"));
            stack.Children.Add(startupCard);

            errorText.Foreground = new SolidColorBrush(Color.FromRgb(198, 52, 52));
            errorText.FontSize = 12;
            errorText.Margin = new Thickness(2, 2, 0, 0);
            errorText.Visibility = Visibility.Collapsed;
            stack.Children.Add(errorText);

            // 卡片区可滚动，页脚固定常驻，避免保存按钮被挤出屏幕
            ScrollViewer scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = stack
            };
            Grid layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.Children.Add(scroller);

            UIElement footer = BuildFooter();
            Grid.SetRow(footer, 1);
            layout.Children.Add(footer);

            shell.Child = layout;

            return shell;
        }











        /// <summary>解析 "dx,dy" 形式的偏移，非法就返回 false。</summary>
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

        private UIElement BuildAddressCard()
        {
            StackPanel card = new StackPanel();
            UIElement cardHost = Card("Ubuntu 地址", card);

            Grid addressRow = new Grid();
            addressRow.ColumnDefinitions.Add(new ColumnDefinition());
            addressRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            hostBox.Text = Host;
            addressRow.Children.Add(Field(hostBox));

            Button detect = SecondaryButton("测一下");
            detect.Margin = new Thickness(8, 0, 0, 0);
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
                probeText.Text = "正在测试全部地址…";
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
                            { probeText.Text = "地址或端口已修改，请重新测试。"; return; }
                            probeText.Text = report;
                            errorText.Visibility = Visibility.Collapsed;
                        }));
                    }
                    catch { }
                });
            };
            Grid.SetColumn(detect, 1);
            addressRow.Children.Add(detect);

            card.Children.Add(Label("多个地址用逗号分隔，自动连延迟最低的那个"));
            card.Children.Add(addressRow);

            Grid portRow = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            portRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            portRow.ColumnDefinitions.Add(new ColumnDefinition());
            portBox.Text = Port.ToString(CultureInfo.InvariantCulture);
            portRow.Children.Add(Field(portBox));

            TextBlock portHint = new TextBlock
            {
                Text = "默认 4321",
                FontSize = 12,
                Foreground = new SolidColorBrush(Sub),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            Grid.SetColumn(portHint, 1);
            portRow.Children.Add(portHint);

            card.Children.Add(Label("端口"));
            card.Children.Add(portRow);
            card.Children.Add(probeText);
            hostBox.TextChanged += delegate { InvalidateProbe(); };
            portBox.TextChanged += delegate { InvalidateProbe(); };
            return cardHost;
        }

        private void InvalidateProbe()
        {
            probeGeneration++;
            if (probeText.Text.Length > 0) probeText.Text = "地址或端口已修改，请重新测试。";
        }

        private void RefreshConnectionStatus()
        {
            routeText.Text = ConnectionStatus == null ? "控制通道：尚未连接" : ConnectionStatus();
        }

        private UIElement BuildLinkRow()
        {
            Grid row = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());

            linkSwitch.IsOn = linkMouse;
            linkSwitch.Toggled += delegate
            {
                linkMouse = linkSwitch.IsOn;
                mouseCapture.IsEnabled = !linkMouse;
                mouseCapture.Opacity = linkMouse ? 0.45 : 1.0;
            };
            row.Children.Add(linkSwitch);

            TextBlock text = new TextBlock
            {
                Text = "键盘和鼠标一起切换",
                FontSize = 14,
                Foreground = new SolidColorBrush(Ink),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            mouseCapture.IsEnabled = !linkMouse;
            mouseCapture.Opacity = linkMouse ? 0.45 : 1.0;
            return row;
        }

        private UIElement BuildFooter()
        {
            Grid footer = new Grid { Margin = new Thickness(22, 10, 22, 18) };
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button cancel = SecondaryButton("取消");
            cancel.Width = 96;
            cancel.HorizontalAlignment = HorizontalAlignment.Right;
            cancel.Click += delegate { DialogResult = false; Close(); };

            Button save = PrimaryButton("保存");
            save.Width = 96;
            save.Click += delegate { Save(); };
            save.Margin = new Thickness(10, 0, 0, 0);

            footer.Children.Add(cancel);
            Grid.SetColumn(cancel, 0);
            Grid.SetColumn(save, 1);
            footer.HorizontalAlignment = HorizontalAlignment.Stretch;
            footer.Children.Add(save);
            return footer;
        }

        // ---------- 保存 ----------

        private void Save()
        {
            errorText.Visibility = Visibility.Collapsed;

            string newHost = hostBox.Text.Trim();
            if (newHost.Length == 0) { Fail("请输入 Ubuntu 地址"); return; }

            int newPort;
            if (!int.TryParse(portBox.Text.Trim(), out newPort) || newPort < 1 || newPort > 65535)
            { Fail("端口必须是 1 到 65535 之间的数字"); return; }

            Hotkey newKeyboard = kbCapture.Value;
            if (newKeyboard == null || !newKeyboard.IsValidHotkey)
            { Fail("键盘快捷键需要至少一个修饰键（Ctrl / Alt / Shift），或使用 ScrollLock / Pause / Menu 这类无冲突整键"); return; }

            Hotkey newMouse = mouseCapture.Value ?? Hotkey.DefaultMouse();
            if (!newMouse.IsValidHotkey)
            { Fail("鼠标快捷键需要至少一个修饰键（Ctrl / Alt / Shift），或使用 ScrollLock / Pause / Menu 这类无冲突整键"); return; }
            if (!linkMouse && newKeyboard.Key == newMouse.Key
                && newKeyboard.Ctrl == newMouse.Ctrl && newKeyboard.Alt == newMouse.Alt
                && newKeyboard.Shift == newMouse.Shift && newKeyboard.Win == newMouse.Win)
            { Fail("键盘和鼠标快捷键不能相同，分开切换时鼠标快捷键会失效"); return; }

            // 开机自启和快捷方式是系统状态，不进 ini；在这里应用，失败就把窗口留在原地让用户改
            string exePath = integration != null && !string.IsNullOrEmpty(integration.ExecutablePath)
                ? integration.ExecutablePath : WindowsInstall.CurrentExecutable;
            string integrationError;
            if (!WindowsInstall.ApplySettings(exePath, autoStart, startMenuShortcut, desktopShortcut,
                    WindowsInstall.LayoutFor(exePath), out integrationError))
            {
                Fail("无法更新开机启动或快捷方式：" + integrationError);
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

        private void Fail(string message)
        {
            errorText.Text = message;
            errorText.Visibility = Visibility.Visible;
        }

        // ---------- 控件工厂（共用实现见 WpfUi） ----------

        private static UIElement ToggleRow(Switch toggle, string title, string detail)
        {
            return WpfUi.ToggleRow(toggle, title, detail);
        }

        private static UIElement Card(string title, StackPanel body)
        {
            return WpfUi.Card(title, body);
        }

        private static TextBlock Label(string text)
        {
            return WpfUi.Label(text);
        }

        private static TextBlock Note(string text)
        {
            return WpfUi.Note(text);
        }

        private static UIElement Field(TextBox box)
        {
            return WpfUi.Field(box);
        }

        private static UIElement Row(string label, UIElement control, double labelWidth)
        {
            return WpfUi.Row(label, control, labelWidth);
        }

        private static Button SecondaryButton(string text)
        {
            return WpfUi.SecondaryButton(text);
        }

        private static Button PrimaryButton(string text)
        {
            return WpfUi.PrimaryButton(text);
        }

        // ---------- 内部控件 ----------

        /// <summary>按键捕获框：点进去按组合键即可。</summary>
        private sealed class HotkeyCapture : Border
        {
            private readonly TextBlock text = new TextBlock
            {
                FontSize = 13,
                Foreground = new SolidColorBrush(Ink),
                VerticalAlignment = VerticalAlignment.Center
            };

            internal Hotkey Value { get; set; }
            internal bool IsActive
            {
                set
                {
                    BorderBrush = new SolidColorBrush(value ? Accent : Color.FromRgb(226, 233, 245));
                    BorderThickness = new Thickness(value ? 1.6 : 1);
                }
            }

            internal HotkeyCapture(Action<HotkeyCapture> activate)
            {
                CornerRadius = new CornerRadius(9);
                Background = new SolidColorBrush(FieldBg);
                BorderThickness = new Thickness(1);
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 233, 245));
                Padding = new Thickness(10, 7, 10, 7);
                Cursor = Cursors.Hand;
                Child = text;

                MouseLeftButtonDown += delegate
                {
                    if (activate != null) activate(this);
                    if (Value == null) text.Text = "按下组合键…";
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
                text.Foreground = new SolidColorBrush(Value == null ? Sub : Ink);
            }

        }

        /// <summary>Real local monitors plus one draggable Ubuntu display, in desktop coordinates.</summary>
        private sealed class ScreenArranger : Canvas
        {
            private const double CanvasH = 300, Padding = 28;
            private System.Drawing.Rectangle[] locals = new System.Drawing.Rectangle[0];
            private System.Drawing.Size remoteSize = new System.Drawing.Size(1920, 1080);
            private System.Drawing.Point remotePosition;
            private string preferredEdge = "right";
            private readonly Border ubuntu = MakeBox("Ubuntu", true);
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
            private double ViewWidth { get { return ActualWidth > 1 ? ActualWidth : 440; } }

            internal ScreenArranger()
            {
                Height = CanvasH;
                MinWidth = 300;
                Background = new SolidColorBrush(Color.FromRgb(237, 242, 250));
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

            private void DisplayChanged(object sender, EventArgs args)
            {
                Dispatcher.BeginInvoke(new Action(delegate { if (IsLoaded) RefreshScreens(); }));
            }

            internal void Configure(string position, int width, int height, string edge)
            {
                remoteSize = new System.Drawing.Size(Math.Max(1, width), Math.Max(1, height));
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
                    Border box = MakeBox(rectangle == primary ? "本机主屏" : "本机扩展屏 " + number, false);
                    box.ToolTip = rectangle.Width + " × " + rectangle.Height + "  (" + rectangle.X + ", " + rectangle.Y + ")";
                    localBoxes.Add(box);
                    Children.Add(box);
                }
                remotePosition = ScreenLayout.Snap(locals, remoteSize, remotePosition);
                ArrangeScreens(true);
            }

            protected override Size MeasureOverride(Size constraint)
            {
                base.MeasureOverride(constraint);
                return new Size(double.IsInfinity(constraint.Width) ? 440 : constraint.Width, CanvasH);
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
                ubuntu.ToolTip = remoteSize.Width + " × " + remoteSize.Height + " · 拖动调整";
                foreach (Line line in portalLines) Children.Remove(line);
                portalLines.Clear();
                foreach (ScreenPortal portal in model.Portals)
                {
                    double fixedCoordinate = portal.Side == "left" ? portal.Local.Left
                        : portal.Side == "right" ? portal.Local.Right
                        : portal.Side == "top" ? portal.Local.Top : portal.Local.Bottom;
                    Line line = new Line
                    {
                        Stroke = new SolidColorBrush(Color.FromRgb(20, 170, 112)),
                        StrokeThickness = 4, IsHitTestVisible = false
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

            private static Border MakeBox(string title, bool remote)
            {
                TextBlock text = new TextBlock
                {
                    Text = title, FontSize = 13, Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(6)
                };
                return new Border
                {
                    Background = new LinearGradientBrush(remote ? Color.FromRgb(232, 99, 51) : Color.FromRgb(70, 134, 224),
                        remote ? Color.FromRgb(176, 60, 30) : Color.FromRgb(37, 80, 150), 90),
                    BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5), Child = text,
                    Cursor = remote ? Cursors.SizeAll : Cursors.Arrow
                };
            }
        }
    }
}
