using System;
using System.Drawing;
using System.Windows.Forms;

namespace EmergencyKey
{
    internal sealed partial class MainForm
    {
        private NotifyIcon tray;
        private TrayMenuForm trayMenu;

        private void BuildTray()
        {
            tray = new NotifyIcon
            {
                Icon = WindowStyle.CreateTrayIcon(),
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
    }
}
