using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TypeBridgeApp
{
    internal static class DiagnosticsChecks
    {
        private static int checks;
        private static void Check(bool ok, string message)
        {
            checks++;
            if (!ok) throw new Exception("Diagnostics: " + message);
        }

        private sealed class Server : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Any, 0);
            private readonly Thread accept;
            private volatile bool running = true;
            internal int Port;
            internal Server()
            {
                listener.Start();
                Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                accept = new Thread(delegate()
                {
                    while (running)
                    {
                        try
                        {
                            TcpClient client = listener.AcceptTcpClient();
                            Thread worker = new Thread(delegate() { Serve(client); }) { IsBackground = true };
                            worker.Start();
                        }
                        catch (SocketException) { }
                        catch (ObjectDisposedException) { }
                    }
                }) { IsBackground = true };
                accept.Start();
            }
            private void Serve(TcpClient client)
            {
                using (client)
                try
                {
                    client.NoDelay = true;
                    client.ReceiveTimeout = 2000;
                    string ip = ((IPEndPoint)client.Client.LocalEndPoint).Address.ToString();
                    StreamReader reader = new StreamReader(client.GetStream());
                    StreamWriter writer = new StreamWriter(client.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
                    writer.WriteLine("S 1920 1080");
                    string line;
                    while (running && (line = reader.ReadLine()) != null)
                    {
                        if (line != "PING") continue;
                        if (ip.EndsWith(".4")) { Thread.Sleep(600); continue; }
                        if (ip.EndsWith(".3")) { writer.WriteLine("NOTPONG"); return; }
                        Thread.Sleep(ip.EndsWith(".1") ? 140 : 2);
                        writer.Write("PO");
                        Thread.Sleep(2);
                        writer.Write("NG\n");
                    }
                }
                catch (IOException) { }
                catch (SocketException) { }
            }
            public void Dispose() { running = false; listener.Stop(); accept.Join(1000); }
        }

        internal static void Run()
        {
            using (Server server = new Server())
            {
                using (ProbeBatch batch = ProbeBatch.Run(new string[] { "127.0.0.1", "127.0.0.2", "127.0.0.3", "127.0.0.4" }, server.Port, 500, 350))
                {
                    Check(batch.Results.Length == 4, "every candidate reported");
                    Check(batch.Best.Host == "127.0.0.2", "select lowest service RTT, not first connectable address");
                    Check(batch.Results[0].RttMs > batch.Results[1].RttMs, "per-address latency");
                    Check(!batch.Results[2].Success && !batch.Results[3].Success, "reject substring PONG and silent TCP service");
                    Check(batch.Best.Greeting.Contains("S 1920 1080"), "preserve screen greeting before PONG");
                    Check(batch.Best.Adapter.Length > 0 && batch.Best.LocalEndpoint.Length > 0, "capture actual endpoints and adapter");
                    Check(batch.Report().Contains(server.Port.ToString()) && batch.Report().Contains("[本次最快]"), "report configured port and choice");
                    using (TcpClient selected = batch.TakeBest())
                    {
                        Check(selected.ReceiveTimeout == 0, "selected session has no probe read timeout");
                        batch.Dispose();
                        byte[] ping = Encoding.ASCII.GetBytes("PING\n");
                        selected.GetStream().Write(ping, 0, ping.Length);
                        Check(new StreamReader(selected.GetStream()).ReadLine() == "PONG", "retained session remains usable after closing probes");
                    }
                }
                using (ProbeBatch batch = ProbeBatch.Run(new string[] { "127.0.0.3", "127.0.0.4" }, server.Port, 200, 150))
                    Check(batch.Best == null && batch.TakeBest() == null, "all failures have no selected socket");
            }

            HeartbeatClock heartbeat = new HeartbeatClock();
            Check(heartbeat.Begin() && !heartbeat.Begin(), "outstanding heartbeat timestamp cannot be overwritten");
            Thread.Sleep(25);
            heartbeat.Sending();
            Thread.Sleep(15);
            HeartbeatSample sample = heartbeat.Received();
            Thread.Sleep(20);
            Check(sample.QueueMs >= 20 && sample.RttMs >= 10 && sample.UiMs >= 15, "queue, service and UI timings are separate");
            Check(heartbeat.Received() == null && heartbeat.Begin(), "duplicate pong rejected, next heartbeat allowed");
            heartbeat.Reset();
            Check(heartbeat.Received() == null && heartbeat.Begin(), "disconnect clears old pending heartbeat");

            string root = Path.Combine(Path.GetTempPath(), "typebridge-diagnostic-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string blocked = Path.Combine(root, "not-a-directory");
                File.WriteAllText(blocked, "fixture");
                using (DiagnosticLog log = new DiagnosticLog(blocked, Path.Combine(root, "fallback"), 1024))
                {
                    for (int i = 0; i < 40; i++) log.Write("record " + i + " " + new string('x', 300));
                    log.Write("最终错误：网络断开");
                    Check(log.Flush(4000), "queued records flush before export");
                    Check(log.DirectoryPath.EndsWith("fallback") && log.LastError.Length > 0, "unwritable primary falls back and reports error");
                    Check(log.SnapshotFiles().Count == 4, "bounded rolling logs");
                    string destination = Path.Combine(root, "中文诊断包.zip");
                    Diagnostics.Export(destination, "控制通道：127.0.0.2:4567", log);
                    using (FileStream stream = File.OpenRead(destination))
                    using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
                    {
                        Check(zip.GetEntry("environment.txt") != null && zip.GetEntry("network.txt") != null, "diagnostic environment included");
                        using (StreamReader reader = new StreamReader(zip.GetEntry("connection.txt").Open()))
                            Check(reader.ReadToEnd().Contains("127.0.0.2:4567"), "selected route exported");
                        using (StreamReader reader = new StreamReader(zip.GetEntry("logs/typebridge.log").Open()))
                            Check(reader.ReadToEnd().Contains("最终错误"), "most recent UTF8 error exported");
                        foreach (ZipArchiveEntry entry in zip.Entries)
                            using (StreamReader reader = new StreamReader(entry.Open())) Check(reader.ReadToEnd().Length > 0 || entry.Name == "network.txt", "ZIP entry readable");
                    }
                    Diagnostics.Export(destination, "second export", log);
                    Check(new FileInfo(destination).Length > 0, "existing destination replaced after complete write");
                }
                using (DiagnosticLog log = new DiagnosticLog(blocked, blocked, 1024))
                {
                    log.Write("memory survives disk failure");
                    Check(log.Flush(2000) && log.MemorySnapshot().Contains("survives") && log.LastError.Length > 0, "disk failure retains memory evidence");
                }
            }
            finally { Directory.Delete(root, true); }
            Console.WriteLine("PASS " + checks + " diagnostics assertions (real TCP, heartbeat, rotation, fallback and ZIP)");
        }

        private static object Field(object instance, string name)
        {
            return instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance);
        }
        private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
        {
            if (root is T) yield return (T)root;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                foreach (T child in Descendants<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
        }
        internal static void Runtime()
        {
            if (Environment.GetEnvironmentVariable("TYPEBRIDGE_TEST_DESKTOP") != "1") throw new Exception("Use private desktop runner");
            using (Server server = new Server())
            {
                WpfSettingsWindow window = new WpfSettingsWindow("127.0.0.1,127.0.0.2,127.0.0.3", server.Port,
                    Hotkey.DefaultKeyboard(), Hotkey.DefaultMouse(), true, true, "right", "", "", false, "", true, null, "", 1920, 1080);
                window.ConnectionStatus = delegate { return "控制通道：当前连接 192.0.2.25:4321\r\n本地网卡：Wi-Fi\r\n文件通道：尚未传输"; };
                try
                {
                    window.Show();
                    window.UpdateLayout();
                    Button detect = null;
                    foreach (Button button in Descendants<Button>(window))
                        if (Convert.ToString(button.Content) == "测一下") detect = button;
                    Check(detect != null, "test action rendered");
                    detect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    PumpUntil(delegate { return detect.IsEnabled; });
                    TextBlock report = (TextBlock)Field(window, "probeText");
                    Check(report.Text.Contains("本次推荐：127.0.0.2:" + server.Port), "UI uses entered port and shows recommendation");
                    Check(report.Text.Contains("127.0.0.1") && report.Text.Contains("127.0.0.3") && report.Text.Contains("ms"), "UI displays all candidates and failures");
                    Check(((TextBlock)Field(window, "routeText")).Text.Contains("192.0.2.25"), "test recommendation never overwrites live route");
                    window.UpdateLayout();
                    RenderTargetBitmap image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    image.Render(window);
                    PngBitmapEncoder encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(image));
                    using (Stream file = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "diagnostics-settings.png"))) encoder.Save(file);
                    detect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    ((TextBox)Field(window, "hostBox")).Text = "127.0.0.4";
                    PumpUntil(delegate { return detect.IsEnabled; });
                    Check(report.Text.Contains("重新测试"), "stale results discarded after host edit");
                    detect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    window.Close();
                    Thread.Sleep(1200);
                    System.Windows.Forms.Application.DoEvents();
                    Check(true, "closing during probe is safe");
                }
                finally { window.Close(); }
            }
            Console.WriteLine("PASS diagnostics WPF test results, active route, stale-result rejection and close-during-probe");
        }
        private static void PumpUntil(Func<bool> ready)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!ready() && watch.ElapsedMilliseconds < 6000) { System.Windows.Forms.Application.DoEvents(); Thread.Sleep(10); }
            Check(ready(), "background probe completed without blocking UI");
        }
    }
}
