using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TypeBridgeApp
{
    internal static class ScreenLayoutChecks
    {
        private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly Rectangle MainScreen = new Rectangle(0, 0, 2560, 1440);
        private static readonly Rectangle Wireless = new Rectangle(2560, 980, 2560, 1600);
        private static ScreenLayout ThreeScreens()
        { return new ScreenLayout(new Rectangle[] { MainScreen, Wireless }, new Rectangle(2560, -100, 1920, 1080)); }
        private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        private static void Set(object target, string name, object value)
        { target.GetType().GetField(name, Private).SetValue(target, value); }
        private static object Get(object target, string name)
        { return target.GetType().GetField(name, Private).GetValue(target); }

        internal static void Geometry()
        {
            ScreenLayout layout = ThreeScreens();
            Check(layout.Portals.Length == 2, "three screens need two shared segments with Ubuntu");
            Check(layout.FindLocal(new Point(2559, 1200), 0) == null, "primary lower right must reach wireless locally");
            Check(layout.FindLocal(new Point(3000, 1200), 0) == null, "wireless interior must remain local");
            Check(layout.FindLocal(new Point(5119, 1300), 0) == null, "wireless outer right has no Ubuntu neighbor");
            Check(layout.FindLocal(new Point(2559, 979), 0).Side == "right", "primary upper right reaches Ubuntu");
            Check(layout.FindLocal(new Point(3000, 980), 0).Side == "top", "wireless top reaches Ubuntu");
            Check(layout.FindLocal(new Point(4800, 980), 0) == null, "non-overlapping wireless top stays local");
            Check(layout.FindRemoteExit(-1, 500).Local == MainScreen, "Ubuntu left returns to primary");
            Check(layout.FindRemoteExit(500, 1080).Local == Wireless, "Ubuntu bottom returns to wireless");
            Check(layout.FindRemoteExit(-1, 0) == null, "Ubuntu left unshared section must not return");
            Point crossing;
            Check(layout.FindLocalMotion(new Point(2400, 400), 2000, 0, out crossing).Local == MainScreen
                && crossing == new Point(2559, 400), "fast remote motion crosses the actual primary portal before overshooting");
            Check(layout.FindLocalMotion(new Point(2400, 1200), 500, 0, out crossing) == null,
                "remote movement between local monitors does not return Ubuntu");
            Check(layout.FindLocalMotion(new Point(3000, 1100), 0, -500, out crossing).Local == Wireless,
                "fast remote movement out of wireless top returns Ubuntu");
            Check(ScreenLayout.NearestLocalPoint(layout.Locals, new Point(2600, 500)) == new Point(2559, 500),
                "programmatic warp targets must be real monitor pixels");
            ScreenPortal top = layout.FindLocal(new Point(3000, 980), 0);
            Point remote = top.ToRemote(new Point(3000, 980), 48);
            Check(remote.X == 440 && remote.Y == 1031, "wireless entry preserves horizontal position");
            Point local = top.ToLocal(new Point(440, 1080), 40);
            Check(local == new Point(3000, 1020), "return lands inside wireless without falling into a desktop gap");
            ScreenPortal right = layout.FindLocal(new Point(2559, 400), 0);
            Check(right.ToRemote(new Point(2559, 400), 48) == new Point(48, 500), "primary entry includes vertical offset");
            foreach (ScreenPortal portal in layout.Portals)
                Check(layout.FindRemoteEntry(portal.RemoteSide, portal.NormalizedStart) == portal, "wire protocol selects correct portal");
            Check(layout.FindRemoteEntry("left", 0) == null, "unshared Ubuntu upper-left is rejected");
            Check(new ScreenLayout(new Rectangle[] { MainScreen }, new Rectangle(2560, 1440, 1920, 1080)).Portals.Length == 0,
                "corner contact is not a shared segment");
            Check(new ScreenLayout(new Rectangle[] { MainScreen }, new Rectangle(2000, 0, 1920, 1080)).Portals.Length == 0,
                "overlapping layouts cannot switch");
            Point snapped = ScreenLayout.Snap(new Rectangle[] { MainScreen, Wireless }, new Size(1920, 1080), new Point(2560, 0));
            Check(snapped == new Point(2560, -100), "right-upper Ubuntu snaps above lower-right wireless");
            Point parsed;
            Check(ScreenLayout.TryPosition("-1920,-100", out parsed) && parsed == new Point(-1920, -100), "negative coordinates persist");
            Check(!ScreenLayout.TryPosition("2147483647,0", out parsed), "extreme configuration is rejected");
            Rectangle shifted = new Rectangle(-2560, -980, 2560, 1440);
            foreach (string side in new string[] { "left", "right", "top", "bottom" })
            {
                Point pos = ScreenLayout.LegacyPosition(shifted, new Size(1920, 1080), side);
                ScreenLayout single = new ScreenLayout(new Rectangle[] { shifted }, new Rectangle(pos, new Size(1920, 1080)));
                Check(single.Portals.Length == 1 && single.PrimarySide == side, "single screen and negative origin: " + side);
                ScreenPortal portal = single.Portals[0];
                for (int along = portal.Start; along < portal.End; along += 97)
                {
                    Point p = portal.Vertical ? new Point(side == "left" ? shifted.Left : shifted.Right - 1, along)
                        : new Point(along, side == "top" ? shifted.Top : shifted.Bottom - 1);
                    Check(single.FindLocal(p, 0) == portal, "shared edge detected " + side);
                    Check(shifted.Contains(portal.ToLocal(portal.ToRemote(p, 48), 40)), "round trip stays inside screen " + side);
                }
            }
            ScreenLayout unplugged = new ScreenLayout(new Rectangle[] { MainScreen }, layout.Remote);
            Check(unplugged.FindLocal(new Point(3000, 980), 0) == null && unplugged.Portals.Length == 1,
                "disconnected wireless screen loses its portal");
            Console.WriteLine("PASS monitor geometry, partial seams, four directions, negative coordinates, snap, mapping and unplug");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseData { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
        private static void Move(GlobalMouseHook hook, Point point)
        {
            MouseData data = new MouseData { X = point.X, Y = point.Y };
            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf(data));
            try
            {
                Marshal.StructureToPtr(data, memory, false);
                typeof(GlobalMouseHook).GetMethod("MouseCallback", Private).Invoke(hook, new object[] { 0, (IntPtr)0x200, memory });
            }
            finally { Marshal.FreeHGlobal(memory); }
        }
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
        internal static void SlowEntry()
        {
            if (Environment.GetEnvironmentVariable("TYPEBRIDGE_TEST_DESKTOP") != "1") throw new Exception("Use private desktop runner");
            int failures = 0;
            foreach (bool returning in new bool[] { false, true })
            {
                using (GlobalMouseHook hook = new GlobalMouseHook())
                {
                    try
                    {
                        hook.Layout = ThreeScreens();
                        Set(hook, "hook", (IntPtr)1); Set(hook, "connected", true);
                        hook.Watching = true;
                        int entered = 0;
                        hook.EdgeEntered += delegate { entered++; };
                        if (returning)
                        {
                            Set(hook, "edgeCooldownUntil", unchecked(Environment.TickCount + 1000));
                        }
                        // The pointer is returned 40 px inside the wireless screen.
                        // Replay small steps, followed by the clipped position at its top edge.
                        for (int y = 1020; y >= 980; y--) Move(hook, new Point(3000, y));
                        if (returning)
                        {
                            Check(entered == 0, "return cooldown must block entry");
                            Set(hook, "edgeCooldownUntil", unchecked(Environment.TickCount - 1));
                            for (int i = 0; i < 5; i++) Push(hook, new Point(3000, 980), 0, -1);
                        }
                        Check(entered == 1, "wireless slow entry" + (returning ? " after return cooldown" : "")
                            + " must enter once, actual=" + entered);
                        Console.WriteLine("PASS wireless slow entry" + (returning ? " after return cooldown" : ""));
                    }
                    catch (Exception error) { failures++; Console.WriteLine("FAIL " + error.Message); }
                    finally { Set(hook, "hook", IntPtr.Zero); }
                }
            }
            using (GlobalMouseHook hook = new GlobalMouseHook())
            {
                try
                {
                    hook.Layout = ThreeScreens();
                    Set(hook, "hook", (IntPtr)1); Set(hook, "connected", true); hook.Watching = true;
                    int entered = 0;
                    hook.EdgeEntered += delegate { entered++; };
                    Move(hook, new Point(2500, 980)); Move(hook, new Point(2560, 980)); Move(hook, new Point(3000, 980));
                    Check(entered == 0, "parallel local crossing must not enter Ubuntu");
                    Push(hook, new Point(3000, 980), 0, -1);
                    Check(entered == 1, "one-unit outward push with a clipped cursor must enter Ubuntu, actual=" + entered);
                    Console.WriteLine("PASS wireless clipped cursor outward push after parallel crossing");
                }
                catch (Exception error) { failures++; Console.WriteLine("FAIL " + error.Message); }
                finally { Set(hook, "hook", IntPtr.Zero); }
            }
            if (failures != 0) throw new Exception(failures + " slow edge regressions");
        }

        private static void Push(GlobalMouseHook hook, Point point, int dx, int dy)
        {
            Move(hook, point);
            hook.ObserveRawMotion(point, dx, dy, false);
        }

        internal static void Runtime()
        {
            if (Environment.GetEnvironmentVariable("TYPEBRIDGE_TEST_DESKTOP") != "1") throw new Exception("Use private desktop runner");
            SetProcessDPIAware();
            Geometry();
            SlowEntry();
            RawEntryGuards();
            CursorHandoffChecks.Run();
            using (GlobalMouseHook hook = new GlobalMouseHook())
            {
                try
                {
                    hook.Layout = ThreeScreens();
                    hook.RemoteWidth = 1920; hook.RemoteHeight = 1080;
                    Set(hook, "hook", (IntPtr)1); Set(hook, "connected", true);
                    hook.Watching = true;
                    int entered = 0, returned = 0;
                    hook.EdgeEntered += delegate { entered++; };
                    hook.EdgeReturned += delegate { returned++; };
                    Move(hook, new Point(2559, 1200)); Move(hook, new Point(2650, 1200));
                    Check(entered == 0, "actual callback must allow primary-to-wireless movement");
                    Move(hook, new Point(2500, 980)); Move(hook, new Point(2560, 980)); Move(hook, new Point(2700, 980));
                    Check(entered == 0, "moving horizontally onto wireless top row must stay local");
                    Move(hook, new Point(2500, 400));
                    Move(hook, new Point(2559, 400));
                    Check(entered == 1 && hook.EntryPortal.Local == MainScreen, "actual callback enters Ubuntu at primary upper right");
                    Move(hook, new Point(3000, 1100)); Move(hook, new Point(3000, 980));
                    Check(entered == 2 && hook.EntryPortal.Local == Wireless, "actual callback enters Ubuntu at wireless top");
                    Set(hook, "enabled", true);
                    hook.BeginTracking(440, 1075);
                    Set(hook, "trackingStartedTick", unchecked(Environment.TickCount - 500));
                    Move(hook, new Point((int)Get(hook, "anchorX"), (int)Get(hook, "anchorY") + 20));
                    Check(returned == 1 && hook.ReturnPortal.Local == Wireless, "actual callback returns through Ubuntu bottom to wireless");
                    hook.BeginTracking(5, 500);
                    Set(hook, "trackingStartedTick", unchecked(Environment.TickCount - 500));
                    Move(hook, new Point((int)Get(hook, "anchorX") - 20, (int)Get(hook, "anchorY")));
                    Check(returned == 2 && hook.ReturnPortal.Local == MainScreen, "actual callback returns through Ubuntu left to primary");
                }
                finally { Set(hook, "hook", IntPtr.Zero); Set(hook, "enabled", false); }
            }
            Console.WriteLine("PASS real mouse callbacks for all three screen routes");
            Settings();
        }

        private static void RawEntryGuards()
        {
            Rectangle local = new Rectangle(-2560, -980, 2560, 1440);
            foreach (string side in new string[] { "left", "right", "top", "bottom" })
            {
                using (GlobalMouseHook hook = new GlobalMouseHook())
                {
                    try
                    {
                        Size size = new Size(1920, 1080);
                        hook.Layout = new ScreenLayout(new Rectangle[] { local }, new Rectangle(ScreenLayout.LegacyPosition(local, size, side), size));
                        Set(hook, "hook", (IntPtr)1); Set(hook, "connected", true); hook.Watching = true;
                        ScreenPortal portal = hook.Layout.Portals[0];
                        Point edge = portal.Vertical ? new Point(side == "left" ? local.Left : local.Right - 1, (portal.Start + portal.End) / 2)
                            : new Point((portal.Start + portal.End) / 2, side == "top" ? local.Top : local.Bottom - 1);
                        int dx = side == "left" ? -1 : side == "right" ? 1 : 0;
                        int dy = side == "top" ? -1 : side == "bottom" ? 1 : 0;
                        int entries = 0;
                        hook.EdgeEntered += delegate { entries++; };
                        hook.ObserveRawMotion(edge, 0, 0, false);
                        hook.ObserveRawMotion(edge, -dx, -dy, false);
                        hook.ObserveRawMotion(edge, dy, dx, false);
                        hook.ObserveRawMotion(edge, dx, dy, true);
                        Set(hook, "connected", false); hook.ObserveRawMotion(edge, dx, dy, false);
                        Set(hook, "connected", true); Set(hook, "enabled", true); hook.ObserveRawMotion(edge, dx, dy, false);
                        Set(hook, "enabled", false); hook.Watching = false; hook.ObserveRawMotion(edge, dx, dy, false);
                        hook.Watching = true;
                        Check(entries == 0, side + ": stationary, inward, tangent, drag, disconnected, captured and disabled must not enter");
                        Set(hook, "edgeArmed", false);
                        Set(hook, "edgeCooldownUntil", unchecked(Environment.TickCount + 1000));
                        Point inside = new Point(edge.X - dx * 40, edge.Y - dy * 40);
                        hook.ObserveRawMotion(inside, dx, dy, false);
                        hook.ObserveRawMotion(edge, dx, dy, false);
                        Check(entries == 0, side + ": return cooldown blocks raw input");
                        Set(hook, "edgeCooldownUntil", unchecked(Environment.TickCount - 1));
                        hook.ObserveRawMotion(edge, dx, dy, false);
                        Check(entries == 1 && hook.EntryPortal == portal && hook.EntryPoint == edge,
                            side + ": one-unit push after cooldown must select the correct portal");
                        hook.ObserveRawMotion(edge, dx, dy, false);
                        Check(entries == 1, side + ": hook/raw double delivery must not enter twice");
                        Console.WriteLine("PASS raw direction guards and one-unit cooldown return: " + side);
                    }
                    finally { Set(hook, "hook", IntPtr.Zero); Set(hook, "enabled", false); }
                }
            }
            using (GlobalMouseHook hook = new GlobalMouseHook())
            {
                try
                {
                    hook.Layout = ThreeScreens();
                    Set(hook, "hook", (IntPtr)1); Set(hook, "connected", true); hook.Watching = true;
                    int entries = 0;
                    hook.EdgeEntered += delegate { entries++; };
                    hook.ObserveRawMotion(new Point(2559, 1200), 1, 0, false);
                    hook.ObserveRawMotion(new Point(2560, 1200), -1, 0, false);
                    hook.ObserveRawMotion(new Point(4800, 980), 0, -1, false);
                    Check(entries == 0, "raw motion must preserve both local seams and unshared segments");
                }
                finally { Set(hook, "hook", IntPtr.Zero); }
            }
            RawMouseInput.Packet packet = new RawMouseInput.Packet();
            packet.Header.Size = (uint)Marshal.SizeOf(typeof(RawMouseInput.Packet));
            Check(packet.Header.Size == 8 + 2 * IntPtr.Size + 24, "raw mouse ABI size");
            Check((int)Marshal.OffsetOf(typeof(RawMouseInput.Packet), "Mouse") == 8 + 2 * IntPtr.Size, "raw mouse ABI offset");
            packet.Mouse.Y = -1;
            Point movement;
            Check(RawMouseInput.TryMotion(packet, out movement) && movement == new Point(0, -1), "relative one-unit motion decoded");
            packet.Mouse.Flags = 1;
            Check(!RawMouseInput.TryMotion(packet, out movement), "absolute packets must not be treated as relative motion");
            packet.Mouse.Flags = 0; packet.Header.Type = 1;
            Check(!RawMouseInput.TryMotion(packet, out movement), "non-mouse packet ignored");
            packet.Header.Type = 0; packet.Mouse.Y = 0; packet.Mouse.Buttons = 0x400;
            Check(!RawMouseInput.TryMotion(packet, out movement), "wheel without movement must not enter");
            packet.Mouse.Y = -1; packet.Header.Size--;
            Check(!RawMouseInput.TryMotion(packet, out movement), "truncated mouse packet ignored");
            using (HotkeyForm form = new HotkeyForm())
            {
                IntPtr handle = form.Handle;
                Check((bool)Get(form, "rawMouseRegistered"), "native raw input must register on the application window");
            }
            Console.WriteLine("PASS raw packets, native registration, local seams and unshared segments");
        }

        private static void Render(System.Windows.FrameworkElement element, string name)
        {
            element.UpdateLayout();
            RenderTargetBitmap bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),
                (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(element);
            PngBitmapEncoder encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (System.IO.Stream file = System.IO.File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name))) encoder.Save(file);
        }
        internal static void Application(BridgeApplicationContext context)
        {
            Rectangle[] screens = ScreenLayout.CurrentScreens();
            Rectangle primary = Screen.PrimaryScreen.Bounds;
            Size size = new Size(1920, 1080);
            Point position = ScreenLayout.Snap(screens, size, new Point(primary.Right, primary.Bottom - 540));
            ScreenLayout layout = new ScreenLayout(screens, new Rectangle(position, size));
            object originalLayout = Get(context, "screenLayout");
            object originalWidth = Get(context, "remoteWidth"), originalHeight = Get(context, "remoteHeight");
            object originalEdgeSwitch = Get(context, "edgeSwitch");
            Func<Point> readPosition = RemoteInput.ReadPosition;
            Action<Point> writePosition = RemoteInput.WritePosition;
            Point replayPosition = new Point(primary.Left + 100, primary.Top + 100);
            RemoteInput.ReadPosition = delegate { return replayPosition; };
            RemoteInput.WritePosition = delegate(Point point) { replayPosition = point; };
            MethodInfo dispatch = typeof(BridgeApplicationContext).GetMethod("HandleServerLine", Private);
            try
            {
                Set(context, "screenLayout", layout);
                Set(context, "remoteWidth", 1920); Set(context, "remoteHeight", 1080);
                Set(context, "edgeSwitch", true);
                foreach (ScreenPortal portal in layout.Portals)
                {
                    int norm = (portal.NormalizedStart + portal.NormalizedEnd) / 2;
                    dispatch.Invoke(context, new object[] { "RGW 1 " + norm + " " + portal.RemoteSide });
                    Check((bool)Get(context, "remoteDrive") && portal.Local.Contains(RemoteInput.Position),
                        "reverse request must enter the correct local monitor");
                    Set(context, "remoteDriveSince", DateTime.UtcNow.AddSeconds(-1));
                    Point entryPosition = RemoteInput.Position;
                    string move = portal.Side == "right" ? "RM 200 0" : portal.Side == "left" ? "RM -200 0"
                        : portal.Side == "top" ? "RM 0 -200" : "RM 0 200";
                    dispatch.Invoke(context, new object[] { move });
                    Check(!(bool)Get(context, "remoteDrive"), "outward motion must return to Ubuntu: " + portal.Side
                        + " local=" + portal.Local + " before=" + entryPosition + " after=" + RemoteInput.Position
                        + " portal=" + (Get(context, "remoteReturnPortal") != null));
                }
                foreach (Rectangle from in screens) foreach (Rectangle to in screens)
                {
                    ScreenLayout pair = new ScreenLayout(new Rectangle[] { from }, to);
                    if (pair.Portals.Length == 0) continue;
                    ScreenPortal seam = pair.Portals[0];
                    dispatch.Invoke(context, new object[] { "RGW 1 32768 hotkey" });
                    Point edge = seam.Vertical ? new Point(seam.Side == "right" ? from.Right - 1 : from.Left, (seam.Start + seam.End) / 2)
                        : new Point((seam.Start + seam.End) / 2, seam.Side == "bottom" ? from.Bottom - 1 : from.Top);
                    Point before = seam.ToLocal(seam.ToRemote(edge, 0), 20);
                    Point afterRelative = seam.ToRemote(edge, 20);
                    Point after = new Point(to.Left + afterRelative.X, to.Top + afterRelative.Y);
                    RemoteInput.SetPosition(before);
                    Set(context, "remoteDriveSince", DateTime.UtcNow.AddSeconds(-1));
                    dispatch.Invoke(context, new object[] { "RM " + (after.X - before.X) + " " + (after.Y - before.Y) });
                    Check((bool)Get(context, "remoteDrive") && to.Contains(RemoteInput.Position),
                        "reverse input must cross local monitor seams freely");
                    dispatch.Invoke(context, new object[] { "RGW 0" });
                }
                dispatch.Invoke(context, new object[] { "RGW 1 0 invalid" });
                Check(!(bool)Get(context, "remoteDrive"), "request from an unshared side must be rejected");
                Console.WriteLine("PASS real RGW/RM dispatch with replay cursor through " + layout.Portals.Length + " portals, local traversal and segment rejection");
            }
            finally
            {
                dispatch.Invoke(context, new object[] { "RGW 0" });
                Set(context, "screenLayout", originalLayout);
                Set(context, "remoteWidth", originalWidth); Set(context, "remoteHeight", originalHeight);
                Set(context, "edgeSwitch", originalEdgeSwitch);
                RemoteInput.ReadPosition = readPosition;
                RemoteInput.WritePosition = writePosition;
            }
        }
        private static void Settings()
        {
            WpfSettingsWindow form = new WpfSettingsWindow("127.0.0.1", 4321, Hotkey.DefaultKeyboard(), Hotkey.DefaultMouse(),
                true, true, "right", "", "", false, "150,0", true, null, "2560,-100", 1920, 1080);
            try
            {
                form.Show(); form.UpdateLayout();
                object arranger = Get(form, "arranger");
                System.Windows.FrameworkElement visual = (System.Windows.FrameworkElement)arranger;
                visual.BringIntoView(); form.UpdateLayout();
                Check(((System.Collections.ICollection)Get(arranger, "localBoxes")).Count == Screen.AllScreens.Length,
                    "settings must show every local screen");
                Render(visual, "screen-arrangement.png"); Render((System.Windows.FrameworkElement)form.Content, "settings.png");
                System.Windows.Controls.Border ubuntu = (System.Windows.Controls.Border)Get(arranger, "ubuntu");
                System.Windows.Point center = new System.Windows.Point(System.Windows.Controls.Canvas.GetLeft(ubuntu) + ubuntu.Width / 2,
                    System.Windows.Controls.Canvas.GetTop(ubuntu) + ubuntu.Height / 2);
                string before = form.RemotePosition;
                MethodInfo begin = arranger.GetType().GetMethod("BeginDrag", Private);
                Check((bool)begin.Invoke(arranger, new object[] { center }), "Ubuntu rectangle must start dragging");
                arranger.GetType().GetMethod("DragTo", Private).Invoke(arranger, new object[] { new System.Windows.Point(10, 140) });
                arranger.GetType().GetMethod("EndDrag", Private).Invoke(arranger, null);
                Check(form.RemotePosition != before, "dragged Ubuntu position must be persisted by the settings value");
                ScreenLayout model = (ScreenLayout)arranger.GetType().GetProperty("Model", Private).GetValue(arranger, null);
                Check(model.Portals.Length > 0, "drop must snap to valid shared edges");
                Check(model.Locals.Length == Screen.AllScreens.Length, "drag keeps local screens");
                Console.WriteLine("PASS settings multi-monitor rendering, Ubuntu drag, snap and persisted position");
            }
            finally { form.Close(); }
        }
    }
}
