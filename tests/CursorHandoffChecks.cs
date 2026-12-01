using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;

namespace TypeBridgeApp
{
    // Exercise real entry, recenter, tracking, callback and sender flush with
    // source samples that were already queued when ownership changed.
    internal static class CursorHandoffChecks
    {
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Set(object target, string name, object value)
        { target.GetType().GetField(name, Private).SetValue(target, value); }
        private static object Get(object target, string name)
        { return target.GetType().GetField(name, Private).GetValue(target); }
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
        [StructLayout(LayoutKind.Sequential)]
        private struct MouseData { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
        private static void Move(GlobalMouseHook hook, Point point, int tick)
        {
            MouseData data = new MouseData { X = point.X, Y = point.Y, Time = unchecked((uint)tick) };
            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(data));
            try
            {
                Marshal.StructureToPtr(data, memory, false);
                typeof(GlobalMouseHook).GetMethod("MouseCallback", Private).Invoke(hook, new object[] { 0, (IntPtr)0x200, memory });
            }
            finally { Marshal.FreeHGlobal(memory); }
        }
        private static void Check(bool condition, string message)
        { if (!condition) throw new Exception(message); }
        private static void Flush(GlobalMouseHook hook)
        { typeof(GlobalMouseHook).GetMethod("Flush", Private).Invoke(hook, new object[] { false }); }

        internal static void Run()
        {
            if (Environment.GetEnvironmentVariable("TYPEBRIDGE_TEST_DESKTOP") != "1")
                throw new InvalidOperationException("Use the private desktop runner with --handoff-runtime");
            SetProcessDPIAware();
            int failures = 0, cases = 0;
            Rectangle[] locals = { new Rectangle(0, 0, 2560, 1440), new Rectangle(2560, 967, 2560, 1600),
                new Rectangle(-2560, -980, 2560, 1440) };
            foreach (Rectangle local in locals)
            foreach (string side in new string[] { "right", "left", "top", "bottom" })
            foreach (bool rawEntry in new bool[] { false, true })
            foreach (bool acknowledgement in new bool[] { false, true })
            {
                try { Entry(local, side, rawEntry, acknowledgement); cases++; }
                catch (Exception error) { failures++; Console.WriteLine("FAIL " + side + " " + local + ": " + error.Message); }
            }
            Check(failures == 0, failures + " cursor handoff regressions");
            Console.WriteLine("PASS " + cases + " handoffs: four directions, primary/secondary/negative coordinates, hook/raw entry, queued motion and missing warp callbacks");
            TimestampWrap();
        }

