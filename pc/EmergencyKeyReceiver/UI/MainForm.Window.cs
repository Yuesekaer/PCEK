using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed partial class MainForm
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr,
            ref int value, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBar();
            ApplyWindowRegion();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int CS_DROPSHADOW = 0x00020000;
                var cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        private void ApplyWindowRegion()
        {
            if (!IsHandleCreated) return;
            WindowStyle.ApplyRoundRegion(this);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (contentHost != null)
            {
                contentHost.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
                contentHost.PerformLayout();
            }
            ApplyWindowRegion();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public Point ptReserved;
            public Point ptMaxSize;
            public Point ptMaxPosition;
            public Point ptMinTrackSize;
            public Point ptMaxTrackSize;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int WM_GETMINMAXINFO = 0x24;
            if (m.Msg == WM_GETMINMAXINFO)
            {
                var mm = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                mm.ptMaxPosition = new Point(wa.Left, wa.Top);
                mm.ptMaxSize = new Point(wa.Width, wa.Height);
                Marshal.StructureToPtr(mm, m.LParam, false);
                return;
            }
            const int HTCLIENT = 1;
            const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13;
            const int HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if ((int)m.Result == HTCLIENT)
                {
                    int x = (short)((long)m.LParam & 0xFFFF);
                    int y = (short)(((long)m.LParam >> 16) & 0xFFFF);
                    var p = PointToClient(new Point(x, y));
                    int edge = Math.Max(4, (int)Math.Round(6 * DpiUtil.Factor(this)));
                    bool left = p.X <= edge, right = p.X >= ClientSize.Width - edge;
                    bool top = p.Y <= edge, bottom = p.Y >= ClientSize.Height - edge;
                    int hit = 0;
                    if (left && top) hit = HTTOPLEFT;
                    else if (right && top) hit = HTTOPRIGHT;
                    else if (left && bottom) hit = HTBOTTOMLEFT;
                    else if (right && bottom) hit = HTBOTTOMRIGHT;
                    else if (left) hit = HTLEFT;
                    else if (right) hit = HTRIGHT;
                    else if (top) hit = HTTOP;
                    else if (bottom) hit = HTBOTTOM;
                    if (hit != 0) m.Result = (IntPtr)hit;
                }
                return;
            }
            base.WndProc(ref m);
        }

        private void ApplyTitleBar()
        {
            try
            {
                int dark = Palette.Dark ? 1 : 0;
                // 20 on Windows 10 2004+, 19 on older Windows 10 builds.
                if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
                }
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
            }
            catch { }
        }

        private void ToggleTheme()
        {
            if (changingTheme) return;
            changingTheme = true;
            try
            {
                cfg.DarkTheme = !cfg.DarkTheme;
                cfg.Save();
                Palette.ApplyTheme(cfg.DarkTheme);
                SuspendLayout();
                try
                {
                    applyThemeColors();
                    ApplyTitleBar();
                }
                finally { ResumeLayout(false); }
                Invalidate(true);
                Update();
            }
            finally
            {
                changingTheme = false;
            }
        }
    }
}
