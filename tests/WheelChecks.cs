using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TypeBridgeApp
{
    internal static class WheelChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern IntPtr SetActiveWindow(IntPtr window);
        private static void Check(bool ok, string message)
        { if (!ok) throw new Exception(message); }

        private static bool Wheel(GlobalMouseHook hook, int message, int delta)
        {
            IntPtr data = Marshal.AllocHGlobal(32);
            try
            {
                Marshal.Copy(new byte[32], 0, data, 32);
                Marshal.WriteInt32(data, 8, delta << 16);
                return (IntPtr)typeof(GlobalMouseHook).GetMethod("MouseCallback", Private)
                    .Invoke(hook, new object[] { 0, (IntPtr)message, data }) != IntPtr.Zero;
            }
            finally { Marshal.FreeHGlobal(data); }
        }

        internal static void Run()
        {
            Check(Environment.GetEnvironmentVariable("TYPEBRIDGE_TEST_DESKTOP") == "1", "Use private desktop");
            using (Form game = new Form())
            using (GlobalMouseHook hook = new GlobalMouseHook())
            {
                game.Text = "金铲铲之战";
                game.Show();
                SetActiveWindow(game.Handle);
                Application.DoEvents();
                Check(GetActiveWindow() == game.Handle, "test requires game in foreground");
                hook.Install();
                hook.Connected = true;
                // A private desktop isn't the system input desktop. Route only
                // the foreground APIs to its own active native window.
                hook.GameFocus.Foreground = GetActiveWindow;
                hook.GameFocus.Activate = delegate(IntPtr window) {
                    SetActiveWindow(window);
                    return GetActiveWindow() == window;
                };
                hook.GameFocus.ProcessName = delegate(IntPtr window) { return window == game.Handle ? "jkchess_hd" : ""; };
                hook.KeyboardRemote = true;
                hook.PlaceCapturedCursor = delegate { return true; };
                string remote = "";
                hook.Wheel += delegate(object sender, BridgeMouseWheelEventArgs e) { remote += e.Direction + " "; };
                hook.ResetAnchor();
                hook.Enabled = true;
                Application.DoEvents();
                bool swallowed = Wheel(hook, 0x20A, 120);
                Check(swallowed && remote == "up ", "vertical wheel must reach remote exactly once");
                IntPtr parked = GetActiveWindow();
                Form sink = Form.FromHandle(parked) as Form;
                Check(parked != game.Handle && sink != null && !sink.ShowInTaskbar,
                    "game still owns foreground input while wheel forwarded");
                using (ToastForm toast = new ToastForm())
                {
                    toast.ShowMessage("TypeBridge", "键盘 + 鼠标 → Ubuntu");
                    Check(GetActiveWindow() == parked, "switch toast stole focus");
                }
                Check(Wheel(hook, 0x20A, -120) && Wheel(hook, 0x20E, 120) && Wheel(hook, 0x20E, -120)
                    && remote == "up down right left ", "vertical and horizontal directions must be forwarded once");
                hook.Wheel += delegate { throw new InvalidOperationException(); };
                Check(Wheel(hook, 0x20A, 120) && remote == "up down right left up ", "handler failure leaked a wheel");
                hook.Connected = true;
                Check(GetActiveWindow() == parked, "status refresh moved focus");
                hook.Enabled = false;
                hook.RestoreCursor();
                Check(GetActiveWindow() == game.Handle && sink.IsDisposed, "game focus not restored");
                Check(!Wheel(hook, 0x20A, 120) && remote == "up down right left up ", "local wheel swallowed after return");
                Console.WriteLine("PASS game deactivated, four wheel directions swallowed and forwarded once, local wheel restored");

                hook.KeyboardRemote = false;
                hook.Enabled = true;
                Check(GetActiveWindow() == game.Handle, "mouse-only switch stole local keyboard focus");
                hook.KeyboardRemote = true;
                Check(GetActiveWindow() != game.Handle, "second input switch did not park focus");
                hook.Connected = false;
                Check(GetActiveWindow() == game.Handle, "disconnect did not restore game");
                hook.Connected = true;
                Check(GetActiveWindow() != game.Handle, "reconnect failed to park focus");
                using (Form other = new Form())
                {
                    other.Show();
                    SetActiveWindow(other.Handle);
                    hook.KeyboardRemote = false;
                    Check(GetActiveWindow() == other.Handle, "return stole another application's focus");
                    hook.KeyboardRemote = true;
                    Check(GetActiveWindow() == other.Handle, "non-game window lost focus");
                    hook.Enabled = false;
                }
                SetActiveWindow(game.Handle);
                hook.GameFocus.Foreground = delegate { return game.Handle; };
                hook.GameFocus.Activate = delegate { SetActiveWindow(game.Handle); return false; };
                hook.Enabled = true;
                Check(GetActiveWindow() == game.Handle, "failed to simulate foreground denial");
                Check(Wheel(hook, 0x20A, -120), "focus denial broke normal interception");
                hook.Enabled = false;
                Check(Application.OpenForms.Count == 1, "focus window leaked");
                Console.WriteLine("PASS split control, disconnect, reconnect, other windows and focus denial");
            }
        }
    }
}
