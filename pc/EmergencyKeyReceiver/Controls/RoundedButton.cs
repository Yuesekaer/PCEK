using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed class RoundedButton : Button
    {
        private bool hover;
        private bool down;

        public RoundedButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            // WinForms buttons are opaque windows; clear the whole client to the
            // parent surface first, otherwise the four transparent corners can
            // retain stale black pixels when the mouse repaints the button.
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Palette.Surface);
            Color fill = Enabled ? BackColor : Palette.Raised;
            Color ink = Enabled ? ForeColor : Palette.Muted;
            Color edge = Palette.Hairline;
            bool primary = BackColor.ToArgb() == Palette.Accent.ToArgb();
            if (Enabled && (hover || down))
            {
                if (primary)
                    fill = Palette.Blend(BackColor, Palette.Dark ? Color.White : Color.Black, down ? .18f : .08f);
                else
                {
                    bool danger = ForeColor.ToArgb() == Palette.Error.ToArgb();
                    ink = danger ? Palette.Error : Palette.ActionText;
                    fill = Palette.ActionFill(danger, down);
                    edge = Palette.Blend(fill, ink, down ? .30f : .18f);
                }
            }
            float w = Math.Max(1, ClientRectangle.Width - 1);
            float h = Math.Max(1, ClientRectangle.Height - 1);
            // Small buttons can be shorter than two 16-DIP radii. Use the
            // actual stroke bounds, including half pixels on odd heights.
            float r = Math.Min(16f * DpiUtil.Factor(this), Math.Min(w, h) / 2f);
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddArc(0, 0, r * 2, r * 2, 180, 90);
            path.AddArc(w - r * 2, 0, r * 2, r * 2, 270, 90);
            path.AddArc(w - r * 2, h - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(0, h - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();

            using (var brush = new SolidBrush(fill)) e.Graphics.FillPath(brush, path);
            if (!primary)
            {
                using (var pen = new Pen(edge, 1f)) e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis);
            path.Dispose();
        }
    }
}
