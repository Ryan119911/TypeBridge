using System;
using System.Windows.Forms;

namespace TypeBridgeApp
{
    internal sealed partial class BridgeApplicationContext
    {
        private readonly Timer updateTimer = new Timer();
        private readonly ToolStripMenuItem updateItem = new ToolStripMenuItem("检查更新...");
        private readonly ToolStripMenuItem updateDownloadItem = new ToolStripMenuItem("打开新版下载页...");
        private bool updateCheckInProgress;
        private string notifiedUpdateTag;
        private ReleaseUpdate availableUpdate;

        private void InitializeUpdates()
        {
            updateItem.Click += delegate { CheckForUpdates(true); };
            updateDownloadItem.Visible = false;
            updateDownloadItem.Click += delegate { OpenUpdatePage(); };
            trayMenu.Items.Add(updateItem);
            trayMenu.Items.Add(updateDownloadItem);
            tray.BalloonTipClicked += delegate { OpenUpdatePage(); };
            // Let startup and input hooks settle; autostart follows the same schedule.
            updateTimer.Interval = 15000;
            updateTimer.Tick += delegate
            {
                updateTimer.Interval = 6 * 60 * 60 * 1000;
                CheckForUpdates(false);
            };
            updateTimer.Start();
        }

        private void OpenUpdatePage()
        {
            if (availableUpdate == null) return;
            try { System.Diagnostics.Process.Start(availableUpdate.PageUrl); }
            catch (Exception error) { ShowTrayTip("无法打开下载页", error.Message); }
        }

        private void CheckForUpdates(bool manual)
        {
            if (disposed) return;
            if (updateCheckInProgress)
            {
                if (manual) ShowTrayTip("检查更新", "正在检查，请稍候…");
                return;
            }
            updateCheckInProgress = true;
            updateItem.Text = "正在检查更新…";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                ReleaseUpdate result = null;
                string failure = null;
                try { result = ReleaseUpdate.Check(Application.ProductVersion); }
                catch (Exception error) { failure = error.Message; }
                try
                {
                    hotkeyForm.BeginInvoke(new Action(delegate
                    {
                        if (disposed) return;
                        updateCheckInProgress = false;
                        updateItem.Text = "检查更新...";
                        if (failure != null)
                        {
                            Log.Write("update check failed: " + failure);
                            if (manual) ShowTrayTip("检查更新失败", "无法取得正式版信息，请稍后重试");
                            return;
                        }
                        availableUpdate = result.IsNewer ? result : null;
                        updateDownloadItem.Visible = result.IsNewer;
                        if (!result.IsNewer)
                        {
                            if (manual) ShowTrayTip("TypeBridge", "当前已是最新版本");
                            return;
                        }
                        updateDownloadItem.Text = "下载新版本 " + result.Tag + "...";
                        if (!manual && notifiedUpdateTag == result.Tag) return;
                        notifiedUpdateTag = result.Tag;
                        tray.ShowBalloonTip(10000, "TypeBridge 有新版本 " + result.Tag,
                            "点击打开下载页，或从托盘菜单下载。当前连接不受影响。", ToolTipIcon.Info);
                        if (manual) ShowTrayTip("发现新版本 " + result.Tag, "请在托盘菜单选择「下载新版本」");
                    }));
                }
                catch (InvalidOperationException) { /* UI has exited. */ }
            });
        }
    }
}
