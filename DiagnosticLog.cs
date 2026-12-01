using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace TypeBridgeApp
{
    // Disk work never runs in input callbacks. A memory copy survives unwritable storage.
    internal sealed class DiagnosticLog : IDisposable
    {
        private sealed class Entry { internal long Id; internal string Text; }
        private readonly object gate = new object(), diskGate = new object();
        private readonly Queue<Entry> pending = new Queue<Entry>();
        private readonly Queue<string> recent = new Queue<string>();
        private readonly string[] directories;
        private readonly int maxBytes;
        private readonly Thread worker;
        private bool stopping;
        private long enqueued, completed, dropped;
        private string directory = string.Empty, lastError = string.Empty;
        internal string DirectoryPath { get { lock (gate) return directory; } }
        internal string LastError { get { lock (gate) return lastError; } }
        internal long Dropped { get { lock (gate) return dropped; } }

        internal DiagnosticLog(string primary, string fallback, int limit)
        {
            directories = new string[] { primary, fallback };
            maxBytes = limit;
            worker = new Thread(WriterLoop) { IsBackground = true, Name = "TypeBridge-Log" };
            worker.Start();
        }
        internal void Write(string message)
        {
            string text = message ?? string.Empty;
            if (text.Length > 8192) text = text.Substring(0, 8192) + " [truncated]";
            text = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz") + "  " + text;
            lock (gate)
            {
                if (stopping) return;
                while (pending.Count >= 1024) { pending.Dequeue(); dropped++; }
                while (recent.Count >= 1024) recent.Dequeue();
                recent.Enqueue(text);
                pending.Enqueue(new Entry { Id = ++enqueued, Text = text });
                Monitor.PulseAll(gate);
            }
        }
        internal bool Flush(int timeoutMs)
        {
            Stopwatch watch = Stopwatch.StartNew();
            lock (gate)
            {
                long target = enqueued;
                while (completed < target)
                {
                    int remaining = timeoutMs - (int)watch.ElapsedMilliseconds;
                    if (remaining <= 0) return false;
                    Monitor.Wait(gate, remaining);
                }
                return true;
            }
        }
        internal string MemorySnapshot()
        {
            lock (gate) return string.Join(Environment.NewLine, recent.ToArray());
        }
        internal Dictionary<string, string> SnapshotFiles()
        {
            Dictionary<string, string> files = new Dictionary<string, string>();
            lock (diskGate)
            {
                string folder = DirectoryPath;
                if (folder.Length == 0) return files;
                for (int i = 3; i >= 0; i--)
                {
                    string name = "typebridge.log" + (i == 0 ? string.Empty : "." + i);
                    string path = Path.Combine(folder, name);
                    try { if (File.Exists(path)) files[name] = File.ReadAllText(path, Encoding.UTF8); }
                    catch (Exception error) { files[name + ".error.txt"] = error.Message; }
                }
            }
            return files;
        }
        private void WriterLoop()
        {
            while (true)
            {
                Entry entry;
                lock (gate)
                {
                    while (pending.Count == 0 && !stopping) Monitor.Wait(gate);
                    if (pending.Count == 0) return;
                    entry = pending.Dequeue();
                }
                lock (diskGate)
                {
                    foreach (string folder in directories)
                    {
                        try
                        {
                            Directory.CreateDirectory(folder);
                            string path = Path.Combine(folder, "typebridge.log");
                            if (File.Exists(path) && new FileInfo(path).Length >= maxBytes)
                            {
                                for (int i = 3; i > 0; i--)
                                {
                                    string older = path + "." + i;
                                    string newer = i == 1 ? path : path + "." + (i - 1);
                                    if (File.Exists(older)) File.Delete(older);
                                    if (File.Exists(newer)) File.Move(newer, older);
                                }
                            }
                            File.AppendAllText(path, entry.Text + Environment.NewLine, new UTF8Encoding(false));
                            lock (gate) { directory = folder; }
                            break;
                        }
                        catch (Exception error) { lock (gate) lastError = error.GetType().Name + ": " + error.Message; }
                    }
                }
                lock (gate) { completed = entry.Id; Monitor.PulseAll(gate); }
            }
        }
        public void Dispose()
        {
            lock (gate) { stopping = true; Monitor.PulseAll(gate); }
            worker.Join(3000);
        }
    }
}
