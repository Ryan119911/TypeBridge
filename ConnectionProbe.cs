using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace TypeBridgeApp
{
    internal sealed class ProbeResult
    {
        internal string Host;
        internal int Port;
        internal double RttMs = -1;
        internal string Error = string.Empty;
        internal string LocalEndpoint = string.Empty;
        internal string RemoteEndpoint = string.Empty;
        internal string Adapter = string.Empty;
        internal readonly List<string> Greeting = new List<string>();
        internal TcpClient Connection;
        internal bool Success { get { return RttMs >= 0 && Error.Length == 0; } }
        internal string Summary
        {
            get
            {
                return NetworkPath.Endpoint(Host, Port) + "  ·  "
                    + (Success ? RttMs.ToString("0.0", CultureInfo.InvariantCulture) + " ms" : Error)
                    + (Adapter.Length == 0 ? string.Empty : "  ·  " + Adapter);
            }
        }
    }

    internal static class NetworkPath
    {
        internal static string Endpoint(string host, int port)
        {
            return (host != null && host.IndexOf(':') >= 0 ? "[" + host + "]" : host)
                + ":" + port.ToString(CultureInfo.InvariantCulture);
        }
        internal static string AdapterFor(IPAddress address)
        {
            if (IPAddress.IsLoopback(address)) return "本机回环";
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                    foreach (UnicastIPAddressInformation local in adapter.GetIPProperties().UnicastAddresses)
                        if (local.Address.Equals(address)) return adapter.Name + " (" + adapter.Description + ")";
            }
            catch { }
            return "网卡未识别";
        }
        internal static string Inventory()
        {
            StringBuilder text = new StringBuilder();
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    text.AppendLine(adapter.Name + " | " + adapter.Description + " | " + adapter.OperationalStatus);
                    foreach (UnicastIPAddressInformation local in adapter.GetIPProperties().UnicastAddresses)
                        text.AppendLine("  " + local.Address);
                }
            }
            catch (Exception error) { text.AppendLine("Network inventory failed: " + error.Message); }
            return text.ToString();
        }
    }

    // The caller owns the batch. Only TakeBest transfers a live socket to the application.
    internal sealed class ProbeBatch : IDisposable
    {
        internal readonly ProbeResult[] Results;
        internal readonly ProbeResult Best;
        private ProbeBatch(ProbeResult[] results)
        {
            Results = results;
            foreach (ProbeResult result in results)
                if (result.Success && (Best == null || result.RttMs < Best.RttMs)) Best = result;
        }
        internal static ProbeBatch Run(string[] hosts, int port, int connectTimeoutMs, int pingTimeoutMs)
        {
            List<Task<ProbeResult>> pending = new List<Task<ProbeResult>>();
            foreach (string host in hosts)
            {
                string captured = host;
                pending.Add(Task.Factory.StartNew(delegate { return Probe(captured, port, connectTimeoutMs, pingTimeoutMs); }));
            }
            Task.WaitAll(pending.ToArray());
            List<ProbeResult> results = new List<ProbeResult>();
            foreach (Task<ProbeResult> task in pending) results.Add(task.Result);
            return new ProbeBatch(results.ToArray());
        }
        internal TcpClient TakeBest()
        {
            if (Best == null) return null;
            TcpClient client = Best.Connection;
            Best.Connection = null;
            return client;
        }
        internal string Report()
        {
            StringBuilder report = new StringBuilder();
            foreach (ProbeResult result in Results)
                report.AppendLine(result.Summary + (result == Best ? "  [本次最快]" : string.Empty));
            return report.ToString().TrimEnd();
        }
        private static ProbeResult Probe(string host, int port, int connectTimeoutMs, int pingTimeoutMs)
        {
            ProbeResult result = new ProbeResult { Host = host, Port = port };
            TcpClient client = null;
            bool connected = false;
            try
            {
                IPAddress literal;
                client = IPAddress.TryParse(host, out literal) ? new TcpClient(literal.AddressFamily) : new TcpClient();
                client.NoDelay = true;
                Task connect = client.ConnectAsync(host, port);
                connect.ContinueWith(delegate(Task failed) { GC.KeepAlive(failed.Exception); },
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
                if (!connect.Wait(connectTimeoutMs)) throw new TimeoutException("TCP 连接超时");
                connected = true;
                IPEndPoint local = (IPEndPoint)client.Client.LocalEndPoint;
                result.LocalEndpoint = local.ToString();
                result.RemoteEndpoint = client.Client.RemoteEndPoint.ToString();
                result.Adapter = NetworkPath.AdapterFor(local.Address);
                NetworkStream stream = client.GetStream();
                stream.WriteTimeout = pingTimeoutMs;
                byte[] ping = Encoding.ASCII.GetBytes("PING\n");
                Stopwatch watch = Stopwatch.StartNew();
                stream.Write(ping, 0, ping.Length);
                // Read exactly through the newline, leaving following session frames on the socket.
                StringBuilder line = new StringBuilder();
                int bytes = 0;
                while (watch.ElapsedMilliseconds < pingTimeoutMs)
                {
                    stream.ReadTimeout = Math.Max(1, pingTimeoutMs - (int)watch.ElapsedMilliseconds);
                    int value = stream.ReadByte();
                    if (value < 0) throw new IOException("服务端提前关闭连接");
                    if (++bytes > 4096) throw new IOException("响应超过探测上限");
                    if (value != '\n') { line.Append((char)value); continue; }
                    string reply = line.ToString().TrimEnd('\r');
                    line.Length = 0;
                    if (reply == "PONG")
                    {
                        result.RttMs = watch.Elapsed.TotalMilliseconds;
                        client.ReceiveTimeout = 0;
                        result.Connection = client;
                        client = null;
                        return result;
                    }
                    // Only preserve screen metadata; a probe must never inject unsolicited input.
                    if (reply.StartsWith("S ", StringComparison.Ordinal)) result.Greeting.Add(reply);
                }
                throw new TimeoutException("TypeBridge PONG 响应超时");
            }
            catch (Exception error)
            {
                AggregateException aggregate = error as AggregateException;
                if (aggregate != null) error = aggregate.GetBaseException();
                result.Error = (connected ? "TypeBridge 无有效回应：" : "连接失败：") + error.Message;
            }
            finally { if (client != null) client.Close(); }
            return result;
        }
        public void Dispose()
        {
            foreach (ProbeResult result in Results)
                if (result.Connection != null) { result.Connection.Close(); result.Connection = null; }
        }
    }

    internal sealed class HeartbeatSample
    {
        internal double QueueMs, RttMs;
        internal long Received;
        internal double UiMs { get { return HeartbeatClock.Milliseconds(Stopwatch.GetTimestamp() - Received); } }
    }
    internal sealed class HeartbeatClock
    {
        private readonly object gate = new object();
        private long queued, sent;
        internal static double Milliseconds(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }
        internal bool Begin()
        {
            lock (gate)
            {
                if (queued != 0) return false;
                queued = Stopwatch.GetTimestamp();
                return true;
            }
        }
        internal void Sending() { lock (gate) { if (queued != 0) sent = Stopwatch.GetTimestamp(); } }
        internal HeartbeatSample Received()
        {
            lock (gate)
            {
                if (sent == 0) return null;
                long now = Stopwatch.GetTimestamp();
                HeartbeatSample sample = new HeartbeatSample {
                    QueueMs = Milliseconds(sent - queued), RttMs = Milliseconds(now - sent), Received = now };
                queued = sent = 0;
                return sample;
            }
        }
        internal void Reset() { lock (gate) { queued = sent = 0; } }
    }
}
