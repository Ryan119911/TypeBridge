using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace TypeBridgeApp
{
    // Geometry is expressed in Windows desktop pixels, never in settings-canvas pixels.
    internal sealed class ScreenPortal
    {
        internal readonly Rectangle Local, Remote;
        internal readonly string Side;
        internal readonly int Start, End;
        internal ScreenPortal(Rectangle local, Rectangle remote, string side, int start, int end)
        { Local = local; Remote = remote; Side = side; Start = start; End = end; }
        internal bool Vertical { get { return Side == "left" || Side == "right"; } }
        internal string RemoteSide { get { return Opposite(Side); } }
        internal static string Opposite(string side)
        { return side == "left" ? "right" : side == "right" ? "left" : side == "top" ? "bottom" : "top"; }
        internal static int Clamp(int value, int low, int high)
        { return Math.Max(low, Math.Min(high, value)); }
        internal bool AtLocal(Point p, int tolerance)
        {
            if (!Local.Contains(p)) return false;
            int along = Vertical ? p.Y : p.X;
            if (along < Start || along >= End) return false;
            return Side == "left" ? p.X <= Local.Left + tolerance
                : Side == "right" ? p.X >= Local.Right - 1 - tolerance
                : Side == "top" ? p.Y <= Local.Top + tolerance : p.Y >= Local.Bottom - 1 - tolerance;
        }
        internal bool Outward(int dx, int dy)
        { return Side == "left" ? dx < 0 : Side == "right" ? dx > 0 : Side == "top" ? dy < 0 : dy > 0; }
        internal bool AtRemoteExit(int x, int y)
        {
            int along = Vertical ? Remote.Top + Clamp(y, 0, Remote.Height - 1)
                : Remote.Left + Clamp(x, 0, Remote.Width - 1);
            if (along < Start || along >= End) return false;
            return Side == "right" ? x < 0 : Side == "left" ? x >= Remote.Width
                : Side == "bottom" ? y < 0 : y >= Remote.Height;
        }
        internal Point ToRemote(Point p, int margin)
        {
            int x = Clamp(p.X - Remote.Left, 0, Remote.Width - 1);
            int y = Clamp(p.Y - Remote.Top, 0, Remote.Height - 1);
            int mx = Math.Min(margin, (Remote.Width - 1) / 2), my = Math.Min(margin, (Remote.Height - 1) / 2);
            if (Side == "right") x = mx;
            else if (Side == "left") x = Remote.Width - 1 - mx;
            else if (Side == "bottom") y = my;
            else y = Remote.Height - 1 - my;
            return new Point(x, y);
        }
        internal Point ToLocal(Point remotePoint, int margin)
        {
            int x = Clamp(Remote.Left + remotePoint.X, Start, End - 1);
            int y = Clamp(Remote.Top + remotePoint.Y, Start, End - 1);
            int mx = Math.Min(margin, (Local.Width - 1) / 2), my = Math.Min(margin, (Local.Height - 1) / 2);
            if (Side == "right") x = Local.Right - 1 - mx;
            else if (Side == "left") x = Local.Left + mx;
            else if (Side == "bottom") y = Local.Bottom - 1 - my;
            else y = Local.Top + my;
            return new Point(x, y);
        }
        internal int NormalizedStart { get { return Normalize(Start); } }
        internal int NormalizedEnd { get { return Normalize(End); } }
        private int Normalize(int coordinate)
        {
            int origin = Vertical ? Remote.Top : Remote.Left;
            int size = Vertical ? Remote.Height : Remote.Width;
            return Clamp((int)Math.Floor((coordinate - origin) * 65536.0 / size), 0, 65536);
        }
    }

    internal sealed class ScreenLayout
    {
        internal readonly Rectangle[] Locals;
        internal readonly Rectangle Remote;
        internal readonly ScreenPortal[] Portals;
        internal ScreenLayout(Rectangle[] locals, Rectangle remote)
        {
            Locals = (Rectangle[])locals.Clone();
            Remote = remote;
            List<ScreenPortal> portals = new List<ScreenPortal>();
            bool overlap = false;
            foreach (Rectangle local in Locals) overlap |= local.IntersectsWith(remote);
            if (!overlap && remote.Width > 0 && remote.Height > 0)
            {
                foreach (Rectangle local in Locals)
                {
                    int top = Math.Max(local.Top, remote.Top), bottom = Math.Min(local.Bottom, remote.Bottom);
                    int left = Math.Max(local.Left, remote.Left), right = Math.Min(local.Right, remote.Right);
                    if (top < bottom && local.Right == remote.Left) portals.Add(new ScreenPortal(local, remote, "right", top, bottom));
                    if (top < bottom && local.Left == remote.Right) portals.Add(new ScreenPortal(local, remote, "left", top, bottom));
                    if (left < right && local.Bottom == remote.Top) portals.Add(new ScreenPortal(local, remote, "bottom", left, right));
                    if (left < right && local.Top == remote.Bottom) portals.Add(new ScreenPortal(local, remote, "top", left, right));
                }
            }
            Portals = portals.ToArray();
        }
        internal static Rectangle[] CurrentScreens()
        {
            List<Rectangle> result = new List<Rectangle>();
            foreach (Screen screen in Screen.AllScreens)
                if (!result.Contains(screen.Bounds)) result.Add(screen.Bounds);
            return result.ToArray();
        }
        internal ScreenPortal FindLocal(Point point, int tolerance)
        {
            foreach (ScreenPortal portal in Portals) if (portal.AtLocal(point, tolerance)) return portal;
            return null;
        }
        internal ScreenPortal FindRemoteExit(int x, int y)
        {
            foreach (ScreenPortal portal in Portals) if (portal.AtRemoteExit(x, y)) return portal;
            return null;
        }
        internal ScreenPortal FindLocalMotion(Point from, int dx, int dy, out Point crossing)
        {
            crossing = from;
            foreach (ScreenPortal portal in Portals)
            {
                if (!portal.Local.Contains(from) || !portal.Outward(dx, dy)) continue;
                int boundary = portal.Side == "left" ? portal.Local.Left : portal.Side == "right" ? portal.Local.Right - 1
                    : portal.Side == "top" ? portal.Local.Top : portal.Local.Bottom - 1;
                double t = portal.Vertical ? (boundary - (double)from.X) / dx : (boundary - (double)from.Y) / dy;
                if (t < 0 || t > 1) continue;
                Point point = new Point((int)Math.Round(from.X + dx * t), (int)Math.Round(from.Y + dy * t));
                if (portal.AtLocal(point, 0)) { crossing = point; return portal; }
            }
            return null;
        }
        internal static Point NearestLocalPoint(Rectangle[] locals, Point desired)
        {
            double best = double.MaxValue;
            Point result = desired;
            foreach (Rectangle local in locals)
            {
                if (local.Contains(desired)) return desired;
                Point point = new Point(ScreenPortal.Clamp(desired.X, local.Left, local.Right - 1),
                    ScreenPortal.Clamp(desired.Y, local.Top, local.Bottom - 1));
                double dx = (double)point.X - desired.X, dy = (double)point.Y - desired.Y;
                double distance = dx * dx + dy * dy;
                if (distance < best) { best = distance; result = point; }
            }
            return result;
        }
        internal ScreenPortal FindRemoteEntry(string side, int normalized)
        {
            foreach (ScreenPortal portal in Portals)
                if (portal.RemoteSide == side && normalized >= portal.NormalizedStart && normalized < portal.NormalizedEnd) return portal;
            return null;
        }
        internal string PrimarySide { get { return Portals.Length > 0 ? Portals[0].Side : "right"; } }
        internal static string PositionText(Point point)
        { return point.X.ToString(CultureInfo.InvariantCulture) + "," + point.Y.ToString(CultureInfo.InvariantCulture); }
        internal static bool TryPosition(string text, out Point point)
        {
            point = Point.Empty;
            string[] values = (text ?? "").Split(',');
            int x, y;
            if (values.Length != 2 || !int.TryParse(values[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
                || !int.TryParse(values[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y)
                || Math.Abs((long)x) > 1000000 || Math.Abs((long)y) > 1000000) return false;
            point = new Point(x, y);
            return true;
        }
        internal static Point LegacyPosition(Rectangle primary, Size remote, string side)
        {
            if (side == "left") return new Point(primary.Left - remote.Width, primary.Top);
            if (side == "top") return new Point(primary.Left, primary.Top - remote.Height);
            if (side == "bottom") return new Point(primary.Left, primary.Bottom);
            return new Point(primary.Right, primary.Top);
        }
        // Snap to real adjacent edges while excluding overlaps and corner-only contacts.
        internal static Point Snap(Rectangle[] locals, Size size, Point desired)
        {
            List<int> xs = new List<int> { desired.X }, ys = new List<int> { desired.Y };
            foreach (Rectangle local in locals)
            {
                xs.AddRange(new int[] { local.Left - size.Width, local.Right, local.Left, local.Right - size.Width });
                ys.AddRange(new int[] { local.Top - size.Height, local.Bottom, local.Top, local.Bottom - size.Height });
            }
            double best = double.MaxValue;
            Point result = desired;
            foreach (int x in xs) foreach (int y in ys)
            {
                ScreenLayout candidate = new ScreenLayout(locals, new Rectangle(new Point(x, y), size));
                if (candidate.Portals.Length == 0) continue;
                double dx = (double)x - desired.X, dy = (double)y - desired.Y;
                double distance = dx * dx + dy * dy;
                if (distance < best) { best = distance; result = new Point(x, y); }
            }
            return result;
        }
    }
}
