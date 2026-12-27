using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal static class HelpDialog
    {
        private static void RenderManual(ThemedRichTextBox box)
        {
            string text = "";
            try
            {
                using (var stream = typeof(HelpDialog).Assembly.GetManifestResourceStream("PCEK.Help.PC.md"))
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

        private static void AppendManualLine(ThemedRichTextBox box, string line, bool heading)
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

        internal static void Show(Form owner)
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
                    Image = WindowStyle.LoadAppIcon(),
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
                Size helpArea = Screen.FromControl(owner).WorkingArea.Size;
                int maxWidth = Math.Max(1, helpArea.Width - 16);
                int maxHeight = Math.Max(1, helpArea.Height - 16);
                f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, maxWidth), Math.Min(f.MinimumSize.Height, maxHeight));
                f.ClientSize = new Size(Math.Min(f.Width, maxWidth), Math.Min(f.Height, maxHeight));
                title.Location = new Point((int)Math.Round(74 * helpScale), (int)Math.Round(12 * helpScale));
                sub.Location = new Point((int)Math.Round(76 * helpScale), (int)Math.Round(54 * helpScale));
                WindowDragHelper.AttachBackground(f, f);
                f.HandleCreated += delegate { WindowStyle.ApplyRoundRegion(f); };
                f.Resize += delegate { WindowStyle.ApplyRoundRegion(f); };
                WindowStyle.ApplyRoundRegion(f);
                f.ActiveControl = by;
                f.ShowDialog(owner);
            }
        }
    }
}
