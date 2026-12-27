using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace EmergencyKey
{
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
}
