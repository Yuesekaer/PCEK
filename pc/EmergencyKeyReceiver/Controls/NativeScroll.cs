using System;
using System.Runtime.InteropServices;

namespace EmergencyKey
{
    internal static class NativeScroll
    {
        internal const int EM_GETLINECOUNT = 0xBA;
        internal const int EM_GETFIRSTVISIBLELINE = 0xCE;
        internal const int EM_LINESCROLL = 0xB6;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        internal static int LineCount(IntPtr h)
        {
            return h == IntPtr.Zero ? 0 : (int)SendMessage(h, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero);
        }

        internal static int FirstVisibleLine(IntPtr h)
        {
            return h == IntPtr.Zero ? 0 : (int)SendMessage(h, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
        }

        internal static void ScrollLines(IntPtr h, int delta)
        {
            if (h != IntPtr.Zero && delta != 0)
                SendMessage(h, EM_LINESCROLL, IntPtr.Zero, (IntPtr)delta);
        }
    }

    /** Slim owner-drawn scrollbar used by both the log and the help window. */
}
