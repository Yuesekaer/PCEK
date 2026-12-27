using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace EmergencyKey
{
    internal static class AdbService
    {
        public static void ResetAuthorization(string adb)
        {
            if (!RunQuietProcess(adb, "kill-server"))
                throw new InvalidOperationException("无法停止 ADB 服务。");
            string keyDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".android");
            BackupKey(Path.Combine(keyDir, "adbkey"));
            BackupKey(Path.Combine(keyDir, "adbkey.pub"));
            if (!RunQuietProcess(adb, "start-server") || !RunQuietProcess(adb, "devices"))
                throw new InvalidOperationException("已备份密钥，但无法重新启动 ADB 或查询设备。");
        }

        private static void BackupKey(string path)
        {
            if (!File.Exists(path)) return;
            string backup = path + ".bak-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            File.Move(path, backup);
        }

        public static bool HasAuthorizedDevice(string adb)
        {
            // Starting the daemon with redirected pipes can keep the handles open.
            RunQuietProcess(adb, "start-server");
            foreach (string line in RunCapture(adb, "devices", 4000).Split('\n'))
                if (line.Trim().EndsWith("\tdevice", StringComparison.Ordinal)) return true;
            return false;
        }

        public static void RemoveForward(string adb, int port)
        {
            RunQuietProcess(adb, "forward --remove tcp:" + port);
        }

        public static bool TryForward(string adb, int localPort, int phonePort)
        {
            try
            {
                var psi = new ProcessStartInfo(adb,
                    "forward --no-rebind tcp:" + localPort + " tcp:" + phonePort)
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
                    var output = p.StandardOutput.ReadToEndAsync();
                    var error = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { if (!p.HasExited) p.Kill(); } catch { }
                        return "";
                    }
                    if (!Task.WaitAll(new Task[] { output, error }, timeoutMs)) return "";
                    return output.Result + "\n" + error.Result;
                }
            }
            catch
            {
                return "";
            }
        }

        private static bool RunQuietProcess(string exe, string arguments)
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
                        return false;
                    }
                    return p.ExitCode == 0;
                }
            }
            catch { return false; }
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
            foreach (string line in RunCapture("where", "adb", 2000).Split('\n'))
            {
                string candidate = line.Trim();
                if (File.Exists(candidate)) return candidate;
            }
            string local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Android\\Sdk\\platform-tools\\adb.exe");
            return File.Exists(local) ? local : null;
        }
    }
}
