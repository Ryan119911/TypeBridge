using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TypeBridgeApp
{
    internal sealed partial class BridgeApplicationContext
    {
        private string remotePosition = string.Empty;
        private ScreenLayout screenLayout;
        private string layoutSignature;

        private void DisplaySettingsChanged(object sender, EventArgs args)
        {
            try { hotkeyForm.BeginInvoke(new Action(delegate { if (!disposed) RefreshScreenLayout(); })); }
            catch (InvalidOperationException) { }
        }

        private void RefreshScreenLayout()
        {
            Rectangle[] locals = ScreenLayout.CurrentScreens();
            Size size = new Size(remoteWidth, remoteHeight);
            Point position;
            bool explicitPosition = ScreenLayout.TryPosition(remotePosition, out position);
            if (!explicitPosition)
                position = ScreenLayout.Snap(locals, size,
                    ScreenLayout.LegacyPosition(Screen.PrimaryScreen.Bounds, size, switchEdge));
            string signature = ScreenLayout.PositionText(position) + ":" + size.ToString();
            foreach (Rectangle local in locals) signature += ":" + local.ToString();
            if (signature == layoutSignature) return;
            // A disappearing monitor invalidates the active entry/return mapping.
            if (screenLayout != null)
            {
                if (remoteDrive) EndRemoteDrive("显示器布局变化", true);
                if (mouseMode) SetMouseMode(false, false);
                if (keyboardMode) SetKeyboardMode(false, false);
            }
            screenLayout = new ScreenLayout(locals, new Rectangle(position, size));
            layoutSignature = signature;
            mouseHook.Layout = screenLayout;
            Log.Write("screen layout: local=" + locals.Length + " remote=" + screenLayout.Remote
                + " portals=" + screenLayout.Portals.Length);
            if (stream != null) SendScreenLayout();
        }

        private void SendScreenLayout()
        {
            if (screenLayout == null) return;
            Rectangle bounds = SystemInformation.VirtualScreen;
            SendLine("SW " + bounds.Width + " " + bounds.Height + " " + ScreenPortal.Opposite(screenLayout.PrimarySide));
            List<object> portals = new List<object>();
            foreach (ScreenPortal portal in screenLayout.Portals)
                portals.Add(new { side = portal.RemoteSide, start = portal.NormalizedStart, end = portal.NormalizedEnd });
            // Optional extension: old peers ignore it and retain the SW fallback.
            SendLine("SE " + json.Serialize(portals));
        }
    }
}
