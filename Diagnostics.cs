using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Windows;

namespace TypeBridgeApp
{
    internal static class Diagnostics
    {
        internal static string LastManualProbe = "尚未手动测试";

        internal static void Export(string destination, string snapshot, DiagnosticLog log)
        {
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                bool flushed = log.Flush(3000);
                StringBuilder environment = new StringBuilder();
                environment.AppendLine("TypeBridge " + System.Windows.Forms.Application.ProductVersion);
                environment.AppendLine("Exported: " + DateTimeOffset.Now.ToString("o"));
                environment.AppendLine("OS: " + Environment.OSVersion + "; 64-bit OS=" + Environment.Is64BitOperatingSystem);
                environment.AppendLine("CLR: " + Environment.Version + "; 64-bit process=" + Environment.Is64BitProcess);
                environment.AppendLine("Process: " + Process.GetCurrentProcess().Id + "; administrator=" + AdministratorMode.IsEnabled);
                environment.AppendLine("Executable: " + System.Windows.Forms.Application.ExecutablePath);
                try
                {
                    using (SHA256 sha = SHA256.Create())
                    using (Stream exe = File.OpenRead(System.Windows.Forms.Application.ExecutablePath))
                        environment.AppendLine("SHA256: " + BitConverter.ToString(sha.ComputeHash(exe)).Replace("-", "").ToLowerInvariant());
                }
                catch (Exception error) { environment.AppendLine("Executable hash failed: " + error.Message); }
                environment.AppendLine("Log directory: " + log.DirectoryPath);
                environment.AppendLine("Log flushed: " + flushed + "; dropped entries=" + log.Dropped);
                environment.AppendLine("Last storage error: " + log.LastError);

                using (FileStream file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                using (ZipArchive zip = new ZipArchive(file, ZipArchiveMode.Create))
                {
                    Add(zip, "说明.txt", "复现故障后导出两端诊断包，并说明发生时间、操作步骤和现象。\r\n"
                        + "包内包含 IP、网卡、路径、运行状态和近期日志；不附带键盘输入正文、剪贴板正文或传输文件内容。\r\n"
                        + "PING/PONG 往返包含服务端处理；发送排队与本机界面等待另行计时。\r\n"
                        + "本地网卡是应用 socket 的出口，不代表 VPN 直连/中继或代理最终路径。\r\n");
                    Add(zip, "environment.txt", environment.ToString());
                    Add(zip, "connection.txt", snapshot ?? "未获取运行状态");
                    Add(zip, "network.txt", NetworkPath.Inventory());
                    Add(zip, "address-test.txt", LastManualProbe);
                    foreach (var entry in log.SnapshotFiles()) Add(zip, "logs/" + entry.Key, entry.Value);
                    Add(zip, "logs/memory-tail.txt", log.MemorySnapshot());
                }
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private static void Add(ZipArchive zip, string name, string text)
        {
            using (StreamWriter writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                writer.Write(text);
        }

        internal static void ExportDialog(Window owner, Func<string> snapshot)
        {
            Microsoft.Win32.SaveFileDialog dialog = new Microsoft.Win32.SaveFileDialog {
                Title = "导出 TypeBridge 诊断日志", Filter = "诊断包 (*.zip)|*.zip", DefaultExt = ".zip",
                FileName = "TypeBridge-诊断-Windows-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip" };
            if ((owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) != true) return;
            string state = snapshot == null ? "运行状态提供器不可用" : snapshot();
            string target = dialog.FileName;
            var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            Log.Write("diagnostics export requested");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string result;
                try { Export(target, state, Log.Current); result = "诊断日志已保存：\r\n" + target; }
                catch (Exception error) { Log.Write("diagnostics export failed: " + error); result = "导出失败：" + error.Message; }
                try { dispatcher.BeginInvoke(new Action(delegate { MessageBox.Show(result, "TypeBridge 诊断日志"); })); }
                catch { }
            });
        }
    }
}
