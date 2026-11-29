using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace TypeBridgeApp
{
    // Relative device motion remains available when the desktop cursor is clipped
    // at a monitor edge. It supplies direction only; screen geometry stays in pixels.
    internal static class RawMouseInput
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Device
        {
            internal ushort UsagePage, Usage;
            internal uint Flags;
            internal IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Header
        {
            internal uint Type, Size;
            internal IntPtr Device, WParam;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        internal struct Mouse
        {
            [FieldOffset(0)] internal ushort Flags;
            [FieldOffset(4)] internal uint Buttons;
            [FieldOffset(8)] internal uint RawButtons;
            [FieldOffset(12)] internal int X;
            [FieldOffset(16)] internal int Y;
            [FieldOffset(20)] internal uint ExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Packet
        {
            internal Header Header;
            internal Mouse Mouse;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr input, uint command, out Packet packet,
            ref uint size, uint headerSize);

        internal static bool Register(IntPtr window)
        {
            // INPUTSINK keeps monitoring while another app is foreground. Legacy
            // input is deliberately left enabled for Windows and the existing hook.
            Device mouse = new Device { UsagePage = 1, Usage = 2, Flags = 0x100, Target = window };
            return RegisterRawInputDevices(new Device[] { mouse }, 1, (uint)Marshal.SizeOf(typeof(Device)));
        }

        internal static void Unregister()
        {
            Device mouse = new Device { UsagePage = 1, Usage = 2, Flags = 1, Target = IntPtr.Zero };
            RegisterRawInputDevices(new Device[] { mouse }, 1, (uint)Marshal.SizeOf(typeof(Device)));
        }

        internal static bool TryRead(IntPtr input, out Point movement)
        {
            uint size = (uint)Marshal.SizeOf(typeof(Packet));
            Packet packet;
            uint read = GetRawInputData(input, 0x10000003, out packet, ref size, (uint)Marshal.SizeOf(typeof(Header)));
            movement = Point.Empty;
            return read == (uint)Marshal.SizeOf(typeof(Packet)) && TryMotion(packet, out movement);
        }

        internal static bool TryMotion(Packet packet, out Point movement)
        {
            movement = Point.Empty;
            // Absolute tablet/touch packets use normalized coordinates, not deltas.
            if (packet.Header.Type != 0 || packet.Header.Size != Marshal.SizeOf(typeof(Packet))
                || (packet.Mouse.Flags & 1) != 0 || (packet.Mouse.X == 0 && packet.Mouse.Y == 0)) return false;
            movement = new Point(packet.Mouse.X, packet.Mouse.Y);
            return true;
        }
    }
}
