using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed class ThemedRichTextBox : UserControl
    {
        public readonly RichTextBox Box;
        private readonly ThemedVScrollBar bar;

        public ThemedRichTextBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Box = new RichTextBox
            {
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                BackColor = Palette.Surface,
                ForeColor = Palette.Text,
                Font = new Font("Microsoft YaHei UI", 9.5f),
                ScrollBars = RichTextBoxScrollBars.None,
                DetectUrls = false,
                WordWrap = true,
                TabStop = false
            };
            bar = new ThemedVScrollBar { Dock = DockStyle.Right };
            Controls.Add(Box);
            Controls.Add(bar);
            // Reserve the right dock before RichEdit measures the wrapping width.
            // The track is centered in its own strip, clear of the final glyph.
            bar.Width = 20;
            Padding = new Padding(10, 6, 2, 6);
            Box.BringToFront();
            BackColor = Palette.Surface;
            ForeColor = Palette.Text;
            Box.TextChanged += delegate { SyncFromBox(); };
            Box.Resize += delegate { SyncFromBox(); };
            Box.HandleCreated += delegate { SyncFromBox(); };
            Box.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                ScrollLines(-(e.Delta / 120) * 3);
                var h = e as HandledMouseEventArgs;
                if (h != null) h.Handled = true;
            };
            bar.ValueChanged += delegate { ScrollToLine(bar.Value); };
        }

        public Font SelectionFont
        {
            get { return Box.SelectionFont; }
            set { Box.SelectionFont = value; }
        }

        public Color SelectionColor
        {
            get { return Box.SelectionColor; }
            set { Box.SelectionColor = value; }
        }

        public int SelectionStart
        {
            get { return Box.SelectionStart; }
            set { Box.SelectionStart = value; }
        }

        public int SelectionLength
        {
            get { return Box.SelectionLength; }
            set { Box.SelectionLength = value; }
        }

        public bool DetectUrls
        {
            get { return Box.DetectUrls; }
            set { Box.DetectUrls = value; }
        }

        public bool WordWrap
        {
            get { return Box.WordWrap; }
            set { Box.WordWrap = value; }
        }

        public bool ReadOnly
        {
            get { return Box.ReadOnly; }
            set { Box.ReadOnly = value; }
        }

        public override string Text
        {
            get { return Box.Text; }
            set { Box.Text = value; Box.SelectionStart = 0; SyncFromBox(); }
        }

        public new Color BackColor
        {
            get { return Box.BackColor; }
            set { base.BackColor = value; Box.BackColor = value; }
        }

        public new Color ForeColor
        {
            get { return Box.ForeColor; }
            set { base.ForeColor = value; Box.ForeColor = value; }
        }

        public new Font Font
        {
            get { return Box.Font; }
            set { base.Font = value; Box.Font = value; }
        }

        public void AppendText(string text)
        {
            Box.AppendText(text);
            Box.SelectionStart = Box.TextLength;
            Box.ScrollToCaret();
            SyncFromBox();
        }

        public void ScrollToTop()
        {
            NativeScroll.ScrollLines(Box.Handle, -NativeScroll.FirstVisibleLine(Box.Handle));
            SyncFromBox();
        }

        private void SyncFromBox()
        {
            if (Box.IsDisposed) return;
            int total = NativeScroll.LineCount(Box.Handle);
            int first = NativeScroll.FirstVisibleLine(Box.Handle);
            bar.Maximum = Math.Max(1, total);
            // Measure the last page in RichEdit coordinates. A font-height
            // estimate misses wrapped lines and the taller headings.
            int last = Math.Max(0, Box.TextLength - 1);
            int target = Box.GetPositionFromCharIndex(last).Y + Box.Font.Height + 4 - Box.ClientSize.Height;
            int lo = 0, hi = Math.Max(0, total - 1);
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                int index = Box.GetFirstCharIndexFromLine(mid);
                if (index >= 0 && Box.GetPositionFromCharIndex(index).Y < target) lo = mid + 1;
                else hi = mid;
            }
            bar.LargeChange = Math.Max(1, total - lo);
            syncing = true;
            try { bar.Value = first; }
            finally { syncing = false; }
        }

        private bool syncing;
        private void ScrollToLine(int line)
        {
            if (syncing) return;
            int first = NativeScroll.FirstVisibleLine(Box.Handle);
            NativeScroll.ScrollLines(Box.Handle, line - first);
            SyncFromBox();
        }

        private void ScrollLines(int delta)
        {
            bar.Value += delta;
        }
    }

    /** Old-frame overlay used to cross-fade the day/night palette. */
}
