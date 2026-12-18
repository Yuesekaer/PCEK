using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion(EmergencyKey.AppInfo.Version + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(EmergencyKey.AppInfo.Version + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(EmergencyKey.AppInfo.Version)]

namespace EmergencyKey
{
    internal static class AppInfo
    {
        public const string Version = "2.0.3";
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string crash = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "receiver-crash.log");
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                try { File.AppendAllText(crash, DateTime.Now.ToString("s") + " FATAL: " +
                    e.ExceptionObject + "\r\n"); } catch { }
            };

            bool adbMode = false, dryRun = false, hidden = false, allowMulti = false;
            bool? darkArg = null;
            string tokenArg = null, adbPath = null, logPath = null;
            int portArg = 0, adbPortArg = 0;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--adb": adbMode = true; break;
                    case "--lan": adbMode = false; break;
                    case "--dark": darkArg = true; break;
                    case "--light": darkArg = false; break;
                    case "--dry-run": dryRun = true; break;
                    case "--hidden": hidden = true; break;
                    case "--multi": allowMulti = true; break;
                    case "--port":
                        if (i + 1 < args.Length) int.TryParse(args[++i], out portArg);
                        break;
                    case "--adb-port":
                        if (i + 1 < args.Length) int.TryParse(args[++i], out adbPortArg);
                        break;
                    case "--token":
                        if (i + 1 < args.Length) tokenArg = args[++i];
                        break;
                    case "--adb-path":
                        if (i + 1 < args.Length) adbPath = args[++i];
                        break;
                    case "--log-file":
                        if (i + 1 < args.Length) logPath = args[++i];
                        break;
                    case "--help":
                        MessageBox.Show(
                            "PCEK.exe [--adb|--lan] [--port 9090] [--token 123456]\r\n" +
                            "  [--adb-port 58400] [--adb-path adb.exe] [--dry-run] [--hidden]\r\n" +
                            "  [--light|--dark]\r\n\r\n" +
                            "--adb      使用数据线 ADB 转发模式（自动执行 adb forward；adb 随包附带）\r\n" +
                            "--lan      使用局域网模式（默认；显示本机 IP，手机填 IP/端口/令牌）\r\n" +
                            "--light    白日模式（默认）\r\n" +
                            "--dark     黑夜模式\r\n" +
                            "--dry-run  只解码并显示按键，不注入系统\r\n" +
                            "--hidden   启动后隐藏到托盘",
                            "PCEK · 接收器");
                        return;
                }
            }

            bool created;
            string mutexName = allowMulti
                ? "PcEmergencyKeyReceiver-test-" + Guid.NewGuid().ToString("N")
                : "PcEmergencyKeyReceiver";
            using (var mutex = new Mutex(true, mutexName, out created))
            {
                if (!created)
                {
                    MessageBox.Show("接收器已经在运行。", "PCEK");
                    return;
                }

                var cfg = Config.Load();
                if (portArg > 0) cfg.Port = portArg;
                if (adbPortArg > 0) cfg.AdbPort = adbPortArg;
                if (tokenArg != null) cfg.Token = tokenArg;
                if (string.IsNullOrEmpty(cfg.Token)) cfg.Token = Config.NewToken();
                if (darkArg.HasValue) cfg.DarkTheme = darkArg.Value;
                cfg.Save();

                Injector.DryRun = dryRun;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
                {
                    try { File.AppendAllText(crash, DateTime.Now.ToString("s") + " UI: " +
                        e.Exception + "\r\n"); } catch { }
                };
                try { File.AppendAllText(crash, DateTime.Now.ToString("s") + " creating form\r\n"); }
                catch { }
                try
                {
                    var form = new MainForm(cfg, adbMode, adbPath, hidden, logPath);
                    Application.Run(form);
                }
                catch (Exception ex)
                {
                    try { File.AppendAllText(crash, DateTime.Now.ToString("s") + " FATAL: " + ex + "\r\n"); } catch { }
                    MessageBox.Show(ex.ToString(), "PCEK · 启动失败");
                }
            }
        }
    }

    internal sealed class Config
    {
        public int Port = 9090;
        public int AdbPort = 58400;
        public string Token = "";
        public string AdbPath = "";
        public bool DarkTheme = false;

        private static string PathFile
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PCEK.ini"); }
        }

        public static Config Load()
        {
            var c = new Config();
            try
            {
                if (File.Exists(PathFile))
                {
                    foreach (string raw in File.ReadAllLines(PathFile))
                    {
                        string line = raw.Trim();
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string v = line.Substring(eq + 1).Trim();
                        if (k == "port") int.TryParse(v, out c.Port);
                        else if (k == "adbport") int.TryParse(v, out c.AdbPort);
                        else if (k == "token") c.Token = v;
                        else if (k == "adbpath") c.AdbPath = v;
                        else if (k == "theme") c.DarkTheme = v.Equals("dark", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
            if (c.Port <= 0 || c.Port > 65535) c.Port = 9090;
            if (c.AdbPort <= 0 || c.AdbPort > 65535) c.AdbPort = 58400;
            return c;
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(PathFile,
                    "port=" + Port + "\r\nadbport=" + AdbPort + "\r\ntoken=" + Token +
                    "\r\nadbpath=" + AdbPath + "\r\ntheme=" + (DarkTheme ? "dark" : "light") + "\r\n");
            }
            catch { }
        }

        public static string NewToken()
        {
            var bytes = new byte[4];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(bytes);
            int v = (int)(BitConverter.ToUInt32(bytes, 0) % 1000000);
            return v.ToString("D6");
        }
    }

    internal static class NativeScroll
    {
        internal const int EM_GETLINECOUNT = 0xBA;
        internal const int EM_GETFIRSTVISIBLELINE = 0xCE;
        internal const int EM_LINESCROLL = 0xB6;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        internal static int LineCount(IntPtr h)
        {
            return h == IntPtr.Zero ? 0 : (int)SendMessage(h, EM_GETLINECOUNT, IntPtr.Zero, IntPtr.Zero);
        }

        internal static int FirstVisibleLine(IntPtr h)
        {
            return h == IntPtr.Zero ? 0 : (int)SendMessage(h, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero);
        }

        internal static void ScrollLines(IntPtr h, int delta)
        {
            if (h != IntPtr.Zero && delta != 0)
                SendMessage(h, EM_LINESCROLL, IntPtr.Zero, (IntPtr)delta);
        }
    }

    /** Slim owner-drawn scrollbar used by both the log and the help window. */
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
    internal sealed class FadeOverlay : Control
    {
        private readonly Image oldImage;
        private readonly Image newImage;
        private int alpha = 255;

        public FadeOverlay(Image oldImage, Image newImage)
        {
            this.oldImage = oldImage;
            this.newImage = newImage;
            Dock = DockStyle.Fill;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
        }

        public int Alpha
        {
            get { return alpha; }
            set { alpha = Math.Max(0, Math.Min(255, value)); Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Palette.Ink);
            if (newImage != null)
                e.Graphics.DrawImage(newImage, ClientRectangle);
            if (oldImage == null || alpha <= 0) return;
            var attrs = new System.Drawing.Imaging.ImageAttributes();
            var matrix = new System.Drawing.Imaging.ColorMatrix();
            matrix.Matrix33 = alpha / 255f;
            attrs.SetColorMatrix(matrix);
            e.Graphics.DrawImage(oldImage, ClientRectangle, 0, 0, oldImage.Width, oldImage.Height,
                GraphicsUnit.Pixel, attrs);
            attrs.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (oldImage != null) oldImage.Dispose();
                if (newImage != null) newImage.Dispose();
            }
            base.Dispose(disposing);
        }
    }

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

    internal sealed class TitleBar : Panel
    {
        private readonly Form owner;
        private readonly ChromeButton min, max, close;
        private readonly Label title;
        private readonly Label sub;
        private bool dragging;
        private Point dragMouse;
        private Point dragWindow;
        private DateTime lastDown;
        private Point lastDownPoint;

        public TitleBar(Form owner)
        {
            this.owner = owner;
            Dock = DockStyle.Top;
            Height = 40;
            BackColor = Palette.Surface;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            title = new Label
            {
                Text = "PCEK",
                AutoSize = true,
                ForeColor = Palette.Text,
                Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            sub = new Label
            {
                Text = "Windows 接收器",
                AutoSize = true,
                ForeColor = Palette.Muted,
                Font = new Font("Microsoft YaHei UI", 8.5f),
                BackColor = Color.Transparent
            };
            Controls.Add(title);
            Controls.Add(sub);
            title.MouseDown += delegate(object s, MouseEventArgs e) { OnMouseDown(e); };
            sub.MouseDown += delegate(object s, MouseEventArgs e) { OnMouseDown(e); };
            title.DoubleClick += delegate { OnDoubleClick(EventArgs.Empty); };
            sub.DoubleClick += delegate { OnDoubleClick(EventArgs.Empty); };

            min = new ChromeButton(ChromeGlyph.Minimize);
            max = new ChromeButton(ChromeGlyph.Maximize);
            close = new ChromeButton(ChromeGlyph.Close);
            min.Click += delegate { owner.WindowState = FormWindowState.Minimized; };
            max.Click += delegate { ToggleMaximize(); };
            close.Click += delegate { owner.Close(); };
            Controls.Add(min);
            Controls.Add(max);
            Controls.Add(close);
            LayoutChrome();
        }

        private void ToggleMaximize()
        {
            owner.WindowState = owner.WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal : FormWindowState.Maximized;
            max.Glyph = owner.WindowState == FormWindowState.Maximized
                ? ChromeGlyph.Restore : ChromeGlyph.Maximize;
            max.Invalidate();
        }

        private void LayoutChrome()
        {
            if (min == null || max == null || close == null || title == null || sub == null) return;
            int right = Width - 4;
            close.Location = new Point(right - close.Width, 0);
            max.Location = new Point(close.Left - max.Width, 0);
            min.Location = new Point(max.Left - min.Width, 0);
            title.Location = new Point(16, 7);
            sub.Location = new Point(70, 11);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChrome();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Palette.Surface);
            using (var pen = new Pen(Palette.Hairline, 1f))
                e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            using (var brush = new SolidBrush(Palette.Accent))
                e.Graphics.FillRectangle(brush, 8, (Height - 8) / 2, 4, 8);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            DateTime now = DateTime.UtcNow;
            if ((now - lastDown).TotalMilliseconds < 450 &&
                Math.Abs(Cursor.Position.X - lastDownPoint.X) < 5 &&
                Math.Abs(Cursor.Position.Y - lastDownPoint.Y) < 5)
            {
                lastDown = DateTime.MinValue;
                dragging = false;
                Capture = false;
                ToggleMaximize();
                return;
            }
            lastDown = now;
            lastDownPoint = Cursor.Position;
            dragging = true;
            dragMouse = Cursor.Position;
            dragWindow = owner.Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging || e.Button != MouseButtons.Left) return;
            Point now = Cursor.Position;
            int dx = now.X - dragMouse.X;
            int dy = now.Y - dragMouse.Y;
            if (owner.WindowState == FormWindowState.Maximized && (Math.Abs(dx) > 2 || Math.Abs(dy) > 2))
            {
                owner.WindowState = FormWindowState.Normal;
                dragWindow = owner.Location;
                dragMouse = now;
            }
            owner.Location = new Point(dragWindow.X + dx, dragWindow.Y + dy);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Capture = false;
        }
    }

    internal static class NativeWindowMethods
    {
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }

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

    internal static class Palette
    {
        public static bool Dark;
        public static Color Ink;
        public static Color Surface;
        public static Color Raised;
        public static Color Hairline;
        public static Color Text;
        public static Color Muted;
        public static Color Dim;
        public static Color Accent;
        public static Color AccentInk;
        public static Color Mint;
        public static Color Amber;
        public static Color Error;
        public static Color LogBg;
        public static Color LogText;

        public static Color ActionText
        {
            get { return Dark ? Color.FromArgb(130, 180, 255) : Color.FromArgb(25, 98, 207); }
        }

        public static Color Blend(Color a, Color b, float amount)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * amount),
                                  (int)(a.G + (b.G - a.G) * amount),
                                  (int)(a.B + (b.B - a.B) * amount));
        }

        public static Color ActionFill(bool danger, bool pressed)
        {
            Color surface = danger
                ? (Dark ? Color.FromArgb(64, 36, 42) : Color.FromArgb(255, 238, 238))
                : (Dark ? Color.FromArgb(35, 54, 79) : Color.FromArgb(234, 242, 255));
            return pressed ? Blend(surface, danger ? Error : ActionText, .13f) : surface;
        }

        static Palette() { ApplyTheme(false); }

        public static void ApplyTheme(bool dark)
        {
            Dark = dark;
            if (dark)
            {
                Ink = Color.FromArgb(17, 19, 24);
                Surface = Color.FromArgb(27, 29, 35);
                Raised = Color.FromArgb(37, 40, 48);
                Hairline = Color.FromArgb(51, 55, 65);
                Text = Color.FromArgb(243, 244, 246);
                Muted = Color.FromArgb(161, 167, 179);
                Dim = Color.FromArgb(154, 164, 180);
                Accent = Color.FromArgb(91, 155, 255);
                AccentInk = Color.FromArgb(8, 16, 28);
                Mint = Color.FromArgb(52, 211, 153);
                Amber = Color.FromArgb(251, 191, 36);
                Error = Color.FromArgb(248, 113, 113);
                LogBg = Color.FromArgb(21, 23, 28);
                LogText = Color.FromArgb(201, 209, 217);
            }
            else
            {
                Ink = Color.FromArgb(244, 245, 247);
                Surface = Color.White;
                Raised = Color.FromArgb(242, 243, 245);
                Hairline = Color.FromArgb(229, 231, 235);
                Text = Color.FromArgb(17, 19, 24);
                Muted = Color.FromArgb(107, 114, 128);
                Dim = Color.FromArgb(99, 108, 122);
                Accent = Color.FromArgb(59, 130, 246);
                AccentInk = Color.White;
                Mint = Color.FromArgb(16, 185, 129);
                Amber = Color.FromArgb(217, 119, 6);
                Error = Color.FromArgb(220, 38, 38);
                LogBg = Color.FromArgb(247, 248, 250);
                LogText = Color.FromArgb(75, 85, 99);
            }
        }
    }

    internal sealed class MainForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr,
            ref int value, int size);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private readonly Config cfg;
        private bool adbMode;
        private string adbPath;
        private readonly bool startHidden;
        private readonly string logPath;

        private Label statusLabel;
        private Label detailLabel;
        private Label modeSub;
        private Label portCaption;
        private RoundedInput tokenBox;
        private ThemedTextBox logBox;
        private Panel contentHost;
        private Panel headPanel;        private Button startBtn;
        private Button modeBtn;
        private Button addrCopyBtn;
        private Button fixBtn;
        private Button chooseAdbBtn;
        private Button refreshBtn;
        private Button themeBtn;
        private NotifyIcon tray;
        private TrayMenuForm trayMenu;
        private Link link;
        private bool exiting;
        private bool running;
        private bool tokenWarned;
        private bool versionWarned;
        private bool themeAnimating;
        private Action applyThemeColors;
        private bool statusConnected;

        public MainForm(Config cfg, bool adbMode, string adbPath, bool startHidden, string logPath)
        {
            this.cfg = cfg;
            Palette.ApplyTheme(cfg.DarkTheme);
            this.adbMode = adbMode;
            this.adbPath = string.IsNullOrEmpty(adbPath) ? cfg.AdbPath : adbPath;
            if (string.IsNullOrEmpty(this.adbPath))
            {
                this.adbPath = AdbClientLink.FindAdb();
                if (string.IsNullOrEmpty(this.adbPath))
                {
                    // surfaced after the form exists; see StartReceiver
                }
            }
            this.startHidden = startHidden;
            this.logPath = logPath;

            Text = "PCEK · Windows 接收器";
            FormBorderStyle = FormBorderStyle.None;
            Width = 720;
            Height = 700;
            MinimumSize = new Size(720, 640);
            Text = "PCEK · 接收器 C";
            Width = 760;
            Height = 720;
            MinimumSize = new Size(740, 660);
            StartPosition = FormStartPosition.CenterScreen;
            MaximizedBounds = Screen.PrimaryScreen.WorkingArea;
            BackColor = Palette.Ink;
            ForeColor = Palette.Text;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            AutoScaleMode = AutoScaleMode.None;
            Icon = CreateTrayIcon();

            BuildUi();
            CreateControl();
            BuildTray();
            StartReceiver();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(18);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 210));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            root.Padding = new Padding(26);
            root.RowStyles[0].Height = 92;
            root.RowStyles[1].Height = 226;
            root.RowStyles[2].Height = 66;
            root.RowStyles[4].Height = 30;
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Palette.Ink };
            content.Controls.Add(root);
            contentHost = content;
            Controls.Add(content);

            var head = new Panel { Dock = DockStyle.Fill, BackColor = Palette.Ink };
            headPanel = head;
            var icon = new PictureBox
            {
                Image = LoadAppIcon(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(0, 8),
                Size = new Size(34, 34)
            };
            var title = new Label
            {
                Text = "PCEK · 接收器",
                Font = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold),
                ForeColor = Palette.Text,
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(44, 0)
            };
            title.Font = new Font("Microsoft YaHei UI", 22f, FontStyle.Bold);
            title.Location = new Point(48, 0);
            var sub = new Label
            {
                Text = adbMode
                    ? "ADB 转发模式 · 手机端监听，PC 自动 adb forward"
                    : "局域网模式 · 手机与电脑需在同一网络",
                ForeColor = Palette.Muted,
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(46, 48)
            };
            modeSub = sub;
            head.Controls.Add(icon);
            head.Controls.Add(title);
            head.Controls.Add(sub);
            var winMin = new ChromeButton(ChromeGlyph.Minimize) { BackColor = Palette.Ink, Width = 40, Height = 30 };
            var winMax = new ChromeButton(ChromeGlyph.Maximize) { BackColor = Palette.Ink, Width = 40, Height = 30 };
            var winClose = new ChromeButton(ChromeGlyph.Close) { BackColor = Palette.Ink, Width = 40, Height = 30 };
            winMin.Click += delegate { WindowState = FormWindowState.Minimized; };
            winMax.Click += delegate
            {
                WindowState = WindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal : FormWindowState.Maximized;
            };
            winClose.Click += delegate { Close(); };
            head.Controls.Add(winMin);
            head.Controls.Add(winMax);
            head.Controls.Add(winClose);
            Action layoutWindowButtons = delegate
            {
                int top = 2;
                winClose.Location = new Point(head.Width - winClose.Width - 2, top);
                winMax.Location = new Point(winClose.Left - winMax.Width, top);
                winMin.Location = new Point(winMax.Left - winMin.Width, top);
            };
            head.Resize += delegate { layoutWindowButtons(); };
            head.Layout += delegate { layoutWindowButtons(); };
            head.Paint += delegate { layoutWindowButtons(); };
            layoutWindowButtons();
            root.Controls.Add(head, 0, 0);

            var info = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 4,
                BackColor = Palette.Surface,
                Padding = new Padding(14)
            };
            info.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
            info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            info.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 104));
            info.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            info.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            info.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            info.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            var infoCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Palette.Surface,
                Radius = 12,
                Padding = new Padding(1)
            };
            infoCard.Radius = 22;
            // Keep the rectangular inner table clear of the curved outline.
            infoCard.Padding = new Padding(8);
            info.Padding = new Padding(12);
            info.Dock = DockStyle.Fill;
            infoCard.Controls.Add(info);
            root.Controls.Add(infoCard, 0, 1);

            info.Controls.Add(Muted("状态"), 0, 0);
            statusLabel = new Label
            {
                Text = "● 未启动",
                ForeColor = Palette.Amber,
                Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            info.Controls.Add(statusLabel, 1, 0);

            portCaption = Muted(adbMode ? "ADB 端口" : "电脑地址");
            info.Controls.Add(portCaption, 0, 1);
            detailLabel = new Label
            {
                Text = adbMode ? cfg.AdbPort.ToString() : cfg.Port.ToString(),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Consolas", 11f),
                ForeColor = Palette.Text
            };
            info.Controls.Add(detailLabel, 1, 1);
            addrCopyBtn = SmallButton("复制地址");
            addrCopyBtn.Click += delegate { CopyAddress(); };
            info.Controls.Add(addrCopyBtn, 2, 1);

            info.Controls.Add(Muted("配对令牌"), 0, 2);
            tokenBox = new RoundedInput
            {
                Text = cfg.Token,
                ReadOnly = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 7, 0, 7)
            };
            tokenBox.Box.ForeColor = Palette.Accent;
            tokenBox.Box.Font = new Font("Consolas", 16f, FontStyle.Bold);
            info.Controls.Add(tokenBox, 1, 2);
            var renew = SmallButton("新令牌");
            renew.Click += delegate { RenewToken(); };
            info.Controls.Add(renew, 2, 2);

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0, 6, 0, 0)
            };
            fixBtn = new RoundedButton
            {
                Text = "修复 ADB 授权",
                Width = 132,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text,
                Font = new Font("Microsoft YaHei UI", 9f)
            };
            fixBtn.FlatAppearance.BorderColor = Palette.Hairline;
            fixBtn.Click += delegate { ResetAdbAuthorization(); };
            actions.Controls.Add(fixBtn);

            refreshBtn = new RoundedButton
            {
                Text = "刷新 ADB",
                Width = 78,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text,
                Font = new Font("Microsoft YaHei UI", 9f),
                Margin = new Padding(8, 3, 0, 3)
            };
            refreshBtn.FlatAppearance.BorderColor = Palette.Hairline;
            refreshBtn.Click += delegate { RefreshReceiver(); };
            actions.Controls.Add(refreshBtn);

            var copyToken = new RoundedButton
            {
                Text = "复制令牌",
                Width = 92,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text,
                Font = new Font("Microsoft YaHei UI", 9f),
                Margin = new Padding(8, 3, 0, 3)
            };
            copyToken.FlatAppearance.BorderColor = Palette.Hairline;
            copyToken.Click += delegate { CopyToken(); };
            actions.Controls.Add(copyToken);

            var release = new RoundedButton
            {
                Text = "释放按键",
                Width = 90,
                Height = 28,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text,
                Font = new Font("Microsoft YaHei UI", 9f),
                Margin = new Padding(8, 3, 0, 3)
            };
            release.FlatAppearance.BorderColor = Palette.Hairline;
            release.Click += delegate { ReleaseAll(); };
            actions.Controls.Add(release);

            info.Controls.Add(actions, 0, 3);
            info.SetColumnSpan(actions, 3);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 6, 0, 0)
            };
            startBtn = new RoundedButton
            {
                Text = "停止",
                Width = 92,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Accent,
                ForeColor = Palette.AccentInk,
                Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold)
            };
            startBtn.FlatAppearance.BorderSize = 0;
            startBtn.Click += delegate { ToggleRunning(); };
            buttons.Controls.Add(startBtn);

            modeBtn = new RoundedButton
            {
                Text = adbMode ? "切换到局域网" : "切换到 USB/ADB",
                Width = 150,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text
            };
            modeBtn.FlatAppearance.BorderColor = Palette.Hairline;
            modeBtn.Click += delegate { ToggleMode(); };
            buttons.Controls.Add(modeBtn);

            chooseAdbBtn = new RoundedButton
            {
                Text = "选择 ADB",
                Width = 98,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text
            };
            chooseAdbBtn.FlatAppearance.BorderColor = Palette.Hairline;
            chooseAdbBtn.Click += delegate { ChooseAdbExecutable(); };
            buttons.Controls.Add(chooseAdbBtn);

            var help = new RoundedButton { Text = "使用说明", Width = 86, Height = 34, FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised, ForeColor = Palette.Text };
            help.FlatAppearance.BorderColor = Palette.Hairline;
            help.Click += delegate { ShowHelp(); };
            buttons.Controls.Add(help);

            themeBtn = new RoundedButton
            {
                Text = Palette.Dark ? "白日模式" : "黑夜模式",
                Width = 88,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text
            };
            themeBtn.FlatAppearance.BorderColor = Palette.Hairline;
            themeBtn.Click += delegate { ToggleTheme(); };
            buttons.Controls.Add(themeBtn);
            root.Controls.Add(buttons, 0, 2);

            logBox = new ThemedTextBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Margin = new Padding(1)
            };
            var logCard = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Palette.LogBg,
                Radius = 10,
                Padding = new Padding(1)
            };
            logCard.Radius = 18;
            logCard.Padding = new Padding(12);
            logCard.Controls.Add(logBox);
            root.Controls.Add(logCard, 0, 3);

            var foot = new Label
            {
                Text = "网线/局域网与 USB/ADB 可点上方按钮互切；右上角关闭可选择最小化或退出。",
                ForeColor = Palette.Dim,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            root.Controls.Add(foot, 0, 4);
            // Store controls by role. The daytime text and nighttime
            // background are identical. Replacing RGB values recursively
            // recolors inherited backgrounds a second time.
            var captions = info.Controls.OfType<Label>().Where(l => info.GetColumn(l) == 0).ToArray();
            var secondary = new Button[] { addrCopyBtn, renew, fixBtn, refreshBtn,
                copyToken, release, modeBtn, chooseAdbBtn, help, themeBtn };
            applyThemeColors = delegate
            {
                BackColor = content.BackColor = head.BackColor = Palette.Ink;
                ForeColor = title.ForeColor = detailLabel.ForeColor = Palette.Text;
                winMin.BackColor = winMax.BackColor = winClose.BackColor = Palette.Ink;
                sub.ForeColor = Palette.Muted;
                foot.ForeColor = Palette.Dim;
                infoCard.BackColor = info.BackColor = Palette.Surface;
                foreach (Label caption in captions) caption.ForeColor = Palette.Muted;
                statusLabel.ForeColor = statusConnected ? Palette.Mint : Palette.Amber;
                tokenBox.BackColor = tokenBox.Box.BackColor = Palette.Raised;
                tokenBox.Box.ForeColor = Palette.Accent;
                foreach (Button button in secondary)
                {
                    button.BackColor = Palette.Raised;
                    button.ForeColor = Palette.Text;
                    button.FlatAppearance.BorderColor = Palette.Hairline;
                }
                startBtn.BackColor = Palette.Accent;
                startBtn.ForeColor = Palette.AccentInk;
                themeBtn.Text = Palette.Dark ? "白日模式" : "黑夜模式";
                logCard.BackColor = logBox.BackColor = logBox.Box.BackColor = Palette.LogBg;
                logBox.Box.ForeColor = Palette.LogText;
            };
            applyThemeColors();
            FitWindowToScreen(title, sub, infoCard, logCard);
            WindowDragHelper.AttachBackground(this, this);
        }

        // Scale only after every control exists. Form sizing may create a
        // handle before BuildUi, when there are no child controls to scale.
        private void FitWindowToScreen(Label title, Label subtitle, RoundedPanel info, RoundedPanel log)
        {
            float device = DpiUtil.Factor(this);
            Size area = Screen.FromHandle(Handle).WorkingArea.Size;
            int availableWidth = Math.Max(1, area.Width - 16);
            int availableHeight = Math.Max(1, area.Height - 16);
            // Leave room for a short log on small, highly scaled displays.
            float fit = Math.Min(availableWidth / 700f, availableHeight / 570f);
            float factor = Math.Max(1f, Math.Min(device, fit));
            int Px(int value) { return (int)Math.Round(value * factor); }
            SuspendLayout();
            try
            {
                if (factor < device - .01f) FitFonts(this, factor / device);
                info.Radius = Px(22);
                log.Radius = Px(18);
                DpiUtil.ScaleChildren(this, factor);
                // AutoSize labels do not have their origin scaled by ScaleTree.
                title.Location = new Point(Px(48), 0);
                subtitle.Location = new Point(Px(50), Px(45));
                MinimumSize = new Size(Math.Min(Px(740), availableWidth), Math.Min(Px(660), availableHeight));
                ClientSize = new Size(Math.Min(Px(760), availableWidth), Math.Min(Px(720), availableHeight));
            }
            finally { ResumeLayout(true); }
        }

        private static void FitFonts(Control control, float ratio)
        {
            // Visit inherited fonts before changing their parent.
            foreach (Control child in control.Controls) FitFonts(child, ratio);
            Font font = control.Font;
            if (control.Parent != null && font.Equals(control.Parent.Font)) return;
            control.Font = new Font(font.FontFamily, font.SizeInPoints * ratio, font.Style);
        }

        private static Bitmap LoadAppIcon()
        {
            try
            {
                using (Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                {
                    if (ico != null) return ico.ToBitmap();
                }
            }
            catch { }
            return CreateTrayIcon().ToBitmap();
        }

        private static Label Muted(string text)
        {
            return new Label
            {
                Text = text,
                ForeColor = Palette.Muted,
                Font = new Font("Microsoft YaHei UI", 9f),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private static Button SmallButton(string text)
        {
            var b = new RoundedButton
            {
                Text = text,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                BackColor = Palette.Raised,
                ForeColor = Palette.Text,
                Font = new Font("Microsoft YaHei UI", 9f),
                Margin = new Padding(4, 3, 0, 3)
            };
            b.FlatAppearance.BorderColor = Palette.Hairline;
            return b;
        }

        private void BuildTray()
        {
            tray = new NotifyIcon
            {
                Icon = CreateTrayIcon(),
                Text = "PCEK 接收器",
                Visible = true
            };
            tray.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) ShowTrayMenu();
            };
            tray.DoubleClick += delegate { ShowFromTray(); };
        }

        private void ShowTrayMenu()
        {
            if (trayMenu != null)
            {
                try { trayMenu.Close(); } catch { }
                trayMenu = null;
            }
            var menu = new TrayMenuForm();
            trayMenu = menu;
            menu.FormClosed += delegate
            {
                if (ReferenceEquals(trayMenu, menu)) trayMenu = null;
            };
            menu.AddItem(TrayGlyph.Window, "显示窗口", ShowFromTray);
            menu.AddItem(TrayGlyph.Refresh, "刷新 ADB 连接", RefreshReceiver);
            menu.AddItem(TrayGlyph.Switch, "切换 ADB / 局域网", ToggleMode);
            menu.AddItem(TrayGlyph.Keyboard, "释放所有按键", ReleaseAll);
            menu.AddItem(TrayGlyph.Repair, "修复 ADB 授权", ResetAdbAuthorization);
            menu.AddItem(TrayGlyph.Exit, "退出", ExitApp);
            menu.ShowAtCursor();
        }

        private static Icon CreateTrayIcon()
        {
            try
            {
                Icon embedded = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (embedded != null) return embedded;
            }
            catch { }
            try
            {
                using (var bmp = new Bitmap(32, 32))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var blue = new SolidBrush(Color.FromArgb(76, 141, 255)))
                    {
                        g.FillRectangle(blue, 2, 7, 28, 18);
                    }
                    using (var dark = new SolidBrush(Color.FromArgb(14, 17, 22)))
                    {
                        for (int r = 0; r < 2; r++)
                        {
                            for (int c = 0; c < 5; c++)
                            {
                                g.FillRectangle(dark, 5 + c * 5, 10 + r * 5, 3, 3);
                            }
                        }
                        g.FillRectangle(dark, 5, 20, 22, 3);
                    }
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch
            {
                return SystemIcons.Application;
            }
        }

        private void StartReceiver()
        {
            if (running) return;
            tokenWarned = false;
            versionWarned = false;
            UpdateModeUi();
            string ip = LocalIPv4();
            running = true;
            startBtn.Text = "停止";
            link = adbMode
                ? (Link)new AdbClientLink(cfg, adbPath)
                : new TcpServerLink(cfg);
            link.Log += OnLog;
            link.Status += OnStatus;
            link.Start();
            SetStatus(false, link.IsActive
                ? (adbMode
                    ? "ADB 等待手机"
                    : (string.IsNullOrEmpty(ip)
                        ? "监听中 · 端口 " + cfg.Port
                        : "监听中 · " + ip + ":" + cfg.Port))
                : "启动失败，请查看日志");
            Log(adbMode
                ? "ADB 模式：手机端口 " + cfg.AdbPort + "，自动选择空闲本地端口" +
                  (string.IsNullOrEmpty(adbPath) ? "（未找到 adb，请确认 platform-tools 与接收器同目录）"
                      : "（adb: " + adbPath + "）")
                : "局域网模式：电脑地址 " + (string.IsNullOrEmpty(ip)
                    ? "未检测到 IPv4（请连接 Wi‑Fi 或网线）"
                    : ip + "，端口 " + cfg.Port) +
                  "；手机选「局域网」填电脑 IP、端口和配对令牌。UDP 发现端口 9092");
            if (!adbMode) StartDiscovery();
        }

        private void UpdateModeUi()
        {
            if (modeSub == null) return;
            if (adbMode)
            {
                modeSub.Text = "USB/ADB 转发模式 · 手机端监听，PC 自动 adb forward";
                portCaption.Text = "ADB 端口";
                detailLabel.Text = cfg.AdbPort.ToString();
                if (addrCopyBtn != null) addrCopyBtn.Visible = false;
                if (fixBtn != null) fixBtn.Visible = true;
                if (refreshBtn != null) refreshBtn.Visible = true;
                if (chooseAdbBtn != null) chooseAdbBtn.Visible = true;
            }
            else
            {
                string ip = LocalIPv4();
                modeSub.Text = string.IsNullOrEmpty(ip)
                    ? "局域网模式 · 未检测到 IPv4，请连接 Wi‑Fi 或网线"
                    : "局域网模式 · 手机输入 " + ip + " : " + cfg.Port;
                portCaption.Text = "电脑地址";
                detailLabel.Text = string.IsNullOrEmpty(ip)
                    ? "未检测到 IPv4"
                    : ip + " : " + cfg.Port;
                if (addrCopyBtn != null) addrCopyBtn.Visible = true;
                if (fixBtn != null) fixBtn.Visible = false;
                if (refreshBtn != null) refreshBtn.Visible = false;
                if (chooseAdbBtn != null) chooseAdbBtn.Visible = false;
            }
            if (modeBtn != null)
                modeBtn.Text = adbMode ? "切换到局域网" : "切换到 USB/ADB";
        }

        private void ResetAdbAuthorization()
        {
            if (MessageBox.Show(
                    "将备份并重置本机 adbkey，然后重新触发手机的“允许 USB 调试”弹窗。\n\n" +
                    "所有曾经授权过这台电脑的设备都需要重新授权一次。继续？",
                    "修复 ADB 授权", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }
            string adb = adbPath;
            if (string.IsNullOrEmpty(adb)) adb = AdbClientLink.FindAdb();
            if (string.IsNullOrEmpty(adb))
            {
                Log("未找到 adb，无法重置授权。");
                return;
            }
            try
            {
                RunQuiet(adb, "kill-server");
                string keyDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".android");
                BackupKey(Path.Combine(keyDir, "adbkey"));
                BackupKey(Path.Combine(keyDir, "adbkey.pub"));
                RunQuiet(adb, "start-server");
                RunQuiet(adb, "devices");
                Log("已重置本机 ADB 密钥。请解锁手机、重新插拔 USB，看到“允许 USB 调试”时勾选始终允许并点允许。");
                if (adbMode && running)
                {
                    StopReceiver();
                    startBtn.Text = "停止";
                    StartReceiver();
                }
                ShowFromTray();
            }
            catch (Exception ex)
            {
                Log("修复授权失败：" + ex.Message);
            }
        }

        private static void RunQuiet(string exe, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    if (!p.WaitForExit(5000))
                    {
                        try { if (!p.HasExited) p.Kill(); } catch { }
                    }
                }
            }
            catch { }
        }

        private static void BackupKey(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string backup = path + ".bak-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                File.Move(path, backup);
            }
            catch { }
        }

        private void ChooseAdbExecutable()        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "选择 adb.exe（Android SDK Platform-Tools）";
                dlg.Filter = "adb.exe|adb.exe|可执行文件|*.exe";
                dlg.CheckFileExists = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                adbPath = dlg.FileName;
                cfg.AdbPath = adbPath;
                cfg.Save();
                Log("已选择 adb：" + adbPath);
                if (adbMode && running)
                {
                    StopReceiver();
                    startBtn.Text = "停止";
                    StartReceiver();
                }
            }
        }

        private void ToggleMode()
        {
            SwitchMode(!adbMode);
        }

        private void SwitchToAdb()
        {
            if (adbMode)
            {
                Log("当前已经是 USB/ADB 模式；请确认手机选择“ADB 转发”并点“开始键盘”。");
                return;
            }
            SwitchMode(true);
        }

        private void SwitchToLan()
        {
            if (!adbMode) return;
            SwitchMode(false);
        }

        private void SwitchMode(bool toAdb)
        {
            StopReceiver();
            adbMode = toAdb;
            UpdateModeUi();
            startBtn.Text = "停止";
            StartReceiver();
            if (toAdb)
            {
                Log("已切换到 USB/ADB 模式。请连接数据线、手机开启 USB 调试并选择“ADB 转发”→ 开始键盘。");
            }
            else
            {
                Log("已切换到局域网模式，不再使用数据线。手机选「局域网」，填上方电脑地址、端口 "
                    + cfg.Port + " 和配对令牌。");
            }
        }

        private void ToggleRunning()
        {
            if (running)
            {
                StopReceiver();
                startBtn.Text = "启动";
            }
            else
            {
                StartReceiver();
            }
        }

        private void StopReceiver()
        {
            running = false;
            if (link != null)
            {
                link.Stop();
                link = null;
            }
            StopDiscovery();
            Injector.ReleaseAll(0, new int[0]);
            SetStatus(false, "● 已停止");
        }

        private void RefreshReceiver()
        {
            // Manual recovery for "PC waiting for phone" after a USB replug.
            bool wasRunning = running;
            string address = LocalIPv4();
            if (wasRunning) StopReceiver();
            Log("手动刷新连接" + (adbMode ? "（ADB）" : "（局域网）"));
            StartReceiver();
            if (!adbMode && !string.IsNullOrEmpty(address))
                Log("局域网地址刷新为 " + address + ":" + cfg.Port);
        }

        private void OnStatus(bool connected, string text)
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(delegate { SetStatus(connected, text); }));
            }
            catch { }
        }

        private void SetStatus(bool connected, string text)
        {
            statusConnected = connected;
            statusLabel.Text = (connected ? "● " : "● ") + text;
            statusLabel.ForeColor = connected ? Palette.Mint : Palette.Amber;
            if (connected)
            {
                tray.ShowBalloonTip(1500, "PCEK", "手机已连接，可以开始输入。", ToolTipIcon.Info);
            }
        }

        private void OnLog(string message)
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    Log(message);
                    if (message.IndexOf("版本不一致", StringComparison.Ordinal) >= 0)
                    {
                        SetStatus(false, "版本不一致 · 可继续使用");
                        if (!versionWarned)
                        {
                            versionWarned = true;
                            if (tray != null)
                            {
                                tray.ShowBalloonTip(4000, "PCEK 版本不一致",
                                    "手机与接收器版本不同，建议更新；当前仍可继续使用。",
                                    ToolTipIcon.Warning);
                            }
                            MessageBox.Show(this,
                                "手机端与 PC 接收器版本不一致。\n\n" +
                                "可以继续使用，但建议把两端更新到同一版本。\n" +
                                message,
                                "PCEK 版本不一致", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    }
                    if (message.IndexOf("配对令牌", StringComparison.Ordinal) >= 0 &&
                        (message.IndexOf("不一致", StringComparison.Ordinal) >= 0 ||
                         message.IndexOf("错误", StringComparison.Ordinal) >= 0))
                    {
                        SetStatus(false, "配对令牌不一致 · 请修改手机端令牌");
                        if (!tokenWarned)
                        {
                            tokenWarned = true;
                            if (tray != null)
                            {
                                tray.ShowBalloonTip(4000, "配对令牌不一致",
                                    "请把手机 App 的配对令牌改成 " + cfg.Token + "。",
                                    ToolTipIcon.Warning);
                            }
                            MessageBox.Show(this,
                                "手机端配对令牌与接收器不一致。\n\n" +
                                "请打开手机 App → 局域网 / ADB 设置，把“配对令牌”改成：\n\n" +
                                cfg.Token + "\n\n" +
                                "手机令牌必须与接收器窗口显示的令牌一致。",
                                "配对令牌不一致", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }));
            }
            catch { }
        }

        private void Log(string message)
        {
            if (logBox.Lines.Length > 400)
            {
                logBox.Text = string.Join("\r\n",
                    logBox.Lines, logBox.Lines.Length - 300, 300);
            }
            logBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + message + "\r\n");
            if (!string.IsNullOrEmpty(logPath))
            {
                try
                {
                    File.AppendAllText(logPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + "\r\n");
                }
                catch { }
            }
        }

        private void ReleaseAll()
        {
            if (link != null) link.ReleaseAll();
            else Injector.ReleaseAll(0, new int[0]);
            Log("已释放全部按键");
        }

        private void CopyAddress()
        {
            if (adbMode)
            {
                Log("当前是 USB/ADB 模式；局域网地址只在局域网模式下显示。");
                return;
            }
            string ip = LocalIPv4();
            if (string.IsNullOrEmpty(ip))
            {
                Log("未检测到可用的 IPv4 地址，请先连接 Wi‑Fi 或网线。");
                return;
            }
            try
            {
                Clipboard.SetText(ip);
                Log("电脑 IP 已复制：" + ip + "（端口 " + cfg.Port + "）");
            }
            catch { }
        }

        internal static string LocalIPv4()
        {
            var list = LocalIPv4Candidates();
            if (list.Count == 0) return "";
            return list[0].Split('|')[0];
        }

        private static List<string> LocalIPv4Candidates()
        {
            var preferred = new List<string>();
            var rest = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    bool gateway = false;
                    foreach (var g in ni.GetIPProperties().GatewayAddresses)
                    {
                        if (g.Address != null && !g.Address.Equals(IPAddress.Any))
                        {
                            gateway = true;
                            break;
                        }
                    }
                    bool wired = ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet
                        || ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.")) continue;
                        string entry = ip + "|" + ni.Name;
                        if (gateway && wired) preferred.Add(entry);
                        else rest.Add(entry);
                    }
                }
            }
            catch { }
            return preferred.Concat(rest).Distinct().ToList();
        }

        private void CopyToken()
        {
            try
            {
                Clipboard.SetText(cfg.Token);
                Log("令牌已复制到剪贴板");
            }
            catch { }
        }

        private void RenewToken()
        {
            cfg.Token = Config.NewToken();
            cfg.Save();
            tokenBox.Text = cfg.Token;
            Log("已生成新令牌；已连接的设备不受影响，新连接需使用新令牌。");
        }

        private void RestartAsAdmin()
        {
            try
            {
                var psi = new ProcessStartInfo(Application.ExecutablePath);
                psi.Arguments = adbMode ? "--adb" : "--lan";
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                ExitApp();
            }
            catch
            {
                MessageBox.Show("未获得管理员权限。普通模式下按键注入通常可用；只有向提权窗口注入时才需要管理员。",
                    "提示");
            }
        }

        private void RenderManual(ThemedRichTextBox box)
        {
            string text = "";
            try
            {
                using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("PCEK.Help.PC.md"))
                {
                    if (stream != null)
                    {
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                            text = reader.ReadToEnd();
                    }
                }
            }
            catch { }
            if (string.IsNullOrWhiteSpace(text))
            {
                text = "# 使用帮助\n\n帮助内容已内置于程序中。\n\n" +
                       "- 局域网：手机填电脑地址、端口和配对令牌。\n" +
                       "- USB/ADB：手机选「ADB 转发」，电脑点「切换到 USB/ADB」。\n" +
                       "- 退出：右上角关闭可选择最小化或退出。\n";
            }

            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line == "---") continue;
                bool heading = line.StartsWith("#");
                while (line.StartsWith("#")) line = line.Substring(1).Trim();
                line = line.Replace("__", "").Trim();
                if (line == "使用帮助" || line.StartsWith("版本 2.0.1")) continue;
                if (line.StartsWith("- ")) line = "• " + line.Substring(2).Trim();
                if (line.StartsWith("* ")) line = "• " + line.Substring(2).Trim();
                AppendManualLine(box, line, heading);
            }
        }

        private void AppendManualLine(ThemedRichTextBox box, string line, bool heading)
        {
            string[] parts = line.Split(new string[] { "**" }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                bool bold = heading || (i % 2 == 1);
                box.SelectionFont = new Font("Microsoft YaHei UI", heading ? 11.5f : 9.5f,
                    bold ? FontStyle.Bold : FontStyle.Regular);
                box.SelectionColor = heading ? Palette.Accent : Palette.Text;
                box.AppendText(parts[i]);
            }
            box.SelectionFont = new Font("Microsoft YaHei UI", 9.5f);
            box.SelectionColor = Palette.Text;
            box.AppendText("\r\n");
        }

        private void ShowHelp()
        {
            using (var f = new Form())
            {
                f.Text = "使用说明 · PCEK";
                f.Width = 670;
                f.Height = 680;
                f.MinimumSize = new Size(560, 520);
                f.StartPosition = FormStartPosition.CenterParent;
                f.FormBorderStyle = FormBorderStyle.None;
                f.ShowInTaskbar = false;
                f.MinimizeBox = false;
                f.MaximizeBox = false;
                f.BackColor = Palette.Ink;
                f.ForeColor = Palette.Text;
                f.Font = new Font("Microsoft YaHei UI", 9.5f);
                f.AutoScaleMode = AutoScaleMode.None;

                var top = new Panel { Dock = DockStyle.Top, Height = 96, Padding = new Padding(16, 12, 16, 6),
                    BackColor = Palette.Ink };
                var icon = new PictureBox
                {
                    Image = LoadAppIcon(),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Location = new Point(16, 12),
                    Size = new Size(46, 46)
                };
                var title = new Label
                {
                    Text = "使用说明",
                    AutoSize = true,
                    Font = new Font("Microsoft YaHei UI", 17f, FontStyle.Bold),
                    ForeColor = Palette.Text,
                    Location = new Point(74, 12)
                };
                var sub = new Label
                {
                    Text = "PCEK · 接收器",
                    AutoSize = true,
                    ForeColor = Palette.Muted,
                    Location = new Point(76, 54)
                };
                top.Controls.Add(icon);
                top.Controls.Add(title);
                top.Controls.Add(sub);
                var winMin = new ChromeButton(ChromeGlyph.Minimize) { BackColor = Palette.Ink, Width = 40, Height = 30 };
                var winMax = new ChromeButton(ChromeGlyph.Maximize) { BackColor = Palette.Ink, Width = 40, Height = 30 };
                var winClose = new ChromeButton(ChromeGlyph.Close) { BackColor = Palette.Ink, Width = 40, Height = 30 };
                winMin.Click += delegate { f.WindowState = FormWindowState.Minimized; };
                winMax.Click += delegate
                {
                    f.WindowState = f.WindowState == FormWindowState.Maximized
                        ? FormWindowState.Normal : FormWindowState.Maximized;
                };
                winClose.Click += delegate { f.Close(); };
                top.Controls.Add(winMin);
                top.Controls.Add(winMax);
                top.Controls.Add(winClose);
                Action layoutHelpButtons = delegate
                {
                    winClose.Location = new Point(top.Width - winClose.Width - 2, 2);
                    winMax.Location = new Point(winClose.Left - winMax.Width, 2);
                    winMin.Location = new Point(winMax.Left - winMin.Width, 2);
                };
                top.Resize += delegate { layoutHelpButtons(); };
                top.Layout += delegate { layoutHelpButtons(); };
                top.Paint += delegate { layoutHelpButtons(); };

                var box = new ThemedRichTextBox
                {
                    ReadOnly = true,
                    Dock = DockStyle.Fill,
                    BackColor = Palette.Surface,
                    ForeColor = Palette.Text,
                    Font = new Font("Microsoft YaHei UI", 9.5f),
                    DetectUrls = false,
                    WordWrap = true,
                    TabStop = false,
                    Margin = new Padding(16, 0, 16, 0)
                };
                var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 0, 28, 0) };
                body.Controls.Add(box);

                Action<string> h = delegate(string s)
                {
                    box.SelectionFont = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);
                    box.SelectionColor = Palette.Accent;
                    box.AppendText(s + "\r\n");
                    box.SelectionFont = new Font("Microsoft YaHei UI", 9.5f);
                    box.SelectionColor = Palette.Text;
                };
                Action<string> p = delegate(string s)
                {
                    box.SelectionFont = new Font("Microsoft YaHei UI", 9.5f);
                    box.SelectionColor = Palette.Text;
                    box.AppendText(s + "\r\n");
                };

                RenderManual(box);

                box.SelectionStart = 0;
                box.SelectionLength = 0;
                box.ScrollToTop();
                f.Shown += delegate
                {
                    box.SelectionStart = 0;
                    box.SelectionLength = 0;
                    box.ScrollToTop();
                };

                var foot = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(18, 10, 18, 10) };
                var by = new LinkLabel
                {
                    Text = "By：Yuesekaer",
                    AutoSize = true,
                    LinkColor = Palette.Accent,
                    ActiveLinkColor = Palette.Accent,
                    VisitedLinkColor = Palette.Accent,
                    Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
                    Location = new Point(18, 14)
                };
                by.LinkClicked += delegate
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo("https://github.com/Yuesekaer")
                        {
                            UseShellExecute = true
                        });
                    }
                    catch { }
                };
                var close = new RoundedButton
                {
                    Text = "关闭",
                    Width = 88,
                    Height = 32,
                    BackColor = Palette.Raised,
                    ForeColor = Palette.Text,
                    Font = new Font("Microsoft YaHei UI", 9f),
                    Anchor = AnchorStyles.Top | AnchorStyles.Right,
                    Location = new Point(f.ClientSize.Width - 106, 10)
                };
                close.Click += delegate { f.Close(); };
                foot.Resize += delegate { close.Left = foot.ClientSize.Width - close.Width - 4; };
                foot.Controls.Add(by);
                foot.Controls.Add(close);

                var content = new Panel { Dock = DockStyle.Fill };
                content.Controls.Add(body);
                content.Controls.Add(foot);
                content.Controls.Add(top);
                f.Controls.Add(content);
                f.CreateControl();
                float helpScale = DpiUtil.Factor(f);
                DpiUtil.Scale(f, helpScale);
                Size helpArea = Screen.FromControl(this).WorkingArea.Size;
                int maxWidth = Math.Max(1, helpArea.Width - 16);
                int maxHeight = Math.Max(1, helpArea.Height - 16);
                f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, maxWidth), Math.Min(f.MinimumSize.Height, maxHeight));
                f.ClientSize = new Size(Math.Min(f.Width, maxWidth), Math.Min(f.Height, maxHeight));
                title.Location = new Point((int)Math.Round(74 * helpScale), (int)Math.Round(12 * helpScale));
                sub.Location = new Point((int)Math.Round(76 * helpScale), (int)Math.Round(54 * helpScale));
                WindowDragHelper.AttachBackground(f, f);
                f.HandleCreated += delegate { ApplyRoundRegion(f); };
                f.Resize += delegate { ApplyRoundRegion(f); };
                ApplyRoundRegion(f);
                f.ActiveControl = by;
                f.ShowDialog(this);
            }
        }

        private void ShowFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void ExitApp()
        {
            exiting = true;
            Close();
        }

        private enum CloseChoice { Cancel, Minimize, Exit }
        private bool closingPrompt;

        private CloseChoice AskCloseChoice()
        {
            using (var f = new Form())
            {
                f.Text = "关闭 PCEK";
                f.FormBorderStyle = FormBorderStyle.None;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ShowInTaskbar = false;
                f.BackColor = Palette.Ink;
                f.ForeColor = Palette.Text;
                f.ClientSize = new Size(380, 210);
                f.AutoScaleMode = AutoScaleMode.None;
                f.Padding = new Padding(22, 18, 22, 18);
                f.Paint += delegate(object s, PaintEventArgs e)
                {
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var path = RoundedPanel.RoundPath(
                        new Rectangle(0, 0, f.Width - 1, f.Height - 1), 14))
                    using (var pen = new Pen(Palette.Hairline))
                        e.Graphics.DrawPath(pen, path);
                };

                var title = new Label
                {
                    Text = "关闭 PCEK 接收器",
                    Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold),
                    ForeColor = Palette.Text,
                    AutoSize = true,
                    Location = new Point(22, 20)
                };
                var text = new Label
                {
                    Text = "最小化到任务栏继续接收，还是完全退出程序？",
                    Font = new Font("Microsoft YaHei UI", 9.5f),
                    ForeColor = Palette.Muted,
                    AutoSize = false,
                    Location = new Point(22, 62),
                    Size = new Size(330, 44)
                };
                f.Controls.Add(title);
                f.Controls.Add(text);

                var row = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    Location = new Point(22, 142),
                    Size = new Size(336, 44),
                    BackColor = Palette.Ink
                };
                var minimize = new RoundedButton
                {
                    Text = "最小化",
                    Width = 112,
                    Height = 38,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Palette.Accent,
                    ForeColor = Palette.AccentInk,
                    Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
                    DialogResult = DialogResult.OK
                };
                minimize.FlatAppearance.BorderSize = 0;
                var exit = new RoundedButton
                {
                    Text = "退出程序",
                    Width = 104,
                    Height = 38,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Palette.Raised,
                    ForeColor = Palette.Error,
                    Font = new Font("Microsoft YaHei UI", 9f),
                    DialogResult = DialogResult.Yes,
                    Margin = new Padding(8, 0, 0, 0)
                };
                exit.FlatAppearance.BorderColor = Palette.Hairline;
                var cancel = new RoundedButton
                {
                    Text = "取消",
                    Width = 80,
                    Height = 38,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Palette.Raised,
                    ForeColor = Palette.Text,
                    Font = new Font("Microsoft YaHei UI", 9f),
                    DialogResult = DialogResult.Cancel,
                    Margin = new Padding(8, 0, 0, 0)
                };
                cancel.FlatAppearance.BorderColor = Palette.Hairline;
                row.Controls.Add(minimize);
                row.Controls.Add(exit);
                row.Controls.Add(cancel);
                f.Controls.Add(row);

                f.CreateControl();
                DpiUtil.Scale(f, DpiUtil.Factor(f));
                ApplyRoundRegion(f);
                var result = f.ShowDialog(this);
                if (result == DialogResult.Yes) return CloseChoice.Exit;
                if (result == DialogResult.OK) return CloseChoice.Minimize;
                return CloseChoice.Cancel;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && !closingPrompt && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                closingPrompt = true;
                CloseChoice choice;
                try { choice = AskCloseChoice(); }
                finally { closingPrompt = false; }
                if (choice == CloseChoice.Exit)
                {
                    exiting = true;
                    BeginInvoke(new Action(delegate { Close(); }));
                }
                else if (choice == CloseChoice.Minimize)
                {
                    WindowState = FormWindowState.Minimized;
                }
                return;
            }
            StopReceiver();
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
            base.OnFormClosing(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyTitleBar();
            ApplyWindowRegion();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                const int CS_DROPSHADOW = 0x00020000;
                var cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2,
            int cx, int cy);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

        internal static void ApplyRoundRegion(Form form)
        {
            try
            {
                if (form.Handle == IntPtr.Zero) return;
                if (form.WindowState == FormWindowState.Maximized)
                {
                    SetWindowRgn(form.Handle, IntPtr.Zero, true);
                    return;
                }
                int radius = Math.Max(8, (int)Math.Round(12 * DpiUtil.Factor(form)));
                IntPtr rgn = CreateRoundRectRgn(0, 0, form.Width + 1, form.Height + 1, radius, radius);
                SetWindowRgn(form.Handle, rgn, true);
            }
            catch { }
        }

        private void ApplyWindowRegion()
        {
            if (!IsHandleCreated) return;
            ApplyRoundRegion(this);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (contentHost != null)
            {
                contentHost.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
                contentHost.PerformLayout();
            }
            ApplyWindowRegion();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public Point ptReserved;
            public Point ptMaxSize;
            public Point ptMaxPosition;
            public Point ptMinTrackSize;
            public Point ptMaxTrackSize;
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int WM_GETMINMAXINFO = 0x24;
            if (m.Msg == WM_GETMINMAXINFO)
            {
                var mm = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                mm.ptMaxPosition = new Point(wa.Left, wa.Top);
                mm.ptMaxSize = new Point(wa.Width, wa.Height);
                Marshal.StructureToPtr(mm, m.LParam, false);
                return;
            }
            const int HTCLIENT = 1;
            const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13;
            const int HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if ((int)m.Result == HTCLIENT)
                {
                    int x = (short)((long)m.LParam & 0xFFFF);
                    int y = (short)(((long)m.LParam >> 16) & 0xFFFF);
                    var p = PointToClient(new Point(x, y));
                    int edge = Math.Max(4, (int)Math.Round(6 * DpiUtil.Factor(this)));
                    bool left = p.X <= edge, right = p.X >= ClientSize.Width - edge;
                    bool top = p.Y <= edge, bottom = p.Y >= ClientSize.Height - edge;
                    int hit = 0;
                    if (left && top) hit = HTTOPLEFT;
                    else if (right && top) hit = HTTOPRIGHT;
                    else if (left && bottom) hit = HTBOTTOMLEFT;
                    else if (right && bottom) hit = HTBOTTOMRIGHT;
                    else if (left) hit = HTLEFT;
                    else if (right) hit = HTRIGHT;
                    else if (top) hit = HTTOP;
                    else if (bottom) hit = HTBOTTOM;
                    if (hit != 0) m.Result = (IntPtr)hit;
                }
                return;
            }
            base.WndProc(ref m);
        }

        private void ApplyTitleBar()
        {
            try
            {
                int dark = Palette.Dark ? 1 : 0;
                // 20 on Windows 10 2004+, 19 on older Windows 10 builds.
                if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
                }
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
            }
            catch { }
        }

        private void ApplyThemeInPlace()
        {
            if (themeAnimating) return;
            themeAnimating = true;
            try
            {
                cfg.DarkTheme = !cfg.DarkTheme;
                cfg.Save();
                Palette.ApplyTheme(cfg.DarkTheme);
                SuspendLayout();
                try
                {
                    applyThemeColors();
                    ApplyTitleBar();
                }
                finally { ResumeLayout(false); }
                Invalidate(true);
                Update();
            }
            finally
            {
                themeAnimating = false;
            }
        }

        private void ToggleTheme()
        {
            ApplyThemeInPlace();
        }
        private Bitmap CaptureClient()
        {
            if (!Visible || WindowState == FormWindowState.Minimized ||
                ClientSize.Width <= 0 || ClientSize.Height <= 0) return null;
            try
            {
                var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
                using (var g = Graphics.FromImage(bmp))
                {
                    try { g.CopyFromScreen(PointToScreen(Point.Empty), Point.Empty, ClientSize); }
                    catch { DrawToBitmap(bmp, new Rectangle(Point.Empty, ClientSize)); }
                }
                return bmp;
            }
            catch { return null; }
        }

        private void AnimateTheme(Bitmap before, Bitmap after)
        {
            if (before == null || !Visible || IsDisposed)
            {
                if (before != null) before.Dispose();
                if (after != null) after.Dispose();
                return;
            }
            themeAnimating = true;
            var overlay = new FadeOverlay(before, after) { Dock = DockStyle.Fill };
            Controls.Add(overlay);
            overlay.BringToFront();
            int alpha = 255;
            var timer = new System.Windows.Forms.Timer { Interval = 16 };
            timer.Tick += delegate
            {
                alpha -= 22;
                if (alpha <= 0)
                {
                    timer.Stop();
                    timer.Dispose();
                    Controls.Remove(overlay);
                    overlay.Dispose();
                    themeAnimating = false;
                }
                else
                {
                    overlay.Alpha = alpha;
                }
            };
            overlay.Alpha = alpha;
            timer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (tray != null) tray.Visible = true;
            if (startHidden)
            {
                Hide();
                tray.ShowBalloonTip(1500, "PCEK",
                    "接收器已在后台运行。", ToolTipIcon.Info);
            }
        }

        // ---------------------------------------------------------- discovery

        private UdpClient discoveryUdp;
        private System.Windows.Forms.Timer discoveryTimer;

        private void StartDiscovery()
        {
            if (discoveryTimer != null) return;
            try
            {
                discoveryUdp = new UdpClient { EnableBroadcast = true };
                discoveryTimer = new System.Windows.Forms.Timer { Interval = 2000 };
                discoveryTimer.Tick += delegate { BroadcastPresence(); };
                discoveryTimer.Start();
                BroadcastPresence();
            }
            catch (Exception ex)
            {
                Log("UDP 发现启动失败：" + ex.Message);
            }
        }

        private void StopDiscovery()
        {
            if (discoveryTimer != null)
            {
                discoveryTimer.Stop();
                discoveryTimer.Dispose();
                discoveryTimer = null;
            }
            if (discoveryUdp != null)
            {
                discoveryUdp.Close();
                discoveryUdp = null;
            }
        }

        private void BroadcastPresence()
        {
            if (discoveryUdp == null) return;
            string name = Environment.MachineName.Replace("\\", "").Replace("\"", "");
            string json = "EKDISC {\"port\":" + cfg.Port + ",\"name\":\"" + name +
                          "\",\"token\":" + (cfg.Token.Length > 0 ? "true" : "false") + "}";
            byte[] data = Encoding.UTF8.GetBytes(json);
            try
            {
                discoveryUdp.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, 9092));
                foreach (IPAddress b in BroadcastAddresses())
                {
                    try { discoveryUdp.Send(data, data.Length, new IPEndPoint(b, 9092)); }
                    catch { }
                }
            }
            catch { }
        }

        private static IEnumerable<IPAddress> BroadcastAddresses()
        {
            var list = new List<IPAddress>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] ip = ua.Address.GetAddressBytes();
                        byte[] mask = ua.IPv4Mask.GetAddressBytes();
                        if (mask.Length != 4) continue;
                        var bc = new byte[4];
                        for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | (mask[i] ^ 255));
                        list.Add(new IPAddress(bc));
                    }
                }
            }
            catch { }
            return list;
        }
    }

    // ================================================================== links

    internal abstract class Link
    {
        public event Action<string> Log;
        public event Action<bool, string> Status;

        public abstract bool IsActive { get; }

        protected void EmitLog(string s)
        {
            var h = Log;
            if (h != null) h(s);
        }

        protected void EmitStatus(bool connected, string s)
        {
            var h = Status;
            if (h != null) h(connected, s);
        }

        public abstract void Start();
        public abstract void Stop();
        public abstract void ReleaseAll();
    }

    internal sealed class TcpServerLink : Link
    {
        private readonly Config cfg;
        private TcpListener listener;
        private Thread thread;
        private volatile bool running;
        private Session current;

        public TcpServerLink(Config cfg)
        {
            this.cfg = cfg;
        }

        public override bool IsActive
        {
            get { return running; }
        }

        public override void Start()
        {
            try
            {
                listener = new TcpListener(IPAddress.Any, cfg.Port);
                listener.Start();
                running = true;
                thread = new Thread(AcceptLoop) { IsBackground = true };
                thread.Start();
                string ip = MainForm.LocalIPv4();
                EmitStatus(false, string.IsNullOrEmpty(ip)
                    ? "监听中 · 端口 " + cfg.Port
                    : "监听中 · " + ip + ":" + cfg.Port);
                EmitLog("TCP 监听 0.0.0.0:" + cfg.Port);
            }
            catch (Exception ex)
            {
                EmitStatus(false, "端口监听失败");
                EmitLog("监听失败：" + ex.Message + "（端口可能被占用）");
            }
        }

        private void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    TcpClient c = listener.AcceptTcpClient();
                    c.NoDelay = true;
                    EmitLog("手机已连接：" + c.Client.RemoteEndPoint);
                    var s = new Session(c, cfg.Token, false);
                    s.Log += EmitLog;
                    s.Closed += delegate
                    {
                        if (current == s) current = null;
                        EmitStatus(false, "监听中 · 等待手机");
                    };
                    s.Connected += delegate { EmitStatus(true, "已连接"); };
                    current = s;
                    s.RunServer(); // blocks until disconnect
                }
                catch (Exception ex)
                {
                    if (running) EmitLog("接受连接失败：" + ex.Message);
                    if (running) Thread.Sleep(300);
                }
            }
        }

        public override void Stop()
        {
            running = false;
            try { if (listener != null) listener.Stop(); } catch { }
            if (current != null) current.Close();
            current = null;
        }

        public override void ReleaseAll()
        {
            if (current != null) current.ReleaseAll();
        }
    }

    internal sealed class AdbClientLink : Link
    {
        private readonly Config cfg;
        private readonly string adbPath;
        private Thread thread;
        private volatile bool running;
        private volatile Session current;
        private bool adbWarned;
        private bool connectWarned;
        private int localPort;
        private bool forwardReady;

        public AdbClientLink(Config cfg, string adbPath)
        {
            this.cfg = cfg;
            this.adbPath = adbPath;
        }

        public override bool IsActive
        {
            get { return running; }
        }

        public override void Start()
        {
            running = true;
            thread = new Thread(Loop) { IsBackground = true };
            thread.Start();
        }

        private void Loop()
        {
            while (running)
            {
                if (!forwardReady)
                {
                    RunForward();
                    if (!forwardReady)
                    {
                        for (int i = 0; i < 30 && running; i++) Thread.Sleep(100);
                        continue;
                    }
                }
                int port = localPort > 0 ? localPort : cfg.AdbPort;
                TcpClient c = null;
                try
                {
                    c = new TcpClient();
                    c.NoDelay = true;
                    c.Connect(IPAddress.Loopback, port);
                    EmitLog("已连接手机 ADB 端口 127.0.0.1:" + port);
                    var s = new Session(c, cfg.Token, true);
                    s.Log += EmitLog;
                    s.Connected += delegate
                    {
                        connectWarned = false;
                        EmitStatus(true, "ADB 已连接");
                    };
                    s.Closed += delegate { EmitStatus(false, "ADB 等待手机"); };
                    current = s;
                    s.RunClient();
                }
                catch (Exception ex)
                {
                    EmitStatus(false, "ADB 等待手机");
                    if (!connectWarned)
                    {
                        connectWarned = true;
                        EmitLog("ADB 连接失败：" + ex.Message +
                                "（请确认手机已点“开始键盘”、USB 调试已授权、端口一致）");
                    }
                    // Re-run adb forward on the next tick. Without this, a USB
                    // unplug/replug leaves forwardReady=true and the loop keeps
                    // dialing a dead forwarded port forever.
                    forwardReady = false;
                    if (c != null) c.Close();
                }
                current = null;
                for (int i = 0; i < 30 && running; i++) Thread.Sleep(100);
            }
        }

        private string ResolveAdb()
        {
            string adb = adbPath;
            if (string.IsNullOrEmpty(adb)) adb = FindAdb();
            return adb;
        }

        private void RunForward()
        {
            string adb = ResolveAdb();
            if (string.IsNullOrEmpty(adb))
            {
                if (!adbWarned)
                {
                    adbWarned = true;
                    EmitLog("未找到 adb.exe。请安装 platform-tools 并将其加入 PATH，或用 --adb-path 指定。");
                }
                return;
            }
            try
            {
                // Start the server without redirection first: the daemon inherits
                // stdio and would otherwise keep a redirected pipe open forever.
                RunQuietProcess(adb, "start-server");

                string devices = RunCapture(adb, "devices", 4000);
                bool ready = false;
                foreach (string line in devices.Split('\n'))
                {
                    if (line.Trim().EndsWith("\tdevice", StringComparison.Ordinal))
                    {
                        ready = true;
                        break;
                    }
                }
                if (!ready)
                {
                    forwardReady = false;
                    if (!adbWarned)
                    {
                        adbWarned = true;
                        EmitLog("未检测到已授权的 USB 设备。请解锁手机并允许 USB 调试。");
                    }
                    return;
                }

                // Do NOT use "tcp:0": on some adb/device combinations it reports
                // an assigned port but never tunnels data. Pick an explicit free
                // local port instead.
                int chosen = 0;
                for (int candidate = 58401; candidate <= 58410; candidate++)
                {
                    if (TryForward(adb, candidate))
                    {
                        chosen = candidate;
                        break;
                    }
                }
                if (chosen > 0)
                {
                    localPort = chosen;
                    forwardReady = true;
                    adbWarned = false;
                    EmitLog("adb forward 本地端口 " + chosen + " → 手机 " + cfg.AdbPort);
                }
                else
                {
                    localPort = cfg.AdbPort;
                    forwardReady = true;
                    if (!adbWarned)
                    {
                        adbWarned = true;
                        EmitLog("adb forward 失败。请确认手机已授权 USB 调试，且手机端已点“开始键盘”。");
                    }
                }
            }
            catch (Exception ex)
            {
                forwardReady = false;
                if (!adbWarned)
                {
                    adbWarned = true;
                    EmitLog("执行 adb 失败：" + ex.Message);
                }
            }
        }

        private bool TryForward(string adb, int localPort)
        {
            try
            {
                var psi = new ProcessStartInfo(adb,
                    "forward tcp:" + localPort + " tcp:" + cfg.AdbPort)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    if (!p.WaitForExit(5000))
                    {
                        try { if (!p.HasExited) p.Kill(); } catch { }
                        return false;
                    }
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string RunCapture(string exe, string arguments, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    string error = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { if (!p.HasExited) p.Kill(); } catch { }
                    }
                    return output + "\n" + error;
                }
            }
            catch
            {
                return "";
            }
        }

        private static void RunQuietProcess(string exe, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    if (!p.WaitForExit(5000))
                    {
                        try { if (!p.HasExited) p.Kill(); } catch { }
                    }
                }
            }
            catch { }
        }

        private void RemoveForward()
        {
            if (localPort <= 0) return;
            string adb = ResolveAdb();
            if (!string.IsNullOrEmpty(adb))
            {
                RunQuietProcess(adb, "forward --remove tcp:" + localPort);
            }
            localPort = 0;
            forwardReady = false;
        }

        internal static string FindAdb()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] nearby =
            {
                Path.Combine(baseDir, "platform-tools", "adb.exe"),
                Path.Combine(baseDir, "adb", "adb.exe"),
                Path.Combine(baseDir, "adb.exe")
            };
            foreach (string candidate in nearby)
            {
                if (File.Exists(candidate)) return candidate;
            }
            try
            {
                var psi = new ProcessStartInfo("where", "adb")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                };
                using (var p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(2000);
                    foreach (string line in output.Split('\n'))
                    {
                        string s = line.Trim();
                        if (s.Length > 4 && File.Exists(s)) return s;
                    }
                }
            }
            catch { }
            string local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Android\\Sdk\\platform-tools\\adb.exe");
            return File.Exists(local) ? local : null;
        }

        public override void Stop()
        {
            running = false;
            Session s = current;
            if (s != null) s.Close();
            current = null;
            RemoveForward();
        }

        public override void ReleaseAll()
        {
            Session s = current;
            if (s != null) s.ReleaseAll();
        }
    }

    // ================================================================= session

    internal sealed class Session
    {
        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly byte[] token;
        private readonly bool clientMode;
        private readonly object sync = new object();
        private volatile bool open = true;
        private int lastMods;
        private readonly int[] lastUsages = new int[6];
        private System.Threading.Timer repeatTimer;
        private int repeatUsage;
        private int repeatGeneration;

        public event Action<string> Log;
        public event Action<bool> Connected;
        public event Action Closed;

        public Session(TcpClient client, string token, bool clientMode)
        {
            this.client = client;
            this.stream = client.GetStream();
            try { client.NoDelay = true; } catch { }
            this.token = Encoding.UTF8.GetBytes(token ?? "");
            this.clientMode = clientMode;
        }

        public void RunServer()
        {
            try
            {
                stream.ReadTimeout = 6000;
                string line = ReadLine(stream, 256);
                if (line == null) throw new IOException("缺少握手");
                string remoteVersion;
                bool legacy = line.StartsWith("EK1 ", StringComparison.Ordinal);
                if (!line.StartsWith("EK2 ", StringComparison.Ordinal) && !legacy)
                {
                    WriteAscii("ERR proto\n");
                    throw new IOException("协议不匹配");
                }
                string rest = line.Substring(4).Trim();
                int split = rest.IndexOf(' ');
                remoteVersion = legacy ? "2.0.0" : (split >= 0 ? rest.Substring(0, split) : rest);
                string got = legacy ? rest : (split >= 0 ? rest.Substring(split + 1) : "");
                string expect = Encoding.UTF8.GetString(token);
                if (got.Length > 0 && got != expect)
                {
                    WriteAscii("ERR token\n");
                    throw new IOException("配对令牌不一致：手机端必须填写接收器窗口显示的 " +
                        (expect.Length > 0 ? expect : "（接收器令牌为空）") + "，请修改后重试");
                }
                // Empty phone token is the first-install state: adopt the receiver token
                // and echo it, so both sides HMAC with the same key.
                WriteAscii("OK 2 " + AppInfo.Version + " " + expect + "\n");
                stream.ReadTimeout = Timeout.Infinite;
                EmitLog(got.Length == 0 && expect.Length > 0
                    ? "手机未填令牌，已采用接收器令牌"
                    : "握手成功" + (expect.Length > 0 ? "（令牌校验通过）" : "（未设置令牌）"));
                if (!remoteVersion.Equals(AppInfo.Version, StringComparison.Ordinal))
                {
                    EmitLog("版本不一致：手机 v" + remoteVersion + "，接收器 v" + AppInfo.Version +
                        "（可以继续使用，建议更新）");
                }
                var h = Connected;
                if (h != null) h(true);
                ReadLoop();
            }
            catch (Exception ex)
            {
                EmitLog("会话结束：" + ex.Message);
            }
            finally
            {
                Close();
            }
        }

        public void RunClient()
        {
            try
            {
                string tokenText = Encoding.UTF8.GetString(token);
                WriteAscii("EK2 " + AppInfo.Version + " " + tokenText + "\n");
                stream.ReadTimeout = 6000;
                string line = ReadLine(stream, 128);
                if (line == null)
                {
                    throw new IOException("手机无响应：请确认手机已开始键盘、ADB 已转发；若仍失败，请把手机端配对令牌改成接收器窗口的 " +
                        (tokenText.Length > 0 ? tokenText : "6 位令牌") + "，或清空手机令牌");
                }
                if (!line.StartsWith("OK", StringComparison.Ordinal))
                {
                    if (line.Trim().IndexOf("ERR token", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        throw new IOException("配对令牌不一致：请把手机端配对令牌改成接收器窗口的 " +
                            (tokenText.Length > 0 ? tokenText : "6 位令牌") + "，或清空手机令牌");
                    }
                    throw new IOException("手机拒绝连接：" + line.Trim());
                }
                string ack = line.Trim();
                string remoteVersion = "2.0.0";
                if (ack.StartsWith("OK 2 ", StringComparison.Ordinal))
                {
                    string rest = ack.Substring(5);
                    int split = rest.IndexOf(' ');
                    remoteVersion = split >= 0 ? rest.Substring(0, split) : rest;
                }
                stream.ReadTimeout = Timeout.Infinite;
                EmitLog("手机握手成功");
                if (!remoteVersion.Equals(AppInfo.Version, StringComparison.Ordinal))
                {
                    EmitLog("版本不一致：手机 v" + remoteVersion + "，接收器 v" + AppInfo.Version +
                        "（可以继续使用，建议更新）");
                }
                var h = Connected;
                if (h != null) h(true);
                ReadLoop();
            }
            catch (Exception ex)
            {
                EmitLog("ADB 会话结束：" + ex.Message);
            }
            finally
            {
                Close();
            }
        }

        private void ReadLoop()
        {
            byte[] frame = new byte[Protocol.FrameLength];
            while (open)
            {
                if (!ReadExact(frame, frame.Length)) break;
                HandleFrame(frame);
            }
        }

        private void HandleFrame(byte[] frame)
        {
            if (frame[0] != (byte)'E' || frame[1] != (byte)'K' || frame[2] != 1)
            {
                EmitLog("丢弃非法帧");
                return;
            }
            if (!Protocol.Verify(frame, token))
            {
                EmitLog("丢弃 HMAC 校验失败的帧");
                return;
            }
            int type = frame[3];
            int seq = Protocol.GetInt(frame, 4);
            int mods = frame[8];
            int count = frame[9];
            if (count > 6) return;
            int[] usages = new int[count];
            for (int i = 0; i < count; i++) usages[i] = frame[10 + i];

            switch (type)
            {
                case Protocol.TypeKey:
                    Injector.Apply(mods, usages, lastMods, lastUsages, EmitLog);
                    bool changed = !SameUsages(usages, lastUsages);
                    lastMods = mods;
                    Array.Clear(lastUsages, 0, lastUsages.Length);
                    Array.Copy(usages, lastUsages, Math.Min(6, usages.Length));
                    int candidate = 0;
                    foreach (int u in usages)
                        if (u >= 0x04 && u <= 0xE7) candidate = u;
                    if (candidate != 0 && (changed || repeatUsage != candidate))
                        StartRepeat(candidate);
                    else if (candidate == 0)
                        StopRepeat();
                    break;
                case Protocol.TypeRelease:
                    StopRepeat();
                    Injector.ReleaseAll(lastMods, lastUsages);
                    lastMods = 0;
                    Array.Clear(lastUsages, 0, lastUsages.Length);
                    EmitLog("收到释放全部按键");
                    break;
                case Protocol.TypePing:
                    SendControl(Protocol.TypePong, seq);
                    break;
            }
        }

        private static bool SameUsages(int[] a, int[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private void StartRepeat(int usage)
        {
            StopRepeat();
            repeatUsage = usage;
            int generation = ++repeatGeneration;
            repeatTimer = new System.Threading.Timer(delegate
            {
                if (!open || repeatUsage != usage || generation != repeatGeneration) return;
                Injector.Repeat(usage);
            }, null, 480, 45);
        }

        private void StopRepeat()
        {
            repeatGeneration++;
            repeatUsage = 0;
            var timer = repeatTimer;
            repeatTimer = null;
            if (timer != null)
            {
                try { timer.Dispose(); } catch { }
            }
        }

        private void SendControl(int type, int seq)
        {
            byte[] f = Protocol.ControlFrame(type, seq, token);
            lock (sync)
            {
                try
                {
                    stream.Write(f, 0, f.Length);
                }
                catch { }
            }
        }

        public void ReleaseAll()
        {
            StopRepeat();
            Injector.ReleaseAll(lastMods, lastUsages);
            lastMods = 0;
            Array.Clear(lastUsages, 0, lastUsages.Length);
            SendControl(Protocol.TypeRelease, 0);
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            StopRepeat();
            try
            {
                Injector.ReleaseAll(lastMods, lastUsages);
            }
            catch { }
            lastMods = 0;
            Array.Clear(lastUsages, 0, lastUsages.Length);
            try { client.Close(); } catch { }
            var h = Closed;
            if (h != null) h();
        }

        private bool ReadExact(byte[] buf, int len)
        {
            int off = 0;
            while (off < len)
            {
                int n;
                try { n = stream.Read(buf, off, len - off); }
                catch { return false; }
                if (n <= 0) return false;
                off += n;
            }
            return true;
        }

        private void WriteAscii(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            lock (sync)
            {
                stream.Write(b, 0, b.Length);
                stream.Flush();
            }
        }

        private static string ReadLine(Stream s, int max)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < max; i++)
            {
                int c = s.ReadByte();
                if (c < 0) return null;
                if (c == '\n') return sb.ToString();
                sb.Append((char)c);
            }
            return null;
        }

        private void EmitLog(string s)
        {
            var h = Log;
            if (h != null) h(s);
        }
    }

    // =============================================================== protocol

    internal static class Protocol
    {
        public const int FrameLength = 22;
        public const int TypeHello = 1;
        public const int TypeKey = 3;
        public const int TypeRelease = 4;
        public const int TypePing = 5;
        public const int TypePong = 6;

        public static byte[] ControlFrame(int type, int seq, byte[] token)
        {
            return KeyFrame(type, seq, 0, new int[0], token);
        }

        public static byte[] KeyFrame(int type, int seq, int mods, int[] usages, byte[] token)
        {
            byte[] b = new byte[FrameLength];
            b[0] = (byte)'E';
            b[1] = (byte)'K';
            b[2] = 1;
            b[3] = (byte)type;
            PutInt(b, 4, seq);
            b[8] = (byte)mods;
            int n = Math.Min(usages.Length, 6);
            b[9] = (byte)n;
            for (int i = 0; i < n; i++) b[10 + i] = (byte)usages[i];
            byte[] mac = Hmac(token, b, 0, 16);
            Array.Copy(mac, 0, b, 16, 6);
            return b;
        }

        public static bool Verify(byte[] frame, byte[] token)
        {
            byte[] mac = Hmac(token, frame, 0, 16);
            int diff = 0;
            for (int i = 0; i < 6; i++) diff |= mac[i] ^ frame[16 + i];
            return diff == 0;
        }

        private static byte[] Hmac(byte[] key, byte[] data, int off, int len)
        {
            byte[] k = key.Length == 0 ? new byte[] { 0x50, 0x4B } : key;
            using (var h = new HMACSHA256(k))
            {
                byte[] full = h.ComputeHash(data, off, len);
                byte[] r = new byte[6];
                Array.Copy(full, 0, r, 0, 6);
                return r;
            }
        }

        public static int GetInt(byte[] b, int off)
        {
            return (b[off] << 24) | (b[off + 1] << 16) | (b[off + 2] << 8) | b[off + 3];
        }

        private static void PutInt(byte[] b, int off, int v)
        {
            b[off] = (byte)(v >> 24);
            b[off + 1] = (byte)(v >> 16);
            b[off + 2] = (byte)(v >> 8);
            b[off + 3] = (byte)v;
        }
    }

    // ================================================================ injector

    internal static class Injector
    {
        public static volatile bool DryRun;

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_SCANCODE = 0x0008;

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion u;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        private static readonly int[] Scan = new int[256];
        private static readonly bool[] Ext = new bool[256];
        private static int sendFailures;
        private static int lastSendError;

        static Injector()
        {
            Scan[0x04] = 0x1E; Scan[0x05] = 0x30; Scan[0x06] = 0x2E; Scan[0x07] = 0x20;
            Scan[0x08] = 0x12; Scan[0x09] = 0x21; Scan[0x0A] = 0x22; Scan[0x0B] = 0x23;
            Scan[0x0C] = 0x17; Scan[0x0D] = 0x24; Scan[0x0E] = 0x25; Scan[0x0F] = 0x26;
            Scan[0x10] = 0x32; Scan[0x11] = 0x31; Scan[0x12] = 0x18; Scan[0x13] = 0x19;
            Scan[0x14] = 0x10; Scan[0x15] = 0x13; Scan[0x16] = 0x1F; Scan[0x17] = 0x14;
            Scan[0x18] = 0x16; Scan[0x19] = 0x2F; Scan[0x1A] = 0x11; Scan[0x1B] = 0x2D;
            Scan[0x1C] = 0x15; Scan[0x1D] = 0x2C;
            Scan[0x1E] = 0x02; Scan[0x1F] = 0x03; Scan[0x20] = 0x04; Scan[0x21] = 0x05;
            Scan[0x22] = 0x06; Scan[0x23] = 0x07; Scan[0x24] = 0x08; Scan[0x25] = 0x09;
            Scan[0x26] = 0x0A; Scan[0x27] = 0x0B;
            Scan[0x28] = 0x1C; Scan[0x29] = 0x01; Scan[0x2A] = 0x0E; Scan[0x2B] = 0x0F;
            Scan[0x2C] = 0x39; Scan[0x2D] = 0x0C; Scan[0x2E] = 0x0D; Scan[0x2F] = 0x1A;
            Scan[0x30] = 0x1B; Scan[0x31] = 0x2B; Scan[0x33] = 0x27; Scan[0x34] = 0x28;
            Scan[0x35] = 0x29; Scan[0x36] = 0x33; Scan[0x37] = 0x34; Scan[0x38] = 0x35;
            Scan[0x39] = 0x3A;
            Scan[0x3A] = 0x3B; Scan[0x3B] = 0x3C; Scan[0x3C] = 0x3D; Scan[0x3D] = 0x3E;
            Scan[0x3E] = 0x3F; Scan[0x3F] = 0x40; Scan[0x40] = 0x41; Scan[0x41] = 0x42;
            Scan[0x42] = 0x43; Scan[0x43] = 0x44; Scan[0x44] = 0x57; Scan[0x45] = 0x58;
            Scan[0x46] = 0x37; Ext[0x46] = true;      // PrintScreen
            Scan[0x47] = 0x46;                          // ScrollLock
            Scan[0x48] = 0x45;                          // Pause (special-cased)
            Scan[0x49] = 0x52; Ext[0x49] = true;       // Insert
            Scan[0x4A] = 0x47; Ext[0x4A] = true;       // Home
            Scan[0x4B] = 0x49; Ext[0x4B] = true;       // PageUp
            Scan[0x4C] = 0x53; Ext[0x4C] = true;       // Delete
            Scan[0x4D] = 0x4F; Ext[0x4D] = true;       // End
            Scan[0x4E] = 0x51; Ext[0x4E] = true;       // PageDown
            Scan[0x4F] = 0x4D; Ext[0x4F] = true;       // Right
            Scan[0x50] = 0x4B; Ext[0x50] = true;       // Left
            Scan[0x51] = 0x50; Ext[0x51] = true;       // Down
            Scan[0x52] = 0x48; Ext[0x52] = true;       // Up
            Scan[0x65] = 0x5D; Ext[0x65] = true;       // Menu
            Scan[0xE0] = 0x1D; Scan[0xE1] = 0x2A; Scan[0xE2] = 0x38;
            Scan[0xE3] = 0x5B; Ext[0xE3] = true;
            Scan[0xE4] = 0x1D; Ext[0xE4] = true;
            Scan[0xE5] = 0x36; Scan[0xE6] = 0x38; Ext[0xE6] = true;
            Scan[0xE7] = 0x5C; Ext[0xE7] = true;
        }

        public static void Repeat(int usage)
        {
            if (usage >= 0x04 && usage <= 0xE7) Key(usage, true);
        }

        public static void Apply(int mods, int[] usages, int oldMods, int[] oldUsages,
                                 Action<string> log)
        {
            // Release keys first, then modifiers.
            foreach (int u in oldUsages)
            {
                if (u != 0 && !Contains(usages, u)) Key(u, false);
            }
            for (int bit = 0; bit < 8; bit++)
            {
                int m = 1 << bit;
                if ((oldMods & m) != 0 && (mods & m) == 0) Key(0xE0 + bit, false);
            }
            // Press modifiers first, then keys.
            for (int bit = 0; bit < 8; bit++)
            {
                int m = 1 << bit;
                if ((mods & m) != 0 && (oldMods & m) == 0) Key(0xE0 + bit, true);
            }
            foreach (int u in usages)
            {
                if (u != 0 && !Contains(oldUsages, u)) Key(u, true);
            }

            if (log != null && DryRun)
            {
                var sb = new StringBuilder("dry-run: mods=");
                sb.Append(mods).Append(" keys=[");
                foreach (int u in usages) sb.Append("0x").Append(u.ToString("X2")).Append(' ');
                sb.Append(']');
                log(sb.ToString());
            }
            else if (log != null && (usages.Length > 0 || oldUsages.Length > 0))
            {
                var sb = new StringBuilder("按键: mods=");
                sb.Append(mods).Append(" keys=[");
                foreach (int u in usages) sb.Append("0x").Append(u.ToString("X2")).Append(' ');
                sb.Append(']');
                log(sb.ToString());
            }

            if (log != null && sendFailures > 0)
            {
                log("SendInput 失败 " + sendFailures + " 次，错误码 " + lastSendError +
                    "（5=拒绝访问，请用「管理员重启」；0=输入被系统拦截）");
                sendFailures = 0;
            }

            if (log != null && mods == 0x07 && usages.Length == 1 && usages[0] == 0x4C)
            {
                log("检测到 Ctrl+Alt+Del：网络/ADB 无法触发 Windows 安全注意序列，请用蓝牙 HID。");
            }
        }

        public static void ReleaseAll(int mods, int[] usages)
        {
            foreach (int u in usages)
            {
                if (u != 0) Key(u, false);
            }
            for (int bit = 0; bit < 8; bit++)
            {
                if ((mods & (1 << bit)) != 0) Key(0xE0 + bit, false);
            }
        }

        private static bool Contains(int[] a, int v)
        {
            foreach (int x in a) if (x == v) return true;
            return false;
        }

        private static void Key(int usage, bool down)
        {
            if (DryRun) return;
            if (usage == 0x48)
            {
                SendVk(0x13, down); // Pause/Break
                return;
            }
            int scan = Scan[usage];
            if (scan == 0) return;
            var input = new INPUT { type = INPUT_KEYBOARD };
            input.u.ki.wVk = 0;
            input.u.ki.wScan = (ushort)scan;
            input.u.ki.dwFlags = KEYEVENTF_SCANCODE
                                 | (down ? 0u : KEYEVENTF_KEYUP)
                                 | (Ext[usage] ? KEYEVENTF_EXTENDEDKEY : 0u);
            if (SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT))) == 0)
            {
                lastSendError = Marshal.GetLastWin32Error();
                sendFailures++;
            }
        }

        private static void SendVk(ushort vk, bool down)
        {
            var input = new INPUT { type = INPUT_KEYBOARD };
            input.u.ki.wVk = vk;
            input.u.ki.wScan = 0;
            input.u.ki.dwFlags = down ? 0u : KEYEVENTF_KEYUP;
            if (SendInput(1, new[] { input }, Marshal.SizeOf(typeof(INPUT))) == 0)
            {
                lastSendError = Marshal.GetLastWin32Error();
                sendFailures++;
            }
        }
    }
}
