using System;
using System.Text;
using System.Windows.Forms;

namespace TypeBridgeApp
{
    internal sealed partial class BridgeApplicationContext
    {
        private readonly ToolStripMenuItem routeItem = new ToolStripMenuItem { Enabled = false };
        private string activePath = string.Empty;
        private string lastProbeReport = "尚未探测";
        private volatile string lastFileRoute = "尚未传输";
        private double lastSendQueueMs, lastUiWaitMs;
        private DateTime lastHeartbeatLogUtc;

        private void InitializeDiagnosticsMenu()
        {
            trayMenu.Items.Add(routeItem);
            ToolStripMenuItem export = new ToolStripMenuItem("导出诊断日志...");
            export.Click += delegate { EnsureWpfApplication(); Diagnostics.ExportDialog(null, DiagnosticSnapshot); };
            trayMenu.Items.Add(export);
            trayMenu.Opening += delegate { UpdateRouteStatus(); };
        }

        private void UpdateRouteStatus()
        {
            routeItem.Text = stream == null ? "控制通道：未连接（自动重连）"
                : "控制通道：" + NetworkPath.Endpoint(activeHost, port) + " · " + lastRttMs.ToString("0.0") + " ms";
        }

        private string ConnectionSummary()
        {
            string control = stream == null ? "控制通道：未连接，正在自动重连"
                : "控制通道（键鼠 / 文本剪贴板）：" + NetworkPath.Endpoint(activeHost, port)
                    + "\r\n" + activePath + "\r\n服务往返 " + lastRttMs.ToString("0.0") + " ms"
                    + " · 发送排队 " + lastSendQueueMs.ToString("0.0") + " ms"
                    + " · 界面等待 " + lastUiWaitMs.ToString("0.0") + " ms";
            return control + "\r\n文件 / 图片通道：最近一次 " + lastFileRoute
                + "\r\n文件接收监听：" + fileRecvPort + (receiverRunning ? "（已启动）" : "（未启动）");
        }

        private string DiagnosticSnapshot()
        {
            StringBuilder text = new StringBuilder(ConnectionSummary());
            text.AppendLine();
            text.AppendLine("Configured hosts: " + ip + "; control port=" + port + "; file port=" + filePort);
            text.AppendLine("keyboardRemote=" + keyboardMode + "; mouseRemote=" + mouseMode + "; reverseDrive=" + remoteDrive);
            text.AppendLine("edgeSwitch=" + edgeSwitch + "; switchEdge=" + switchEdge + "; reverseEnable=" + reverseEnable);
            text.AppendLine("mouseHz=" + mouseHz + "; receiveQueue=" + queuedIncoming + "; receiveChars=" + queuedIncomingCharacters);
            text.AppendLine("lastPongUtc=" + lastPongUtc.ToString("o") + "; connectionGeneration=" + senderGeneration);
            foreach (Screen screen in Screen.AllScreens)
                text.AppendLine("Screen " + screen.DeviceName + " " + screen.Bounds + "; primary=" + screen.Primary);
            text.AppendLine("Remote screen " + remoteWidth + "x" + remoteHeight + "; position=" + remotePosition);
            text.AppendLine("Last automatic probe:\r\n" + lastProbeReport);
            return text.ToString();
        }

        private void RecordHeartbeat(HeartbeatSample sample)
        {
            lastRttMs = sample.RttMs;
            lastSendQueueMs = sample.QueueMs;
            lastUiWaitMs = sample.UiMs;
            bool slow = lastRttMs + lastSendQueueMs + lastUiWaitMs > 120;
            if ((DateTime.UtcNow - lastHeartbeatLogUtc).TotalSeconds >= (slow ? 5 : 30))
            {
                lastHeartbeatLogUtc = DateTime.UtcNow;
                Log.Write("heartbeat " + NetworkPath.Endpoint(activeHost, port) + " rtt=" + lastRttMs.ToString("0.0")
                    + "ms sendQueue=" + lastSendQueueMs.ToString("0.0") + "ms uiWait=" + lastUiWaitMs.ToString("0.0") + "ms");
            }
            UpdateRouteStatus();
        }
    }
}
