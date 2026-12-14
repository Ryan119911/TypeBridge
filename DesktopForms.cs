using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TypeBridgeApp
{
    internal static class UiScale
    {
        internal static readonly float Factor = Detect();

        private static float Detect()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX > 0f)
                        return g.DpiX / 96f;
                }
            }
            catch { }
            return 1f;
        }

        internal static int S(int value)
        {
            return (int)Math.Round(value * Factor);
        }
    }

    internal sealed class ToastForm : Form
    {
        private readonly Label titleLabel = new Label();
        private readonly Label messageLabel = new Label();
        private readonly Timer hideTimer = new Timer();
        private bool roundedByDwm;

        internal ToastForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(UiScale.S(376), UiScale.S(80));
            BackColor = Color.FromArgb(20, 25, 35);
            Opacity = 0.97;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            titleLabel.AutoSize = false;
            titleLabel.SetBounds(UiScale.S(22), UiScale.S(12), UiScale.S(338), UiScale.S(18));
            titleLabel.BackColor = Color.Transparent;
            titleLabel.ForeColor = Color.FromArgb(148, 163, 184);
            titleLabel.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular);
            titleLabel.Text = "TypeBridge";

            messageLabel.AutoSize = false;
            messageLabel.SetBounds(UiScale.S(22), UiScale.S(33), UiScale.S(338), UiScale.S(34));
            messageLabel.BackColor = Color.Transparent;
            messageLabel.ForeColor = Color.FromArgb(241, 245, 249);
            messageLabel.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
            messageLabel.AutoEllipsis = true;

            hideTimer.Interval = 1500;
            hideTimer.Tick += delegate
            {
                hideTimer.Stop();
                Hide();
            };

            Controls.Add(titleLabel);
            Controls.Add(messageLabel);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            roundedByDwm = Glass.TryEnableRoundedCorners(Handle);
            if (!roundedByDwm)
            {
                using (GraphicsPath shape = Glass.Rounded(new Rectangle(0, 0, Width, Height), UiScale.S(12)))
                    Region = new Region(shape);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 外框高光描边
            Rectangle borderRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (Pen pen = new Pen(Color.FromArgb(42, 53, 72), 1f))
            {
                if (roundedByDwm)
                    g.DrawRectangle(pen, borderRect);
                else
                {
                    using (GraphicsPath path = Glass.Rounded(borderRect, UiScale.S(12)))
                        g.DrawPath(pen, path);
                }
            }

            // 左侧钴蓝指示条
            Rectangle accent = new Rectangle(UiScale.S(10), UiScale.S(14), UiScale.S(4), Height - UiScale.S(28));
            using (GraphicsPath bar = Glass.Rounded(accent, UiScale.S(2)))
            using (Brush brush = new SolidBrush(Color.FromArgb(59, 130, 246)))
            {
                g.FillPath(brush, bar);
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr window);

        internal void ShowMessage(string title, string message)
        {
            titleLabel.Text = title;
            messageLabel.Text = message;

            Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(
                workArea.Right - Width - UiScale.S(24),
                workArea.Bottom - Height - UiScale.S(24));

            hideTimer.Stop();
            hideTimer.Start();
            if (!Visible)
            {
                // WinForms can still activate the toast on this UI thread.
                // Keep the parked input window active during a hotkey switch.
                IntPtr active = GetActiveWindow();
                Show();
                if (active != IntPtr.Zero && GetActiveWindow() == Handle)
                    SetActiveWindow(active);
            }
            else
                Invalidate();
        }
    }

    internal static class Glass
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            internal int AccentState;
            internal int AccentFlags;
            internal int GradientColor;
            internal int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            internal int Attribute;
            internal IntPtr Data;
            internal int SizeOfData;
        }

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        internal static readonly Color WindowColor = Color.FromArgb(244, 246, 250);
        internal static readonly Color CardColor = Color.FromArgb(255, 255, 255);

        internal static bool TryEnableRoundedCorners(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return false;
            try
            {
                int round = 2; // DWMWCP_ROUND
                return DwmSetWindowAttribute(handle, 33, ref round, sizeof(int)) == 0;
            }
            catch
            {
                return false;
            }
        }

        internal static GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 1 || bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            int size = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.X, bounds.Y, size, size, 180, 90);
            path.AddArc(bounds.Right - size, bounds.Y, size, size, 270, 90);
            path.AddArc(bounds.Right - size, bounds.Bottom - size, size, size, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - size, size, size, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>给窗口加上真正的背景模糊（Win10/11）。返回是否成功。</summary>
        internal static bool EnableAcrylic(IntPtr handle, Color tint)
        {
            try
            {
                AccentPolicy policy = new AccentPolicy();
                policy.AccentState = 4;   // ACCENT_ENABLE_ACRYLICBLURBEHIND
                policy.GradientColor = (tint.A << 24) | (tint.B << 16) | (tint.G << 8) | tint.R;

                int size = Marshal.SizeOf(policy);
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(policy, buffer, false);
                    WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                    data.Attribute = 19;      // WCA_ACCENT_POLICY
                    data.Data = buffer;
                    data.SizeOfData = size;
                    SetWindowCompositionAttribute(handle, ref data);
                    return true;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>整窗底色：有亚克力时用薄雾，没有时用自带渐变，保证两种情况下都好看。</summary>
        internal static void PaintWindow(Graphics g, Rectangle bounds, bool acrylic)
        {
            if (acrylic)
            {
                using (LinearGradientBrush veil = new LinearGradientBrush(bounds,
                    Color.FromArgb(196, 255, 255, 255), Color.FromArgb(158, 224, 234, 248), 115f))
                {
                    g.FillRectangle(veil, bounds);
                }
            }
            else
            {
                using (LinearGradientBrush back = new LinearGradientBrush(bounds,
                    Color.FromArgb(244, 247, 252), Color.FromArgb(218, 228, 243), 120f))
                {
                    g.FillRectangle(back, bounds);
                }
            }

            Rectangle gloss = new Rectangle(bounds.X, bounds.Y, bounds.Width, bounds.Height / 3);
            using (LinearGradientBrush shine = new LinearGradientBrush(
                new Rectangle(gloss.X, gloss.Y - 1, gloss.Width, gloss.Height + 1),
                Color.FromArgb(acrylic ? 70 : 130, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
            {
                g.FillRectangle(shine, gloss);
            }
        }

        internal static void PaintInputWells(Graphics g, Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                TextBox box = child as TextBox;
                if (box == null || !box.Visible)
                    continue;
                Rectangle well = new Rectangle(box.Left - 5, box.Top - 4, box.Width + 10, box.Height + 8);
                using (GraphicsPath path = Rounded(well, 8))
                {
                    using (Brush fill = new SolidBrush(Color.FromArgb(238, 255, 255, 255)))
                        g.FillPath(fill, path);
                    using (Pen pen = new Pen(Color.FromArgb(120, 255, 255, 255), 1f))
                        g.DrawPath(pen, path);
                }
            }
        }

        internal static void PaintCard(Graphics g, Rectangle bounds, int radius, Color top, Color bottom, Color border)
        {
            using (GraphicsPath path = Rounded(bounds, radius))
            {
                using (LinearGradientBrush fill = new LinearGradientBrush(
                    new Rectangle(bounds.X, bounds.Y, bounds.Width, Math.Max(1, bounds.Height + 2)), top, bottom, 90f))
                {
                    g.FillPath(fill, path);
                }
                using (Pen pen = new Pen(border, 1f))
                    g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>现代托盘右键菜单渲染器：圆角选中胶囊、自适应系统明暗主题、无旧式渐变边框。</summary>
    internal sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly bool dark;
        private readonly Color menuBg;
        private readonly Color menuBorder;
        private readonly Color itemHoverBg;
        private readonly Color itemInk;
        private readonly Color itemDisabledInk;
        private readonly Color separatorColor;
        private readonly Color accentColor;

        internal ModernMenuRenderer() : base(new FlatColorTable())
        {
            dark = IsSystemDark();
            if (dark)
            {
                menuBg = Color.FromArgb(26, 34, 51);
                menuBorder = Color.FromArgb(51, 65, 85);
                itemHoverBg = Color.FromArgb(38, 52, 74);
                itemInk = Color.FromArgb(241, 245, 249);
                itemDisabledInk = Color.FromArgb(100, 116, 139);
                separatorColor = Color.FromArgb(38, 50, 72);
                accentColor = Color.FromArgb(59, 130, 246);
            }
            else
            {
                menuBg = Color.FromArgb(255, 255, 255);
                menuBorder = Color.FromArgb(226, 232, 240);
                itemHoverBg = Color.FromArgb(239, 246, 255);
                itemInk = Color.FromArgb(15, 23, 42);
                itemDisabledInk = Color.FromArgb(148, 163, 184);
                separatorColor = Color.FromArgb(238, 242, 247);
                accentColor = Color.FromArgb(37, 99, 235);
            }
        }

        private static bool IsSystemDark()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key == null) return false;
                    object v = key.GetValue("AppsUseLightTheme");
                    if (v is int) return ((int)v) == 0;
                }
            }
            catch { }
            return false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (Brush fill = new SolidBrush(menuBg))
                e.Graphics.FillRectangle(fill, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle rect = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            using (Pen pen = new Pen(menuBorder, 1f))
                e.Graphics.DrawRectangle(pen, rect);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(6, 1, e.Item.Width - 12, e.Item.Height - 2);
            if (e.Item.Selected && e.Item.Enabled)
            {
                using (GraphicsPath path = Glass.Rounded(rect, 6))
                using (Brush fill = new SolidBrush(itemHoverBg))
                {
                    e.Graphics.FillPath(fill, path);
                }
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled
                ? (e.Item.Selected ? (dark ? Color.White : accentColor) : itemInk)
                : itemDisabledInk;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(separatorColor, 1f))
                e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }

        private sealed class FlatColorTable : ProfessionalColorTable
        {
            public override Color MenuBorder { get { return Color.Transparent; } }
            public override Color MenuItemBorder { get { return Color.Transparent; } }
        }
    }

    /// <summary>
    /// 传文件的进度窗口：文件名、百分比、速度、剩余时间，可取消。
    /// </summary>
    internal sealed class TransferProgressForm : Form
    {
        private readonly Label titleLabel = new Label();
        private readonly Label percentLabel = new Label();
        private readonly Label detailLabel = new Label();
        private readonly Button cancelButton = new Button();
        internal volatile bool CancelRequested;

        private long totalBytes;
        private long sentBytes;
        private string fileName = string.Empty;
        private DateTime startedUtc;
        private long lastReportTick;
        private double lastRate;
        private bool finished;
        private bool roundedByDwm;
        private Timer hideTimer;

        internal TransferProgressForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(UiScale.S(408), UiScale.S(124));
            BackColor = Color.FromArgb(20, 25, 35);
            Opacity = 0.97;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            titleLabel.AutoSize = false;
            titleLabel.SetBounds(UiScale.S(30), UiScale.S(12), UiScale.S(290), UiScale.S(18));
            titleLabel.BackColor = Color.Transparent;
            titleLabel.ForeColor = Color.FromArgb(148, 163, 184);
            titleLabel.Font = new Font("Microsoft YaHei UI", 8.5F);
            titleLabel.Text = "发送到 Ubuntu";

            percentLabel.AutoSize = false;
            percentLabel.SetBounds(UiScale.S(16), UiScale.S(33), UiScale.S(304), UiScale.S(22));
            percentLabel.BackColor = Color.Transparent;
            percentLabel.ForeColor = Color.FromArgb(241, 245, 249);
            percentLabel.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            percentLabel.Text = "0%";

            detailLabel.AutoSize = false;
            detailLabel.SetBounds(UiScale.S(16), UiScale.S(57), UiScale.S(376), UiScale.S(34));
            detailLabel.BackColor = Color.Transparent;
            detailLabel.ForeColor = Color.FromArgb(148, 163, 184);
            detailLabel.Font = new Font("Microsoft YaHei UI", 8.5F);
            detailLabel.AutoEllipsis = true;

            cancelButton.SetBounds(UiScale.S(328), UiScale.S(10), UiScale.S(64), UiScale.S(26));
            cancelButton.Text = "取消";
            cancelButton.Font = new Font("Microsoft YaHei UI", 8.5F);
            cancelButton.FlatStyle = FlatStyle.Flat;
            cancelButton.FlatAppearance.BorderSize = 1;
            cancelButton.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
            cancelButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(46, 58, 82);
            cancelButton.BackColor = Color.FromArgb(30, 41, 59);
            cancelButton.ForeColor = Color.FromArgb(226, 232, 240);
            cancelButton.Cursor = Cursors.Hand;
            cancelButton.TabStop = false;
            cancelButton.Click += delegate
            {
                CancelRequested = true;
                cancelButton.Enabled = false;
                detailLabel.Text = "正在取消…";
            };

            Controls.Add(titleLabel);
            Controls.Add(percentLabel);
            Controls.Add(detailLabel);
            Controls.Add(cancelButton);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            roundedByDwm = Glass.TryEnableRoundedCorners(Handle);
            if (!roundedByDwm)
            {
                using (GraphicsPath shape = Glass.Rounded(new Rectangle(0, 0, Width, Height), UiScale.S(12)))
                    Region = new Region(shape);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 外框描边
            Rectangle borderRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (Pen pen = new Pen(Color.FromArgb(42, 53, 72), 1f))
            {
                if (roundedByDwm)
                    g.DrawRectangle(pen, borderRect);
                else
                {
                    using (GraphicsPath path = Glass.Rounded(borderRect, UiScale.S(12)))
                        g.DrawPath(pen, path);
                }
            }

            // 头部状态小圆点
            using (Brush dot = new SolidBrush(finished ? Color.FromArgb(16, 185, 129) : Color.FromArgb(59, 130, 246)))
                g.FillEllipse(dot, UiScale.S(16), UiScale.S(17), UiScale.S(8), UiScale.S(8));

            // 现代胶囊进度条
            Rectangle bar = new Rectangle(UiScale.S(16), UiScale.S(100),
                ClientSize.Width - UiScale.S(32), UiScale.S(7));
            using (GraphicsPath track = Glass.Rounded(bar, UiScale.S(4)))
            using (Brush fill = new SolidBrush(Color.FromArgb(35, 44, 63)))
            {
                g.FillPath(fill, track);
            }

            double ratio = totalBytes <= 0 ? 0 : Math.Min(1.0, (double)sentBytes / totalBytes);
            int width = (int)(bar.Width * ratio);
            if (width > 0)
            {
                Rectangle done = new Rectangle(bar.X, bar.Y, Math.Max(width, UiScale.S(7)), bar.Height);
                using (GraphicsPath path = Glass.Rounded(done, UiScale.S(4)))
                using (LinearGradientBrush brush = new LinearGradientBrush(
                    new Rectangle(done.X, done.Y, Math.Max(done.Width, 2), done.Height),
                    Color.FromArgb(59, 130, 246), Color.FromArgb(56, 189, 248), 0f))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                // 不能抢焦点：传大文件时用户可能还在打字
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024)
                return bytes + " B";
            if (bytes < 1024L * 1024)
                return (bytes / 1024.0).ToString("0.0") + " KB";
            if (bytes < 1024L * 1024 * 1024)
                return (bytes / 1048576.0).ToString("0.0") + " MB";
            return (bytes / 1073741824.0).ToString("0.00") + " GB";
        }

        internal void BeginTransfer()
        {
            CancelRequested = false;
            finished = false;
            fileName = string.Empty;
            totalBytes = 0;
            sentBytes = 0;
            lastRate = 0;
            lastReportTick = 0;
            startedUtc = DateTime.UtcNow;
            if (hideTimer != null)
            {
                hideTimer.Stop();
                hideTimer.Dispose();
                hideTimer = null;
            }
            cancelButton.Visible = true;
            cancelButton.Enabled = true;
            percentLabel.Text = "准备中…";
            detailLabel.Text = string.Empty;
            titleLabel.Text = "发送到 Ubuntu";
            Invalidate();

            Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(
                workArea.Right - Width - UiScale.S(24),
                workArea.Bottom - Height - UiScale.S(116));
            if (!Visible)
                Show();
            BringToFront();
        }

        /// <summary>工作线程里调用；内部做线程切换与节流。</summary>
        internal void Report(string name, long sent, long total)
        {
            if (finished)
                return;
            long now = Environment.TickCount;
            if (sent < total && lastReportTick != 0 && now - lastReportTick < 90)
                return;
            lastReportTick = now;

            if (IsDisposed)
                return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(delegate { Report(name, sent, total); })); }
                catch { }
                return;
            }

            fileName = name;
            totalBytes = total;
            sentBytes = sent;

            double seconds = Math.Max(0.001, (DateTime.UtcNow - startedUtc).TotalSeconds);
            double rate = sent / seconds;
            if (rate > 0)
                lastRate = rate;

            int percent = total <= 0 ? 0 : (int)Math.Min(100, sent * 100 / total);
            percentLabel.Text = percent + "%  ·  " + FormatBytes(sent) + " / " + FormatBytes(total);

            string remaining = "—";
            string speed = "—";
            if (seconds > 0.8 && lastRate > 0)
            {
                speed = FormatBytes((long)lastRate) + "/s";
                if (total > sent)
                {
                    double left = (total - sent) / lastRate;
                    if (left < 3600)
                        remaining = TimeSpan.FromSeconds((int)left).ToString(@"mm\:ss");
                }
                else
                {
                    remaining = "00:00";
                }
            }
            detailLabel.Text = name + "\r\n" + speed + "  ·  剩余 " + remaining;
            Invalidate();
        }

        internal void Finish(string message, bool keepVisible)
        {
            finished = true;
            if (IsDisposed)
                return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(delegate { Finish(message, keepVisible); })); }
                catch { }
                return;
            }

            percentLabel.Text = message;
            detailLabel.Text = string.Empty;
            cancelButton.Visible = false;
            Invalidate();

            if (!keepVisible)
            {
                if (hideTimer != null)
                {
                    hideTimer.Stop();
                    hideTimer.Dispose();
                }
                Timer timer = new Timer();
                hideTimer = timer;
                timer.Interval = 1600;
                timer.Tick += delegate
                {
                    timer.Stop();
                    timer.Dispose();
                    if (hideTimer == timer)
                        hideTimer = null;
                    Hide();
                };
                timer.Start();
            }
        }
    }

    internal sealed class DropPadForm : Form
    {
        private readonly Action<string[]> onDrop;
        private bool hot;
        private Point dragOrigin;
        private bool draggingWindow;
        private bool roundedByDwm;

        internal DropPadForm(Action<string[]> handler)
        {
            onDrop = handler;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(UiScale.S(204), UiScale.S(130));
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AllowDrop = true;

            DragEnter += delegate(object sender, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effect = DragDropEffects.Copy;
                    hot = true;
                    Invalidate();
                }
                else
                {
                    e.Effect = DragDropEffects.None;
                }
            };

            DragLeave += delegate
            {
                hot = false;
                Invalidate();
            };

            DragDrop += delegate(object sender, DragEventArgs e)
            {
                hot = false;
                Invalidate();
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length > 0 && onDrop != null)
                    onDrop(paths);
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            roundedByDwm = Glass.TryEnableRoundedCorners(Handle);
            if (!roundedByDwm)
            {
                using (GraphicsPath shape = Glass.Rounded(new Rectangle(0, 0, Width, Height), UiScale.S(16)))
                    Region = new Region(shape);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle bounds = ClientRectangle;
            using (LinearGradientBrush back = new LinearGradientBrush(bounds,
                hot ? Color.FromArgb(239, 246, 255) : Color.FromArgb(255, 255, 255),
                hot ? Color.FromArgb(219, 234, 254) : Color.FromArgb(244, 247, 252), 90f))
            {
                g.FillRectangle(back, bounds);
            }

            Rectangle borderRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (Pen rim = new Pen(hot ? Color.FromArgb(37, 99, 235) : Color.FromArgb(203, 213, 225), hot ? 1.5f : 1f))
            {
                if (roundedByDwm)
                    g.DrawRectangle(rim, borderRect);
                else
                {
                    using (GraphicsPath path = Glass.Rounded(borderRect, UiScale.S(16)))
                        g.DrawPath(rim, path);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 现代蓝色上传徽章 + 向上箭头矢量图标
            int badgeSize = UiScale.S(38);
            int badgeX = Width / 2 - badgeSize / 2;
            int badgeY = UiScale.S(20);
            Rectangle badge = new Rectangle(badgeX, badgeY, badgeSize, badgeSize);
            using (GraphicsPath path = Glass.Rounded(badge, UiScale.S(11)))
            using (LinearGradientBrush fill = new LinearGradientBrush(
                badge, Color.FromArgb(59, 130, 246), Color.FromArgb(29, 78, 216), 90f))
            {
                g.FillPath(fill, path);
            }

            int cx = badge.X + badge.Width / 2;
            int cy = badge.Y + badge.Height / 2;
            using (Pen arrow = new Pen(Color.White, 2.0f))
            {
                arrow.StartCap = LineCap.Round;
                arrow.EndCap = LineCap.Round;
                arrow.LineJoin = LineJoin.Round;
                g.DrawLine(arrow, cx, cy + UiScale.S(7), cx, cy - UiScale.S(6));
                g.DrawLine(arrow, cx - UiScale.S(5), cy - UiScale.S(1), cx, cy - UiScale.S(6));
                g.DrawLine(arrow, cx + UiScale.S(5), cy - UiScale.S(1), cx, cy - UiScale.S(6));
            }

            using (Font f = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, hot ? "松手发送到 Ubuntu" : "拖文件到这里", f,
                    new Rectangle(0, UiScale.S(66), Width, UiScale.S(22)),
                    hot ? Color.FromArgb(29, 78, 216) : Color.FromArgb(15, 23, 42),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            using (Font f = new Font("Microsoft YaHei UI", 8F))
            {
                TextRenderer.DrawText(g, "自动传送至 Ubuntu 桌面 · 可拖动位置", f,
                    new Rectangle(0, UiScale.S(91), Width, UiScale.S(18)),
                    Color.FromArgb(100, 116, 139),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                draggingWindow = true;
                dragOrigin = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!draggingWindow)
                return;
            Location = new Point(Location.X + e.X - dragOrigin.X, Location.Y + e.Y - dragOrigin.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            draggingWindow = false;
            base.OnMouseUp(e);
        }
    }

    /// <summary>
    /// 按住左键拖到判定线时弹出的玻璃传送区。不抢焦点，这样拖动中的拖放仍能落到它身上。
    /// </summary>
    internal sealed class FileZoneForm : Form
    {
        private readonly Action<string[]> onDrop;
        private bool hot;
        private bool roundedByDwm;

        internal FileZoneForm(Action<string[]> handler)
        {
            onDrop = handler;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(UiScale.S(348), UiScale.S(132));
            DoubleBuffered = true;
            AllowDrop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            DragEnter += delegate(object sender, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    e.Effect = DragDropEffects.Copy;
                    hot = true;
                    Invalidate();
                }
                else
                {
                    e.Effect = DragDropEffects.None;
                }
            };
            DragLeave += delegate { hot = false; Invalidate(); };
            DragOver += delegate(object sender, DragEventArgs e)
            {
                e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            };
            DragDrop += delegate(object sender, DragEventArgs e)
            {
                hot = false;
                Invalidate();
                string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null && paths.Length > 0 && onDrop != null)
                    onDrop(paths);
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            roundedByDwm = Glass.TryEnableRoundedCorners(Handle);
            if (!roundedByDwm)
            {
                using (GraphicsPath shape = Glass.Rounded(new Rectangle(0, 0, Width, Height), UiScale.S(18)))
                    Region = new Region(shape);
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE：别抢走拖动
                cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW：不进任务栏
                return cp;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle bounds = ClientRectangle;
            using (LinearGradientBrush fill = new LinearGradientBrush(bounds,
                hot ? Color.FromArgb(239, 246, 255) : Color.FromArgb(255, 255, 255),
                hot ? Color.FromArgb(219, 234, 254) : Color.FromArgb(244, 247, 252), 90f))
            {
                g.FillRectangle(fill, bounds);
            }

            Rectangle borderRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (Pen rim = new Pen(hot ? Color.FromArgb(37, 99, 235) : Color.FromArgb(203, 213, 225), hot ? 1.5f : 1f))
            {
                if (roundedByDwm)
                    g.DrawRectangle(rim, borderRect);
                else
                {
                    using (GraphicsPath path = Glass.Rounded(borderRect, UiScale.S(18)))
                        g.DrawPath(rim, path);
                }
            }

            Rectangle inner = new Rectangle(UiScale.S(12), UiScale.S(12), Width - UiScale.S(24), Height - UiScale.S(24));
            using (GraphicsPath dash = Glass.Rounded(inner, UiScale.S(12)))
            using (Pen pen = new Pen(hot ? Color.FromArgb(37, 99, 235) : Color.FromArgb(148, 163, 184), 1.5f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.DrawPath(pen, dash);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            string title = hot ? "松手立即传送到 Ubuntu" : "拖到这里，发送到 Ubuntu";
            using (Font f = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, title, f, new Rectangle(0, UiScale.S(40), Width, UiScale.S(26)),
                    hot ? Color.FromArgb(29, 78, 216) : Color.FromArgb(15, 23, 42),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            using (Font f = new Font("Microsoft YaHei UI", 8.5F))
            {
                TextRenderer.DrawText(g, "支持多文件直接拖放，传输时自动支持断点续传", f, new Rectangle(0, UiScale.S(70), Width, UiScale.S(20)),
                    Color.FromArgb(100, 116, 139),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}
