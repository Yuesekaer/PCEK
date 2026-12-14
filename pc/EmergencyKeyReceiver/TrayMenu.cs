using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal enum TrayGlyph { Window, Refresh, Switch, Keyboard, Repair, Exit }

    /// <summary>A transient tray menu. Each row keeps its real button action and accessible name.</summary>
    internal sealed class TrayMenuForm : Form
    {
        private const float CompactScale = .60f;
        private readonly List<TrayMenuRow> rows = new List<TrayMenuRow>();
        private Font menuFont;
        private float scale = 1;
        private int divider;
        private bool closing;
        private int activeIndex = -1;
        private bool keyboardMode;

        public TrayMenuForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Palette.Surface;
            ForeColor = Palette.Text;
            Text = "PCEK";
            AccessibleName = "PCEK 托盘菜单";
            AccessibleRole = AccessibleRole.MenuPopup;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void AddItem(TrayGlyph glyph, string caption, Action command)
        {
            int index = rows.Count;
            var row = new TrayMenuRow(glyph, caption) { TabIndex = index };
            row.MouseEnter += delegate { SelectRow(index, false); };
            row.MouseMove += delegate { SelectRow(index, false); };
            row.MouseLeave += delegate
            {
                if (!keyboardMode && activeIndex == index) SelectRow(-1, false);
            };
            row.Click += delegate
            {
                if (closing) return;
                // Dispose the popup before the action can display another window.
                Close();
                if (command != null) command();
            };
            rows.Add(row);
            Controls.Add(row);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        public void ShowAtCursor()
        {
            // The receiver is system-DPI aware. Only create this popup in the
            // taskbar monitor's coordinates, restoring the thread on every path.
            IntPtr previous = IntPtr.Zero;
            try
            {
                try { previous = SetThreadDpiAwarenessContext(new IntPtr(-4)); } // PER_MONITOR_AWARE_V2
                catch (EntryPointNotFoundException) { } // Early Windows 10
                Point cursor = Cursor.Position;
                Rectangle area = Screen.FromPoint(cursor).WorkingArea;
                ClientSize = new Size(1, 1);
                Location = cursor;
                float dpi = DpiUtil.Factor(this);
                float fit = Math.Min(area.Width / (288f * CompactScale), area.Height / (304f * CompactScale));
                LayoutMenu(Math.Min(dpi, fit));
                Location = PlaceWithin(cursor, area, Size, Px(6));
                Show();
                Activate();
            }
            finally
            {
                if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous);
            }
        }

        internal static Point PlaceWithin(Point anchor, Rectangle area, Size size, int gap)
        {
            int x = anchor.X;
            int y = anchor.Y - size.Height;
            if (y < area.Top + gap) y = anchor.Y;
            int right = area.Right - gap - size.Width;
            int bottom = area.Bottom - gap - size.Height;
            return new Point(Math.Max(area.Left + gap, Math.Min(x, right)),
                             Math.Max(area.Top + gap, Math.Min(y, bottom)));
        }

        private int Px(float value) { return (int)Math.Round(scale * value); }

        internal void LayoutMenu(float factor)
        {
            scale = factor * CompactScale;
            SuspendLayout();
            try
            {
                Font old = menuFont;
                // Keep the type readable at 100% DPI (12px in a 24px row).
                menuFont = new Font("Microsoft YaHei UI", 20f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
                Font = menuFont;
                if (old != null) old.Dispose();
                int top = 14;
                int width = Px(276);
                divider = 0;
                foreach (TrayMenuRow row in rows)
                {
                    if (row.IsExit)
                    {
                        divider = Px(top + 5);
                        top += 15;
                    }
                    row.ScaleFactor = scale;
                    row.SetBounds(Px(9), Px(top), width - Px(9) * 2, Px(40));
                    top += 42;
                }
                // Override the system minimum tracking width on high-DPI
                // desktops when this popup belongs to a lower-DPI monitor.
                MinimumSize = MaximumSize = new Size(width, Px(top + 11));
                ClientSize = MaximumSize;
                using (var path = RoundedPanel.RoundPath(ClientRectangle, Px(20)))
                    Region = new Region(path);
            }
            finally { ResumeLayout(false); }
        }

        // Mouse and keyboard share one highlight. Arrow keys must not leave
        // the row underneath a stationary pointer highlighted as well.
        private void SelectRow(int index, bool keyboard = true)
        {
            if (activeIndex == index && keyboardMode == keyboard) return;
            if (activeIndex >= 0) rows[activeIndex].Highlighted = false;
            activeIndex = index;
            keyboardMode = keyboard;
            if (index >= 0)
            {
                rows[index].Highlighted = true;
                if (keyboard) rows[index].Focus();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            int count = rows.Count;
            if (count > 0)
            {
                switch (keyData)
                {
                    case Keys.Down:
                    case Keys.Tab:
                        SelectRow((activeIndex + 1) % count);
                        return true;
                    case Keys.Up:
                    case Keys.Shift | Keys.Tab:
                        SelectRow(activeIndex < 0 ? count - 1 : (activeIndex + count - 1) % count);
                        return true;
                    case Keys.Home: SelectRow(0); return true;
                    case Keys.End: SelectRow(count - 1); return true;
                    case Keys.Enter:
                    case Keys.Space:
                        if (activeIndex >= 0) rows[activeIndex].PerformClick();
                        return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!closing && Visible && !IsDisposed) Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing = true;
            base.OnFormClosing(e);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Palette.Surface);
            using (var outline = RoundedPanel.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), Px(20)))
            using (var pen = new Pen(Palette.Hairline, Math.Max(1f, scale * .8f)))
            {
                g.DrawPath(pen, outline);
                if (divider > 0) g.DrawLine(pen, Px(19), divider, Width - Px(19), divider);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && menuFont != null)
            {
                menuFont.Dispose();
                menuFont = null;
            }
        }
    }

    internal sealed class TrayMenuRow : Button
    {
        private readonly TrayGlyph glyph;
        private bool down, highlighted;
        public float ScaleFactor = 1;
        public bool IsExit { get { return glyph == TrayGlyph.Exit; } }
        public bool Highlighted
        {
            get { return highlighted; }
            set { highlighted = value; Invalidate(); }
        }

        public TrayMenuRow(TrayGlyph glyph, string caption)
        {
            this.glyph = glyph;
            Text = caption;
            AccessibleName = caption;
            AccessibleRole = AccessibleRole.MenuItem;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            down = false; Invalidate(); base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            down = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            down = false; Invalidate(); base.OnMouseUp(e);
        }

        private int Px(float n) { return (int)Math.Round(n * ScaleFactor); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Palette.Surface);
            bool active = highlighted || down;
            bool dark = Palette.Dark;
            Color danger = dark ? Color.FromArgb(254, 133, 133) : Color.FromArgb(203, 57, 62);
            Color text = IsExit ? danger : active ? Palette.ActionText : Palette.Text;
            Color icon = IsExit || active ? text :
                (dark ? Color.FromArgb(192, 197, 209) : Color.FromArgb(82, 93, 112));
            if (active)
            {
                Color fill = Palette.ActionFill(IsExit, down);
                using (var path = RoundedPanel.RoundPath(ClientRectangle, Px(12)))
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
            }
            GraphicsState state = g.Save();
            g.TranslateTransform(Px(21), Height / 2f);
            g.ScaleTransform(ScaleFactor * 1.2f, ScaleFactor * 1.2f);
            DrawGlyph(g, glyph, icon);
            g.Restore(state);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Px(46), 0, Width - Px(58), Height),
                text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                      TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private static void DrawGlyph(Graphics g, TrayGlyph glyph, Color ink)
        {
            using (var pen = new Pen(ink, 1.6f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                switch (glyph)
                {
                    case TrayGlyph.Window:
                        using (var path = RoundedPanel.RoundPath(new Rectangle(-8, -7, 16, 14), 3))
                            g.DrawPath(pen, path);
                        g.DrawLine(pen, -8f, -2.6f, 8f, -2.6f);
                        break;
                    case TrayGlyph.Refresh:
                        g.DrawArc(pen, -7f, -7f, 14f, 14f, 25f, 312f);
                        g.DrawLines(pen, new[] { new Point(7, -8), new Point(7, -2), new Point(1, -2) });
                        break;
                    case TrayGlyph.Switch:
                        g.DrawLines(pen, new[] { new Point(-8, -4), new Point(8, -4), new Point(4, -8) });
                        g.DrawLines(pen, new[] { new Point(8, 4), new Point(-8, 4), new Point(-4, 8) });
                        break;
                    case TrayGlyph.Keyboard:
                        using (var path = RoundedPanel.RoundPath(new Rectangle(-9, -6, 18, 12), 2))
                            g.DrawPath(pen, path);
                        for (int i = 0; i < 4; i++)
                        {
                            float x = i * 3.6f - 5.5f;
                            g.DrawLine(pen, x, -2, x + .3f, -2);
                        }
                        g.DrawLine(pen, -3.7f, 2f, 3.7f, 2f);
                        break;
                    case TrayGlyph.Repair:
                        using (var shield = new GraphicsPath())
                        {
                            shield.AddLines(new[] { new PointF(0, -8.7f), new PointF(7.2f, -5.7f), new PointF(7, .3f) });
                            shield.AddBezier(7, .3f, 6.8f, 5, 2, 7.4f, 0, 8.6f);
                            shield.AddBezier(0, 8.6f, -2, 7.4f, -6.8f, 5, -7, .3f);
                            shield.AddLine(-7f, .3f, -7.2f, -5.7f);
                            shield.CloseFigure();
                            g.DrawPath(pen, shield);
                        }
                        g.DrawLines(pen, new[] { new PointF(-3, -.3f), new PointF(-.7f, 2), new PointF(3.4f, -2.2f) });
                        break;
                    case TrayGlyph.Exit:
                        g.DrawLine(pen, 0, -8, 0, 0);
                        g.DrawArc(pen, -7.3f, -7f, 14.6f, 14.6f, -51f, 282f);
                        break;
                }
            }
        }
    }
}
