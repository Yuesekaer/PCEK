using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed class ThemedVScrollBar : Control
    {
        private int value;
        private int maximum = 1;
        private int largeChange = 1;
        private bool hover;
        private bool dragging;
        private int dragStartY;
        private int dragStartValue;

        public event EventHandler ValueChanged;

        public ThemedVScrollBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Width = 12;
            TabStop = false;
            Cursor = Cursors.Hand;
        }

        public int Value
        {
            get { return value; }
            set
            {
                int max = Math.Max(0, maximum - largeChange);
                int v = Math.Max(0, Math.Min(max, value));
                if (v == this.value) return;
                this.value = v;
                Invalidate();
                var h = ValueChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public int Maximum
        {
            get { return maximum; }
            set
            {
                maximum = Math.Max(1, value);
                int max = Math.Max(0, maximum - largeChange);
                if (this.value > max) this.value = max;
                Invalidate();
            }
        }

        public int LargeChange
        {
            get { return largeChange; }
            set
            {
                largeChange = Math.Max(1, value);
                int max = Math.Max(0, maximum - largeChange);
                if (this.value > max) this.value = max;
                Invalidate();
            }
        }

        private Rectangle ThumbRect()
        {
            int top = 4, bottom = Height - 4;
            int track = Math.Max(1, bottom - top);
            int thumb = largeChange >= maximum
                ? track
                : Math.Max(24, (int)Math.Round(track * (double)largeChange / maximum));
            int max = Math.Max(1, maximum - largeChange);
            int y = top;
            if (maximum > largeChange)
                y += (int)Math.Round((track - thumb) * (double)value / max);
            return new Rectangle((Width - 8) / 2, y, 8, Math.Min(thumb, track));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Palette.LogBg);

            int center = Width / 2;
            int top = 4, bottom = Height - 4;
            using (var track = new SolidBrush(Palette.Dark ? Palette.Raised : Palette.Hairline))
            using (var path = RoundPath(new Rectangle(center - 2, top, 4, Math.Max(1, bottom - top)), 2))
                e.Graphics.FillPath(track, path);
            if (maximum <= largeChange)
            {
                using (var idle = new SolidBrush(Color.FromArgb(70, Palette.Accent)))
                using (var path = RoundPath(new Rectangle(center - 4, top, 8, Math.Max(1, bottom - top)), 4))
                    e.Graphics.FillPath(idle, path);
                return;
            }

            var thumb = ThumbRect();
            Color thumbColor = hover || dragging
                ? Palette.Accent
                : Color.FromArgb(Palette.Dark ? 190 : 155, Palette.Accent);
            using (var brush = new SolidBrush(thumbColor))
            using (var path = RoundPath(thumb, 4))
                e.Graphics.FillPath(brush, path);
        }

        private static System.Drawing.Drawing2D.GraphicsPath RoundPath(Rectangle r, int radius)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            int d = Math.Max(1, radius * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var thumb = ThumbRect();
            if (thumb.Contains(e.Location))
            {
                dragging = true;
                dragStartY = e.Y;
                dragStartValue = value;
                Capture = true;
            }
            else
            {
                Value += e.Y < thumb.Top ? -largeChange : largeChange;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            int top = 4, bottom = Height - 4;
            int track = Math.Max(1, bottom - top);
            int max = Math.Max(1, maximum - largeChange);
            int thumb = ThumbRect().Height;
            int travel = Math.Max(1, track - thumb);
            Value = dragStartValue + (int)Math.Round((e.Y - dragStartY) * (double)max / travel);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Capture = false;
            Invalidate();
        }
    }
}
