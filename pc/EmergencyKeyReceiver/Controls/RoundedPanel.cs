using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed class RoundedPanel : Panel
    {
        public int Radius = 12;
        public bool DrawBorder = true;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 2 && Height > 2)
            {
                using (var path = RoundPath(new Rectangle(0, 0, Width, Height), Radius))
                    Region = new Region(path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Palette.Ink);
            using (var path = RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
            using (var brush = new SolidBrush(BackColor))
                e.Graphics.FillPath(brush, path);
            if (DrawBorder)
            {
                using (var path = RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
                using (var pen = new Pen(Palette.Hairline, 1f))
                    e.Graphics.DrawPath(pen, path);
            }
        }

        internal static System.Drawing.Drawing2D.GraphicsPath RoundPath(Rectangle r, int radius)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            int d = Math.Max(1, radius * 2);
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
