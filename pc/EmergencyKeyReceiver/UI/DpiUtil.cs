using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal static class DpiUtil
    {
        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        public static float Factor(Control c)
        {
            try
            {
                uint dpi = GetDpiForWindow(c.Handle);
                if (dpi >= 72) return dpi / 96f;
            }
            catch { }
            return Math.Max(1f, c.DeviceDpi / 96f);
        }

        public static void Scale(Form form, float factor)
        {
            if (form == null || factor <= 1.01f || factor > 4f) return;
            form.SuspendLayout();
            var client = form.ClientSize;
            form.ClientSize = new Size(
                (int)Math.Round(client.Width * factor),
                (int)Math.Round(client.Height * factor));
            form.MinimumSize = new Size(
                (int)Math.Round(form.MinimumSize.Width * factor),
                (int)Math.Round(form.MinimumSize.Height * factor));
            foreach (Control child in form.Controls) ScaleTree(child, factor);
            form.ResumeLayout(true);
        }

        public static void ScaleChildren(Control root, float factor)
        {
            if (root == null || factor <= 1.01f || factor > 4f) return;
            root.SuspendLayout();
            foreach (Control child in root.Controls) ScaleTree(child, factor);
            root.ResumeLayout(true);
        }

        private static void ScaleTree(Control c, float f)
        {
            if (c.Dock == DockStyle.None && !c.AutoSize)
            {
                c.Left = (int)Math.Round(c.Left * f);
                c.Top = (int)Math.Round(c.Top * f);
                c.Width = (int)Math.Round(c.Width * f);
                c.Height = (int)Math.Round(c.Height * f);
            }
            else if (c.Dock == DockStyle.Top || c.Dock == DockStyle.Bottom)
            {
                c.Height = (int)Math.Round(c.Height * f);
            }
            else if (c.Dock == DockStyle.Left || c.Dock == DockStyle.Right)
            {
                c.Width = (int)Math.Round(c.Width * f);
            }
            c.Padding = ScalePadding(c.Padding, f);
            c.Margin = ScalePadding(c.Margin, f);

            var table = c as TableLayoutPanel;
            if (table != null)
            {
                foreach (ColumnStyle col in table.ColumnStyles)
                    if (col.SizeType == SizeType.Absolute) col.Width *= f;
                foreach (RowStyle row in table.RowStyles)
                    if (row.SizeType == SizeType.Absolute) row.Height *= f;
            }
            foreach (Control child in c.Controls) ScaleTree(child, f);
        }

        private static Padding ScalePadding(Padding p, float f)
        {
            return new Padding(
                (int)Math.Round(p.Left * f), (int)Math.Round(p.Top * f),
                (int)Math.Round(p.Right * f), (int)Math.Round(p.Bottom * f));
        }
    }
}
