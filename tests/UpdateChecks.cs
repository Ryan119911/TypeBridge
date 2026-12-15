using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace TypeBridgeApp
{
    internal static class UpdateChecks
    {
        private static string Payload(string tag)
        {
            return "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":false,\"html_url\":\"file:///untrusted\"}";
        }

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("Update: " + name);
        }

        internal static void Run()
        {
            UpdateCheckState state = new UpdateCheckState();
            Check(state.TryStart(false), "start automatic check");
            Check(!state.TryStart(true), "manual click shares automatic request");
            Check(!state.TryStart(false), "timer does not overwrite manual request");
            Check(state.Finish(), "show manual result even when automatic check started first");
            Check(state.TryStart(false) && !state.Finish(), "next automatic check is silent");
            Check(state.TryStart(true) && state.Finish(), "manual retry shows result");
            Check(ReleaseUpdate.Parse(Payload("v3.10.0"), "3.9.0.0").IsNewer, "numeric minor comparison");
            Check(!ReleaseUpdate.Parse(Payload("v3.9.0"), "3.9.0.0").IsNewer, "equal assembly version");
            Check(!ReleaseUpdate.Parse(Payload("v3.9.0.0"), "3.9.0").IsNewer, "equal three-part version");
            Check(!ReleaseUpdate.Parse(Payload("v3.8.7"), "3.9.0.0").IsNewer, "no downgrade");
            Check(ReleaseUpdate.Parse(Payload("v3.10.0"), "3.9.0").PageUrl ==
                "https://github.com/Ryan119911/TypeBridge/releases/tag/v3.10.0", "official download link");
            foreach (string payload in new string[] { "{}", "[]", "null", "broken",
                Payload("v3.10.0-rc1"), Payload("v3.10"), Payload("v3.999999999999.0"),
                Payload("v3.10.0").Replace("\"draft\":false", "\"draft\":true"),
                Payload("v3.10.0").Replace("\"prerelease\":false", "\"prerelease\":true") })
            {
                bool rejected = false;
                try { ReleaseUpdate.Parse(payload, "3.9.0.0"); }
                catch (Exception) { rejected = true; }
                Check(rejected, "invalid response rejected: " + payload);
            }
            HttpTest(200, 0, false);
            HttpTest(403, 0, true);
            HttpTest(200, 600, true);
            Console.WriteLine("PASS update version, malformed release, official link, real HTTP and timeout checks");
        }

        private static void HttpTest(int status, int delay, bool shouldFail)
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Exception serverError = null;
            Thread server = new Thread(delegate()
            {
                try
                {
                    using (TcpClient client = listener.AcceptTcpClient())
                    {
                        client.ReceiveTimeout = 2000;
                        using (NetworkStream stream = client.GetStream())
                        {
                            StreamReader reader = new StreamReader(stream);
                            string headers = "", line;
                            while (!string.IsNullOrEmpty(line = reader.ReadLine())) headers += line + "\n";
                            Check(headers.Contains("User-Agent: TypeBridge/3.9.0"), "User-Agent");
                            Thread.Sleep(delay);
                            byte[] body = Encoding.UTF8.GetBytes(Payload("v3.10.0"));
                            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + " Test\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                            stream.Write(head, 0, head.Length);
                            stream.Write(body, 0, body.Length);
                        }
                    }
                }
                catch (IOException) { if (delay == 0) serverError = new Exception("HTTP server IO failure"); }
                catch (Exception error) { serverError = error; }
            }) { IsBackground = true };
            server.Start();
            bool failed = false;
            try
            {
                ReleaseUpdate result = ReleaseUpdate.Fetch("http://127.0.0.1:" + port + "/latest", "3.9.0", delay > 0 ? 100 : 2000);
                Check(result.IsNewer, "HTTP response parsed");
            }
            catch (WebException) { failed = true; }
            finally
            {
                listener.Stop();
                Check(server.Join(3000), "HTTP worker stops");
            }
            if (serverError != null) throw serverError;
            Check(failed == shouldFail, "HTTP status/timeout");
        }
    }
}
