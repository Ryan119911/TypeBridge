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

namespace TypeBridgeApp
{
    internal sealed partial class BridgeApplicationContext
    {
        // ---------- 剪贴板 ----------
        private readonly ClipboardWriteQueue remoteClipboardWrites = new ClipboardWriteQueue(Log.Write);

        private void PollClipboard()
        {
            if (disposed) return;
            remoteClipboardWrites.Retry(GetClipboardSequenceNumber());
            if (remoteClipboardWrites.Pending) return;
            if (stream == null || disposed)
                return;

            // 剪贴板没变就不必每 600ms 把整张位图重新编码成 PNG（4K 截图会明显卡顿）。
            uint seq = GetClipboardSequenceNumber();
            if (seq == lastClipboardSeq)
                return;

            string text;
            byte[] image;
            if (!TryReadClipboard(out text, out image)) return;
            // 读取失败时保留旧序号，下次轮询重试。远端写入在成功时记录其序号，
            // 不再无条件跳过“下一次变化”，避免把用户刚复制的新内容当成回声。
            if (seq != GetClipboardSequenceNumber()) return;
            lastClipboardSeq = seq;

            if (image != null)
            {
                string key = ImageKey(image, text);
                if (key == lastLocalImageKey)
                    return;
                lastLocalImageKey = key;
                lastLocalClip = text;
                Log.Write("clipboard image -> ubuntu (" + image.Length + " bytes, text "
                    + text.Length + " chars)");
                byte[] payload = image;
                string caption = text;
                System.Threading.ThreadPool.QueueUserWorkItem(
                    delegate { UploadClipboardImage(payload, caption); });
                return;
            }

            if (text == lastLocalClip && lastLocalImageKey == null)
                return;
            lastLocalClip = text;
            lastLocalImageKey = null;
            if (text.Length == 0)
                return;
            SendLine("C " + json.Serialize(text));
        }

        [DllImport("ole32.dll", PreserveSig = true)]
        private static extern int OleGetClipboard(out System.Runtime.InteropServices.ComTypes.IDataObject data);

