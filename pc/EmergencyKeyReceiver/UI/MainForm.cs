using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed partial class MainForm : Form
    {
        private readonly Config cfg;
        private readonly ReceiverController receiver;
        private readonly bool startHidden;
        private readonly string logPath;
        private bool exiting;
        private bool closingPrompt;
        private bool tokenWarned;
        private bool versionWarned;
        private bool repairingAdb;

        public MainForm(Config cfg, bool adbMode, string adbPath, bool startHidden, string logPath)
        {
            this.cfg = cfg;
            Palette.ApplyTheme(cfg.DarkTheme);
            receiver = new ReceiverController(cfg, adbMode, adbPath, Dispatch);
            receiver.Log += Log;
            receiver.Warning += OnWarning;
            receiver.Status += OnStatus;
            this.startHidden = startHidden;
            this.logPath = logPath;
            FormBorderStyle = FormBorderStyle.None;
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
            Icon = WindowStyle.CreateTrayIcon();

            BuildUi();
            CreateControl();
            BuildTray();
            receiver.Start();
        }

        private void Dispatch(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            if (!InvokeRequired) { action(); return; }
            try { BeginInvoke(action); }
            catch (InvalidOperationException) { /* Window closed while dispatching. */ }
        }

        private void OnStatus(ReceiverState state, string text)
        {
            if (state == ReceiverState.Stopped)
                tokenWarned = versionWarned = false;
            startBtn.Text = receiver.Running ? "停止" : "启动";
            UpdateModeUi();
            SetStatus(state == ReceiverState.Connected, text);
        }

        private void SetStatus(bool connected, string text)
        {
            statusConnected = connected;
            statusLabel.Text = "● " + text;
            statusLabel.ForeColor = connected ? Palette.Mint : Palette.Amber;
            if (connected)
            {
                tray.ShowBalloonTip(1500, "PCEK", "手机已连接，可以开始输入。", ToolTipIcon.Info);
            }
        }

        private void OnWarning(ReceiverWarning kind, string message)
        {
            if (kind == ReceiverWarning.VersionMismatch)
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
            else if (kind == ReceiverWarning.TokenMismatch)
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

        private void ToggleRunning()
        {
            if (repairingAdb && receiver.AdbMode) return;
            if (receiver.Running) receiver.Stop();
            else receiver.Start();
        }

        private void ToggleMode()
        {
            if (repairingAdb) return;
            receiver.Restart(!receiver.AdbMode);
            if (!receiver.Running) return;
            if (receiver.AdbMode)
            {
                Log("已切换到 USB/ADB 模式。请连接数据线、手机开启 USB 调试并选择“ADB 转发”→ 开始键盘。");
            }
            else
            {
                Log("已切换到局域网模式，不再使用数据线。手机选「局域网」，填上方电脑地址、端口 "
                    + cfg.Port + " 和配对令牌。");
            }
        }

        private void RefreshReceiver()
        {
            if (repairingAdb && receiver.AdbMode) return;
            Log("手动刷新连接" + (receiver.AdbMode ? "（ADB）" : "（局域网）"));
            receiver.Restart(receiver.AdbMode);
        }

        private void ReleaseAll()
        {
            receiver.ReleaseAll();
            Log("已释放全部按键");
        }

        private void CopyAddress()
        {
            if (receiver.AdbMode)
            {
                Log("当前是 USB/ADB 模式；局域网地址只在局域网模式下显示。");
                return;
            }
            string ip = NetworkService.LocalIPv4();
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

        private void ChooseAdbExecutable()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "选择 adb.exe（Android SDK Platform-Tools）";
                dlg.Filter = "adb.exe|adb.exe|可执行文件|*.exe";
                dlg.CheckFileExists = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                receiver.SelectAdb(dlg.FileName);
                Log("已选择 adb：" + dlg.FileName);
            }
        }

        private async void ResetAdbAuthorization()
        {
            if (repairingAdb) return;
            if (MessageBox.Show(
                    "将备份并重置本机 adbkey，然后重新触发手机的“允许 USB 调试”弹窗。\n\n" +
                    "所有曾经授权过这台电脑的设备都需要重新授权一次。继续？",
                    "修复 ADB 授权", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }
            string adb = receiver.AdbPath ?? AdbService.FindAdb();
            if (string.IsNullOrEmpty(adb))
            {
                Log("未找到 adb，无法重置授权。");
                return;
            }
            repairingAdb = true;
            fixBtn.Enabled = modeBtn.Enabled = chooseAdbBtn.Enabled = false;
            if (receiver.AdbMode) refreshBtn.Enabled = startBtn.Enabled = false;
            bool resume = receiver.AdbMode && receiver.Running;
            if (resume) receiver.Stop();
            try
            {
                await Task.Run(() => AdbService.ResetAuthorization(adb));
                if (IsDisposed || exiting) return;
                Log("已重置本机 ADB 密钥。请解锁手机、重新插拔 USB，看到“允许 USB 调试”时勾选始终允许并点允许。");
                ShowFromTray();
            }
            catch (Exception ex)
            {
                if (!IsDisposed) Log("修复授权失败：" + ex.Message);
            }
            finally
            {
                repairingAdb = false;
                if (!IsDisposed && !exiting)
                {
                    fixBtn.Enabled = modeBtn.Enabled = chooseAdbBtn.Enabled = true;
                    refreshBtn.Enabled = startBtn.Enabled = true;
                    if (resume) receiver.Start();
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && !closingPrompt && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                closingPrompt = true;
                CloseChoice choice;
                try { choice = CloseDialog.Show(this); }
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
            receiver.Dispose();
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
            base.OnFormClosing(e);
        }
    }
}
