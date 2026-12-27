using System;
using System.Runtime.InteropServices;
using System.Text;

namespace EmergencyKey
{
    internal static class Injector
    {
        public static volatile bool DryRun;

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_SCANCODE = 0x0008;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion u;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        private static readonly int[] Scan = new int[256];
        private static readonly bool[] Ext = new bool[256];
        private static int sendFailures;
        private static int lastSendError;

        static Injector()
        {
            Scan[0x04] = 0x1E; Scan[0x05] = 0x30; Scan[0x06] = 0x2E; Scan[0x07] = 0x20;
            Scan[0x08] = 0x12; Scan[0x09] = 0x21; Scan[0x0A] = 0x22; Scan[0x0B] = 0x23;
            Scan[0x0C] = 0x17; Scan[0x0D] = 0x24; Scan[0x0E] = 0x25; Scan[0x0F] = 0x26;
            Scan[0x10] = 0x32; Scan[0x11] = 0x31; Scan[0x12] = 0x18; Scan[0x13] = 0x19;
            Scan[0x14] = 0x10; Scan[0x15] = 0x13; Scan[0x16] = 0x1F; Scan[0x17] = 0x14;
            Scan[0x18] = 0x16; Scan[0x19] = 0x2F; Scan[0x1A] = 0x11; Scan[0x1B] = 0x2D;
            Scan[0x1C] = 0x15; Scan[0x1D] = 0x2C;
            Scan[0x1E] = 0x02; Scan[0x1F] = 0x03; Scan[0x20] = 0x04; Scan[0x21] = 0x05;
            Scan[0x22] = 0x06; Scan[0x23] = 0x07; Scan[0x24] = 0x08; Scan[0x25] = 0x09;
            Scan[0x26] = 0x0A; Scan[0x27] = 0x0B;
            Scan[0x28] = 0x1C; Scan[0x29] = 0x01; Scan[0x2A] = 0x0E; Scan[0x2B] = 0x0F;
            Scan[0x2C] = 0x39; Scan[0x2D] = 0x0C; Scan[0x2E] = 0x0D; Scan[0x2F] = 0x1A;
            Scan[0x30] = 0x1B; Scan[0x31] = 0x2B; Scan[0x33] = 0x27; Scan[0x34] = 0x28;
            Scan[0x35] = 0x29; Scan[0x36] = 0x33; Scan[0x37] = 0x34; Scan[0x38] = 0x35;
            Scan[0x39] = 0x3A;
            Scan[0x3A] = 0x3B; Scan[0x3B] = 0x3C; Scan[0x3C] = 0x3D; Scan[0x3D] = 0x3E;
            Scan[0x3E] = 0x3F; Scan[0x3F] = 0x40; Scan[0x40] = 0x41; Scan[0x41] = 0x42;
            Scan[0x42] = 0x43; Scan[0x43] = 0x44; Scan[0x44] = 0x57; Scan[0x45] = 0x58;
            Scan[0x46] = 0x37; Ext[0x46] = true;      // PrintScreen
            Scan[0x47] = 0x46;                          // ScrollLock
            Scan[0x48] = 0x45;                          // Pause (special-cased)
            Scan[0x49] = 0x52; Ext[0x49] = true;       // Insert
            Scan[0x4A] = 0x47; Ext[0x4A] = true;       // Home
            Scan[0x4B] = 0x49; Ext[0x4B] = true;       // PageUp
            Scan[0x4C] = 0x53; Ext[0x4C] = true;       // Delete
            Scan[0x4D] = 0x4F; Ext[0x4D] = true;       // End
            Scan[0x4E] = 0x51; Ext[0x4E] = true;       // PageDown
            Scan[0x4F] = 0x4D; Ext[0x4F] = true;       // Right
            Scan[0x50] = 0x4B; Ext[0x50] = true;       // Left
            Scan[0x51] = 0x50; Ext[0x51] = true;       // Down
            Scan[0x52] = 0x48; Ext[0x52] = true;       // Up
            Scan[0x65] = 0x5D; Ext[0x65] = true;       // Menu
            Scan[0xE0] = 0x1D; Scan[0xE1] = 0x2A; Scan[0xE2] = 0x38;
            Scan[0xE3] = 0x5B; Ext[0xE3] = true;
            Scan[0xE4] = 0x1D; Ext[0xE4] = true;
            Scan[0xE5] = 0x36; Scan[0xE6] = 0x38; Ext[0xE6] = true;
            Scan[0xE7] = 0x5C; Ext[0xE7] = true;
        }

