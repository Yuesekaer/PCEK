using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed partial class MainForm
    {
        private Label statusLabel;
        private Label detailLabel;
        private Label modeSub;
        private Label portCaption;
        private RoundedInput tokenBox;
        private ThemedTextBox logBox;
        private Panel contentHost;
        private Button startBtn;
        private Button modeBtn;
        private Button addrCopyBtn;
        private Button fixBtn;
        private Button chooseAdbBtn;
        private Button refreshBtn;
        private Button themeBtn;

        private bool changingTheme;
        private Action applyThemeColors;
        private bool statusConnected;

        private void BuildUi()
        {
            var root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 226));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            root.Padding = new Padding(26);
            var content = new Panel { Dock = DockStyle.Fill, BackColor = Palette.Ink };
            content.Controls.Add(root);
            contentHost = content;
            Controls.Add(content);
            applyThemeColors = delegate { BackColor = content.BackColor = Palette.Ink; };
            var title = BuildHeader(root);
            var infoCard = BuildInfoCard(root);
            BuildButtons(root);
            var logCard = BuildLog(root);
            applyThemeColors();
            FitWindowToScreen(title, modeSub, infoCard, logCard);
            WindowDragHelper.AttachBackground(this, this);
        }

        private Label BuildHeader(TableLayoutPanel root)
        {
            var head = new Panel { Dock = DockStyle.Fill, BackColor = Palette.Ink };
            var icon = new PictureBox
            {
                Image = WindowStyle.LoadAppIcon(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(0, 8),
                Size = new Size(34, 34)
            };
            var title = new Label
            {
                Text = "PCEK · 接收器",
                Font = new Font("Microsoft YaHei UI", 22f, FontStyle.Bold),
                ForeColor = Palette.Text,
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(48, 0)
            };
            var sub = new Label
            {
                Text = receiver.AdbMode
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
            applyThemeColors += delegate
            {
                head.BackColor = Palette.Ink;
                ForeColor = title.ForeColor = Palette.Text;
                winMin.BackColor = winMax.BackColor = winClose.BackColor = Palette.Ink;
                sub.ForeColor = Palette.Muted;
            };
            return title;
        }

        private RoundedPanel BuildInfoCard(TableLayoutPanel root)
        {
            var info = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 4,
                BackColor = Palette.Surface,
                Padding = new Padding(12)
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
                Radius = 22,
                Padding = new Padding(8)
            };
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

            portCaption = Muted(receiver.AdbMode ? "ADB 端口" : "电脑地址");
            info.Controls.Add(portCaption, 0, 1);
            detailLabel = new Label
            {
                Text = receiver.AdbMode ? cfg.AdbPort.ToString() : cfg.Port.ToString(),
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
            // Store controls by role. The daytime text and nighttime
            // background are identical. Replacing RGB values recursively
            // recolors inherited backgrounds a second time.
            var captions = info.Controls.OfType<Label>().Where(l => info.GetColumn(l) == 0).ToArray();
            applyThemeColors += delegate
            {
                detailLabel.ForeColor = Palette.Text;
                infoCard.BackColor = info.BackColor = Palette.Surface;
                foreach (Label caption in captions) caption.ForeColor = Palette.Muted;
                statusLabel.ForeColor = statusConnected ? Palette.Mint : Palette.Amber;
                tokenBox.BackColor = tokenBox.Box.BackColor = Palette.Raised;
                tokenBox.Box.ForeColor = Palette.Accent;
                StyleSecondary(addrCopyBtn, renew, fixBtn, refreshBtn, copyToken, release);
            };
            return infoCard;
        }

        private void BuildButtons(TableLayoutPanel root)
        {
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
                Text = receiver.AdbMode ? "切换到局域网" : "切换到 USB/ADB",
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
            help.Click += delegate { HelpDialog.Show(this); };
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
            applyThemeColors += delegate
            {
                StyleSecondary(modeBtn, chooseAdbBtn, help, themeBtn);
                startBtn.BackColor = Palette.Accent;
                startBtn.ForeColor = Palette.AccentInk;
                themeBtn.Text = Palette.Dark ? "白日模式" : "黑夜模式";
            };
        }

        private RoundedPanel BuildLog(TableLayoutPanel root)
        {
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
                Radius = 18,
                Padding = new Padding(12)
            };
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
            applyThemeColors += delegate
            {
                foot.ForeColor = Palette.Dim;
                logCard.BackColor = logBox.BackColor = logBox.Box.BackColor = Palette.LogBg;
                logBox.Box.ForeColor = Palette.LogText;
            };
            return logCard;
        }

        private static void StyleSecondary(params Button[] secondary)
        {
            foreach (Button button in secondary)
            {
                button.BackColor = Palette.Raised;
                button.ForeColor = Palette.Text;
                button.FlatAppearance.BorderColor = Palette.Hairline;
            }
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

        private void UpdateModeUi()
        {
            addrCopyBtn.Visible = !receiver.AdbMode;
            fixBtn.Visible = refreshBtn.Visible = chooseAdbBtn.Visible = receiver.AdbMode;
            modeBtn.Text = receiver.AdbMode ? "切换到局域网" : "切换到 USB/ADB";
            if (receiver.AdbMode)
            {
                modeSub.Text = "USB/ADB 转发模式 · 手机端监听，PC 自动 adb forward";
                portCaption.Text = "ADB 端口";
                detailLabel.Text = cfg.AdbPort.ToString();
            }
            else
            {
                string ip = NetworkService.LocalIPv4();
                modeSub.Text = string.IsNullOrEmpty(ip)
                    ? "局域网模式 · 未检测到 IPv4，请连接 Wi‑Fi 或网线"
                    : "局域网模式 · 手机输入 " + ip + " : " + cfg.Port;
                portCaption.Text = "电脑地址";
                detailLabel.Text = string.IsNullOrEmpty(ip)
                    ? "未检测到 IPv4"
                    : ip + " : " + cfg.Port;
            }
        }
    }
}
