using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace TypeBridgeApp
{
    internal static class ClipboardBusyChecks
    {
        [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr window);
        [DllImport("user32.dll")] private static extern bool CloseClipboard();

        internal static void Run()
        {
            if (Environment.GetEnvironmentVariable("TYPEBRIDGE_TEST_DESKTOP") != "1")
                throw new InvalidOperationException("Use the private desktop runner");
            string text;
            byte[] image;
            // Only a disposable GitHub-hosted Windows VM may receive test
            // clipboard contents. Never overwrite a developer's clipboard.
            bool hosted = Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") == "github-hosted"
                && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
            if (hosted)
                Clipboard.SetText("TypeBridge 恢复");
            // Never replace the user's clipboard. Hold it briefly without
            // emptying it, or exercise the existing lock on a restricted desktop.
            using (ManualResetEvent ready = new ManualResetEvent(false))
            using (ManualResetEvent done = new ManualResetEvent(false))
            {
                bool held = false;
                Thread owner = new Thread(delegate() {
                    held = OpenClipboard(IntPtr.Zero);
                    ready.Set();
                    try { done.WaitOne(); }
                    finally { if (held) CloseClipboard(); }
                });
                owner.Start();
                ready.WaitOne();
                try
                {
                    Application.OleRequired();
                    Stopwatch sw = Stopwatch.StartNew();
                    bool success = BridgeApplicationContext.TryReadClipboard(out text, out image);
                    sw.Stop();
                    if (hosted && !held) throw new Exception("Could not create clipboard contention on hosted runner");
                    if (held && success) throw new Exception("Busy clipboard marked as synchronized");
                    if (sw.ElapsedMilliseconds > 300) throw new Exception("Clipboard contention blocked input thread");
                    Console.WriteLine("PASS clipboard contention check in {0}ms", sw.ElapsedMilliseconds);
                }
                finally { done.Set(); owner.Join(); }
            }

            if (hosted)
            {
                if (!BridgeApplicationContext.TryReadClipboard(out text, out image) || text != "TypeBridge 恢复")
                    throw new Exception("Native clipboard read after release");
                using (Bitmap bitmap = new Bitmap(4, 3))
                {
                    DataObject combined = new DataObject();
                    combined.SetText("caption");
                    combined.SetImage(bitmap);
                    Clipboard.SetDataObject(combined, true);
                    if (!BridgeApplicationContext.TryReadClipboard(out text, out image)
                        || text != "caption" || image == null || image.Length == 0)
                        throw new Exception("Native combined clipboard read");
                }
                Console.WriteLine("PASS native clipboard unlock, Unicode and mixed bitmap reads on hosted runner");
            }
            DataObject data = new DataObject();
            data.SetData(DataFormats.UnicodeText, false, "中文 + text");
            BridgeApplicationContext.ReadClipboardData(data, out text, out image);
            if (text != "中文 + text" || image != null) throw new Exception("Text-only clipboard");
            using (Bitmap bitmap = new Bitmap(2, 3))
            {
                bitmap.SetPixel(1, 2, Color.Blue);
                data.SetData(DataFormats.Bitmap, true, bitmap);
                BridgeApplicationContext.ReadClipboardData(data, out text, out image);
                using (MemoryStream bytes = new MemoryStream(image))
                using (Bitmap copy = new Bitmap(bytes))
                    if (text != "中文 + text" || copy.GetPixel(1, 2).ToArgb() != Color.Blue.ToArgb())
                        throw new Exception("Combined text and bitmap");
            }
            data = new DataObject();
            data.SetData("PNG", false, new MemoryStream(image));
            byte[] png;
            BridgeApplicationContext.ReadClipboardData(data, out text, out png);
            if (text != "" || !System.Linq.Enumerable.SequenceEqual(image, png))
                throw new Exception("PNG-only clipboard");
            Console.WriteLine("PASS Unicode, mixed text and bitmap, and registered PNG format");
        }
    }
}