        private static void Entry(Rectangle local, string side, bool rawEntry, bool acknowledgement)
        {
            using (GlobalMouseHook hook = new GlobalMouseHook())
            {
                try
                {
                    Size size = new Size(1920, 1080);
                    hook.Layout = new ScreenLayout(new Rectangle[] { local }, new Rectangle(ScreenLayout.LegacyPosition(local, size, side), size));
                    hook.RemoteWidth = size.Width; hook.RemoteHeight = size.Height;
                    Set(hook, "hook", (IntPtr)1); Set(hook, "connected", true); hook.Watching = true;
                    hook.PlaceCapturedCursor = delegate { return true; };
                    ScreenPortal portal = hook.Layout.Portals[0];
                    int dx = side == "right" ? 1 : side == "left" ? -1 : 0;
                    int dy = side == "bottom" ? 1 : side == "top" ? -1 : 0;
                    Point edge = portal.Vertical ? new Point(side == "right" ? local.Right - 1 : local.Left, (portal.Start + portal.End) / 2)
                        : new Point((portal.Start + portal.End) / 2, side == "bottom" ? local.Bottom - 1 : local.Top);
                    Point target = Point.Empty;
                    int entries = 0, sentX = 0, sentY = 0, returns = 0;
                    hook.Moved += delegate(object sender, BridgeMouseMoveEventArgs e) { sentX += e.Dx; sentY += e.Dy; };
                    hook.EdgeReturned += delegate { returns++; };
                    hook.EdgeEntered += delegate
                    {
                        entries++;
                        target = hook.EntryPortal.ToRemote(hook.EntryPoint, 48);
                        hook.ResetAnchor(); hook.Enabled = true; hook.Watching = false;
                        hook.BeginTracking(target.X, target.Y);
                    };
                    if (rawEntry) hook.ObserveRawMotion(edge, dx, dy, false);
                    else
                    {
                        Move(hook, new Point(edge.X - dx, edge.Y - dy), Environment.TickCount);
                        Move(hook, edge, Environment.TickCount);
                    }
                    Check(entries == 1 && new Point(hook.VirtualX, hook.VirtualY) == target, "entry must preserve its mapped edge point");
                    int cutoff = (int)Get(hook, "captureStartedTick");
                    // Include the same timestamp as the warp and multiple old samples.
                    for (int i = -2; i <= 0; i++) Move(hook, edge, unchecked(cutoff + i));
                    Flush(hook);
                    Check(sentX == 0 && sentY == 0 && new Point(hook.VirtualX, hook.VirtualY) == target,
                        "queued source input jumped from " + target + " to " + new Point(hook.VirtualX, hook.VirtualY));
                    Point anchor = new Point((int)Get(hook, "anchorX"), (int)Get(hook, "anchorY"));
                    if (acknowledgement) Move(hook, anchor, unchecked(cutoff + 1));
                    Move(hook, new Point(anchor.X + dx * 2, anchor.Y + dy * 2), unchecked(cutoff + 2));
                    Flush(hook);
                    Check(hook.VirtualX == target.X + dx * 2 && hook.VirtualY == target.Y + dy * 2
                        && sentX == dx * 2 && sentY == dy * 2, "first genuine 2px movement must be forwarded exactly once");
                    Move(hook, new Point(anchor.X + dx * 200, anchor.Y + dy * 200), unchecked(cutoff + 3));
                    Flush(hook);
                    Check(sentX == dx * 202 && sentY == dy * 202, "fast genuine movement must not be mistaken for stale coordinates");
                    Set(hook, "trackingStartedTick", unchecked(Environment.TickCount - 350));
                    Move(hook, new Point(anchor.X - dx * 400, anchor.Y - dy * 400), unchecked(cutoff + 4));
                    Check(returns == 1 && hook.ReturnPortal == portal, "normal return through the same portal must still work");
                }
                finally { Set(hook, "hook", IntPtr.Zero); hook.Enabled = false; }
            }
        }

        private static void TimestampWrap()
        {
            using (GlobalMouseHook hook = new GlobalMouseHook())
            {
                try
                {
                    Set(hook, "hook", (IntPtr)1); Set(hook, "connected", true); Set(hook, "enabled", true);
                    hook.PlaceCapturedCursor = delegate { return true; };
                    hook.ResetAnchor(); hook.BeginTracking(48, 500);
                    Set(hook, "captureStartedTick", int.MaxValue);
                    Point anchor = new Point((int)Get(hook, "anchorX"), (int)Get(hook, "anchorY"));
                    Move(hook, new Point(anchor.X + 1200, anchor.Y), int.MaxValue);
                    Move(hook, new Point(anchor.X + 1, anchor.Y), int.MinValue);
                    Check(hook.VirtualX == 49, "tick wrap must preserve the first real pixel without forwarding old motion");
                    hook.RestoreCursor();
                    Check(!(bool)Get(hook, "discardPreCaptureMotion"), "return must clear the capture timestamp guard");
                    hook.PlaceCapturedCursor = delegate { return false; };
                    hook.ResetAnchor();
                    Check(!(bool)Get(hook, "discardPreCaptureMotion"), "failed native placement must not leave a waiting guard");
                    Console.WriteLine("PASS capture timestamp wrap, restoration and failed recenter cleanup");
                }
                finally { Set(hook, "hook", IntPtr.Zero); Set(hook, "enabled", false); }
            }
        }
    }
}
