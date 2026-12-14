using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace TypeBridgeApp
{
    /// <summary>
    /// 设置窗口和安装程序共用的一套轻量 Fluent WPF 控件与自适应主题系统。
    /// </summary>
    internal static class WpfUi
    {
        // 兼容旧调用的默认亮色静态色值
        internal static readonly Color Ink = Color.FromRgb(15, 23, 42);
        internal static readonly Color Sub = Color.FromRgb(71, 85, 105);
        internal static readonly Color Line = Color.FromRgb(226, 232, 240);
        internal static readonly Color FieldBg = Color.FromRgb(255, 255, 255);
        internal static readonly Color Accent = Color.FromRgb(37, 99, 235);

        // 常用矢量图标 Path 数据（24x24 viewBox，用于 Geometry.Parse）
        internal const string IconGlobe = "M12,2A10,10 0 1,0 22,12A10,10 0 0,0 12,2M2,12H22M12,2A15.3,15.3 0 0,1 16,12A15.3,15.3 0 0,1 12,22A15.3,15.3 0 0,1 8,12A15.3,15.3 0 0,1 12,2";
        internal const string IconMonitor = "M3,4H21A1,1 0 0,1 22,5V16A1,1 0 0,1 21,17H3A1,1 0 0,1 2,16V5A1,1 0 0,1 3,4M8,21H16M12,17V21";
        internal const string IconKeyboard = "M3,6H21A1.5,1.5 0 0,1 22.5,7.5V16.5A1.5,1.5 0 0,1 21,18H3A1.5,1.5 0 0,1 1.5,16.5V7.5A1.5,1.5 0 0,1 3,6M6,10H7M10,10H11M14,10H15M18,10H19M7,14H17";
        internal const string IconActivity = "M3,12H7L10,4L14,20L17,12H21";
        internal const string IconFolder = "M3,6A2,2 0 0,1 5,4H9L11,6H19A2,2 0 0,1 21,8V18A2,2 0 0,1 19,20H5A2,2 0 0,1 3,18V6Z";
        internal const string IconRocket = "M12,2C15.5,5.5 17,9.5 17,14L12,19L7,14C7,9.5 8.5,5.5 12,2M12,9A1.5,1.5 0 1,0 12,12A1.5,1.5 0 1,0 12,9M7,14L4,17M17,14L20,17M10,19L12,22L14,19";
        internal const string IconShield = "M12,2L20,5.5V11.5C20,16.5 16.5,20.5 12,22C7.5,20.5 4,16.5 4,11.5V5.5L12,2Z";

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        internal sealed class Palette
        {
            internal bool IsDark;
            internal Color WindowBg;
            internal Color SidebarBg;
            internal Color CanvasBg;
            internal Color CardBg;
            internal Color FooterBg;
            internal Color InsetBg;
            internal Color FieldBg;
            internal Color FieldHoverBg;
            internal Color Border;
            internal Color FieldBorder;
            internal Color Divider;
            internal Color Ink;
            internal Color Sub;
            internal Color Muted;
            internal Color Accent;
            internal Color AccentHover;
            internal Color AccentPressed;
            internal Color AccentSoft;
            internal Color AccentSoftBorder;
            internal Color Success;
            internal Color SuccessInk;
            internal Color SuccessSoft;
            internal Color SuccessSoftBorder;
            internal Color Warning;
            internal Color WarningSoft;
            internal Color WarningSoftBorder;
            internal Color Danger;
            internal Color DangerSoft;
            internal Color DangerSoftBorder;
            internal Color NavHover;
            internal Color NavActive;
            internal Color NavActiveBorder;
            internal Color ScrollThumb;
            internal Color ScrollThumbHover;
            internal Color SwitchOff;
            internal Color SecondaryBtnBg;
            internal Color SecondaryBtnHover;
            internal Color SecondaryBtnPressed;
            internal Color ShadowColor;

            internal static readonly Palette Light = CreateLight();
            internal static readonly Palette Dark = CreateDark();

            internal static Palette ForSystem()
            {
                return DetectSystemDarkMode() ? Dark : Light;
            }

            private static Palette CreateLight()
            {
                return new Palette
                {
                    IsDark = false,
                    WindowBg = Color.FromRgb(244, 246, 250),
                    SidebarBg = Color.FromRgb(236, 239, 246),
                    CanvasBg = Color.FromRgb(245, 247, 251),
                    CardBg = Color.FromRgb(255, 255, 255),
                    FooterBg = Color.FromRgb(255, 255, 255),
                    InsetBg = Color.FromRgb(243, 246, 251),
                    FieldBg = Color.FromRgb(255, 255, 255),
                    FieldHoverBg = Color.FromRgb(250, 251, 253),
                    Border = Color.FromRgb(226, 232, 240),
                    FieldBorder = Color.FromRgb(203, 213, 225),
                    Divider = Color.FromRgb(238, 242, 247),
                    Ink = Color.FromRgb(15, 23, 42),
                    Sub = Color.FromRgb(71, 85, 105),
                    Muted = Color.FromRgb(100, 116, 139),
                    Accent = Color.FromRgb(37, 99, 235),
                    AccentHover = Color.FromRgb(29, 78, 216),
                    AccentPressed = Color.FromRgb(30, 64, 175),
                    AccentSoft = Color.FromRgb(239, 246, 255),
                    AccentSoftBorder = Color.FromRgb(191, 219, 254),
                    Success = Color.FromRgb(16, 185, 129),
                    SuccessInk = Color.FromRgb(4, 120, 87),
                    SuccessSoft = Color.FromRgb(236, 253, 245),
                    SuccessSoftBorder = Color.FromRgb(167, 243, 208),
                    Warning = Color.FromRgb(217, 119, 6),
                    WarningSoft = Color.FromRgb(255, 251, 235),
                    WarningSoftBorder = Color.FromRgb(253, 230, 138),
                    Danger = Color.FromRgb(220, 38, 38),
                    DangerSoft = Color.FromRgb(254, 242, 242),
                    DangerSoftBorder = Color.FromRgb(254, 202, 202),
                    NavHover = Color.FromRgb(226, 232, 240),
                    NavActive = Color.FromRgb(255, 255, 255),
                    NavActiveBorder = Color.FromRgb(216, 225, 238),
                    ScrollThumb = Color.FromRgb(203, 213, 225),
                    ScrollThumbHover = Color.FromRgb(148, 163, 184),
                    SwitchOff = Color.FromRgb(203, 213, 225),
                    SecondaryBtnBg = Color.FromRgb(255, 255, 255),
                    SecondaryBtnHover = Color.FromRgb(241, 245, 249),
                    SecondaryBtnPressed = Color.FromRgb(226, 232, 240),
                    ShadowColor = Color.FromRgb(15, 23, 42)
                };
            }

            private static Palette CreateDark()
            {
                return new Palette
                {
                    IsDark = true,
                    WindowBg = Color.FromRgb(15, 20, 31),
                    SidebarBg = Color.FromRgb(12, 17, 27),
                    CanvasBg = Color.FromRgb(18, 24, 38),
                    CardBg = Color.FromRgb(26, 34, 51),
                    FooterBg = Color.FromRgb(21, 28, 43),
                    InsetBg = Color.FromRgb(17, 23, 36),
                    FieldBg = Color.FromRgb(17, 23, 36),
                    FieldHoverBg = Color.FromRgb(22, 30, 47),
                    Border = Color.FromRgb(38, 50, 72),
                    FieldBorder = Color.FromRgb(51, 65, 85),
                    Divider = Color.FromRgb(34, 44, 64),
                    Ink = Color.FromRgb(241, 245, 249),
                    Sub = Color.FromRgb(165, 180, 200),
                    Muted = Color.FromRgb(132, 150, 176),
                    Accent = Color.FromRgb(59, 130, 246),
                    AccentHover = Color.FromRgb(96, 165, 250),
                    AccentPressed = Color.FromRgb(37, 99, 235),
                    AccentSoft = Color.FromRgb(23, 37, 84),
                    AccentSoftBorder = Color.FromRgb(30, 64, 175),
                    Success = Color.FromRgb(52, 211, 153),
                    SuccessInk = Color.FromRgb(110, 231, 183),
                    SuccessSoft = Color.FromRgb(6, 78, 59),
                    SuccessSoftBorder = Color.FromRgb(6, 95, 70),
                    Warning = Color.FromRgb(251, 191, 36),
                    WarningSoft = Color.FromRgb(69, 26, 3),
                    WarningSoftBorder = Color.FromRgb(120, 53, 15),
                    Danger = Color.FromRgb(248, 113, 113),
                    DangerSoft = Color.FromRgb(69, 10, 10),
                    DangerSoftBorder = Color.FromRgb(127, 29, 29),
                    NavHover = Color.FromRgb(26, 35, 54),
                    NavActive = Color.FromRgb(30, 41, 59),
                    NavActiveBorder = Color.FromRgb(51, 65, 85),
                    ScrollThumb = Color.FromRgb(51, 65, 85),
                    ScrollThumbHover = Color.FromRgb(71, 85, 105),
                    SwitchOff = Color.FromRgb(51, 65, 85),
                    SecondaryBtnBg = Color.FromRgb(30, 41, 59),
                    SecondaryBtnHover = Color.FromRgb(38, 52, 74),
                    SecondaryBtnPressed = Color.FromRgb(51, 65, 85),
                    ShadowColor = Color.FromRgb(0, 0, 0)
                };
            }
        }

        internal static bool DetectSystemDarkMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key == null) return false;
                    object value = key.GetValue("AppsUseLightTheme");
                    if (value is int)
                        return ((int)value) == 0;
                }
            }
            catch { }
            return false;
        }

        internal static void ApplyWindowChrome(Window window, Palette theme)
        {
            if (window == null || theme == null) return;
            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;

                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));

                int dark = theme.IsDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));

                Color cap = theme.WindowBg;
                int colorRef = (cap.B << 16) | (cap.G << 8) | cap.R;
                DwmSetWindowAttribute(hwnd, 35, ref colorRef, sizeof(int));
            }
            catch { }
        }

        /// <summary>绘制矢量 TypeBridge 徽标，任意 DPI 下都清晰锐利。</summary>
        internal static UIElement BrandBadge(double size)
        {
            Canvas canvas = new Canvas
            {
                Width = 512,
                Height = 512
            };

            LinearGradientBrush bg = new LinearGradientBrush(
                Color.FromRgb(8, 26, 51),
                Color.FromRgb(15, 111, 216),
                new Point(0, 0),
                new Point(1, 1));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(8, 26, 51), 0.0));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(12, 67, 135), 0.55));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(15, 111, 216), 1.0));

            Rectangle backdrop = new Rectangle
            {
                Width = 496,
                Height = 496,
                RadiusX = 116,
                RadiusY = 116,
                Fill = bg,
                Stroke = new SolidColorBrush(Color.FromArgb(36, 255, 255, 255)),
                StrokeThickness = 4
            };
            Canvas.SetLeft(backdrop, 8);
            Canvas.SetTop(backdrop, 8);
            canvas.Children.Add(backdrop);

            Rectangle leftNode = new Rectangle
            {
                Width = 132,
                Height = 132,
                RadiusX = 36,
                RadiusY = 36,
                Fill = Brushes.White
            };
            Canvas.SetLeft(leftNode, 72);
            Canvas.SetTop(leftNode, 272);
            canvas.Children.Add(leftNode);

            Rectangle rightNode = new Rectangle
            {
                Width = 132,
                Height = 132,
                RadiusX = 36,
                RadiusY = 36,
                Fill = Brushes.White
            };
            Canvas.SetLeft(rightNode, 308);
            Canvas.SetTop(rightNode, 272);
            canvas.Children.Add(rightNode);

            SolidColorBrush slotBrush = new SolidColorBrush(Color.FromArgb(52, 11, 47, 96));
            Rectangle leftSlot = new Rectangle { Width = 92, Height = 14, RadiusX = 7, RadiusY = 7, Fill = slotBrush };
            Canvas.SetLeft(leftSlot, 92);
            Canvas.SetTop(leftSlot, 358);
            canvas.Children.Add(leftSlot);

            Rectangle rightSlot = new Rectangle { Width = 92, Height = 14, RadiusX = 7, RadiusY = 7, Fill = slotBrush };
            Canvas.SetLeft(rightSlot, 328);
            Canvas.SetTop(rightSlot, 358);
            canvas.Children.Add(rightSlot);

            Path bar = new Path
            {
                Data = Geometry.Parse("M 138,306 L 374,306"),
                Stroke = Brushes.White,
                StrokeThickness = 28,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            canvas.Children.Add(bar);

            Path arch = new Path
            {
                Data = Geometry.Parse("M 138,306 C 178,166 334,166 374,306"),
                Stroke = Brushes.White,
                StrokeThickness = 26,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            canvas.Children.Add(arch);

            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = canvas
            };
        }

        /// <summary>绘制 Windows 四格现代标志（矢量化）。</summary>
        internal static UIElement WindowsLogo(double size, Color color)
        {
            Canvas canvas = new Canvas { Width = 24, Height = 24 };
            SolidColorBrush brush = new SolidColorBrush(color);
            double[] xs = new double[] { 2.0, 12.6, 2.0, 12.6 };
            double[] ys = new double[] { 2.0, 2.0, 12.6, 12.6 };
            for (int i = 0; i < 4; i++)
            {
                Rectangle tile = new Rectangle
                {
                    Width = 9.4,
                    Height = 9.4,
                    RadiusX = 1.6,
                    RadiusY = 1.6,
                    Fill = brush
                };
                Canvas.SetLeft(tile, xs[i]);
                Canvas.SetTop(tile, ys[i]);
                canvas.Children.Add(tile);
            }
            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = canvas
            };
        }

        /// <summary>绘制 Ubuntu 标志（三段圆弧与三节点几何构造）。</summary>
        internal static UIElement UbuntuLogo(double size, Color color)
        {
            Canvas canvas = new Canvas { Width = 100, Height = 100 };
            SolidColorBrush brush = new SolidColorBrush(color);
            double cx = 50.0, cy = 50.0;
            double radius = 27.0;

            double[] nodeAngles = new double[] { 180.0, 300.0, 60.0 };
            for (int i = 0; i < 3; i++)
            {
                double rad = nodeAngles[i] * Math.PI / 180.0;
                double nx = cx + radius * Math.Cos(rad);
                double ny = cy + radius * Math.Sin(rad);
                Ellipse dot = new Ellipse
                {
                    Width = 14.4,
                    Height = 14.4,
                    Fill = brush
                };
                Canvas.SetLeft(dot, nx - 7.2);
                Canvas.SetTop(dot, ny - 7.2);
                canvas.Children.Add(dot);

                double startDeg = nodeAngles[i] + 28.0;
                double endDeg = startDeg + 64.0;
                double sRad = startDeg * Math.PI / 180.0;
                double eRad = endDeg * Math.PI / 180.0;
                Point start = new Point(cx + radius * Math.Cos(sRad), cy + radius * Math.Sin(sRad));
                Point end = new Point(cx + radius * Math.Cos(eRad), cy + radius * Math.Sin(eRad));

                PathFigure figure = new PathFigure { StartPoint = start, IsClosed = false };
                figure.Segments.Add(new ArcSegment
                {
                    Point = end,
                    Size = new Size(radius, radius),
                    IsLargeArc = false,
                    SweepDirection = SweepDirection.Clockwise
                });
                PathGeometry geometry = new PathGeometry();
                geometry.Figures.Add(figure);

                Path arc = new Path
                {
                    Data = geometry,
                    Stroke = brush,
                    StrokeThickness = 8.5,
                    StrokeStartLineCap = PenLineCap.Flat,
                    StrokeEndLineCap = PenLineCap.Flat
                };
                canvas.Children.Add(arc);
            }

            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = canvas
            };
        }

        internal static UIElement Icon(string pathData, Color color, double size, double strokeThickness)
        {
            Path path = new Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = new SolidColorBrush(color),
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform
            };
            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = path
            };
        }

        internal static Border PillBadge(string text, Color bg, Color border, Color fg)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(border),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(fg)
                }
            };
        }

        private static string HexColor(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", c.A, c.R, c.G, c.B);
        }

        internal static void ApplyModernScrollBar(ScrollViewer scroller, Palette theme)
        {
            if (scroller == null || theme == null) return;
            try
            {
                string thumbHex = HexColor(theme.ScrollThumb);
                string hoverHex = HexColor(theme.ScrollThumbHover);
                string xaml =
                    "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                    "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
                    "<Setter Property='Width' Value='9'/>" +
                    "<Setter Property='MinWidth' Value='9'/>" +
                    "<Setter Property='Template'>" +
                    "<Setter.Value>" +
                    "<ControlTemplate TargetType='ScrollBar'>" +
                    "<Grid Background='Transparent'>" +
                    "<Track Name='PART_Track' IsDirectionReversed='True'>" +
                    "<Track.DecreaseRepeatButton>" +
                    "<RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>" +
                    "</Track.DecreaseRepeatButton>" +
                    "<Track.Thumb>" +
                    "<Thumb>" +
                    "<Thumb.Template>" +
                    "<ControlTemplate TargetType='Thumb'>" +
                    "<Border x:Name='ThumbPill' CornerRadius='3.5' Margin='2,2,2,2' Background='" + thumbHex + "'/>" +
                    "<ControlTemplate.Triggers>" +
                    "<Trigger Property='IsMouseOver' Value='True'>" +
                    "<Setter TargetName='ThumbPill' Property='Background' Value='" + hoverHex + "'/>" +
                    "</Trigger>" +
                    "</ControlTemplate.Triggers>" +
                    "</ControlTemplate>" +
                    "</Thumb.Template>" +
                    "</Thumb>" +
                    "</Track.Thumb>" +
                    "<Track.IncreaseRepeatButton>" +
                    "<RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>" +
                    "</Track.IncreaseRepeatButton>" +
                    "</Track>" +
                    "</Grid>" +
                    "</ControlTemplate>" +
                    "</Setter.Value>" +
                    "</Setter>" +
                    "</Style>";
                Style barStyle = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
                scroller.Resources[typeof(ScrollBar)] = barStyle;
            }
            catch { }
        }

        internal static UIElement SectionCard(Palette theme, string title, string badgeText, string iconPath, UIElement headerRight, StackPanel body)
        {
            StackPanel outer = new StackPanel();

            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (!string.IsNullOrEmpty(iconPath))
            {
                Border iconBox = new Border
                {
                    Width = 28,
                    Height = 28,
                    CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(theme.AccentSoft),
                    BorderBrush = new SolidColorBrush(theme.AccentSoftBorder),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 10, 0),
                    Child = Icon(iconPath, theme.Accent, 15, 1.8)
                };
                header.Children.Add(iconBox);
            }

            StackPanel titleRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(theme.Ink),
                VerticalAlignment = VerticalAlignment.Center
            });
            if (!string.IsNullOrEmpty(badgeText))
            {
                Border badge = PillBadge(badgeText, theme.InsetBg, theme.Border, theme.Sub);
                badge.Margin = new Thickness(8, 0, 0, 0);
                titleRow.Children.Add(badge);
            }
            Grid.SetColumn(titleRow, 1);
            header.Children.Add(titleRow);

            if (headerRight != null)
            {
                Grid.SetColumn(headerRight, 2);
                header.Children.Add(headerRight);
            }

            outer.Children.Add(header);
            outer.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(theme.Divider),
                Margin = new Thickness(0, 0, 0, 14)
            });
            outer.Children.Add(body);

            Grid host = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            Border shadowLayer = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(theme.CardBg),
                Effect = Shadow(16, 2, theme.IsDark ? 0.24 : 0.05, theme.ShadowColor)
            };
            Border card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(theme.CardBg),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(theme.Border),
                Padding = new Thickness(18, 15, 18, 17),
                Child = outer
            };
            host.Children.Add(shadowLayer);
            host.Children.Add(card);
            return host;
        }

        internal static UIElement SettingToggleRow(Palette theme, Switch toggle, string title, string detail, bool topDivider)
        {
            StackPanel container = new StackPanel();
            if (topDivider)
            {
                container.Children.Add(new Border
                {
                    Height = 1,
                    Background = new SolidColorBrush(theme.Divider),
                    Margin = new Thickness(0, 12, 0, 12)
                });
            }

            Grid row = new Grid();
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
            if (!string.IsNullOrEmpty(detail))
            {
                TextBlock sub = new TextBlock
                {
                    Text = detail,
                    FontSize = 12,
                    Foreground = new SolidColorBrush(theme.Muted),
                    Margin = new Thickness(0, 3, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                };
                text.Children.Add(sub);
            }

            row.Children.Add(text);
            toggle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);

            container.Children.Add(row);
            return container;
        }

        /// <summary>开关 + 标题 + 说明的一行（兼容旧调用）。</summary>
        internal static UIElement ToggleRow(Switch toggle, string title, string detail)
        {
            Grid row = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(toggle);

            StackPanel text = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            text.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                Foreground = new SolidColorBrush(Ink)
            });
            TextBlock sub = Note(detail);
            sub.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(sub);

            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            return row;
        }

        internal static UIElement Card(string title, StackPanel body)
        {
            body.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(52, 66, 92)),
                Margin = new Thickness(0, 0, 0, 12)
            });

            Grid host = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            Border shadowLayer = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Brushes.White,
                Effect = Shadow(18, 3, 0.08)
            };
            Border card = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = Brushes.White,
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Line),
                Padding = new Thickness(16, 12, 16, 14),
                Child = body
            };
            host.Children.Add(shadowLayer);
            host.Children.Add(card);
            return host;
        }

        internal static TextBlock Label(string text)
        {
            return Label(Palette.Light, text);
        }

        internal static TextBlock Label(Palette theme, string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(theme.Sub),
                Margin = new Thickness(0, 0, 0, 6)
            };
        }

        internal static TextBlock Note(string text)
        {
            return Note(Palette.Light, text);
        }

        internal static TextBlock Note(Palette theme, string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                Foreground = new SolidColorBrush(theme.Muted),
                Margin = new Thickness(0, 10, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
        }

        internal static UIElement Field(TextBox box)
        {
            return Field(Palette.Light, box);
        }

        internal static UIElement Field(Palette theme, TextBox box)
        {
            Border frame = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(theme.FieldBg),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(theme.FieldBorder),
                Padding = new Thickness(11, 7, 11, 7),
                MinHeight = 36
            };
            box.BorderThickness = new Thickness(0);
            box.Background = Brushes.Transparent;
            box.FontSize = 13.5;
            box.Foreground = new SolidColorBrush(theme.Ink);
            box.CaretBrush = new SolidColorBrush(theme.Accent);
            box.VerticalContentAlignment = VerticalAlignment.Center;

            box.GotKeyboardFocus += delegate
            {
                frame.BorderBrush = new SolidColorBrush(theme.Accent);
                frame.BorderThickness = new Thickness(1.5);
                frame.Padding = new Thickness(10.5, 6.5, 10.5, 6.5);
            };
            box.LostKeyboardFocus += delegate
            {
                frame.BorderBrush = new SolidColorBrush(theme.FieldBorder);
                frame.BorderThickness = new Thickness(1);
                frame.Padding = new Thickness(11, 7, 11, 7);
            };
            frame.MouseLeftButtonDown += delegate { box.Focus(); };
            frame.Child = box;
            return frame;
        }

        internal static UIElement Row(string label, UIElement control, double labelWidth)
        {
            return Row(Palette.Light, label, control, labelWidth);
        }

        internal static UIElement Row(Palette theme, string label, UIElement control, double labelWidth)
        {
            Grid row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            row.ColumnDefinitions.Add(new ColumnDefinition());

            TextBlock text = new TextBlock
            {
                Text = label,
                FontSize = 13.5,
                Foreground = new SolidColorBrush(theme.Ink),
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(text);
            Grid.SetColumn(control, 1);
            row.Children.Add(control);
            return row;
        }

        internal static Button SecondaryButton(string text)
        {
            return SecondaryButton(Palette.Light, text);
        }

        internal static Button SecondaryButton(Palette theme, string text)
        {
            Button button = new Button
            {
                Content = text,
                Height = 36,
                Padding = new Thickness(14, 0, 14, 0),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand,
                Foreground = new SolidColorBrush(theme.Ink),
                Background = new SolidColorBrush(theme.SecondaryBtnBg),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(theme.FieldBorder),
                Template = RoundButtonTemplate(14, 8)
            };
            ApplyInteractiveStyle(button, theme.SecondaryBtnBg, theme.SecondaryBtnHover, theme.SecondaryBtnPressed, theme.Ink);
            return button;
        }

        internal static Button CompactButton(Palette theme, string text)
        {
            Button button = new Button
            {
                Content = text,
                Height = 30,
                Padding = new Thickness(11, 0, 11, 0),
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand,
                Foreground = new SolidColorBrush(theme.Sub),
                Background = new SolidColorBrush(theme.InsetBg),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(theme.Border),
                Template = RoundButtonTemplate(11, 7)
            };
            ApplyInteractiveStyle(button, theme.InsetBg, theme.SecondaryBtnHover, theme.SecondaryBtnPressed, theme.Ink);
            return button;
        }

        /// <summary>主按钮（保存 / 安装）：实心钴蓝底。</summary>
        internal static Button PrimaryButton(string text)
        {
            return PrimaryButton(Palette.Light, text);
        }

        internal static Button PrimaryButton(Palette theme, string text)
        {
            Button button = new Button
            {
                Content = text,
                Height = 36,
                Padding = new Thickness(18, 0, 18, 0),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(theme.Accent),
                BorderThickness = new Thickness(0),
                Template = RoundButtonTemplate(16, 8)
            };
            ApplyInteractiveStyle(button, theme.Accent, theme.AccentHover, theme.AccentPressed, Colors.White);
            return button;
        }

        internal static ControlTemplate RoundButtonTemplate(double contentMargin = 16, double radius = 8)
        {
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });
            border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness")
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
            });

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(FrameworkElement.MarginProperty, new Thickness(contentMargin, 0, contentMargin, 0));
            border.AppendChild(presenter);

            return new ControlTemplate(typeof(Button)) { VisualTree = border };
        }

        private static void ApplyInteractiveStyle(Button button, Color normalBg, Color hoverBg, Color pressedBg, Color hoverFg)
        {
            Style style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(normalBg)));

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(hoverBg)));
            hover.Setters.Add(new Setter(Control.ForegroundProperty, new SolidColorBrush(hoverFg)));
            style.Triggers.Add(hover);

            Trigger pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(pressedBg)));
            style.Triggers.Add(pressed);

            Trigger disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.52));
            style.Triggers.Add(disabled);

            button.Style = style;
        }

        internal static void AddHoverOpacity(Button button)
        {
            Style style = new Style(typeof(Button));
            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.86));
            style.Triggers.Add(hover);
            button.Style = style;
        }

        internal static DropShadowEffect Shadow(double blur, double depth, double opacity)
        {
            return Shadow(blur, depth, opacity, Color.FromRgb(15, 23, 42));
        }

        internal static DropShadowEffect Shadow(double blur, double depth, double opacity, Color color)
        {
            return new DropShadowEffect
            {
                BlurRadius = blur,
                ShadowDepth = depth,
                Direction = 270,
                Opacity = opacity,
                Color = color
            };
        }

        /// <summary>胶囊开关。</summary>
        internal sealed class Switch : Grid
        {
            private Color offColor = Color.FromRgb(203, 213, 225);
            private Color onColor = Accent;

            private readonly Border track = new Border
            {
                Width = 44,
                Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromRgb(203, 213, 225))
            };
            private readonly Ellipse knob = new Ellipse
            {
                Width = 18,
                Height = 18,
                Fill = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(3, 0, 0, 0),
                Effect = Shadow(5, 1, 0.22)
            };

            private bool on;
            internal event EventHandler Toggled;

            internal bool IsOn
            {
                get { return on; }
                set { on = value; Apply(false); }
            }

            internal Switch() : this(Palette.Light)
            {
            }

            internal Switch(Palette theme)
            {
                if (theme != null)
                {
                    offColor = theme.SwitchOff;
                    onColor = theme.Accent;
                }
                Width = 44;
                Height = 24;
                Cursor = Cursors.Hand;
                VerticalAlignment = VerticalAlignment.Center;
                Children.Add(track);
                Children.Add(knob);
                Apply(false);
                MouseLeftButtonUp += delegate
                {
                    if (!IsEnabled) return;
                    on = !on;
                    Apply(true);
                    EventHandler handler = Toggled;
                    if (handler != null) handler(this, EventArgs.Empty);
                };
            }

            internal void ApplyTheme(Palette theme)
            {
                if (theme == null) return;
                offColor = theme.SwitchOff;
                onColor = theme.Accent;
                Apply(false);
            }

            private void Apply(bool animate)
            {
                Color target = on ? onColor : offColor;
                if (animate)
                {
                    ColorAnimation color = new ColorAnimation(target, TimeSpan.FromMilliseconds(140));
                    track.Background = new SolidColorBrush(((SolidColorBrush)track.Background).Color);
                    track.Background.BeginAnimation(SolidColorBrush.ColorProperty, color);
                }
                else
                {
                    track.Background = new SolidColorBrush(target);
                }

                double shift = on ? 20 : 0;
                if (animate)
                {
                    TranslateTransform transform = knob.RenderTransform as TranslateTransform ?? new TranslateTransform();
                    knob.RenderTransform = transform;
                    transform.BeginAnimation(TranslateTransform.XProperty,
                        new DoubleAnimation(shift, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                }
                else
                {
                    knob.RenderTransform = new TranslateTransform(shift, 0);
                }
            }
        }

        /// <summary>两段式胶囊单选开关。</summary>
        internal sealed class SegmentedChoice : Border
        {
            private readonly Palette theme;
            private readonly Border firstTab;
            private readonly Border secondTab;
            private readonly TextBlock firstText;
            private readonly TextBlock secondText;
            private bool secondSelected;

            internal event EventHandler Changed;

            internal bool SecondSelected
            {
                get { return secondSelected; }
                set { secondSelected = value; Apply(); }
            }

            internal SegmentedChoice(Palette palette, string firstLabel, string secondLabel)
            {
                theme = palette ?? Palette.Light;
                CornerRadius = new CornerRadius(9);
                Background = new SolidColorBrush(theme.InsetBg);
                BorderBrush = new SolidColorBrush(theme.Border);
                BorderThickness = new Thickness(1);
                Padding = new Thickness(3);
                VerticalAlignment = VerticalAlignment.Center;

                Grid grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition());

                firstText = new TextBlock
                {
                    Text = firstLabel,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                firstTab = new Border
                {
                    CornerRadius = new CornerRadius(6.5),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(12, 6, 12, 6),
                    Cursor = Cursors.Hand,
                    Child = firstText
                };

                secondText = new TextBlock
                {
                    Text = secondLabel,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                secondTab = new Border
                {
                    CornerRadius = new CornerRadius(6.5),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(2, 0, 0, 0),
                    Cursor = Cursors.Hand,
                    Child = secondText
                };

                firstTab.MouseLeftButtonUp += delegate { Select(false); };
                secondTab.MouseLeftButtonUp += delegate { Select(true); };

                grid.Children.Add(firstTab);
                Grid.SetColumn(secondTab, 1);
                grid.Children.Add(secondTab);
                Child = grid;
                Apply();
            }

            private void Select(bool second)
            {
                if (secondSelected == second) return;
                secondSelected = second;
                Apply();
                EventHandler handler = Changed;
                if (handler != null) handler(this, EventArgs.Empty);
            }

            private void Apply()
            {
                StyleTab(firstTab, firstText, !secondSelected);
                StyleTab(secondTab, secondText, secondSelected);
            }

            private void StyleTab(Border tab, TextBlock label, bool active)
            {
                tab.Background = active ? new SolidColorBrush(theme.CardBg) : Brushes.Transparent;
                tab.BorderBrush = active ? new SolidColorBrush(theme.Border) : Brushes.Transparent;
                label.Foreground = new SolidColorBrush(active ? theme.Accent : theme.Sub);
                label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
            }
        }
    }
}
