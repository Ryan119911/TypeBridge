using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace TypeBridgeApp
{
    /// <summary>
    /// 安装窗口：选择安装目录，决定是否开机自启、是否创建桌面快捷方式。
    /// 开始菜单快捷方式在安装时固定创建，所以不提供勾选。
    /// </summary>
    internal sealed class WpfInstallWindow : Window
    {
        private readonly WpfUi.Palette theme;
        private readonly TextBox dirBox = new TextBox();
        private readonly WpfUi.Switch autoStartSwitch;
        private readonly WpfUi.Switch autoStartAdminSwitch;
        private readonly WpfUi.Switch desktopSwitch;
        private readonly TextBlock errorText = new TextBlock();
        private Border errorBanner;
        private TextBlock footerHint;
        private readonly string sourceExe;
        private Button installButton;
        private Button cancelButton;
        private bool installing;
        private string installedExe;

        internal string InstalledExecutable { get { return installedExe; } }

        internal WpfInstallWindow(string sourceExePath, string suggestedDir, bool autoStart, bool desktop)
            : this(sourceExePath, suggestedDir, autoStart, false, desktop)
        {
        }

        internal WpfInstallWindow(string sourceExePath, string suggestedDir, bool autoStart, bool autoStartAsAdmin, bool desktop)
        {
            theme = WpfUi.Palette.ForSystem();
            autoStartSwitch = new WpfUi.Switch(theme);
            autoStartAdminSwitch = new WpfUi.Switch(theme);
            desktopSwitch = new WpfUi.Switch(theme);
            sourceExe = sourceExePath;

            Title = "安装 TypeBridge";
            WindowStyle = WindowStyle.SingleBorderWindow;
            AllowsTransparency = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Background = new SolidColorBrush(theme.CanvasBg);
            Width = 600;
            Height = Math.Min(630, SystemParameters.WorkArea.Height - 60);
            FontFamily = new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            autoStartSwitch.IsOn = autoStart || autoStartAsAdmin;
            autoStartAdminSwitch.IsOn = autoStartAsAdmin;
            desktopSwitch.IsOn = desktop;

            Content = BuildContent();
            dirBox.Text = suggestedDir;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WpfUi.ApplyWindowChrome(this, theme);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (installing)
            {
                e.Cancel = true;
                return;
            }
            base.OnClosing(e);
        }

        private UIElement BuildContent()
        {
            Grid layout = new Grid { Background = new SolidColorBrush(theme.CanvasBg) };
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel stack = new StackPanel { Margin = new Thickness(24, 22, 24, 20) };

            // Hero Header
            StackPanel hero = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(2, 0, 0, 18)
            };
            hero.Children.Add(WpfUi.BrandBadge(46));
            StackPanel heroText = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 0, 0)
            };
            heroText.Children.Add(new TextBlock
            {
                Text = "安装 TypeBridge 到本机",
                FontSize = 19.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(theme.Ink)
            });
            heroText.Children.Add(new TextBlock
            {
                Text = "一套键盘鼠标，跨设备无缝操控 Windows 与 Ubuntu。",
                FontSize = 12.5,
                Foreground = new SolidColorBrush(theme.Muted),
                Margin = new Thickness(0, 3, 0, 0)
            });
            hero.Children.Add(heroText);
            stack.Children.Add(hero);

            // 安装位置卡片
            StackPanel locationBody = new StackPanel();
            locationBody.Children.Add(WpfUi.Label(theme, "程序文件将复制到以下文件夹"));
            Grid pathRow = new Grid();
            pathRow.ColumnDefinitions.Add(new ColumnDefinition());
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pathRow.Children.Add(WpfUi.Field(theme, dirBox));

            Button browse = WpfUi.SecondaryButton(theme, "浏览…");
            browse.Margin = new Thickness(8, 0, 0, 0);
            browse.Click += delegate
            {
                using (System.Windows.Forms.FolderBrowserDialog dialog =
                    new System.Windows.Forms.FolderBrowserDialog())
                {
                    dialog.Description = "选择 TypeBridge 的安装文件夹";
                    if (Directory.Exists(dirBox.Text))
                        dialog.SelectedPath = dirBox.Text;
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        dirBox.Text = dialog.SelectedPath;
                }
            };
            Grid.SetColumn(browse, 1);
            pathRow.Children.Add(browse);
            locationBody.Children.Add(pathRow);
            locationBody.Children.Add(WpfUi.Note(theme,
                "仅安装给当前用户，无需管理员权限。卸载时会自动清理程序与快捷方式。"));
            stack.Children.Add(WpfUi.SectionCard(theme, "安装位置", "当前用户", WpfUi.IconFolder, null, locationBody));

            // 安装选项卡片
            StackPanel optionBody = new StackPanel();
            SyncAdminSwitchState();
            autoStartSwitch.Toggled += delegate
            {
                if (!autoStartSwitch.IsOn && autoStartAdminSwitch.IsOn)
                    autoStartAdminSwitch.IsOn = false;
                SyncAdminSwitchState();
            };
            autoStartAdminSwitch.Toggled += delegate
            {
                if (autoStartAdminSwitch.IsOn && !autoStartSwitch.IsOn)
                    autoStartSwitch.IsOn = true;
                SyncAdminSwitchState();
            };

            optionBody.Children.Add(WpfUi.SettingToggleRow(theme, autoStartSwitch,
                "开机自动启动", "登录 Windows 后自动在托盘运行，无需每次手动打开", false));
            optionBody.Children.Add(WpfUi.SettingToggleRow(theme, autoStartAdminSwitch,
                "以管理员权限开机自启", "通过 Windows 计划任务免 UAC 弹窗提权自启，兼容管理员终端与游戏窗口", true));
            optionBody.Children.Add(WpfUi.SettingToggleRow(theme, desktopSwitch,
                "创建桌面快捷方式", "在桌面放置一个 TypeBridge 快捷图标", true));

            Border startMenuHint = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(theme.InsetBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 14, 0, 0),
                Child = new TextBlock
                {
                    Text = "开始菜单快捷方式会在安装时自动注册，之后在开始菜单搜索 TypeBridge 即可打开。",
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(theme.Muted),
                    TextWrapping = TextWrapping.Wrap
                }
            };
            optionBody.Children.Add(startMenuHint);
            stack.Children.Add(WpfUi.SectionCard(theme, "系统集成选项", null, WpfUi.IconRocket, null, optionBody));

            ScrollViewer scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = stack
            };
            WpfUi.ApplyModernScrollBar(scroller, theme);
            layout.Children.Add(scroller);

            UIElement footer = BuildFooter();
            Grid.SetRow(footer, 1);
            layout.Children.Add(footer);
            return layout;
        }

        private UIElement BuildFooter()
        {
            Border bar = new Border
            {
                Background = new SolidColorBrush(theme.FooterBg),
                BorderBrush = new SolidColorBrush(theme.Border),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(24, 12, 24, 12)
            };

            Grid footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid statusHost = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            footerHint = new TextBlock
            {
                Text = "升级安装会保留已有 typebridge.ini 配置",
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

            cancelButton = WpfUi.SecondaryButton(theme, "取消");
            cancelButton.Width = 92;
            cancelButton.Click += delegate { Close(); };

            installButton = WpfUi.PrimaryButton(theme, "立即安装");
            installButton.Width = 114;
            installButton.Margin = new Thickness(10, 0, 0, 0);
            installButton.IsDefault = true;
            installButton.Click += delegate { StartInstall(); };

            cancelButton.IsCancel = true;

            Grid.SetColumn(cancelButton, 1);
            Grid.SetColumn(installButton, 2);
            footer.Children.Add(cancelButton);
            footer.Children.Add(installButton);
            bar.Child = footer;
            return bar;
        }

        private void StartInstall()
        {
            if (installing)
                return;

            string dir = (dirBox.Text ?? string.Empty).Trim();
            if (dir.Length == 0)
            {
                Fail("请选择安装位置");
                return;
            }
            try
            {
                dir = Path.GetFullPath(dir);
            }
            catch
            {
                Fail("安装位置不是合法路径");
                return;
            }
            if (WindowsInstall.PathsEqual(Path.GetPathRoot(dir), dir))
            {
                Fail("不能安装到磁盘根目录，请选择子文件夹");
                return;
            }
            dirBox.Text = dir;

            installing = true;
            installButton.IsEnabled = false;
            installButton.Content = "正在安装…";
            cancelButton.IsEnabled = false;
            ClearError();

            string source = sourceExe;
            bool autoStart = autoStartSwitch.IsOn;
            bool autoStartAdmin = autoStartAdminSwitch.IsOn;
            bool desktop = desktopSwitch.IsOn;

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                InstallLayout layout = WindowsInstall.DefaultLayout(dir);
                string installedPath = null;
                string error = null;
                bool ok = false;
                try
                {
                    ok = WindowsInstall.Install(source, layout, autoStart, autoStartAdmin, desktop,
                        out installedPath, out error);
                }
                catch (Exception ex)
                {
                    ok = false;
                    error = ex.Message;
                }

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    installing = false;
                    installButton.IsEnabled = true;
                    installButton.Content = "立即安装";
                    cancelButton.IsEnabled = true;
                    if (!ok)
                    {
                        Fail(error);
                        return;
                    }
                    installedExe = installedPath;
                    DialogResult = true;
                    Close();
                }));
            });
        }

        private void SyncAdminSwitchState()
        {
            autoStartAdminSwitch.IsEnabled = autoStartSwitch.IsOn;
            autoStartAdminSwitch.Opacity = autoStartSwitch.IsOn ? 1.0 : 0.45;
        }

        private void ClearError()
        {
            errorText.Visibility = Visibility.Collapsed;
            if (errorBanner != null) errorBanner.Visibility = Visibility.Collapsed;
            if (footerHint != null) footerHint.Visibility = Visibility.Visible;
        }

        private void Fail(string message)
        {
            errorText.Text = string.IsNullOrEmpty(message) ? "安装失败" : message;
            errorText.Visibility = Visibility.Visible;
            if (errorBanner != null) errorBanner.Visibility = Visibility.Visible;
            if (footerHint != null) footerHint.Visibility = Visibility.Collapsed;
        }
    }
}