        public static void Repeat(int usage)
        {
            if (usage >= 0x04 && usage <= 0xE7) Key(usage, true);
        }

        public static void Apply(int mods, int[] usages, int oldMods, int[] oldUsages,
                                 Action<string> log)
        {
            // Release keys first, then modifiers.
            foreach (int u in oldUsages)
            {
                if (u != 0 && !Contains(usages, u)) Key(u, false);
            }
            for (int bit = 0; bit < 8; bit++)
            {
                int m = 1 << bit;
                if ((oldMods & m) != 0 && (mods & m) == 0) Key(0xE0 + bit, false);
            }
            // Press modifiers first, then keys.
            for (int bit = 0; bit < 8; bit++)
            {
                int m = 1 << bit;
                if ((mods & m) != 0 && (oldMods & m) == 0) Key(0xE0 + bit, true);
            }
            foreach (int u in usages)
            {
                if (u != 0 && !Contains(oldUsages, u)) Key(u, true);
            }

            if (log != null && DryRun)
            {
                var sb = new StringBuilder("dry-run: mods=");
                sb.Append(mods).Append(" keys=[");
                foreach (int u in usages) sb.Append("0x").Append(u.ToString("X2")).Append(' ');
                sb.Append(']');
                log(sb.ToString());
            }
            else if (log != null && (usages.Length > 0 || oldUsages.Length > 0))
            {
                var sb = new StringBuilder("按键: mods=");
                sb.Append(mods).Append(" keys=[");
                foreach (int u in usages) sb.Append("0x").Append(u.ToString("X2")).Append(' ');
                sb.Append(']');
                log(sb.ToString());
            }

            if (log != null && sendFailures > 0)
            {
                log("SendInput 失败 " + sendFailures + " 次，错误码 " + lastSendError +
                    "（5=拒绝访问，请用「管理员重启」；0=输入被系统拦截）");
                sendFailures = 0;
            }

            if (log != null && mods == 0x07 && usages.Length == 1 && usages[0] == 0x4C)
            {
                log("检测到 Ctrl+Alt+Del：网络/ADB 无法触发 Windows 安全注意序列，请用蓝牙 HID。");
            }
        }

        public static void ReleaseAll(int mods, int[] usages)
        {
            foreach (int u in usages)
            {
                if (u != 0) Key(u, false);
            }
            for (int bit = 0; bit < 8; bit++)
            {
                if ((mods & (1 << bit)) != 0) Key(0xE0 + bit, false);
            }
        }

        private static bool Contains(int[] a, int v)
        {
            foreach (int x in a) if (x == v) return true;
            return false;
        }

        private static void Key(int usage, bool down)
        {
            if (DryRun) return;
            if (usage == 0x48)
            {
                SendVk(0x13, down); // Pause/Break
                return;
            }
            int scan = Scan[usage];
            if (scan == 0) return;
            var input = new INPUT { type = INPUT_KEYBOARD };
            input.u.ki.wVk = 0;
            input.u.ki.wScan = (ushort)scan;
            input.u.ki.dwFlags = KEYEVENTF_SCANCODE
                                 | (down ? 0u : KEYEVENTF_KEYUP)
                                 | (Ext[usage] ? KEYEVENTF_EXTENDEDKEY : 0u);
            if (SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT))) == 0)
            {
                lastSendError = Marshal.GetLastWin32Error();
                sendFailures++;
            }
        }

        private static void SendVk(ushort vk, bool down)
        {
            var input = new INPUT { type = INPUT_KEYBOARD };
            input.u.ki.wVk = vk;
            input.u.ki.wScan = 0;
            input.u.ki.dwFlags = down ? 0u : KEYEVENTF_KEYUP;
            if (SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT))) == 0)
            {
                lastSendError = Marshal.GetLastWin32Error();
                sendFailures++;
            }
        }
    }
}
