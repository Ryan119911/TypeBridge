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
    internal static class Log
    {
        internal static readonly DiagnosticLog Current = new DiagnosticLog(
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TypeBridge", "logs"),
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TypeBridge", "logs"), 1024 * 1024);
        internal static void Write(string message) { Current.Write(message); }
        internal static void Exception(Exception error)
        {
            if (error == null) return;
            Write("unhandled exception: " + error);
            Current.Flush(2000);
        }
    }
}
