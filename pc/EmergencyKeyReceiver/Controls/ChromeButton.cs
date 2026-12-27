using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal enum ChromeGlyph { Minimize, Maximize, Restore, Close }

    internal sealed class ChromeButton : Control
    {
        public ChromeGlyph Glyph;
        private bool hover;
        private bool down;

        public ChromeButton(ChromeGlyph glyph)
        {
            Glyph = glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = 44;
            Height = 32;
            TabStop = false;
            Cursor = Cursors.Hand;
            BackColor = Palette.Surface;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color fill = BackColor;
            if (hover) fill = Glyph == ChromeGlyph.Close
                ? Color.FromArgb(232, 17, 35)
                : ControlPaint.Light(BackColor, 0.08f);
            if (down) fill = ControlPaint.Dark(fill, 0.06f);
            e.Graphics.Clear(fill);
            Color ink = Glyph == ChromeGlyph.Close && hover ? Color.White : Palette.Text;
            using (var pen = new Pen(ink, Math.Max(1f, 1.2f * DpiUtil.Factor(this))))
            {
                float cx = Width / 2f, cy = Height / 2f;
                float s = 4.5f * DpiUtil.Factor(this);
                if (Glyph == ChromeGlyph.Minimize)
                {
                    e.Graphics.DrawLine(pen, cx - s, cy + 2, cx + s, cy + 2);
                }
                else if (Glyph == ChromeGlyph.Close)
                {
                    e.Graphics.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
                    e.Graphics.DrawLine(pen, cx + s, cy - s, cx - s, cy + s);
                }
                else
                {
                    var rect = new RectangleF(cx - s, cy - s, s * 2, s * 2);
                    if (Glyph == ChromeGlyph.Restore)
                    {
                        e.Graphics.DrawRectangle(pen, rect.X + 2, rect.Y - 2, rect.Width - 2, rect.Height - 2);
                        e.Graphics.DrawRectangle(pen, rect.X - 2, rect.Y + 2, rect.Width - 2, rect.Height - 2);
                    }
                    else
                    {
                        e.Graphics.DrawRectangle(pen, rect.X, rect.Y, rect.Width, rect.Height);
                    }
                }
            }
        }
    }
}
