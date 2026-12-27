using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal static class WindowDragHelper
    {
        // WinForms mouse events do not bubble. Only register passive surfaces,
        // leaving buttons, links, text selection and scrollbars to their owners.
        public static void AttachBackground(Control surface, Form owner)
        {
            if (surface is LinkLabel) return;
            if (!(surface is Form || surface is Panel || surface is Label ||
                  surface is PictureBox || surface is ThemedTextBox)) return;
            Attach(surface, owner);
            foreach (Control child in surface.Controls) AttachBackground(child, owner);
        }
        public static void Attach(Control c, Form owner)
        {
            bool dragging = false;
            Point startMouse = Point.Empty, startWindow = Point.Empty;
            c.MouseCaptureChanged += delegate { if (!c.Capture) dragging = false; };

            c.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                if (e.Clicks == 2)
                {
                    dragging = false;
                    c.Capture = false;
                    owner.WindowState = owner.WindowState == FormWindowState.Maximized
                        ? FormWindowState.Normal : FormWindowState.Maximized;
                    return;
                }
                startMouse = c.PointToScreen(e.Location);
                dragging = true;
                startWindow = owner.Location;
                c.Capture = true;
            };
            c.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!dragging || e.Button != MouseButtons.Left) return;
                Point now = c.PointToScreen(e.Location);
                int dx = now.X - startMouse.X;
                int dy = now.Y - startMouse.Y;
                if (owner.WindowState == FormWindowState.Maximized && (Math.Abs(dx) > 2 || Math.Abs(dy) > 2))
                {
                    owner.WindowState = FormWindowState.Normal;
                    startWindow = owner.Location;
                    startMouse = now;
                }
                owner.Location = new Point(startWindow.X + dx, startWindow.Y + dy);
            };
            c.MouseUp += delegate
            {
                dragging = false;
                c.Capture = false;
            };
        }
    }
}
