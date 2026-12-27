using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed class ThemedTextBox : UserControl
    {
        public readonly TextBox Box;
        private readonly ThemedVScrollBar bar;

        public ThemedTextBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.LogBg;
            BorderStyle = BorderStyle.FixedSingle;
            Box = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.None,
                BorderStyle = BorderStyle.None,
                Dock = DockStyle.Fill,
                BackColor = Palette.LogBg,
                ForeColor = Palette.LogText,
                Font = new Font("Consolas", 9.5f),
                WordWrap = true,
                TabStop = false
            };
            bar = new ThemedVScrollBar { Dock = DockStyle.Right };
            Controls.Add(Box);
            Controls.Add(bar);
            // Reserve the docked strip before laying out the log text.
            Box.BringToFront();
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

        public string[] Lines { get { return Box.Lines; } }
        public override string Text
        {
            get { return Box.Text; }
            set { Box.Text = value; Box.SelectionStart = 0; SyncFromBox(); }
        }

        public void AppendText(string text)
        {
            Box.AppendText(text);
            Box.SelectionStart = Box.TextLength;
            Box.ScrollToCaret();
            bar.Value = Math.Max(0, NativeScroll.LineCount(Box.Handle) - VisibleLines());
        }

        public void ScrollToTop()
        {
            NativeScroll.ScrollLines(Box.Handle, -NativeScroll.FirstVisibleLine(Box.Handle));
            SyncFromBox();
        }

        private int VisibleLines()
        {
            return Math.Max(1, Box.ClientSize.Height / Math.Max(1, Box.Font.Height));
        }

        private void SyncFromBox()
        {
            if (Box.IsDisposed) return;
            int total = NativeScroll.LineCount(Box.Handle);
            int first = NativeScroll.FirstVisibleLine(Box.Handle);
            bar.Maximum = Math.Max(1, total);
            bar.LargeChange = Math.Max(1, VisibleLines() - 2);
            bar.Value = first;
        }

        private void ScrollToLine(int line)
        {
            int first = NativeScroll.FirstVisibleLine(Box.Handle);
            NativeScroll.ScrollLines(Box.Handle, line - first);
            SyncFromBox();
        }

        private void ScrollLines(int delta)
        {
            NativeScroll.ScrollLines(Box.Handle, delta);
            SyncFromBox();
        }
    }
}