        // WinForms Clipboard.GetDataObject retries a busy clipboard for ~1s.
        // This STA also runs the input hooks. Let the next timer tick retry.
        internal static bool TryReadClipboard(out string text, out byte[] image)
        {
            text = string.Empty;
            image = null;
            try
            {
                Application.OleRequired();
                System.Runtime.InteropServices.ComTypes.IDataObject source;
                if (OleGetClipboard(out source) != 0) return false;
                if (source != null) ReadClipboardData(source, out text, out image);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static void ReadClipboardData(System.Runtime.InteropServices.ComTypes.IDataObject source,
            out string text, out byte[] image)
        {
            // Use the same snapshot for text and images (e.g. Excel cells).
            IDataObject data = source as IDataObject ?? new DataObject(source);
            text = data.GetDataPresent(DataFormats.UnicodeText, false)
                ? data.GetData(DataFormats.UnicodeText, false) as string ?? string.Empty : string.Empty;
            image = ClipboardImageToPng(data);
        }

        /// <summary>优先取 CF_DIB/位图；有些程序只往剪贴板放注册格式 PNG。</summary>
        private static byte[] ClipboardImageToPng(IDataObject data)
        {
            try
            {
                using (Image image = data.GetDataPresent(DataFormats.Bitmap, true)
                    ? data.GetData(DataFormats.Bitmap, true) as Image : null)
                {
                    if (image != null)
                    {
                        using (MemoryStream buffer = new MemoryStream())
                        {
                            image.Save(buffer, System.Drawing.Imaging.ImageFormat.Png);
                            return buffer.ToArray();
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                if (data.GetDataPresent("PNG"))
                {
                    object value = data.GetData("PNG");
                    MemoryStream stream = value as MemoryStream;
                    if (stream != null)
                        return stream.ToArray();
                    byte[] raw = value as byte[];
                    if (raw != null)
                        return raw;
                }
            }
            catch
            {
            }
            return null;
        }

        private static string ImageKey(byte[] png, string text)
        {
            return Hash(png) + "#" + Hash(Encoding.UTF8.GetBytes(text ?? string.Empty));
        }

        private static string Hash(byte[] data)
        {
            using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] hash = md5.ComputeHash(data);
                StringBuilder text = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }

        /// <summary>
        /// 把剪贴板图片（以及可选的文本）按 CLIPIMG 协议推给 Ubuntu 的文件端口，不落盘。
        /// 报文：CLIPIMG &lt;图片字节数&gt; &lt;文本字节数&gt;\n + PNG + 文本。
        /// 文本放在后面，旧版守护进程只读图片部分也能正常工作。
        /// </summary>
        private void UploadClipboardImage(byte[] png, string text)
        {
            if (png == null || png.Length == 0)
                return;
            if (png.Length > MaxClipImageBytes)
            {
                Log.Write("clipboard image too large, skipped: " + png.Length + " bytes");
                return;
            }
            if (System.Threading.Interlocked.CompareExchange(ref imageSending, 1, 0) != 0)
                return;   // 上一张还在传，这张直接跳过，避免堆积

            byte[] caption = Encoding.UTF8.GetBytes(text ?? string.Empty);
            TcpClient socket = null;
            try
            {
                socket = new TcpClient();
                socket.NoDelay = true;
                string[] fileHosts = FileTargetHosts();
                string route = NetworkPath.Endpoint(fileHosts[0], filePort);
                lastFileRoute = route + "（图片发送中）";
                Log.Write("clipboard image route: " + route);
                if (!socket.ConnectAsync(fileHosts[0], filePort).Wait(4000))
                {
                    lastFileRoute = route + "（图片连接超时）";
                    Log.Write("clipboard image: 连不上 " + route);
                    return;
                }

                NetworkStream target = socket.GetStream();
                byte[] head = Encoding.UTF8.GetBytes("CLIPIMG " + png.Length + " " + caption.Length + "\n");
                target.Write(head, 0, head.Length);
                target.Write(png, 0, png.Length);
                if (caption.Length > 0)
                    target.Write(caption, 0, caption.Length);
                target.Flush();

                string reply = ReadReply(socket);
                lastFileRoute = route + (reply != null && reply.StartsWith("OK", StringComparison.Ordinal)
                    ? "（图片发送成功）" : "（图片发送失败）");
                Log.Write("clipboard image -> ubuntu: " + (reply ?? "(no reply)"));
            }
            catch (Exception ex)
            {
                lastFileRoute = lastFileRoute.Replace("（图片发送中）", "（图片发送失败）");
                Log.Write("clipboard image upload failed: " + ex.Message);
            }
            finally
            {
                if (socket != null)
                {
                    try { socket.Close(); }
                    catch { }
                }
                System.Threading.Interlocked.Exchange(ref imageSending, 0);
            }
        }

        private void ApplyRemoteClipboard(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            remoteClipboardWrites.Enqueue(delegate
            {
                DataObject payload = new DataObject();
                payload.SetData(DataFormats.UnicodeText, true, text);
                Clipboard.SetDataObject(payload, true, 0, 0);
                lastLocalClip = text;
                lastLocalImageKey = null;
                lastClipboardSeq = GetClipboardSequenceNumber();
                Log.Write("clipboard <- ubuntu text (" + text.Length + " chars)");
            }, GetClipboardSequenceNumber());
        }

        private void ApplyRemoteClipboardImage(byte[] png, string text)
        {
            if (png == null || png.Length == 0)
                return;
            remoteClipboardWrites.Enqueue(delegate
            {
                // DataObject 会持有 Bitmap 供剪贴板按需序列化，成功时不能 Dispose；
                // 但 SetDataObject 抛异常（剪贴板被别的程序占用很常见）时要释放，
                // 否则每失败一次就泄漏一个 GDI+ 句柄。
                Bitmap image = null;
                bool handedOff = false;
                try
                {
                    using (MemoryStream buffer = new MemoryStream(png))
                    using (Image loaded = Image.FromStream(buffer))
                        image = new Bitmap(loaded);

                    // 图 + 文一起放：粘到图片程序里是图，粘到输入框里是文本
                    DataObject payload = new DataObject();
                    payload.SetData(DataFormats.Bitmap, true, image);
                    if (!string.IsNullOrEmpty(text))
                        payload.SetData(DataFormats.UnicodeText, true, text);
                    Clipboard.SetDataObject(payload, true, 0, 0);
                    handedOff = true;
                }
                finally
                {
                    if (!handedOff && image != null)
                        image.Dispose();
                }

                lastLocalImageKey = ImageKey(png, text);
                lastLocalClip = text ?? string.Empty;
                lastClipboardSeq = GetClipboardSequenceNumber();
                Log.Write("clipboard <- ubuntu image (" + png.Length + " bytes, text "
                    + (text == null ? 0 : text.Length) + " chars)");
            }, GetClipboardSequenceNumber());
        }

    }
}
