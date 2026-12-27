using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal static class WindowStyle
    {
        internal static Bitmap LoadAppIcon()
        {
            try
            {
                using (Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                {
                    if (ico != null) return ico.ToBitmap();
                }
            }
            catch { }
            return CreateTrayIcon().ToBitmap();
        }

        internal static Icon CreateTrayIcon()
        {
            try
            {
                Icon embedded = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (embedded != null) return embedded;
            }
            catch { }
            try
            {
                using (var bmp = new Bitmap(32, 32))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var blue = new SolidBrush(Color.FromArgb(76, 141, 255)))
                    {
                        g.FillRectangle(blue, 2, 7, 28, 18);
                    }
                    using (var dark = new SolidBrush(Color.FromArgb(14, 17, 22)))
                    {
                        for (int r = 0; r < 2; r++)
                        {
                            for (int c = 0; c < 5; c++)
                            {
                                g.FillRectangle(dark, 5 + c * 5, 10 + r * 5, 3, 3);
                            }
                        }
                        g.FillRectangle(dark, 5, 20, 22, 3);
                    }
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch
            {
                return SystemIcons.Application;
            }
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2,
            int cx, int cy);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

        internal static void ApplyRoundRegion(Form form)
        {
            try
            {
                if (form.Handle == IntPtr.Zero) return;
                if (form.WindowState == FormWindowState.Maximized)
                {
                    SetWindowRgn(form.Handle, IntPtr.Zero, true);
                    return;
                }
                int radius = Math.Max(8, (int)Math.Round(12 * DpiUtil.Factor(form)));
                IntPtr rgn = CreateRoundRectRgn(0, 0, form.Width + 1, form.Height + 1, radius, radius);
                SetWindowRgn(form.Handle, rgn, true);
            }
            catch { }
        }
    }
}
