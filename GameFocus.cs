using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TypeBridgeApp
{
    // Swallowing WM_MOUSEWHEEL does not change who owns foreground input.
    // Keep the game visible and put a small tool window at the parked cursor.
    internal sealed class GameFocus
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);

        internal Func<IntPtr> Foreground = GetForegroundWindow;
        internal Func<IntPtr, bool> Activate = SetForegroundWindow;
        internal Func<IntPtr, string> ProcessName = WindowProcessName;

        private bool capturing;
        private IntPtr previous;
        private Form sink;

        private static string WindowProcessName(IntPtr window)
        {
            uint pid;
            if (GetWindowThreadProcessId(window, out pid) == 0) return "";
            using (Process process = Process.GetProcessById((int)pid))
                return process.ProcessName;
        }

        private bool IsGame(IntPtr window)
        {
            return window != IntPtr.Zero &&
                string.Equals(ProcessName(window), "jkchess_hd", StringComparison.OrdinalIgnoreCase);
        }

        internal void Update(bool remote, int x, int y)
        {
            if (remote == capturing) return;
            capturing = remote;
            try
            {
                if (!remote)
                {
                    if (sink != null && !sink.IsDisposed && IsGame(previous) && Foreground() == sink.Handle)
                        Activate(previous);
                    return;
                }
                IntPtr window = Foreground();
                if (!IsGame(window) || Foreground() != window) return;
                previous = window;
                sink = new FocusWindow();
                sink.Bounds = new Rectangle(x - 4, y - 4, 9, 9);
                sink.Show();
                bool parked = Foreground() == sink.Handle || Activate(sink.Handle);
                Log.Write(parked ? "game focus parked" : "game focus change declined");
            }
            catch (Exception error)
            {
                // The foreground process may have exited during handoff.
                Log.Write("game focus unavailable: " + error.GetType().Name);
            }
            finally
            {
                if (!remote && sink != null)
                {
                    sink.Dispose();
                    sink = null;
                    previous = IntPtr.Zero;
                }
            }
        }

        private sealed class FocusWindow : Form
        {
            internal FocusWindow()
            {
                ShowInTaskbar = false;
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                Opacity = 0.01;
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams options = base.CreateParams;
                    options.ExStyle |= 0x80; // WS_EX_TOOLWINDOW: keep out of Alt+Tab.
                    return options;
                }
            }
        }
    }
}
