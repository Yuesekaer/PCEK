using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed class RoundedInput : UserControl
    {
        public readonly TextBox Box;

        public RoundedInput()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Palette.Raised;
            BorderStyle = BorderStyle.None;
            Box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Palette.Raised,
                ForeColor = Palette.Accent,
                Font = new Font("Consolas", 16f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Left
            };
            Controls.Add(Box);
            Box.Click += delegate { SelectAll(); };
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
        }

        public override string Text
        {
            get { return Box.Text; }
            set { Box.Text = value; }
        }

        public bool ReadOnly
        {
            get { return Box.ReadOnly; }
            set { Box.ReadOnly = value; }
        }

        public void SelectAll()
        {
            Box.SelectAll();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Box.SetBounds(12, Math.Max(2, (Height - Box.PreferredHeight) / 2),
                Math.Max(1, Width - 20), Box.PreferredHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Palette.Surface);
            using (var path = RoundedPanel.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), 9))
            using (var brush = new SolidBrush(BackColor))
                e.Graphics.FillPath(brush, path);
            using (var path = RoundedPanel.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), 9))
            using (var pen = new Pen(Box.Focused ? Palette.Accent : Palette.Hairline, 1f))
                e.Graphics.DrawPath(pen, path);
        }
    }
}
